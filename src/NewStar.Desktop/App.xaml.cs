using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using NewStar.Core.Models;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;
using NewStar.Desktop.Views;

namespace NewStar.Desktop;

public partial class App : Application
{
    public static AppServices S { get; private set; } = null!;
    public static User User { get; set; } = null!;
    /// <summary>Aviso exibido após o login (ex.: backup externo falhou).</summary>
    public static string? Warn { get; set; }
    public static CompanyInfo Company => S.Settings.GetCompany();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CultureInfo.DefaultThreadCurrentCulture = Ui.Br;
        CultureInfo.DefaultThreadCurrentUICulture = Ui.Br;
        Thread.CurrentThread.CurrentCulture = Ui.Br;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("pt-BR")));

        DispatcherUnhandledException += (_, args) =>
        {
            LogError(args.Exception);
            Ui.Error("Ocorreu um erro inesperado:\n\n" + args.Exception.Message + "\n\nO detalhe foi gravado no arquivo erros.log, na pasta de dados do sistema.");
            args.Handled = true;
        };

        try
        {
            S = new AppServices(AppPaths.Default());
            DailyBackup();
            try { S.ExternalBackupIfDue(); }
            catch (Exception ex) { LogError(ex); Warn = "A cópia na pasta externa de backup falhou (pasta indisponível?). Verifique em Empresa e Backup."; }
        }
        catch (Exception ex)
        {
            LogError(ex);
            MessageBox.Show("Não foi possível abrir o banco de dados:\n\n" + ex.Message, "Eletrônica New Star", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        new LoginWindow().Show();
    }

    /// <summary>Uma cópia do banco por dia, mantendo as últimas 14.</summary>
    static void DailyBackup()
    {
        try
        {
            var prefix = $"eletronica-{DateTime.Now:yyyyMMdd}";
            if (!Directory.GetFiles(S.Paths.BackupDir, prefix + "*.db").Any()) S.Backup();
            foreach (var old in Directory.GetFiles(S.Paths.BackupDir, "eletronica-*.db").OrderByDescending(f => f).Skip(14))
                File.Delete(old);
        }
        catch (Exception ex) { LogError(ex); }
    }

    public static void LogError(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(S?.Paths.Root ?? Path.GetTempPath(), "erros.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n"); }
        catch { }
    }
}
