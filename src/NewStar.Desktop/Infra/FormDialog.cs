using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NewStar.Core.Services;

namespace NewStar.Desktop.Infra;

/// <summary>Formulário modal montado em código: cada tela só descreve os campos e o que fazer ao salvar.</summary>
public sealed class FormDialog : Window
{
    sealed record Field(string Key, string Label, Func<object?> Get, FrameworkElement Editor);

    readonly Dictionary<string, Field> _fields = new();
    readonly Grid _grid = new() { Margin = new Thickness(0, 0, 0, 8) };
    readonly TextBlock _error = new() { Foreground = (System.Windows.Media.Brush)Application.Current.Resources["Danger"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
    int _col, _row = -1;
    Control? _first;

    /// <summary>Roda ao clicar em Salvar, depois de validar os obrigatórios. Lançar AppException mantém o formulário aberto.</summary>
    public Action? Submit { get; set; }

    public FormDialog(string title, double width = 560, string saveText = "Salvar")
    {
        Title = title;
        Width = width;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height - 40;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Ui.OwnerFor(this);
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        _grid.ColumnDefinitions.Add(new ColumnDefinition());
        _grid.ColumnDefinitions.Add(new ColumnDefinition());

        var save = new Button { Content = saveText, IsDefault = false, Style = (Style)Application.Current.Resources["PrimaryButton"], MinWidth = 90 };
        var cancel = new Button { Content = "Cancelar", IsCancel = true, MinWidth = 90, Margin = new Thickness(0) };
        save.Click += (_, _) => Save();
        _buttons.Children.Add(save);
        _buttons.Children.Add(cancel);

        var root = new DockPanel { Margin = new Thickness(20) };
        var bottom = new StackPanel();
        bottom.Children.Add(_error);
        bottom.Children.Add(_buttons);
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(new ScrollViewer { Content = _grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        Loaded += (_, _) => _first?.Focus();
    }

    /// <summary>Botão extra ao lado de Salvar/Cancelar.</summary>
    public FormDialog AddButton(string text, Action click)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => click();
        _buttons.Children.Insert(0, b);
        return this;
    }

    public FormDialog Note(string text)
    {
        Place(new TextBlock { Text = text, Style = (Style)Application.Current.Resources["Hint"], Margin = new Thickness(0, 0, 0, 8) }, 2);
        return this;
    }

    void Place(FrameworkElement element, int span)
    {
        if (span == 2 && _col == 1) { _col = 0; }
        if (_col == 0) { _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); _row++; }
        Grid.SetRow(element, _row);
        Grid.SetColumn(element, _col);
        Grid.SetColumnSpan(element, span);
        element.Margin = new Thickness(_col == 1 ? 6 : 0, 0, span == 2 || _col == 1 ? 0 : 6, 10);
        _grid.Children.Add(element);
        _col = span == 2 ? 0 : (_col + 1) % 2;
    }

    FormDialog AddField(string key, string label, FrameworkElement editor, Func<object?> get, int span)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = label, Style = (Style)Application.Current.Resources["FieldLabel"] });
        panel.Children.Add(editor);
        Place(panel, span);
        _fields[key] = new Field(key, label, get, editor);
        _first ??= editor as Control;
        return this;
    }

    public FormDialog Text(string key, string label, string? value = null, int span = 1, bool required = false, bool multiline = false, bool readOnly = false, int maxLength = 0)
    {
        var tb = new TextBox { Text = value ?? "", IsReadOnly = readOnly };
        if (maxLength > 0) tb.MaxLength = maxLength;
        if (multiline) { tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.MinHeight = 64; tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; }
        tb.Tag = required;
        return AddField(key, required ? label + " *" : label, tb, () => string.IsNullOrWhiteSpace(tb.Text) ? null : tb.Text.Trim(), multiline ? 2 : span);
    }

    public FormDialog Phone(string key, string label, string? value = null, bool required = false)
    {
        var tb = Ui.MaskPhone(new TextBox { Text = value ?? "" });
        tb.Tag = required;
        return AddField(key, required ? label + " *" : label, tb, () => string.IsNullOrWhiteSpace(tb.Text) ? null : tb.Text.Trim(), 1);
    }

    public FormDialog Password(string key, string label, int span = 1)
    {
        var pb = new PasswordBox { Padding = new Thickness(8, 6, 8, 6) };
        return AddField(key, label, pb, () => string.IsNullOrEmpty(pb.Password) ? null : pb.Password, span);
    }

    public FormDialog Decimal(string key, string label, decimal? value = null, int span = 1, bool required = false)
    {
        var tb = new TextBox { Text = value is null ? "" : Ui.Num(value.Value), HorizontalContentAlignment = HorizontalAlignment.Right };
        return AddField(key, required ? label + " *" : label, tb, () =>
        {
            if (!Ui.TryParseDecimal(tb.Text, out var d)) throw new AppException($"Valor inválido em \"{label}\".");
            return string.IsNullOrWhiteSpace(tb.Text) ? null : d;
        }, span);
    }

    public FormDialog Int(string key, string label, int? value = null, int span = 1)
    {
        var tb = new TextBox { Text = value?.ToString() ?? "", HorizontalContentAlignment = HorizontalAlignment.Right };
        return AddField(key, label, tb, () =>
        {
            if (string.IsNullOrWhiteSpace(tb.Text)) return null;
            if (!int.TryParse(tb.Text.Trim(), out var i)) throw new AppException($"Número inválido em \"{label}\".");
            return i;
        }, span);
    }

    public FormDialog Combo(string key, string label, IEnumerable<string> items, string? selected = null, int span = 1, bool editable = false, bool allowEmpty = false)
    {
        var cb = new ComboBox { IsEditable = editable };
        if (allowEmpty) cb.Items.Add("");
        foreach (var i in items) cb.Items.Add(i);
        if (selected is not null) { if (!cb.Items.Contains(selected) && !editable) cb.Items.Add(selected); cb.Text = selected; cb.SelectedItem = selected; }
        else if (!editable && cb.Items.Count > 0) cb.SelectedIndex = 0;
        return AddField(key, label, cb, () => string.IsNullOrWhiteSpace(cb.Text) ? null : cb.Text.Trim(), span);
    }

    /// <summary>Combo de objetos (ex.: técnicos). allowEmpty adiciona a opção "(nenhum)".</summary>
    public FormDialog ComboObj<T>(string key, string label, IEnumerable<T> items, T? selected, int span = 1, string? emptyText = null) where T : class
    {
        var cb = new ComboBox();
        if (emptyText is not null) cb.Items.Add(emptyText);
        foreach (var i in items) cb.Items.Add(i);
        cb.SelectedItem = (object?)selected ?? (emptyText ?? (cb.Items.Count > 0 ? cb.Items[0] : null));
        return AddField(key, label, cb, () => cb.SelectedItem as T, span);
    }

    public FormDialog Check(string key, string label, bool value = false, int span = 1)
    {
        var cb = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 4, 0, 0) };
        var panel = new StackPanel();
        panel.Children.Add(cb);
        Place(panel, span);
        _fields[key] = new Field(key, label, () => cb.IsChecked == true, cb);
        return this;
    }

    public FormDialog Date(string key, string label, DateTime? value = null, int span = 1)
    {
        var dp = new DatePicker { SelectedDate = value };
        return AddField(key, label, dp, () => dp.SelectedDate, span);
    }

    /// <summary>Campo de escolha por janela de busca. pick abre a busca e devolve o item escolhido (ou null).</summary>
    public FormDialog Lookup(string key, string label, object? selected, Func<object?> pick, int span = 1, bool required = false, string? extraText = null, Func<object?>? extra = null)
    {
        object? current = selected;
        var text = new TextBox { IsReadOnly = true, Text = selected?.ToString() ?? "" };
        var choose = new Button { Content = "Buscar…", Margin = new Thickness(6, 0, 0, 0) };
        void Apply(object? item) { if (item is null) return; current = item; text.Text = item.ToString(); Changed?.Invoke(key, item); }
        choose.Click += (_, _) => Apply(pick());
        text.MouseDoubleClick += (_, _) => Apply(pick());
        var row = new DockPanel();
        DockPanel.SetDock(choose, Dock.Right);
        row.Children.Add(choose);
        if (extra is not null)
        {
            var more = new Button { Content = extraText ?? "Novo…", Margin = new Thickness(6, 0, 0, 0) };
            more.Click += (_, _) => Apply(extra());
            DockPanel.SetDock(more, Dock.Right);
            row.Children.Add(more);
        }
        row.Children.Add(text);
        return AddField(key, required ? label + " *" : label, row, () => current, span);
    }

    /// <summary>Avisado quando um Lookup troca de valor (para preencher outros campos).</summary>
    public event Action<string, object?>? Changed;

    /// <summary>Avisa quando o valor de uma lista (combo) muda.</summary>
    public FormDialog OnComboChanged(string key, Action<string?> handler)
    {
        if (_fields[key].Editor is ComboBox cb) cb.SelectionChanged += (_, _) => handler(cb.SelectedItem as string);
        return this;
    }

    public void SetItems(string key, IEnumerable<string> items)
    {
        if (_fields[key].Editor is not ComboBox cb) return;
        cb.Items.Clear();
        foreach (var i in items) cb.Items.Add(i);
        if (cb.Items.Count > 0) cb.SelectedIndex = 0;
    }

    public void SetText(string key, string? value)
    {
        if (_fields[key].Editor is TextBox tb) tb.Text = value ?? "";
    }

    public string? Str(string key) => (string?)_fields[key].Get();
    public decimal Dec(string key) => (decimal?)_fields[key].Get() ?? 0m;
    public decimal? DecOrNull(string key) => (decimal?)_fields[key].Get();
    public int Int32(string key) => (int?)_fields[key].Get() ?? 0;
    public bool Bool(string key) => (bool)_fields[key].Get()!;
    public DateTime? Dt(string key) => (DateTime?)_fields[key].Get();
    public T? Obj<T>(string key) where T : class => _fields[key].Get() as T;

    void Save()
    {
        _error.Text = "";
        try
        {
            foreach (var f in _fields.Values)
                if (f.Editor is TextBox { Tag: true } && f.Get() is null)
                    throw new AppException($"{f.Label.TrimEnd('*', ' ')} é obrigatório.");
            Submit?.Invoke();
            DialogResult = true;
        }
        catch (AppException ex) { _error.Text = ex.Message; }
        catch (Microsoft.Data.Sqlite.SqliteException ex) { _error.Text = "Erro no banco de dados: " + ex.Message; }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Enter salva (menos em campos de várias linhas)
        if (e.Key == Key.Enter && Keyboard.FocusedElement is not TextBox { AcceptsReturn: true } && Keyboard.FocusedElement is not Button)
        {
            e.Handled = true;
            Save();
        }
        base.OnPreviewKeyDown(e);
    }
}
