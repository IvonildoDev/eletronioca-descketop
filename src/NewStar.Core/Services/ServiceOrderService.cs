using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class ServiceOrderFilter
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Priority { get; set; }
    public long? TechnicianId { get; set; }
    public long? CustomerId { get; set; }
    public bool OverdueOnly { get; set; }
    /// <summary>Esconde as OS entregues e canceladas (visão de trabalho do dia a dia).</summary>
    public bool OpenOnly { get; set; }
    public int Limit { get; set; } = 500;
}

public class NewServiceOrder
{
    public long CustomerId { get; set; }
    public long EquipmentId { get; set; }
    public long? TechnicianId { get; set; }
    public string Priority { get; set; } = "Normal";
    public string ReportedDefect { get; set; } = "";
    public DateTime? EstimatedDeadline { get; set; }
    public int WarrantyDays { get; set; } = 90;
    public string? InternalNotes { get; set; }
    public bool IsWarrantyReturn { get; set; }
    public long? ParentOsId { get; set; }
}

public class ServiceOrderUpdate
{
    public long? TechnicianId { get; set; }
    public string Priority { get; set; } = "Normal";
    public string ReportedDefect { get; set; } = "";
    public string? TechnicalDiagnosis { get; set; }
    public string? SolutionApplied { get; set; }
    public string? InternalNotes { get; set; }
    /// <summary>Total de peças: as lançadas do estoque mais o valor avulso digitado.</summary>
    public decimal PartsCost { get; set; }
    public decimal LaborCost { get; set; }
    public decimal Discount { get; set; }
    public bool BudgetApproved { get; set; }
    public string? BudgetNotes { get; set; }
    public DateTime? EstimatedDeadline { get; set; }
    public int WarrantyDays { get; set; } = 90;
}

public class AddPartResult
{
    public ServiceOrder Order { get; set; } = new();
    public bool LowStockAlert { get; set; }
    public string PartName { get; set; } = "";
    public int RemainingStock { get; set; }
}

public class ServiceOrderService
{
    readonly Database _db;
    public ServiceOrderService(Database db) { _db = db; }

    const string ListSelect = @"
        SELECT os.*, c.name AS customer_name, c.phone AS customer_phone, c.person_type AS customer_type,
               e.category AS equipment_category, e.subtype AS equipment_subtype, e.brand AS equipment_brand,
               e.model AS equipment_model, e.serial_number AS equipment_serial,
               t.name AS technician_name, u.name AS opened_by_name
        FROM service_orders os
        JOIN customers c ON c.id = os.customer_id
        JOIN equipments e ON e.id = os.equipment_id
        LEFT JOIN technicians t ON t.id = os.technician_id
        LEFT JOIN users u ON u.id = os.opened_by";

    const string DetailSelect = @"
        SELECT os.*, c.name AS customer_name, c.trade_name AS customer_trade_name, c.person_type AS customer_type,
               c.document AS customer_document, c.phone AS customer_phone, c.email AS customer_email,
               TRIM(COALESCE(c.street,'') || CASE WHEN c.number IS NOT NULL AND c.number<>'' THEN ', ' || c.number ELSE '' END
                 || CASE WHEN c.neighborhood IS NOT NULL AND c.neighborhood<>'' THEN ' - ' || c.neighborhood ELSE '' END
                 || CASE WHEN c.city IS NOT NULL AND c.city<>'' THEN ', ' || c.city ELSE '' END
                 || CASE WHEN c.state IS NOT NULL AND c.state<>'' THEN '/' || c.state ELSE '' END
                 || CASE WHEN c.zip_code IS NOT NULL AND c.zip_code<>'' THEN ' - CEP ' || c.zip_code ELSE '' END) AS customer_address,
               e.category AS equipment_category, e.subtype AS equipment_subtype, e.brand AS equipment_brand,
               e.model AS equipment_model, e.serial_number AS equipment_serial, e.voltage AS equipment_voltage,
               e.accessories AS equipment_accessories, e.entry_condition AS equipment_entry_condition,
               t.name AS technician_name, u.name AS opened_by_name
        FROM service_orders os
        JOIN customers c ON c.id = os.customer_id
        JOIN equipments e ON e.id = os.equipment_id
        LEFT JOIN technicians t ON t.id = os.technician_id
        LEFT JOIN users u ON u.id = os.opened_by";

