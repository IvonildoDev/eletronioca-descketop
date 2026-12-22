using Microsoft.Data.Sqlite;
using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class PartService
{
    readonly Database _db;
    public PartService(Database db) { _db = db; }

    public List<Part> List(string? search = null, string? category = null, bool lowStockOnly = false, bool activeOnly = false) => _db.Run(u =>
    {
        var like = $"%{search?.Trim()}%";
        return u.Query<Part>(
            @"SELECT * FROM parts
              WHERE (@s = '' OR sku LIKE @like OR name LIKE @like OR compatible_equipments LIKE @like OR barcode LIKE @like)
                AND (@cat IS NULL OR category=@cat) AND (@low=0 OR stock_quantity <= min_stock) AND (@act=0 OR active=1)
              ORDER BY (stock_quantity <= min_stock) DESC, name COLLATE NOCASE",
            new { s = search?.Trim() ?? "", like, cat = category, low = lowStockOnly ? 1 : 0, act = activeOnly ? 1 : 0 });
    });

    public List<string> Categories() => _db.Run(u => u.Query<string>("SELECT DISTINCT category FROM parts ORDER BY category"));

    public Part Get(long id) => _db.Run(u => u.First<Part>("SELECT * FROM parts WHERE id=@id", new { id })) ?? throw new AppException("Peça não encontrada no estoque.");

    /// <summary>Busca exata por código de barras ou SKU (leitor de código de barras).</summary>
    public Part? FindByCode(string code) => _db.Run(u => u.First<Part>("SELECT * FROM parts WHERE barcode=@c OR sku=@c COLLATE NOCASE", new { c = code.Trim() }));

    public Part Save(Part p, long userId)
    {
        Validate.Required(p.Sku, "Código SKU é obrigatório.");
        Validate.Required(p.Name, "Nome da peça é obrigatório.");
        if (p.CostPrice < 0 || p.SalePrice < 0) throw new AppException("Preços não podem ser negativos.");
        if (p.StockQuantity < 0 || p.MinStock < 0) throw new AppException("Quantidades não podem ser negativas.");
        p.Sku = p.Sku.Trim();
        p.Barcode = Validate.Empty(p.Barcode);
        p.Category = string.IsNullOrWhiteSpace(p.Category) ? "Geral" : p.Category.Trim();
        p.Unit = string.IsNullOrWhiteSpace(p.Unit) ? "UN" : p.Unit.Trim();
        p.CostPrice = Money.Round(p.CostPrice);
        p.SalePrice = Money.Round(p.SalePrice);

        try
        {
            return _db.Run(u =>
            {
                if (p.Id == 0)
                {
                    p.Id = u.Insert(
                        @"INSERT INTO parts (sku,barcode,name,description,category,compatible_equipments,cost_price,sale_price,stock_quantity,min_stock,unit,location,active)
                          VALUES (@Sku,@Barcode,@Name,@Description,@Category,@CompatibleEquipments,@CostPrice,@SalePrice,@StockQuantity,@MinStock,@Unit,@Location,@Active)", p);
                    if (p.StockQuantity > 0)
                        AddMovement(u, p.Id, null, "entrada", p.StockQuantity, 0, p.StockQuantity, p.CostPrice, "Estoque inicial no cadastro da peça", userId);
                }
                else
                {
                    // A quantidade só muda por movimentação de estoque; a edição não mexe nela
                    if (u.Exec(
                        @"UPDATE parts SET sku=@Sku,barcode=@Barcode,name=@Name,description=@Description,category=@Category,compatible_equipments=@CompatibleEquipments,
                            cost_price=@CostPrice,sale_price=@SalePrice,min_stock=@MinStock,unit=@Unit,location=@Location,active=@Active,
                            updated_at=datetime('now','localtime') WHERE id=@Id", p) == 0)
                        throw new AppException("Peça não encontrada no estoque.");
                }
                return u.First<Part>("SELECT * FROM parts WHERE id=@id", new { id = p.Id })!;
            });
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new AppException("Já existe uma peça com este SKU ou código de barras.");
        }
    }

    /// <summary>Cadastra a lista padrão (TV Smart e micro-ondas), pulando SKUs que já existem. Devolve quantas foram criadas.</summary>
    public int ImportCatalog(long userId)
    {
        int created = 0;
        foreach (var p in PartCatalog.Items())
        {
            if (_db.Run(u => u.Scalar<long>("SELECT COUNT(*) FROM parts WHERE sku=@s COLLATE NOCASE", new { s = p.Sku })) > 0) continue;
            Save(p, userId);
            created++;
        }
        return created;
    }

    internal static void AddMovement(Unit u, long partId, long? osId, string type, int qty, int prev, int next, decimal unitCost, string? reason, long? userId) =>
        u.Exec(
            @"INSERT INTO stock_movements (part_id,service_order_id,movement_type,quantity,previous_quantity,new_quantity,unit_cost,reason,created_by)
              VALUES (@partId,@osId,@type,@qty,@prev,@next,@unitCost,@reason,@userId)",
            new { partId, osId, type, qty, prev, next, unitCost, reason, userId });

    /// <summary>Entrada soma, saída subtrai, ajuste define a quantidade final (contagem).</summary>
    public (Part Part, bool LowStock) RegisterMovement(long partId, string type, int quantity, string reason, long userId, decimal? unitCost = null)
    {
        if (type is not ("entrada" or "saida" or "ajuste")) throw new AppException("Tipo deve ser entrada, saída ou ajuste.");
        if (quantity < 0 || (quantity == 0 && type != "ajuste")) throw new AppException("Quantidade deve ser maior que zero.");
        Validate.Required(reason, "Informe o motivo da movimentação.");

        return _db.Run(u =>
        {
            var part = u.First<Part>("SELECT * FROM parts WHERE id=@partId", new { partId }) ?? throw new AppException("Peça não encontrada no estoque.");
            var prev = part.StockQuantity;
            var next = type switch
            {
                "entrada" => prev + quantity,
                "saida" when prev < quantity => throw new AppException($"Estoque insuficiente para \"{part.Name}\". Disponível: {prev} {part.Unit}."),
                "saida" => prev - quantity,
                _ => quantity,
            };
            u.Exec("UPDATE parts SET stock_quantity=@next, updated_at=datetime('now','localtime') WHERE id=@partId", new { next, partId });
            // No ajuste a quantidade registrada é a diferença contada (mínimo 1, por regra da tabela)
            var recorded = type == "ajuste" ? Math.Max(1, Math.Abs(next - prev)) : quantity;
            AddMovement(u, partId, null, type, recorded, prev, next, unitCost ?? part.CostPrice, reason.Trim(), userId);
            var updated = u.First<Part>("SELECT * FROM parts WHERE id=@partId", new { partId })!;
            return (updated, updated.IsLowStock);
        });
    }

    public List<StockMovement> Movements(long? partId = null, int limit = 300) => _db.Run(u => u.Query<StockMovement>(
        @"SELECT m.*, p.name AS part_name, p.sku, u.name AS created_by_name
          FROM stock_movements m JOIN parts p ON p.id = m.part_id LEFT JOIN users u ON u.id = m.created_by
          WHERE (@partId IS NULL OR m.part_id=@partId) ORDER BY m.id DESC LIMIT @limit", new { partId, limit }));
}
