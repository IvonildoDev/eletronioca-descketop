using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NewStar.Core.Models;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

/// <summary>Financeiro: contas a receber, relatório de receitas e controle de garantias.</summary>
public sealed class FinancialView : UserControl
{
    public FinancialView()
    {
        var tabs = new TabControl { Padding = new Thickness(10) };
        tabs.Items.Add(new TabItem { Header = "Contas a receber", Content = new ReceivablesTab() });
        tabs.Items.Add(new TabItem { Header = "Receitas", Content = new RevenueTab() });
        tabs.Items.Add(new TabItem { Header = "Garantias", Content = new WarrantyTab() });
        Content = tabs;
    }
}

// ============================================================ CONTAS A RECEBER
sealed class ReceivablesTab : ListPage<Receivable>
{
    ComboBox _status = null!;
    protected override string CounterNoun => "contas";
    protected override IEnumerable<Receivable> Load(string search) => App.S.Financial.List(new ReceivableFilter { Search = search, Status = FilterValue(_status) });
    protected override Brush? RowBrush(Receivable r) => r.IsOverdue ? (Brush)Application.Current.Resources["DangerSoft"] : r.Status == "Pago" ? (Brush)Application.Current.Resources["SuccessSoft"] : null;

    protected override void Build()
    {
        SearchBox.ToolTip = "Cliente, nº da OS ou descrição";
        OnSelected("Receber", Pay, "SuccessButton");
        Btn("+ Nova conta", NewAccount);
        OnSelected("Nota do último pagamento", r => { if (r.LastPaymentId is { } id) CashierView.PrintPayment(id); else Ui.Info("Esta conta ainda não tem pagamentos."); });
        OnSelected("Cancelar conta", r => { if (Ui.Confirm("Cancelar esta conta a receber?") && Ui.Try(() => App.S.Financial.Cancel(r.Id))) Reload(); }, "DangerButton");
        _status = Filter(new[] { "Pendente", "Parcial", "Pago", "Cancelado" }, "Todas as situações", 160);
        Col("OS", "OsNumber", 110); Col("Cliente", "CustomerName", 190); Col("Descrição", "Description"); Col("Vencimento", "DueDate", 100, "dd/MM/yyyy");
        Col("Valor", "Amount", 95, "C2", true); Col("Pago", "PaidAmount", 95, "C2", true); Col("Saldo", "Balance", 95, "C2", true); Col("Situação", "Status", 85);
        Assemble();
    }

    void Pay(Receivable r)
    {
        if (r.Status is "Pago" or "Cancelado") { Ui.Info($"Esta conta está {r.Status.ToLower()}."); return; }
        if (!App.S.CashSessions.IsOpen())
        {
            if (!Ui.Confirm("O caixa está fechado. Abrir o caixa agora para registrar o recebimento?") || !CashierView.OpenCash()) return;
        }
        var choice = PaymentDialog.Ask("Receber pagamento", $"{r.OsNumber} — {r.CustomerName}\n{r.Description}", r.Balance, allowZero: false);
        if (choice is null) return;
        long paymentId = 0;
        if (!Ui.Try(() => paymentId = App.S.Financial.RegisterPayment(r.Id, choice.Amount, choice.Method!, choice.Installments, choice.ChargedTotal, App.User.Id))) return;
        if (Ui.Confirm("Pagamento registrado. Imprimir a nota de pagamento?")) CashierView.PrintPayment(paymentId);
        Reload();
    }

