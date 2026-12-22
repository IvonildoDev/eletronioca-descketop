using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class SettingsService
{
    readonly Database _db;
    public SettingsService(Database db) { _db = db; }

    static readonly Dictionary<string, string> Defaults = new()
    {
        ["company.name"] = "Eletrônica New Star",
        ["company.legal_name"] = "Benedito Luciano de Lima",
        ["company.cnpj"] = "07.914.206/0001-76",
        ["company.phone"] = "(82) 99908-0401",
        ["company.email"] = "atendimento@eletronicanewstar.com.br",
        ["company.address"] = "Rua 07 de Maio, nº 559, Chã do Pilar, Pilar - AL, CEP 57150-000",
        ["company.hours"] = "Segunda a sábado, das 8h às 12h e das 14h às 18h",
    };

    public CompanyInfo GetCompany() => _db.Run(u =>
    {
        string Get(string key) => u.First<string>("SELECT value FROM settings WHERE key=@key", new { key }) ?? Defaults[key];
        return new CompanyInfo
        {
            Name = Get("company.name"), LegalName = Get("company.legal_name"), Cnpj = Get("company.cnpj"),
            Phone = Get("company.phone"), Email = Get("company.email"), Address = Get("company.address"), Hours = Get("company.hours"),
        };
    });

    public void SaveCompany(CompanyInfo c)
    {
        Validate.Required(c.Name, "Informe o nome da empresa.");
        c.Phone = Validate.Phone(c.Phone, false, "Telefone da empresa") ?? "";
        _db.Run(u =>
        {
            void Set(string key, string? value) =>
                u.Exec("INSERT INTO settings(key,value) VALUES(@key,@value) ON CONFLICT(key) DO UPDATE SET value=excluded.value", new { key, value = value ?? "" });
            Set("company.name", c.Name); Set("company.legal_name", c.LegalName); Set("company.cnpj", c.Cnpj);
            Set("company.phone", c.Phone); Set("company.email", c.Email); Set("company.address", c.Address); Set("company.hours", c.Hours);
        });
    }

    /// <summary>Pasta externa para a cópia diária (pen drive, OneDrive...). Vazio = desligado.</summary>
    public string GetBackupFolder() => _db.Run(u => u.First<string>("SELECT value FROM settings WHERE key='backup.external_dir'") ?? "");

    public void SetBackupFolder(string? folder) => _db.Run(u =>
        u.Exec("INSERT INTO settings(key,value) VALUES('backup.external_dir',@v) ON CONFLICT(key) DO UPDATE SET value=excluded.value", new { v = folder?.Trim() ?? "" }));
}
