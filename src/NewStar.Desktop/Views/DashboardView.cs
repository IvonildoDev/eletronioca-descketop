using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NewStar.Core.Models;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

/// <summary>Blocos visuais reutilizados no dashboard e no relatório de receitas.</summary>
static class Dashboards
{
    static Brush B(string key) => (Brush)Application.Current.Resources[key];

    public static Border Kpi(string title, string value, string subtitle, string color = "Primary")
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = B("TextMuted") });
        sp.Children.Add(new TextBlock { Text = value, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = B(color), Margin = new Thickness(0, 4, 0, 2) });
        sp.Children.Add(new TextBlock { Text = subtitle, Style = (Style)Application.Current.Resources["Hint"] });
        return new Border { Style = (Style)Application.Current.Resources["Card"], Child = sp, Width = 210, Margin = new Thickness(0, 0, 12, 12) };
    }

    public static Border Section(string title, UIElement content)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 0, 0, 10) });
        sp.Children.Add(content);
        return new Border { Style = (Style)Application.Current.Resources["Card"], Child = sp, Margin = new Thickness(0, 0, 12, 12) };
    }

    /// <summary>Barras horizontais proporcionais ao maior valor.</summary>
    public static UIElement Bars(IEnumerable<(string Label, double Value, string Text)> items)
    {
        var list = items.ToList();
        if (list.Count == 0) return new TextBlock { Text = "Sem dados no período.", Style = (Style)Application.Current.Resources["Hint"] };
        var max = Math.Max(1, list.Max(i => i.Value));
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var i = 0; i < list.Count; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });
            var label = new TextBlock { Text = list[i].Label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var track = new Border { Background = B("Subtle"), CornerRadius = new CornerRadius(4), Height = 14, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var fill = new Border { Background = B("Primary"), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Stretch };
            var cell = new Grid();
            cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.02, list[i].Value / max), GridUnitType.Star) });
            cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - Math.Max(0.02, list[i].Value / max), GridUnitType.Star) });
            Grid.SetColumn(fill, 0); cell.Children.Add(fill);
            track.Child = cell;
            var text = new TextBlock { Text = list[i].Text, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
            Grid.SetRow(label, i); Grid.SetRow(track, i); Grid.SetRow(text, i);
            Grid.SetColumn(track, 1); Grid.SetColumn(text, 2);
            grid.Children.Add(label); grid.Children.Add(track); grid.Children.Add(text);
        }
        return grid;
    }

    public static DataGrid Table(IEnumerable<object> rows, params (string Header, string Path, double Width, string? Format)[] columns)
    {
        var g = new DataGrid { ItemsSource = rows.ToList(), MaxHeight = 280, IsHitTestVisible = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        foreach (var c in columns)
            g.Columns.Add(new DataGridTextColumn
            {
                Header = c.Header, Binding = new Binding(c.Path) { StringFormat = c.Format, ConverterCulture = Ui.Br },
                Width = c.Width > 0 ? new DataGridLength(c.Width) : new DataGridLength(1, DataGridLengthUnitType.Star),
                ElementStyle = (Style)Application.Current.Resources["CellText"],
            });
        return g;
    }
}

public sealed class DashboardView : UserControl
{
    public DashboardView()
    {
        Loaded += (_, _) => Build();
    }

    void Build()
    {
        DashboardData d = null!;
        if (!Ui.Try(() => d = App.S.Dashboard.Get())) return;
        var revenue = App.S.Financial.Revenue();

        var root = new StackPanel();
        var kpis = new WrapPanel();
        kpis.Children.Add(Dashboards.Kpi("OS em andamento", d.ActiveOs.ToString(), $"{d.TotalOs} no total • {d.CompletedOs} concluídas"));
        kpis.Children.Add(Dashboards.Kpi("OS atrasadas", d.OverdueOs.ToString(), "prazo vencido", d.OverdueOs > 0 ? "Danger" : "Success"));
        kpis.Children.Add(Dashboards.Kpi("Recebido no mês", Money.Format(d.MonthReceived), $"faturado {Money.Format(d.MonthBilled)}", "Success"));
        kpis.Children.Add(Dashboards.Kpi("A receber", Money.Format(d.TotalReceivable), $"vencido {Money.Format(d.OverdueReceivable)}", d.OverdueReceivable > 0 ? "Warning" : "Primary"));
        kpis.Children.Add(Dashboards.Kpi("Aprovação de orçamentos", $"{d.ApprovalRate:0.#}%", "orçamentos aprovados"));
        kpis.Children.Add(Dashboards.Kpi("Tempo médio de reparo", $"{d.AvgRepairHours:0.#} h", "da abertura à conclusão"));
        kpis.Children.Add(Dashboards.Kpi("Clientes", d.TotalCustomers.ToString(), $"{d.TotalEquipments} equipamentos"));
        root.Children.Add(kpis);

        var two = new Grid();
        two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new StackPanel(); var right = new StackPanel();
        Grid.SetColumn(right, 1);
        two.Children.Add(left); two.Children.Add(right);

        left.Children.Add(Dashboards.Section("OS por status", Dashboards.Bars(d.ByStatus.OrderByDescending(s => s.Count).Select(s => (s.Status, (double)s.Count, s.Count.ToString())))));
        left.Children.Add(Dashboards.Section("Prazos próximos ou vencidos",
            d.DeadlineAlerts.Count == 0 ? new TextBlock { Text = "Nenhuma OS com prazo vencendo.", Style = (Style)Application.Current.Resources["Hint"] }
            : Dashboards.Table(d.DeadlineAlerts, ("OS", "OsNumber", 105, null), ("Cliente", "CustomerName", 0, null), ("Equipamento", "EquipmentDescription", 0, null), ("Prazo", "EstimatedDeadline", 90, "dd/MM/yyyy"))));
        left.Children.Add(Dashboards.Section("Últimas ordens de serviço",
            Dashboards.Table(d.RecentOrders, ("OS", "OsNumber", 105, null), ("Cliente", "CustomerName", 0, null), ("Status", "Status", 150, null), ("Total", "TotalCost", 90, "C2"))));

        right.Children.Add(Dashboards.Section("Recebido nos últimos meses", Dashboards.Bars(revenue.Monthly.Select(m => (m.Month, (double)m.Received, Money.Format(m.Received))))));
        right.Children.Add(Dashboards.Section("OS por categoria", Dashboards.Bars(d.ByCategory.Select(c => (c.Category, (double)c.Count, c.Count.ToString())))));
        right.Children.Add(Dashboards.Section("Estoque baixo",
            d.LowStock.Count == 0 ? new TextBlock { Text = "Nenhuma peça abaixo do mínimo.", Style = (Style)Application.Current.Resources["Hint"] }
            : Dashboards.Table(d.LowStock, ("SKU", "Sku", 100, null), ("Peça", "Name", 0, null), ("Estoque", "StockQuantity", 70, null), ("Mínimo", "MinStock", 70, null))));
        right.Children.Add(Dashboards.Section("Técnicos",
            Dashboards.Table(d.TechnicianPerformance, ("Técnico", "Name", 0, null), ("Concluídas", "CompletedOrders", 90, null), ("Em aberto", "OpenOrders", 80, null), ("Faturamento", "TotalRevenue", 110, "C2"))));
        root.Children.Add(two);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}
