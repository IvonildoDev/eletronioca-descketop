using System.Windows;
using System.Windows.Controls;
using NewStar.Core.Models;
using NewStar.Core.Services;

namespace NewStar.Desktop.Infra;

public record PaymentChoice(decimal Amount, string? Method, int Installments, decimal ChargedTotal);

/// <summary>Recebimento: forma, valor, parcelas e juro da maquininha, troco do dinheiro. Cálculos ao vivo.</summary>
public sealed class PaymentDialog : Window
{
    static readonly string[] WithInstallments = { "Cartão de Crédito", "Boleto" };
    static readonly string[] Cards = { "Cartão de Crédito", "Cartão de Débito" };

    readonly decimal _due;
    readonly ComboBox _method = new() { ItemsSource = Lists.PaymentMethods, SelectedIndex = 0 };
    readonly TextBox _amount = new() { HorizontalContentAlignment = HorizontalAlignment.Right };
    readonly ComboBox _installments = new();
    readonly TextBox _interest = new() { HorizontalContentAlignment = HorizontalAlignment.Right };
    readonly TextBox _charged = new() { HorizontalContentAlignment = HorizontalAlignment.Right };
    readonly TextBox _given = new() { HorizontalContentAlignment = HorizontalAlignment.Right };
    readonly TextBlock _each = new() { FontWeight = FontWeights.SemiBold };
    readonly TextBlock _change = new() { FontWeight = FontWeights.SemiBold, Text = "—" };
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    readonly StackPanel _installmentsRow = new(), _interestRow = new(), _cashRow = new();
    readonly Button _ok = new() { Style = (Style)Application.Current.Resources["SuccessButton"], MinWidth = 120 };
    bool _typedTotal, _busy;

    public PaymentChoice? Result { get; private set; }

