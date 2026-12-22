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
                   "Guarde também uma cópia em pen drive ou na nuvem — se o computador estragar, o backup é o que salva a loja. As fotos ficam na pasta \"fotos\".",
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
        root.Children.Add(Dashboards.Section("Cópia de segurança", backup));

        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    static void BackupNow()
    {
        var dlg = new SaveFileDialog { Title = "Salvar backup", FileName = $"eletronica-{DateTime.Now:yyyyMMdd-HHmm}.db", Filter = "Banco SQLite (*.db)|*.db" };
        if (dlg.ShowDialog() != true) return;
        if (Ui.Try(() => App.S.Db.BackupTo(dlg.FileName))) Ui.Info("Backup salvo em:\n" + dlg.FileName);
    }

    static void Restore()
    {
        var dlg = new OpenFileDialog { Title = "Escolher backup", Filter = "Banco SQLite (*.db)|*.db" };
        if (dlg.ShowDialog() != true) return;
        if (!Ui.Confirm("Restaurar este backup SUBSTITUI todos os dados atuais (clientes, OS, caixa, estoque).\n" +
                        "Uma cópia dos dados atuais será guardada antes. O sistema vai reiniciar.\n\nContinuar?", "Restaurar backup")) return;
        try
        {
            if (!IsSqlite(dlg.FileName)) throw new IOException("O arquivo escolhido não é um banco do sistema.");
            var safety = App.S.Backup(Path.Combine(App.S.Paths.BackupDir, "antes-da-restauracao"));
            File.Copy(dlg.FileName, App.S.Paths.DatabaseFile, overwrite: true);
            foreach (var ext in new[] { "-wal", "-shm" }) { var f = App.S.Paths.DatabaseFile + ext; if (File.Exists(f)) File.Delete(f); }
            Ui.Info($"Backup restaurado. A cópia dos dados anteriores ficou em:\n{safety}\n\nO sistema será reiniciado.");
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true });
            Application.Current.Shutdown();
        }
        catch (Exception ex) { Ui.Error("Não foi possível restaurar: " + ex.Message); }
    }

    static bool IsSqlite(string path)
    {
        var head = new byte[16];
        using var fs = File.OpenRead(path);
        return fs.Read(head, 0, 16) == 16 && System.Text.Encoding.ASCII.GetString(head, 0, 15) == "SQLite format 3";
    }
}