    void NewAccount()
    {
        ServiceOrder? os = null;
        var f = new FormDialog("Nova conta a receber", 520, "Criar conta")
            .Lookup("os", "Ordem de serviço", null, () =>
                PickerDialog.Pick("Escolher OS", s => App.S.Orders.List(new ServiceOrderFilter { Search = s, Limit = 100 }),
                    new[] { new PickColumn("Nº", "OsNumber", 110), new PickColumn("Cliente", "CustomerName"), new PickColumn("Equipamento", "EquipmentDescription"), new PickColumn("Status", "Status", 150) }),
                2, required: true)
            .Text("desc", "Descrição", null, 2, required: true)
            .Decimal("amount", "Valor (R$)", null, 1, required: true)
            .Date("due", "Vencimento", DateTime.Today.AddDays(7))
            .Text("notes", "Observações", null, 2);
        f.Changed += (key, item) =>
        {
            if (key == "os" && item is ServiceOrder o) { os = o; if (string.IsNullOrWhiteSpace(f.Str("desc"))) f.SetText("desc", $"Serviço referente à {o.OsNumber}"); }
        };
        f.Submit = () =>
        {
            var chosen = f.Obj<ServiceOrder>("os") ?? throw new AppException("Escolha a ordem de serviço.");
            App.S.Financial.Create(chosen.Id, f.Str("desc")!, f.Dec("amount"), f.Dt("due") ?? DateTime.Today, f.Str("notes"), App.User.Id);
        };
        if (f.ShowDialog() == true) Reload();
    }
}