    public List<ServiceOrder> List(ServiceOrderFilter? f = null) => _db.Run(u =>
    {
        f ??= new ServiceOrderFilter();
        var like = $"%{f.Search?.Trim()}%";
        return u.Query<ServiceOrder>(
            $@"{ListSelect}
               WHERE (@s = '' OR os.os_number LIKE @like OR c.name LIKE @like OR e.brand LIKE @like OR e.model LIKE @like OR e.serial_number LIKE @like OR e.barcode LIKE @like)
                 AND (@status IS NULL OR os.status = @status)
                 AND (@prio IS NULL OR os.priority = @prio)
                 AND (@tech IS NULL OR os.technician_id = @tech)
                 AND (@cust IS NULL OR os.customer_id = @cust)
                 AND (@overdue = 0 OR (os.estimated_deadline IS NOT NULL AND date(os.estimated_deadline) < date('now','localtime')
                                       AND os.status NOT IN ('Finalizado','Entregue','Cancelado')))
                 AND (@open = 0 OR os.status NOT IN ('Entregue','Cancelado'))
               ORDER BY CASE os.priority WHEN 'Urgente' THEN 1 WHEN 'Alta' THEN 2 WHEN 'Normal' THEN 3 ELSE 4 END, os.created_at DESC
               LIMIT @limit",
            new
            {
                s = f.Search?.Trim() ?? "", like, status = f.Status, prio = f.Priority, tech = f.TechnicianId, cust = f.CustomerId,
                overdue = f.OverdueOnly ? 1 : 0, open = f.OpenOnly ? 1 : 0, limit = f.Limit,
            });
    });

    public ServiceOrder Get(long id) => _db.Run(u => Load(u, id)) ?? throw new AppException("Ordem de Serviço não encontrada.");

