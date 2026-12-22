using NewStar.Core.Data;

namespace NewStar.Core.Services;

/// <summary>Reúne banco e serviços; a interface cria uma instância única na abertura do programa.</summary>
public sealed class AppServices
{
    public AppServices(AppPaths paths, Database? db = null)
    {
        Paths = paths;
        Db = db ?? new Database(paths.DatabaseFile);
        Auth = new AuthService(Db);
        Settings = new SettingsService(Db);
        Customers = new CustomerService(Db);
        Equipments = new EquipmentService(Db, paths);
        Parts = new PartService(Db);
        Technicians = new TechnicianService(Db);
        Orders = new ServiceOrderService(Db);
        CashSessions = new CashSessionService(Db);
        Payments = new PaymentService(Db);
        Cashier = new CashierService(Db);
        Financial = new FinancialService(Db);
        Dashboard = new DashboardService(Db);
        Auth.EnsureSeed();
    }

    public AppPaths Paths { get; }
    public Database Db { get; }
    public AuthService Auth { get; }
    public SettingsService Settings { get; }
    public CustomerService Customers { get; }
    public EquipmentService Equipments { get; }
    public PartService Parts { get; }
    public TechnicianService Technicians { get; }
    public ServiceOrderService Orders { get; }
    public CashSessionService CashSessions { get; }
    public PaymentService Payments { get; }
    public CashierService Cashier { get; }
    public FinancialService Financial { get; }
    public DashboardService Dashboard { get; }

    /// <summary>Backup consistente do banco (as fotos ficam na pasta "fotos", ao lado).</summary>
    public string Backup(string? folder = null)
    {
        var dir = folder ?? Paths.BackupDir;
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"eletronica-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        Db.BackupTo(file);
        return file;
    }
}
