using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NewStar.Desktop.Infra;

public record PickColumn(string Header, string Path, double Width = 0, string? Format = null);

/// <summary>Janela de busca: digita, a lista filtra, duplo clique ou Enter escolhe.</summary>
public sealed class PickerDialog : Window
{
    readonly TextBox _search = new() { Margin = new Thickness(0, 0, 0, 8) };
    readonly DataGrid _grid = new() { IsReadOnly = true };
    readonly Func<string, IEnumerable> _query;
    readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(250) };
    public object? Selected { get; private set; }

    PickerDialog(string title, Func<string, IEnumerable> query, PickColumn[] columns, string? initial)
    {
        _query = query;
        Title = title;
        Width = 760; Height = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Ui.OwnerFor(this);
        ShowInTaskbar = false;

        foreach (var c in columns)
        {
            var binding = new Binding(c.Path) { ConverterCulture = Ui.Br, StringFormat = c.Format };
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = c.Header, Binding = binding,
                Width = c.Width > 0 ? new DataGridLength(c.Width) : new DataGridLength(1, DataGridLengthUnitType.Star),
                ElementStyle = (Style)Application.Current.Resources["CellText"],
            });
        }
        _grid.MouseDoubleClick += (_, e) => { if (Ui.FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject) is not null) Choose(); };
        _grid.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Choose(); } };

        var ok = new Button { Content = "Selecionar", Style = (Style)Application.Current.Resources["PrimaryButton"] };
        ok.Click += (_, _) => Choose();
        var cancel = new Button { Content = "Cancelar", IsCancel = true, Margin = new Thickness(0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);

        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(_search, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(_search); root.Children.Add(buttons); root.Children.Add(_grid);
        Content = root;

        _debounce.Tick += (_, _) => { _debounce.Stop(); Reload(); };
        _search.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
        _search.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && _grid.Items.Count > 0) { _grid.SelectedIndex = Math.Max(0, _grid.SelectedIndex); _grid.Focus(); }
            if (e.Key == Key.Enter) { _debounce.Stop(); Reload(); if (_grid.Items.Count == 1) { _grid.SelectedIndex = 0; Choose(); } }
        };
        _search.Text = initial ?? "";
        Loaded += (_, _) => { Reload(); _search.Focus(); _search.SelectAll(); };
    }

    void Reload()
    {
        Ui.Try(() => _grid.ItemsSource = _query(_search.Text.Trim()));
        if (_grid.Items.Count > 0) _grid.SelectedIndex = 0;
    }

    void Choose()
    {
        if (_grid.SelectedItem is null) return;
        Selected = _grid.SelectedItem;
        DialogResult = true;
    }

    public static T? Pick<T>(string title, Func<string, IEnumerable<T>> query, PickColumn[] columns, string? initial = null) where T : class
    {
        var dlg = new PickerDialog(title, s => query(s), columns, initial);
        return dlg.ShowDialog() == true ? dlg.Selected as T : null;
    }
}