    internal static ServiceOrder? Load(Unit u, long id)
    {
        var os = u.First<ServiceOrder>($"{DetailSelect} WHERE os.id=@id", new { id });
        if (os is null) return null;
        os.Parts = u.Query<ServiceOrderPart>(
            @"SELECT sop.*, p.sku, p.name AS part_name, p.unit FROM service_order_parts sop JOIN parts p ON p.id=sop.part_id
              WHERE sop.service_order_id=@id ORDER BY sop.id", new { id });
        os.StatusHistory = u.Query<StatusHistory>(
            @"SELECT h.*, u.name AS changed_by_name FROM service_order_status_history h LEFT JOIN users u ON u.id=h.changed_by
              WHERE h.service_order_id=@id ORDER BY h.id DESC", new { id });
        os.Photos = u.Query<EquipmentPhoto>(
            "SELECT * FROM equipment_photos WHERE equipment_id=@eq OR service_order_id=@id ORDER BY photo_type, created_at DESC", new { eq = os.EquipmentId, id });
        os.Receivables = u.Query<Receivable>("SELECT * FROM accounts_receivable WHERE service_order_id=@id ORDER BY id DESC", new { id });
        return os;
    }

    public ServiceOrder Create(NewServiceOrder data, long userId)
    {
        Validate.Required(data.ReportedDefect, "Defeito relatado é obrigatório.");
        if (!Lists.Priorities.Contains(data.Priority)) throw new AppException("Prioridade inválida.");
        if (data.WarrantyDays is < 0 or > 3650) throw new AppException("Garantia inválida.");

        return _db.Run(u =>
        {
            var equipment = u.First<Equipment>("SELECT * FROM equipments WHERE id=@id", new { id = data.EquipmentId }) ?? throw new AppException("Equipamento não encontrado.");
            if (u.Scalar<long>("SELECT COUNT(*) FROM customers WHERE id=@id", new { id = data.CustomerId }) == 0) throw new AppException("Cliente não encontrado.");
            if (equipment.CustomerId != data.CustomerId) throw new AppException("O equipamento selecionado não pertence a este cliente.");

            const string initial = "Aguardando diagnóstico";
            var id = u.Insert(
                @"INSERT INTO service_orders (customer_id,equipment_id,technician_id,opened_by,status,priority,reported_defect,estimated_deadline,warranty_days,internal_notes,is_warranty_return,parent_os_id)
                  VALUES (@CustomerId,@EquipmentId,@TechnicianId,@userId,@initial,@Priority,@ReportedDefect,@EstimatedDeadline,@WarrantyDays,@InternalNotes,@IsWarrantyReturn,@ParentOsId)",
                new
                {
                    data.CustomerId, data.EquipmentId, data.TechnicianId, userId, initial, data.Priority, ReportedDefect = data.ReportedDefect.Trim(),
                    EstimatedDeadline = data.EstimatedDeadline?.Date, data.WarrantyDays, InternalNotes = Validate.Empty(data.InternalNotes), data.IsWarrantyReturn, data.ParentOsId,
                });
            u.Exec("UPDATE service_orders SET os_number=@n WHERE id=@id", new { n = $"OS-{DateTime.Now.Year}-{id:D4}", id });
            AddHistory(u, id, null, initial, "Ordem de Serviço aberta no sistema.", userId);
            return Load(u, id)!;
        });
    }

    public ServiceOrder Update(long id, ServiceOrderUpdate d, long userId) => _db.Run(u =>
    {
        var existing = Load(u, id) ?? throw new AppException("Ordem de Serviço não encontrada.");
        if (existing.IsClosed) throw new AppException($"Não é possível editar uma OS com status \"{existing.Status}\".");
        Validate.Required(d.ReportedDefect, "Defeito relatado é obrigatório.");
        if (!Lists.Priorities.Contains(d.Priority)) throw new AppException("Prioridade inválida.");
        if (d.PartsCost < 0 || d.LaborCost < 0 || d.Discount < 0) throw new AppException("Valores não podem ser negativos.");

        // "Peças (R$)" = peças lançadas do estoque + valor avulso digitado; grava só o avulso
        var stockParts = existing.Parts.Sum(p => p.TotalPrice);
        var extra = Money.Round(d.PartsCost - stockParts);
        if (extra < 0)
            throw new AppException($"O valor de peças não pode ser menor que as peças lançadas do estoque ({Money.Format(stockParts)}). Estorne a peça ou use o desconto.");

        var approvedAt = d.BudgetApproved
            ? (existing.BudgetApproved ? existing.BudgetApprovedAt : DateTime.Now)
            : null;

        u.Exec(
            @"UPDATE service_orders SET technician_id=@TechnicianId, priority=@Priority, reported_defect=@ReportedDefect, technical_diagnosis=@TechnicalDiagnosis,
                solution_applied=@SolutionApplied, internal_notes=@InternalNotes, labor_cost=@LaborCost, parts_extra_cost=@extra, discount=@Discount,
                budget_approved=@BudgetApproved, budget_approved_at=@approvedAt, budget_notes=@BudgetNotes, estimated_deadline=@deadline, warranty_days=@WarrantyDays,
                updated_at=datetime('now','localtime') WHERE id=@id",
            new
            {
                d.TechnicianId, d.Priority, ReportedDefect = d.ReportedDefect.Trim(), d.TechnicalDiagnosis, d.SolutionApplied, d.InternalNotes,
                LaborCost = Money.Round(d.LaborCost), extra, Discount = Money.Round(d.Discount), d.BudgetApproved, approvedAt, d.BudgetNotes,
                deadline = d.EstimatedDeadline?.Date, d.WarrantyDays, id,
            });
        Recalculate(u, id);
        return Load(u, id)!;
    });

    public ServiceOrder ChangeStatus(long id, string newStatus, string? notes, long userId) => _db.Run(u => ChangeStatus(u, id, newStatus, notes, userId));

    internal static ServiceOrder ChangeStatus(Unit u, long id, string newStatus, string? notes, long userId)
    {
        if (!Lists.OsStatuses.Contains(newStatus)) throw new AppException("Status inválido para Ordem de Serviço.");
        var existing = Load(u, id) ?? throw new AppException("Ordem de Serviço não encontrada.");
        if (existing.Status == newStatus) throw new AppException($"A OS já está com o status \"{newStatus}\".");
        if (existing.Status == "Entregue") throw new AppException("Uma OS entregue não pode mudar de status.");
        // A entrega é feita pelo Caixa, e só de serviço finalizado
        if (newStatus == "Entregue" && existing.Status != "Finalizado")
            throw new AppException("Só é possível entregar uma OS com status \"Finalizado\", pela tela Caixa.");

        var now = DateTime.Now;
        // Ao entrar no Caixa (pronto ou devolução), o cliente precisa ser avisado de novo
        if (newStatus is "Finalizado" or "Cancelado")
            u.Exec("UPDATE service_orders SET contacted_at=NULL, contacted_by=NULL, contact_reached=NULL, contact_notes=NULL, returned_at=NULL WHERE id=@id", new { id });

        if (newStatus == "Em reparo" && !existing.BudgetApproved && existing.TotalCost > 0)
            u.Exec("UPDATE service_orders SET budget_approved=1, budget_approved_at=@now WHERE id=@id", new { now, id });

        if (newStatus is "Finalizado" or "Entregue")
        {
            u.Exec("UPDATE service_orders SET finished_at=COALESCE(finished_at,@now) WHERE id=@id", new { now, id });
            if (existing.WarrantyDays > 0)
                u.Exec("UPDATE service_orders SET warranty_expires_at=@exp WHERE id=@id", new { exp = now.Date.AddDays(existing.WarrantyDays), id });
        }

        if (newStatus == "Entregue")
        {
            u.Exec("UPDATE service_orders SET delivered_at=@now WHERE id=@id", new { now, id });
            // Gera a conta a receber se há valor e nenhuma conta ativa
            if (existing.TotalCost > 0 && existing.Receivables.All(r => r.Status == "Cancelado"))
                u.Exec(
                    @"INSERT INTO accounts_receivable (service_order_id,customer_id,description,amount,due_date,notes,created_by)
                      VALUES (@id,@cust,@desc,@amount,@due,'Gerado automaticamente na entrega do equipamento.',@userId)",
                    new
                    {
                        id, cust = existing.CustomerId, desc = $"Serviço referente à {existing.OsNumber} ({existing.EquipmentBrand} {existing.EquipmentModel})",
                        amount = existing.TotalCost, due = now.Date.AddDays(7), userId,
                    });
        }

        // Cancelamento devolve ao estoque as peças usadas
        if (newStatus == "Cancelado" && existing.Parts.Count > 0)
        {
            foreach (var item in existing.Parts)
            {
                RestockPart(u, item, id, existing.OsNumber, $"Estorno automático por cancelamento da {existing.OsNumber}", userId);
                u.Exec("DELETE FROM service_order_parts WHERE id=@id", new { id = item.Id });
            }
            Recalculate(u, id);
        }

        u.Exec("UPDATE service_orders SET status=@newStatus, updated_at=datetime('now','localtime') WHERE id=@id", new { newStatus, id });
        AddHistory(u, id, existing.Status, newStatus, string.IsNullOrWhiteSpace(notes) ? $"Status alterado para {newStatus}." : notes.Trim(), userId);
        return Load(u, id)!;
    }

    static void RestockPart(Unit u, ServiceOrderPart item, long osId, string osNumber, string reason, long userId)
    {
        var part = u.First<Part>("SELECT * FROM parts WHERE id=@id", new { id = item.PartId });
        if (part is null) return;
        var next = part.StockQuantity + item.Quantity;
        u.Exec("UPDATE parts SET stock_quantity=@next WHERE id=@id", new { next, id = part.Id });
        PartService.AddMovement(u, part.Id, osId, "estorno", item.Quantity, part.StockQuantity, next, part.CostPrice, reason, userId);
    }

    public AddPartResult AddPart(long osId, long partId, int quantity, decimal? unitPrice, long userId) => _db.Run(u =>
    {
        if (quantity <= 0) throw new AppException("Quantidade deve ser maior que zero.");
        if (unitPrice < 0) throw new AppException("Preço inválido.");
        var os = Load(u, osId) ?? throw new AppException("Ordem de Serviço não encontrada.");
        if (os.IsClosed) throw new AppException($"Não é possível adicionar peças em OS com status \"{os.Status}\".");
        var part = u.First<Part>("SELECT * FROM parts WHERE id=@partId", new { partId }) ?? throw new AppException("Peça não encontrada no estoque.");
        if (!part.Active) throw new AppException("Esta peça está inativa no catálogo.");
        if (part.StockQuantity < quantity) throw new AppException($"Estoque insuficiente para \"{part.Name}\". Disponível: {part.StockQuantity} {part.Unit}.");

        var price = Money.Round(unitPrice ?? part.SalePrice);
        var next = part.StockQuantity - quantity;
        u.Exec("UPDATE parts SET stock_quantity=@next WHERE id=@partId", new { next, partId });
        PartService.AddMovement(u, partId, osId, "saida", quantity, part.StockQuantity, next, part.CostPrice, $"Baixa automática utilizada na {os.OsNumber}", userId);
        u.Exec("INSERT INTO service_order_parts (service_order_id,part_id,quantity,unit_price,total_price,added_by) VALUES (@osId,@partId,@quantity,@price,@total,@userId)",
            new { osId, partId, quantity, price, total = Money.Round(price * quantity), userId });
        Recalculate(u, osId);
        return new AddPartResult { Order = Load(u, osId)!, LowStockAlert = next <= part.MinStock, PartName = part.Name, RemainingStock = next };
    });

    public ServiceOrder RemovePart(long osId, long orderPartId, long userId) => _db.Run(u =>
    {
        var os = Load(u, osId) ?? throw new AppException("Ordem de Serviço não encontrada.");
        if (os.IsClosed) throw new AppException($"Não é possível remover peças de OS com status \"{os.Status}\".");
        var item = os.Parts.FirstOrDefault(p => p.Id == orderPartId) ?? throw new AppException("Peça vinculada à OS não encontrada.");
        RestockPart(u, item, osId, os.OsNumber, $"Estorno por remoção da peça na {os.OsNumber}", userId);
        u.Exec("DELETE FROM service_order_parts WHERE id=@orderPartId", new { orderPartId });
        Recalculate(u, osId);
        return Load(u, osId)!;
    });

    /// <summary>Peças = estoque + avulso; total = mão de obra + peças - desconto (nunca negativo).</summary>
    internal static void Recalculate(Unit u, long osId)
    {
        var stockParts = u.Scalar<decimal>("SELECT COALESCE(SUM(total_price),0) FROM service_order_parts WHERE service_order_id=@osId", new { osId });
        var os = u.First<ServiceOrder>("SELECT labor_cost, discount, parts_extra_cost FROM service_orders WHERE id=@osId", new { osId });
        if (os is null) return;
        var parts = Money.Round(stockParts + os.PartsExtraCost);
        var total = Math.Max(0, Money.Round(os.LaborCost + parts - os.Discount));
        u.Exec("UPDATE service_orders SET parts_cost=@parts, total_cost=@total, updated_at=datetime('now','localtime') WHERE id=@osId", new { parts, total, osId });
    }

    internal static void AddHistory(Unit u, long osId, string? previous, string next, string? notes, long? userId) =>
        u.Exec("INSERT INTO service_order_status_history (service_order_id,previous_status,new_status,notes,changed_by) VALUES (@osId,@previous,@next,@notes,@userId)",
            new { osId, previous, next, notes, userId });
}
