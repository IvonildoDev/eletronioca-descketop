using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using NewStar.Core.Models;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

/// <summary>Dados da empresa (saem nos PDFs) e cópias de segurança do banco.</summary>
public sealed class SettingsView : UserControl
{
    readonly Dictionary<string, TextBox> _boxes = new();

    public SettingsView()
    {
        var company = App.S.Settings.GetCompany();
        var root = new StackPanel { MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };

        // --- Empresa
        var form = new StackPanel();
        void Field(string key, string label, string value)
        {
            form.Children.Add(new TextBlock { Text = label, Style = (Style)Application.Current.Resources["FieldLabel"] });
            var box = new TextBox { Text = value, Margin = new Thickness(0, 0, 0, 10) }; if (key == "phone") Ui.MaskPhone(box);
            _boxes[key] = box;
            form.Children.Add(box);
        }
        Field("name", "Nome fantasia", company.Name); Field("legal", "Razão social / titular", company.LegalName); Field("cnpj", "CNPJ", company.Cnpj);
        Field("phone", "Telefone (DDD + 9 dígitos)", company.Phone); Field("email", "E-mail", company.Email); Field("address", "Endereço", company.Address); Field("hours", "Horário de atendimento", company.Hours);
        var save = new Button { Content = "Salvar dados da empresa", Style = (Style)Application.Current.Resources["PrimaryButton"], HorizontalAlignment = HorizontalAlignment.Left };
        save.Click += (_, _) =>
        {
            if (Ui.Try(() => App.S.Settings.SaveCompany(new CompanyInfo
            {
                Name = _boxes["name"].Text, LegalName = _boxes["legal"].Text, Cnpj = _boxes["cnpj"].Text, Phone = _boxes["phone"].Text,
                Email = _boxes["email"].Text, Address = _boxes["address"].Text, Hours = _boxes["hours"].Text,
            }))) Ui.Info("Dados da empresa salvos. Eles já valem para os próximos PDFs.");
        };
        form.Children.Add(save);
        root.Children.Add(Dashboards.Section("Dados da empresa (cabeçalho das impressões)", form));

        // --- Backup
        var backup = new StackPanel();
        backup.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["Hint"], Margin = new Thickness(0, 0, 0, 10),
            Text = $"Os dados ficam em: {App.S.Paths.Root}\nO sistema faz uma cópia automática por dia (mantém as últimas 14) em \"backups\". " +
                   "Guarde também uma cópia em pen drive ou na nuvem — se o computador estragar, o backup é o que salva a loja. O backup manual e o da pasta externa (.zip) incluem as fotos.",
        });
        var buttons = new WrapPanel();
        var now = new Button { Content = "Fazer backup agora…" };
        now.Click += (_, _) => BackupNow();
        var open = new Button { Content = "Abrir pasta dos dados" };
        open.Click += (_, _) => Process.Start(new ProcessStartInfo(App.S.Paths.Root) { UseShellExecute = true });
        var restore = new Button { Content = "Restaurar um backup…", Style = (Style)Application.Current.Resources["DangerButton"] };
        restore.Click += (_, _) => Restore();
        buttons.Children.Add(now); buttons.Children.Add(open); buttons.Children.Add(restore);
        backup.Children.Add(buttons);

        backup.Children.Add(new TextBlock { Text = "Pasta de backup externa (cópia automática diária: banco + fotos)", Style = (Style)Application.Current.Resources["FieldLabel"], Margin = new Thickness(0, 14, 0, 4) });
        var extBox = new TextBox { Text = App.S.Settings.GetBackupFolder(), IsReadOnly = true, Margin = new Thickness(0, 0, 0, 8) };
        var extButtons = new WrapPanel();
        var choose = new Button { Content = "Escolher pasta…" };
        choose.Click += (_, _) =>
        {
            var d = new OpenFolderDialog { Title = "Pasta para o backup diário (pen drive, HD externo ou OneDrive)" };
            if (d.ShowDialog() != true) return;
            if (!Ui.Try(() => { App.S.Settings.SetBackupFolder(d.FolderName); App.S.ExternalBackupIfDue(); })) return;
            extBox.Text = d.FolderName;
            Ui.Info("Pasta configurada. O sistema grava um backup completo (.zip) nela uma vez por dia, ao abrir, e guarda os últimos 30.");
        };
        var clear = new Button { Content = "Desligar" };
        clear.Click += (_, _) => { if (Ui.Try(() => App.S.Settings.SetBackupFolder(""))) extBox.Text = ""; };
        extButtons.Children.Add(choose); extButtons.Children.Add(clear);
        backup.Children.Add(extBox); backup.Children.Add(extButtons);
        root.Children.Add(Dashboards.Section("Cópia de segurança", backup));

        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    static void BackupNow()
    {
        var dlg = new SaveFileDialog { Title = "Salvar backup", FileName = $"eletronica-{DateTime.Now:yyyyMMdd-HHmm}.zip", Filter = "Backup completo - banco e fotos (*.zip)|*.zip" };
        if (dlg.ShowDialog() != true) return;
        if (Ui.Try(() => App.S.BackupFull(dlg.FileName))) Ui.Info("Backup salvo em:\n" + dlg.FileName);
    }

    static void Restore()
    {
        var dlg = new OpenFileDialog { Title = "Escolher backup", Filter = "Backups (*.zip;*.db)|*.zip;*.db" };
        if (dlg.ShowDialog() != true) return;
        if (!Ui.Confirm("Restaurar este backup SUBSTITUI todos os dados atuais (clientes, OS, caixa, estoque).\n" +
                        "Uma cópia dos dados atuais será guardada antes. O sistema vai reiniciar.\n\nContinuar?", "Restaurar backup")) return;
        try
        {
            var safety = App.S.Restore(dlg.FileName);
            Ui.Info($"Backup restaurado. A cópia dos dados anteriores ficou em:\n{safety}\n\nO sistema será reiniciado.");
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true });
            Application.Current.Shutdown();
        }
        catch (Exception ex) { Ui.Error("Não foi possível restaurar: " + ex.Message); }
    }
}
