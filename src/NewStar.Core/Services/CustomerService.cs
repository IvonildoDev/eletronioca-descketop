using Microsoft.Data.Sqlite;
using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class CustomerService
{
    readonly Database _db;
    public CustomerService(Database db) { _db = db; }

    public List<Customer> List(string? search = null, int limit = 500) => _db.Run(u =>
    {
        var like = $"%{search?.Trim()}%";
        return u.Query<Customer>(
            @"SELECT * FROM customers
              WHERE @s = '' OR name LIKE @like OR trade_name LIKE @like OR document LIKE @like OR phone LIKE @like OR email LIKE @like
              ORDER BY name COLLATE NOCASE LIMIT @limit",
            new { s = search?.Trim() ?? "", like, limit });
    });

    public Customer Get(long id) => _db.Run(u => u.First<Customer>("SELECT * FROM customers WHERE id=@id", new { id })) ?? throw new AppException("Cliente não encontrado.");

    public Customer Save(Customer c)
    {
        Validate.Required(c.Name, "Nome / Razão Social é obrigatório.");
        if (c.PersonType is not ("PF" or "PJ")) throw new AppException("Tipo deve ser PF ou PJ.");
        c.Phone = Validate.Phone(c.Phone, true)!;
        c.SecondaryPhone = Validate.Phone(c.SecondaryPhone, false, "Telefone secundário");
        Validate.Email(c.Email);
        c.Document = Validate.Empty(c.Document);
        if (c.Document is not null)
        {
            var digits = Validate.Digits(c.Document);
            if (c.PersonType == "PF" && digits.Length != 11) throw new AppException("CPF deve conter 11 dígitos numéricos.");
            if (c.PersonType == "PJ" && digits.Length != 14) throw new AppException("CNPJ deve conter 14 dígitos numéricos.");
        }
        c.State = Validate.Empty(c.State)?.ToUpperInvariant();

        try
        {
            return _db.Run(u =>
            {
                if (c.Id == 0)
                {
                    c.Id = u.Insert(
                        @"INSERT INTO customers (person_type,name,trade_name,document,phone,secondary_phone,email,zip_code,street,number,complement,neighborhood,city,state,notes)
                          VALUES (@PersonType,@Name,@TradeName,@Document,@Phone,@SecondaryPhone,@Email,@ZipCode,@Street,@Number,@Complement,@Neighborhood,@City,@State,@Notes)", c);
                }
                else
                {
                    var rows = u.Exec(
                        @"UPDATE customers SET person_type=@PersonType,name=@Name,trade_name=@TradeName,document=@Document,phone=@Phone,secondary_phone=@SecondaryPhone,
                            email=@Email,zip_code=@ZipCode,street=@Street,number=@Number,complement=@Complement,neighborhood=@Neighborhood,city=@City,state=@State,
                            notes=@Notes,updated_at=datetime('now','localtime') WHERE id=@Id", c);
                    if (rows == 0) throw new AppException("Cliente não encontrado.");
                }
                return u.First<Customer>("SELECT * FROM customers WHERE id=@id", new { id = c.Id })!;
            });
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067) // UNIQUE
        {
            throw new AppException("Já existe um cliente com este CPF/CNPJ.");
        }
    }

    public void Delete(long id)
    {
        try { _db.Run(u => u.Exec("DELETE FROM customers WHERE id=@id", new { id })); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new AppException("Este cliente tem equipamentos ou ordens de serviço e não pode ser excluído.");
        }
    }

    public List<ServiceOrder> OrderHistory(long customerId) => _db.Run(u => u.Query<ServiceOrder>(
        @"SELECT os.*, e.category AS equipment_category, e.brand AS equipment_brand, e.model AS equipment_model
          FROM service_orders os JOIN equipments e ON e.id = os.equipment_id
          WHERE os.customer_id=@customerId ORDER BY os.created_at DESC", new { customerId }));
}