    PaymentDialog(string title, string summary, decimal due, bool allowZero, string okText)
    {
        _due = due;
        Title = title;
        Width = 520; SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Ui.OwnerFor(this);
        ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
        _ok.Content = okText;
        _installments.ItemsSource = Enumerable.Range(1, 24).Select(n => n == 1 ? "À vista (1x)" : $"{n}x").ToList();
        _installments.SelectedIndex = 0;
        _amount.Text = Ui.Num(due);

        var root = new StackPanel { Margin = new Thickness(20) };
        var box = new Border { Style = (Style)Application.Current.Resources["Card"], Background = (System.Windows.Media.Brush)Application.Current.Resources["Subtle"], Margin = new Thickness(0, 0, 0, 14) };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = summary, TextWrapping = TextWrapping.Wrap });
        var dueRow = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        dueRow.Children.Add(new TextBlock { Text = "Saldo a receber", Style = (Style)Application.Current.Resources["Hint"], VerticalAlignment = VerticalAlignment.Center });
        dueRow.Children.Add(new TextBlock { Text = Money.Format(due), FontSize = 20, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right });
        sp.Children.Add(dueRow);
        box.Child = sp;
        root.Children.Add(box);

        root.Children.Add(Labeled("Forma de pagamento", _method));
        var amountRow = new DockPanel();
        var shortcuts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        shortcuts.Children.Add(Shortcut("Valor total", due));
        shortcuts.Children.Add(Shortcut("Metade", Money.Round(due / 2)));
        if (allowZero) shortcuts.Children.Add(Shortcut("Pagar depois", 0));
        var amountPanel = Labeled("Valor do serviço a pagar, sem juros (R$)", _amount);
        amountPanel.Children.Add(shortcuts);
        root.Children.Add(amountPanel);

        _installmentsRow.Children.Add(Labeled("Parcelas", _installments));
        root.Children.Add(_installmentsRow);

        var interestGrid = new Grid();
        interestGrid.ColumnDefinitions.Add(new ColumnDefinition());
        interestGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var i1 = Labeled("Juro da maquininha (R$)", _interest); i1.Margin = new Thickness(0, 0, 6, 10);
        var i2 = Labeled("Total a passar, com juros (R$)", _charged); i2.Margin = new Thickness(6, 0, 0, 10);
        Grid.SetColumn(i2, 1);
        interestGrid.Children.Add(i1); interestGrid.Children.Add(i2);
        _interestRow.Children.Add(interestGrid);
        _interestRow.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "Cada parcela: ", Style = (Style)Application.Current.Resources["Hint"] }, _each }, Margin = new Thickness(0, 0, 0, 10) });
        root.Children.Add(_interestRow);

        var cashGrid = new Grid();
        cashGrid.ColumnDefinitions.Add(new ColumnDefinition());
        cashGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var c1 = Labeled("Cliente entregou (R$)", _given); c1.Margin = new Thickness(0, 0, 6, 10);
        var c2 = new StackPanel { Margin = new Thickness(6, 0, 0, 10) };
        c2.Children.Add(new TextBlock { Text = "Troco", Style = (Style)Application.Current.Resources["FieldLabel"] });
        c2.Children.Add(_change);
        Grid.SetColumn(c2, 1);
        cashGrid.Children.Add(c1); cashGrid.Children.Add(c2);
        _cashRow.Children.Add(cashGrid);
        root.Children.Add(_cashRow);

        root.Children.Add(_status);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        _ok.Click += (_, _) => Confirm();
        buttons.Children.Add(_ok);
        buttons.Children.Add(new Button { Content = "Cancelar", IsCancel = true, Margin = new Thickness(0) });
        root.Children.Add(buttons);
        Content = root;

        _method.SelectionChanged += (_, _) => Update();
        _installments.SelectionChanged += (_, _) => Update();
        _amount.TextChanged += (_, _) => Update();
        _given.TextChanged += (_, _) => Update();
        _interest.TextChanged += (_, _) => { if (!_busy) { _typedTotal = false; Update(); } };
        _charged.TextChanged += (_, _) => { if (!_busy) { _typedTotal = true; Update(); } };
        Loaded += (_, _) => { Update(); _amount.Focus(); _amount.SelectAll(); };
    }

    static StackPanel Labeled(string label, UIElement editor)
    {
        var p = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        p.Children.Add(new TextBlock { Text = label, Style = (Style)Application.Current.Resources["FieldLabel"] });
        p.Children.Add(editor);
        return p;
    }

    Button Shortcut(string text, decimal value)
    {
        var b = new Button { Content = text, Padding = new Thickness(10, 3, 10, 3), FontWeight = FontWeights.Normal };
        b.Click += (_, _) => _amount.Text = Ui.Num(value);
        return b;
    }

    decimal Dec(TextBox box) => Ui.TryParseDecimal(box.Text, out var v) ? v : 0m;

    string Method => (string)_method.SelectedItem;
    int Count => _installments.SelectedIndex + 1;

    void Update()
    {
        if (!IsLoaded || _busy) return;
        _busy = true;
        try
        {
            var amount = Dec(_amount);
            var canSplit = WithInstallments.Contains(Method) && amount > 0;
            _installmentsRow.Visibility = canSplit ? Visibility.Visible : Visibility.Collapsed;
            var count = canSplit ? Count : 1;
            var hasInterest = amount > 0 && (count > 1 || Cards.Contains(Method));
            _interestRow.Visibility = hasInterest ? Visibility.Visible : Visibility.Collapsed;
            if (hasInterest)
            {
                if (!_typedTotal) _charged.Text = Ui.Num(amount + Dec(_interest));
                else { var diff = Dec(_charged) - amount; _interest.Text = diff > 0 ? Ui.Num(diff) : ""; }
            }
            var total = hasInterest ? Dec(_charged) : amount;
            var parts = PaymentRules.Split(Math.Max(0, total), count);
            _each.Text = string.Join(" + ", parts.GroupBy(x => x).Select(g => $"{g.Count()}x {Money.Format(g.Key)}"));

            var isCash = Method == "Dinheiro" && amount > 0;
            _cashRow.Visibility = isCash ? Visibility.Visible : Visibility.Collapsed;
            var change = Dec(_given) - amount;
            _change.Text = string.IsNullOrWhiteSpace(_given.Text) ? "—" : change < -0.001m ? $"Faltam {Money.Format(-change)}" : Money.Format(Math.Max(0, change));

            var left = _due - amount;
            string text; bool error = false;
            if (left < -0.001m) { text = $"O valor do serviço não pode passar de {Money.Format(_due)}. O juro vai no campo \"Juro da maquininha\"."; error = true; }
            else if (amount <= 0) text = $"Nada será recebido agora. {Money.Format(_due)} fica em Contas a Receber.";
            else if (left > 0.001m) text = $"Pagamento parcial: restam {Money.Format(left)} em Contas a Receber.";
            else text = "Quita o valor total.";
            if (total > amount + 0.001m && !error) text += $" Juro: {Money.Format(total - amount)}. Total a passar: {Money.Format(total)}.";
            _status.Text = text;
            _status.Foreground = (System.Windows.Media.Brush)Application.Current.Resources[error ? "Danger" : amount <= 0 || left > 0.001m ? "Warning" : "Success"];
            _ok.IsEnabled = !error;
        }
        finally { _busy = false; }
    }

    void Confirm()
    {
        var amount = Money.Round(Dec(_amount));
        if (amount < 0 || amount > _due + 0.001m) { Ui.Warn("Valor inválido."); return; }
        var count = WithInstallments.Contains(Method) && amount > 0 ? Count : 1;
        var hasInterest = amount > 0 && (count > 1 || Cards.Contains(Method));
        var charged = hasInterest ? Money.Round(Dec(_charged)) : amount;
        if (charged < amount - 0.001m) { Ui.Warn("O total cobrado não pode ser menor que o valor do serviço."); return; }
        Result = new PaymentChoice(amount, amount > 0 ? Method : null, count, charged);
        DialogResult = true;
    }

    /// <summary>Abre o diálogo; devolve null se cancelado. allowZero permite entregar sem receber nada agora.</summary>
    public static PaymentChoice? Ask(string title, string summary, decimal due, bool allowZero, string okText = "Confirmar recebimento")
    {
        var dlg = new PaymentDialog(title, summary, due, allowZero, okText);
        return dlg.ShowDialog() == true ? dlg.Result : null;
    }
}