// ============================================================ RECEITAS
sealed class RevenueTab : UserControl
{
    readonly DatePicker _from = new() { SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), Width = 140, Margin = new Thickness(0, 0, 10, 0) };
    readonly DatePicker _to = new() { SelectedDate = DateTime.Today, Width = 140, Margin = new Thickness(0, 0, 10, 0) };
    readonly WrapPanel _cards = new();
    readonly StackPanel _lists = new();

    public RevenueTab()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var apply = new Button { Content = "Atualizar", Style = (Style)Application.Current.Resources["PrimaryButton"] };
        apply.Click += (_, _) => Refresh();
        bar.Children.Add(new TextBlock { Text = "De ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        bar.Children.Add(_from);
        bar.Children.Add(new TextBlock { Text = "até ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        bar.Children.Add(_to);
        bar.Children.Add(apply);
        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        var body = new StackPanel();
        body.Children.Add(_cards);
        body.Children.Add(_lists);
        root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        Loaded += (_, _) => Refresh();
    }

    void Refresh() => Ui.Try(() =>
    {
        var r = App.S.Financial.Revenue(_from.SelectedDate, _to.SelectedDate);
        _cards.Children.Clear(); _lists.Children.Clear();
        _cards.Children.Add(Dashboards.Kpi("Faturado", Money.Format(r.TotalBilled), "contas emitidas", "Primary"));
        _cards.Children.Add(Dashboards.Kpi("Recebido", Money.Format(r.TotalReceived), "já pago", "Success"));
        _cards.Children.Add(Dashboards.Kpi("A receber", Money.Format(r.TotalPending), "pendente + parcial", "Warning"));
        _cards.Children.Add(Dashboards.Kpi("Em atraso", Money.Format(r.TotalOverdue), "vencido e não pago", "Danger"));
        _lists.Children.Add(Dashboards.Section("Recebido por forma de pagamento", Dashboards.Bars(r.ByMethod.Select(m => (m.PaymentMethod, (double)m.TotalReceived, $"{Money.Format(m.TotalReceived)}  ({m.Count})")))));
        _lists.Children.Add(Dashboards.Section("Valor dos serviços concluídos por categoria", Dashboards.Bars(r.ByCategory.Select(c => (c.Category, (double)c.TotalValue, $"{Money.Format(c.TotalValue)}  ({c.OrdersCount} OS)")))));
        _lists.Children.Add(Dashboards.Section("Últimos 12 meses — recebido", Dashboards.Bars(r.Monthly.Select(m => (m.Month, (double)m.Received, Money.Format(m.Received))))));
    });
}

// ============================================================ GARANTIAS
sealed class WarrantyTab : UserControl
{
    readonly DataGrid _warranties = new(), _claims = new();
    readonly CheckBox _activeOnly = new() { Content = "Só em garantia", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };

    public WarrantyTab()
    {
        AddCol("OS", "OsNumber", 110, _warranties); AddCol("Cliente", "CustomerName", 0, _warranties); AddCol("Equipamento", "Equipment", 0, _warranties);
        AddCol("Entregue em", "DeliveredAt", 100, _warranties, "dd/MM/yyyy"); AddCol("Garantia até", "WarrantyExpiresAt", 100, _warranties, "dd/MM/yyyy"); AddCol("Situação", "WarrantyLabel", 100, _warranties);
        AddCol("Aberto em", "ClaimDate", 100, _claims, "dd/MM/yyyy"); AddCol("OS", "OsNumber", 110, _claims); AddCol("Cliente", "CustomerName", 0, _claims);
        AddCol("Problema", "ReportedIssue", 0, _claims); AddCol("Situação", "Status", 100, _claims); AddCol("Técnico", "TechnicianName", 130, _claims);

        var open = new Button { Content = "Abrir chamado de garantia", Style = (Style)Application.Current.Resources["PrimaryButton"] };
        open.Click += (_, _) => OpenClaim();
        var update = new Button { Content = "Atualizar chamado" };
        update.Click += (_, _) => UpdateClaim();
        _activeOnly.Click += (_, _) => Refresh();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10), Children = { _activeOnly, open, update } };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var title1 = new TextBlock { Text = "Serviços com garantia", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
        var title2 = new TextBlock { Text = "Chamados de garantia", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 6) };
        Grid.SetRow(_warranties, 0); Grid.SetRow(title2, 1); Grid.SetRow(_claims, 2);
        _warranties.Margin = new Thickness(0, 0, 0, 0);
        var top = new DockPanel();
        DockPanel.SetDock(title1, Dock.Top);
        top.Children.Add(title1); top.Children.Add(_warranties);
        Grid.SetRow(top, 0);
        grid.Children.Add(top); grid.Children.Add(title2); grid.Children.Add(_claims);

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar); root.Children.Add(grid);
        Content = root;
        Loaded += (_, _) => Refresh();
    }

    static void AddCol(string header, string path, double width, DataGrid grid, string? format = null) =>
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = header, Binding = new Binding(path) { StringFormat = format, ConverterCulture = Ui.Br },
            Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star),
            ElementStyle = (Style)Application.Current.Resources["CellText"],
        });

    void Refresh() => Ui.Try(() =>
    {
        var data = App.S.Financial.Warranties(_activeOnly.IsChecked == true);
        _warranties.ItemsSource = data.Warranties;
        _claims.ItemsSource = data.Claims;
    });

    void OpenClaim()
    {
        if (_warranties.SelectedItem is not WarrantyItem w) { Ui.Info("Selecione, na lista de cima, o serviço em garantia."); return; }
        if (!w.WarrantyActive && !Ui.Confirm("A garantia desta OS está vencida. Abrir o chamado mesmo assim?")) return;
        var f = new FormDialog($"Chamado de garantia — {w.OsNumber}", 500, "Abrir chamado")
            .Note($"{w.CustomerName} • {w.Equipment}")
            .Text("issue", "Problema relatado", null, 2, required: true, multiline: true);
        f.Submit = () => App.S.Financial.CreateClaim(w.Id, null, f.Str("issue")!, App.User.Id);
        if (f.ShowDialog() == true) Refresh();
    }

    void UpdateClaim()
    {
        if (_claims.SelectedItem is not WarrantyClaim c) { Ui.Info("Selecione o chamado na lista de baixo."); return; }
        var f = new FormDialog($"Chamado — {c.OsNumber}", 500, "Salvar")
            .Note($"Problema: {c.ReportedIssue}")
            .Combo("status", "Situação", Lists.ClaimStatuses, c.Status, 2)
            .Text("resolution", "Resolução", c.Resolution, 2, multiline: true);
        f.Submit = () => App.S.Financial.UpdateClaim(c.Id, f.Str("status")!, f.Str("resolution"), null);
        if (f.ShowDialog() == true) Refresh();
    }
}
