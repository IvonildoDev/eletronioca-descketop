using System.IO.Compression;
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

    /// <summary>Backup completo (.zip): banco + pasta de fotos. É o formato recomendado para guardar fora do computador.</summary>
    public string BackupFull(string zipPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath))!);
        var tmp = Path.Combine(Path.GetTempPath(), "ens-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            Db.BackupTo(tmp);
            if (File.Exists(zipPath)) File.Delete(zipPath);
            using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            zip.CreateEntryFromFile(tmp, "eletronica.db");
            foreach (var f in Directory.EnumerateFiles(Paths.PhotosDir, "*", SearchOption.AllDirectories))
                zip.CreateEntryFromFile(f, "fotos/" + Path.GetRelativePath(Paths.PhotosDir, f).Replace('\\', '/'));
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        return zipPath;
    }

    /// <summary>Cópia diária na pasta externa (pen drive, OneDrive, HD externo), se configurada. Mantém as últimas 30.</summary>
    public string? ExternalBackupIfDue()
    {
        var dir = Settings.GetBackupFolder();
        if (string.IsNullOrWhiteSpace(dir)) return null;
        Directory.CreateDirectory(dir);
        var prefix = $"eletronica-{DateTime.Now:yyyyMMdd}";
        if (Directory.GetFiles(dir, prefix + "*.zip").Length > 0) return null;
        var file = BackupFull(Path.Combine(dir, $"{prefix}-{DateTime.Now:HHmm}.zip"));
        foreach (var old in Directory.GetFiles(dir, "eletronica-*.zip").OrderByDescending(f => f).Skip(30)) File.Delete(old);
        return file;
    }

    /// <summary>Restaura um backup .db (só o banco) ou .zip (banco + fotos). Guarda antes uma cópia dos dados atuais e devolve o caminho dela.</summary>
    public string Restore(string file)
    {
        var isZip = file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
        string? tmpDir = null;
        var newDb = file;
        if (isZip)
        {
            tmpDir = Path.Combine(Path.GetTempPath(), "ens-restore-" + Guid.NewGuid().ToString("N"));
            ZipFile.ExtractToDirectory(file, tmpDir);
            newDb = Path.Combine(tmpDir, "eletronica.db");
            if (!File.Exists(newDb)) throw new IOException("O arquivo escolhido não é um backup do sistema.");
        }
        try
        {
            if (!IsSqlite(newDb)) throw new IOException("O arquivo escolhido não é um banco do sistema.");
            var safety = BackupFull(Path.Combine(Paths.BackupDir, "antes-da-restauracao", $"eletronica-{DateTime.Now:yyyyMMdd-HHmmss}.zip"));
            File.Copy(newDb, Paths.DatabaseFile, overwrite: true);
            foreach (var ext in new[] { "-wal", "-shm" }) { var f = Paths.DatabaseFile + ext; if (File.Exists(f)) File.Delete(f); }
            if (tmpDir is not null && Directory.Exists(Path.Combine(tmpDir, "fotos")))
                foreach (var f in Directory.EnumerateFiles(Path.Combine(tmpDir, "fotos"), "*", SearchOption.AllDirectories))
                {
                    var target = Path.Combine(Paths.PhotosDir, Path.GetRelativePath(Path.Combine(tmpDir, "fotos"), f));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(f, target, overwrite: true);
                }
            return safety;
        }
        finally { if (tmpDir is not null && Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); }
    }

    static bool IsSqlite(string path)
    {
        var head = new byte[16];
        using var fs = File.OpenRead(path);
        return fs.Read(head, 0, 16) == 16 && System.Text.Encoding.ASCII.GetString(head, 0, 15) == "SQLite format 3";
    }
}
