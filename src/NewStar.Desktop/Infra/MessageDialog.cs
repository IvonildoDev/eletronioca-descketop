using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace NewStar.Desktop.Infra;

public enum DialogKind { Info, Warning, Error, Question }

/// <summary>Caixa de mensagem no visual do sistema (substitui o MessageBox do Windows).</summary>
public sealed class MessageDialog : Window
{
    public bool Result { get; private set; }

    MessageDialog(string title, string message, DialogKind kind, bool confirm, string yes, string no)
    {
        var (accent, soft, glyph) = kind switch
        {
            DialogKind.Error => ("Danger", "DangerSoft", "✕"),
            DialogKind.Warning => ("Warning", "WarningSoft", "!"),
            DialogKind.Question => ("Primary", "PrimarySoft", "?"),
            _ => ("Primary", "PrimarySoft", "i"),
        };
        Brush B(string key) => (Brush)Application.Current.FindResource(key);

        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; SizeToContent = SizeToContent.WidthAndHeight;
        MinWidth = 400; MaxWidth = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Title = title;

        var icon = new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = B(soft), VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = glyph, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = B(accent), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var texts = new StackPanel { Margin = new Thickness(16, 0, 0, 0) };
        texts.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = B("TextPrimary"), TextWrapping = TextWrapping.Wrap });
        texts.Children.Add(new TextBlock { Text = message, FontSize = 13.5, Foreground = B("TextSecondary"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), MaxWidth = 440 });
        var body = new DockPanel { Margin = new Thickness(24, 24, 24, 20) };
        DockPanel.SetDock(icon, Dock.Left);
        body.Children.Add(icon); body.Children.Add(texts);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(24, 14, 16, 14) };
        Button Make(string text, bool primary, bool result)
        {
            var b = new Button { Content = text, MinWidth = 88, Margin = new Thickness(8, 0, 0, 0), IsDefault = primary, IsCancel = !primary || !confirm };
            b.Style = (Style)Application.Current.FindResource(primary ? (kind == DialogKind.Error ? "DangerButton" : "PrimaryButton") : typeof(Button));
            b.Click += (_, _) => { Result = result; DialogResult = true; };
            return b;
        }
        if (confirm) { buttons.Children.Add(Make(no, false, false)); buttons.Children.Add(Make(yes, true, true)); }
        else buttons.Children.Add(Make(yes, true, true));

        var footer = new Border { Background = B("Subtle"), BorderBrush = B("Border"), BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(0, 0, 12, 12), Child = buttons };
        var stack = new StackPanel();
        stack.Children.Add(body); stack.Children.Add(footer);

        var card = new Border
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(12), BorderBrush = B("BorderStrong"), BorderThickness = new Thickness(1),
            Margin = new Thickness(14), Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.3, Color = Colors.Black },
            Child = new Grid
            {
                Children = { stack, new Border { Height = 4, CornerRadius = new CornerRadius(12, 12, 0, 0), Background = B(accent), VerticalAlignment = VerticalAlignment.Top } },
            },
        };
        stack.Margin = new Thickness(0, 4, 0, 0);
        Content = card;
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
    }

    public static bool Show(Window? owner, string title, string message, DialogKind kind, bool confirm = false, string yes = "OK", string no = "Cancelar")
    {
        var dlg = new MessageDialog(title, message, kind, confirm, yes, no);
        if (owner is not null && owner != dlg && owner.IsVisible) dlg.Owner = owner; else dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dlg.ShowDialog();
        return dlg.Result;
    }
}
