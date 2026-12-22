using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NewStar.Desktop.Infra;

/// <summary>Tela de lista padrão: barra de busca + botões + tabela + contador. As telas só descrevem colunas e ações.</summary>
public abstract class ListPage<T> : UserControl where T : class
{
    protected readonly TextBox SearchBox = new() { Width = 280, Margin = new Thickness(0, 0, 10, 0), ToolTip = "Digite para buscar" };
    protected readonly WrapPanel Toolbar = new() { Margin = new Thickness(0, 0, 0, 12) };
    protected readonly DataGrid Grid = new();
    protected readonly TextBlock Counter = new() { Margin = new Thickness(2, 8, 0, 0), Style = (Style)Application.Current.Resources["Hint"] };
    readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(300) };
    bool _built;

    protected abstract IEnumerable<T> Load(string search);
    protected virtual string CounterNoun => "registros";
    protected virtual bool HasSearch => true;
    /// <summary>Cor de fundo da linha (ex.: atrasada em vermelho claro).</summary>
    protected virtual System.Windows.Media.Brush? RowBrush(T item) => null;
    protected virtual void OnDoubleClick(T item) { }

    protected T? Selected => Grid.SelectedItem as T;

    /// <summary>Painel opcional acima da barra de busca (ex.: situação do caixa).</summary>
    protected UIElement? HeaderPanel { get; set; }

    protected ListPage()
    {
        Loaded += (_, _) =>
        {
            if (_built) return;
            _built = true;
            Build();
            Reload();
        };
    }

    protected abstract void Build();

    /// <summary>Monta a tela; chamado por Build() das telas depois de declarar colunas e botões.</summary>
    protected void Assemble(UIElement? extraFilters = null)
    {
        var root = new DockPanel();
        if (HeaderPanel is not null)
        {
            DockPanel.SetDock(HeaderPanel, Dock.Top);
            root.Children.Add(HeaderPanel);
        }
        if (HasSearch)
        {
            _debounce.Tick += (_, _) => { _debounce.Stop(); Reload(); };
            SearchBox.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
            Toolbar.Children.Insert(0, SearchBox);
        }
        if (extraFilters is not null) Toolbar.Children.Add(extraFilters);
        DockPanel.SetDock(Toolbar, Dock.Top);
        DockPanel.SetDock(Counter, Dock.Bottom);
        root.Children.Add(Toolbar);
        root.Children.Add(Counter);
        Grid.LoadingRow += (_, e) =>
        {
            if (e.Row.Item is T item) e.Row.Background = RowBrush(item) ?? System.Windows.Media.Brushes.White;
        };
        Grid.MouseDoubleClick += (_, e) =>
        {
            if (Ui.FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject) is { Item: T item }) OnDoubleClick(item);
        };
        root.Children.Add(Border(Grid));
        Content = root;
    }

    static Border Border(UIElement child) => new() { Style = (Style)Application.Current.Resources["Card"], Padding = new Thickness(0), Child = child, ClipToBounds = true };

    public void Reload()
    {
        var selectedKey = Grid.SelectedItem;
        List<T>? items = null;
        if (!Ui.Try(() => items = Load(SearchBox.Text.Trim()).ToList())) return;
        Grid.ItemsSource = items;
        Counter.Text = $"{items!.Count} {CounterNoun}";
    }

    // ---------- Construção de colunas e botões ----------
    protected void Col(string header, string path, double width = 0, string? format = null, bool right = false)
    {
        var binding = new Binding(path) { StringFormat = format, ConverterCulture = Ui.Br };
        Grid.Columns.Add(new DataGridTextColumn
        {
            Header = header, Binding = binding,
            Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star),
            ElementStyle = (Style)Application.Current.Resources[right ? "CellRight" : "CellText"],
        });
    }

    protected Button Btn(string text, Action click, string? style = null, bool needsSelection = false)
    {
        var b = new Button { Content = text };
        if (style is not null) b.Style = (Style)Application.Current.Resources[style];
        b.Click += (_, _) => click();
        if (needsSelection)
        {
            b.IsEnabled = false;
            Grid.SelectionChanged += (_, _) => b.IsEnabled = Grid.SelectedItem is not null;
        }
        Toolbar.Children.Add(b);
        return b;
    }

    /// <summary>Botão que só age com uma linha escolhida.</summary>
    protected Button OnSelected(string text, Action<T> action, string? style = null) =>
        Btn(text, () => { if (Selected is { } item) action(item); }, style, needsSelection: true);

    protected ComboBox Filter(IEnumerable<string> items, string allText, double width = 170)
    {
        var cb = new ComboBox { Width = width, Margin = new Thickness(0, 0, 10, 0) };
        cb.Items.Add(allText);
        foreach (var i in items) cb.Items.Add(i);
        cb.SelectedIndex = 0;
        cb.SelectionChanged += (_, _) => { if (IsLoaded) Reload(); };
        Toolbar.Children.Add(cb);
        return cb;
    }

    protected static string? FilterValue(ComboBox cb) => cb.SelectedIndex <= 0 ? null : cb.SelectedItem as string;

    protected CheckBox FilterCheck(string text)
    {
        var cb = new CheckBox { Content = text, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        cb.Click += (_, _) => Reload();
        Toolbar.Children.Add(cb);
        return cb;
    }
}
