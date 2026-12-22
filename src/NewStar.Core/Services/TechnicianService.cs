using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class TechnicianProductivity
{
    public int TotalOrders { get; set; }
    public int CompletedOrders { get; set; }
    public int CancelledOrders { get; set; }
    public int ActiveOrders { get; set; }
    public decimal LaborRevenue { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal AvgRepairHours { get; set; }
    public List<ServiceOrder> RecentOrders { get; set; } = new();
}

public class TechnicianService
{
    readonly Database _db;
    public TechnicianService(Database db) { _db = db; }

    public List<Technician> List(bool? active = null) => _db.Run(u => u.Query<Technician>(
        @"SELECT t.*,
            COUNT(os.id) FILTER (WHERE os.status IN ('Aguardando diagnóstico','Aguardando orçamento','Aguardando aprovação','Em reparo','Aguardando peça')) AS open_orders,
            COUNT(os.id) FILTER (WHERE os.status IN ('Finalizado','Entregue')) AS completed_orders,
            COALESCE(SUM(os.total_cost) FILTER (WHERE os.status IN ('Finalizado','Entregue')), 0) AS total_revenue,
            COALESCE(AVG((julianday(os.finished_at) - julianday(os.created_at)) * 24) FILTER (WHERE os.finished_at IS NOT NULL), 0) AS avg_repair_hours
          FROM technicians t LEFT JOIN service_orders os ON os.technician_id = t.id
          WHERE (@a IS NULL OR t.active=@a)
          GROUP BY t.id ORDER BY t.name COLLATE NOCASE", new { a = active is null ? (int?)null : active.Value ? 1 : 0 }));

    public Technician Save(Technician t)
    {
        Validate.Required(t.Name, "Nome do técnico é obrigatório.");
        if (!Lists.Specialties.Contains(t.Specialty)) throw new AppException("Especialidade inválida.");
        if (t.CommissionRate is < 0 or > 100) throw new AppException("Comissão deve estar entre 0 e 100.");
        t.Phone = Validate.Phone(t.Phone, false);
        t.Email = Validate.Empty(t.Email);
        Validate.Email(t.Email);
        return _db.Run(u =>
        {
            if (t.Id == 0)
                t.Id = u.Insert("INSERT INTO technicians (user_id,name,phone,email,specialty,commission_rate,active) VALUES (@UserId,@Name,@Phone,@Email,@Specialty,@CommissionRate,@Active)", t);
            else if (u.Exec("UPDATE technicians SET name=@Name,phone=@Phone,email=@Email,specialty=@Specialty,commission_rate=@CommissionRate,active=@Active,updated_at=datetime('now','localtime') WHERE id=@Id", t) == 0)
                throw new AppException("Técnico não encontrado.");
            return u.First<Technician>("SELECT * FROM technicians WHERE id=@id", new { id = t.Id })!;
        });
    }

    public TechnicianProductivity Productivity(long id, DateTime? from = null, DateTime? to = null) => _db.Run(u =>
    {
        var p = new { id, from = from?.Date.ToString("yyyy-MM-dd"), to = to?.Date.AddDays(1).ToString("yyyy-MM-dd") };
        const string range = "os.technician_id=@id AND (@from IS NULL OR os.created_at >= @from) AND (@to IS NULL OR os.created_at < @to)";
        var s = u.First<TechnicianProductivity>(
            $@"SELECT COUNT(os.id) AS total_orders,
                 COUNT(os.id) FILTER (WHERE os.status IN ('Finalizado','Entregue')) AS completed_orders,
                 COUNT(os.id) FILTER (WHERE os.status='Cancelado') AS cancelled_orders,
                 COUNT(os.id) FILTER (WHERE os.status NOT IN ('Finalizado','Entregue','Cancelado')) AS active_orders,
                 COALESCE(SUM(os.labor_cost) FILTER (WHERE os.status IN ('Finalizado','Entregue')),0) AS labor_revenue,
                 COALESCE(SUM(os.total_cost) FILTER (WHERE os.status IN ('Finalizado','Entregue')),0) AS total_revenue,
                 COALESCE(AVG((julianday(os.finished_at)-julianday(os.created_at))*24) FILTER (WHERE os.finished_at IS NOT NULL),0) AS avg_repair_hours
               FROM service_orders os WHERE {range}", p)!;
        s.RecentOrders = u.Query<ServiceOrder>(
            $@"SELECT os.*, c.name AS customer_name, e.category AS equipment_category, e.brand AS equipment_brand, e.model AS equipment_model
               FROM service_orders os JOIN customers c ON c.id=os.customer_id JOIN equipments e ON e.id=os.equipment_id
               WHERE {range} ORDER BY os.created_at DESC LIMIT 30", p);
        return s;
    });
}
