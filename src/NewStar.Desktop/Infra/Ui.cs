using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NewStar.Core.Reports;
using NewStar.Core.Services;

namespace NewStar.Desktop.Infra;

public static class Ui
{
    /// <summary>Campo de telefone: só dígitos, no máximo 11 (DDD + 9), formatado na digitação como (82) 98864-5507.</summary>
    public static TextBox MaskPhone(TextBox tb)
    {
        bool busy = false;
        static string Fmt(string raw)
        {
            var d = new string(raw.Where(char.IsDigit).Take(11).ToArray());
            if (d.Length <= 2) return d.Length == 0 ? "" : $"({d}";
            if (d.Length <= 7) return $"({d[..2]}) {d[2..]}";
            return $"({d[..2]}) {d.Substring(2, 5)}-{d[7..]}";
        }
        tb.MaxLength = 15;
        DataObject.AddPastingHandler(tb, (s, e) =>
        {
            if (e.DataObject.GetData(DataFormats.UnicodeText) is string t)
            {
                e.CancelCommand();
                tb.Text = Fmt(t); tb.CaretIndex = tb.Text.Length;
            }
        });
        tb.TextChanged += (s, e) =>
        {
            if (busy) return;
            busy = true;
            var f = Fmt(tb.Text);
            if (f != tb.Text) { tb.Text = f; tb.CaretIndex = f.Length; }
            busy = false;
        };
        tb.Text = Fmt(tb.Text);
        return tb;
    }

    public static readonly CultureInfo Br = new("pt-BR");

    static Window? Owner => OwnerFor(null);

    /// <summary>Janela ativa (ou a principal) para ser dona de um diálogo, nunca a própria janela que está sendo criada.</summary>
    public static Window? OwnerFor(Window? self)
    {
        var wins = Application.Current?.Windows.OfType<Window>().Where(w => w != self && w.IsVisible).ToList() ?? new();
        return wins.FirstOrDefault(w => w.IsActive) ?? wins.OfType<NewStar.Desktop.Views.MainWindow>().FirstOrDefault() ?? wins.FirstOrDefault();
    }

    public static void Info(string message, string title = "Eletrônica New Star") =>
        MessageDialog.Show(Owner, title, message, DialogKind.Info);

    public static void Warn(string message) =>
        MessageDialog.Show(Owner, "Atenção", message, DialogKind.Warning);

    public static void Error(string message) =>
        MessageDialog.Show(Owner, "Não foi possível concluir", message, DialogKind.Error);

    public static bool Confirm(string message, string title = "Confirmar") =>
        MessageDialog.Show(Owner, title, message, DialogKind.Question, confirm: true, yes: "Sim", no: "Não");

    /// <summary>Executa mostrando erros de regra ao usuário. Devolve false se falhou.</summary>
    public static bool Try(Action action)
    {
        try { action(); return true; }
        catch (AppException ex) { Error(ex.Message); return false; }
        catch (Microsoft.Data.Sqlite.SqliteException ex) { Error("Erro no banco de dados: " + ex.Message); return false; }
        catch (IOException ex) { Error("Erro ao acessar arquivo: " + ex.Message); return false; }
    }

    public static bool TryParseDecimal(string? text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return true;
        var t = text.Trim().Replace("R$", "").Replace(" ", "");
        // "10.5" (ponto como decimal) vale 10,5; "1.234,56" e "1.234" seguem o padrão brasileiro
        if (t.Contains('.') && !t.Contains(',') && t.Count(c => c == '.') == 1 && t.Length - t.IndexOf('.') - 1 != 3) t = t.Replace('.', ',');
        return decimal.TryParse(t, NumberStyles.Number, Br, out value);
    }

    public static string Num(decimal value) => value.ToString("0.00", Br);

    static byte[]? _logo;
    public static byte[]? Logo
    {
        get
        {
            if (_logo is not null) return _logo;
            try
            {
                var info = Application.GetResourceStream(new Uri("pack://application:,,,/EletronicaNewStar;component/Assets/logo-icone.png"));
                using var ms = new MemoryStream();
                info.Stream.CopyTo(ms);
                return _logo = ms.ToArray();
            }
            catch { return null; }
        }
    }

    public static void OpenPdf(byte[] pdf, string prefix)
    {
        try { PdfReports.Open(pdf, prefix); }
        catch (Exception ex) { Error("Não foi possível abrir o PDF: " + ex.Message); }
    }

    /// <summary>Carrega a imagem sem manter o arquivo preso (permite excluir depois).</summary>
    public static BitmapImage? LoadImage(string path, int decodeWidth = 0)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    public static T? FindAncestor<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null && child is not T) child = VisualTreeHelper.GetParent(child);
        return child as T;
    }
}
