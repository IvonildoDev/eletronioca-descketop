using System.Windows;
using System.Windows.Media;
using NewStar.Core.Models;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

// ============================================================ CLIENTES
public sealed class CustomersView : ListPage<Customer>
{
    protected override string CounterNoun => "clientes";
    protected override IEnumerable<Customer> Load(string search) => App.S.Customers.List(search);
    protected override void OnDoubleClick(Customer c) => Edit(c);

    protected override void Build()
    {
        SearchBox.ToolTip = "Nome, documento, telefone ou e-mail";
        Btn("+ Novo cliente", () => { if (Forms.Customer() is not null) Reload(); }, "PrimaryButton");
        OnSelected("Editar", Edit);
        OnSelected("+ Equipamento", c => Forms.Equipment(null, c));
        OnSelected("Nova OS", c => ServiceOrdersView.StartNewOrder(c));
        OnSelected("Histórico", ShowHistory);
        OnSelected("Excluir", c =>
        {
            if (Ui.Confirm($"Excluir o cliente \"{c.Name}\"?") && Ui.Try(() => App.S.Customers.Delete(c.Id))) Reload();
        }, "DangerButton");
        Col("Nome", "Name"); Col("Tipo", "PersonType", 50); Col("Documento", "Document", 150); Col("Telefone", "Phone", 130);
        Col("E-mail", "Email", 200); Col("Cidade / UF", "CityState", 150);
        Assemble();
    }

    void Edit(Customer c) { if (Forms.Customer(App.S.Customers.Get(c.Id)) is not null) Reload(); }


    static void ShowHistory(Customer c)
    {
        var orders = App.S.Customers.OrderHistory(c.Id);
        var text = orders.Count == 0
            ? "Este cliente ainda não tem ordens de serviço."
            : string.Join("\n", orders.Select(o => $"{o.OsNumber}  •  {o.CreatedAt:dd/MM/yyyy}  •  {o.EquipmentDescription}  •  {o.Status}  •  {Money.Format(o.TotalCost)}"));
        Ui.Info(text, $"Histórico — {c.Name}");
    }
}

// ============================================================ EQUIPAMENTOS
public sealed class EquipmentsView : ListPage<Equipment>
{
    System.Windows.Controls.ComboBox _cat = null!;
    protected override string CounterNoun => "equipamentos";
    protected override IEnumerable<Equipment> Load(string search) => App.S.Equipments.List(search, null, FilterValue(_cat));
    protected override void OnDoubleClick(Equipment e) => Edit(e);

    protected override void Build()
    {
        SearchBox.ToolTip = "Marca, modelo, série, código de barras ou cliente";
        Btn("+ Novo equipamento", () => { if (Forms.Equipment() is not null) Reload(); }, "PrimaryButton");
        OnSelected("Editar", Edit);
        OnSelected("Fotos", e => new PhotosWindow(e.Id, e.Description).ShowDialog());
        OnSelected("Abrir OS", e => ServiceOrdersView.StartNewOrder(App.S.Customers.Get(e.CustomerId), e));
        if (App.User.IsAdmin)
            OnSelected("Excluir", e =>
            {
                if (Ui.Confirm($"Excluir o equipamento \"{e.Description}\"?") && Ui.Try(() => App.S.Equipments.Delete(e.Id))) Reload();
            }, "DangerButton");
        _cat = Filter(Lists.Categories, "Todas as categorias");
        Col("Equipamento", "Description"); Col("Tipo", "Subtype", 130); Col("Nº de série", "SerialNumber", 130);
        Col("Cód. barras", "Barcode", 120); Col("Cliente", "CustomerName", 200); Col("Entrada", "CreatedAt", 100, "dd/MM/yyyy");
        Assemble();
    }

    void Edit(Equipment e) { if (Forms.Equipment(App.S.Equipments.Get(e.Id)) is not null) Reload(); }
}

// ============================================================ ESTOQUE
public sealed class PartsView : ListPage<Part>
{
    System.Windows.Controls.CheckBox _low = null!;
    protected override string CounterNoun => "peças";
    protected override IEnumerable<Part> Load(string search) => App.S.Parts.List(search, null, _low.IsChecked == true);
    protected override Brush? RowBrush(Part p) => !p.Active ? Brushes.WhiteSmoke : p.IsLowStock ? (Brush)Application.Current.Resources["WarningSoft"] : null;
    protected override void OnDoubleClick(Part p) => Edit(p);

    protected override void Build()
    {
        SearchBox.ToolTip = "SKU, nome, compatibilidade ou código de barras (leitor)";
        var manage = App.User.Role != Roles.Tecnico;
        if (manage)
        {
            Btn("+ Nova peça", () => { if (Forms.Part(null, App.User.Id) is not null) Reload(); }, "PrimaryButton");
            OnSelected("Editar", Edit);
            Btn("Importar lista padrão (TV/micro-ondas)", () =>
            {
                var n = App.S.Parts.ImportCatalog(App.User.Id);
                Ui.Info(n == 0 ? "Todas as peças da lista já estão cadastradas." : $"{n} peças cadastradas com estoque 0. Use \"Movimentar estoque\" para lançar as quantidades.",
                    "Lista padrão");
                Reload();
            });
        }
        OnSelected("Movimentar estoque", p => { if (Forms.StockMovement(p)) Reload(); }, manage ? null : "PrimaryButton");
        OnSelected("Histórico", p => ShowMovements(p));
        _low = FilterCheck("Só estoque baixo");
        Col("SKU", "Sku", 110); Col("Peça", "Name"); Col("Categoria", "Category", 120); Col("Estoque", "StockQuantity", 70, null, true);
        Col("Mínimo", "MinStock", 70, null, true); Col("Un.", "Unit", 50); Col("Custo", "CostPrice", 90, "C2", true);
        Col("Venda", "SalePrice", 90, "C2", true); Col("Local", "Location", 110);
        Assemble();
        SearchBox.KeyDown += (_, e) =>
        {
            // Leitor de código de barras digita o código e envia Enter: se achar a peça exata, já abre a movimentação
            if (e.Key != System.Windows.Input.Key.Enter || string.IsNullOrWhiteSpace(SearchBox.Text)) return;
            var part = App.S.Parts.FindByCode(SearchBox.Text);
            if (part is not null) { SearchBox.Clear(); if (Forms.StockMovement(part)) Reload(); }
        };
    }

    void Edit(Part p) { if (Forms.Part(App.S.Parts.Get(p.Id), App.User.Id) is not null) Reload(); }

    static void ShowMovements(Part p)
    {
        var list = App.S.Parts.Movements(p.Id, 40);
        var text = list.Count == 0 ? "Sem movimentações." : string.Join("\n", list.Select(m =>
            $"{m.CreatedAt:dd/MM/yy HH:mm}  {m.MovementType.ToUpperInvariant(),-7} {m.Quantity,4}   ({m.PreviousQuantity} → {m.NewQuantity})   {m.Reason}"));
        Ui.Info(text, $"Movimentações — {p.Name}");
    }
}

// ============================================================ TÉCNICOS
public sealed class TechniciansView : ListPage<Technician>
{
    protected override string CounterNoun => "técnicos";
    protected override bool HasSearch => false;
    protected override IEnumerable<Technician> Load(string search) => App.S.Technicians.List();
    protected override Brush? RowBrush(Technician t) => t.Active ? null : Brushes.WhiteSmoke;
    protected override void OnDoubleClick(Technician t) => Edit(t);

    protected override void Build()
    {
        Btn("+ Novo técnico", () => { if (Forms.NewTechnician() is not null) Reload(); }, "PrimaryButton");
        OnSelected("Editar", Edit);
        OnSelected("Produtividade", ShowProductivity);
        Col("Técnico", "Name"); Col("Especialidade", "Specialty", 130); Col("Telefone", "Phone", 130);
        Col("Em aberto", "OpenOrders", 80, null, true); Col("Concluídas", "CompletedOrders", 90, null, true);
        Col("Faturamento", "TotalRevenue", 110, "C2", true); Col("Tempo médio (h)", "AvgRepairHours", 110, "0.0", true);
        Col("Comissão", "CommissionRate", 80, "0.##'%'", true); Col("Situação", "ActiveLabel", 80);
        Assemble();
    }

    void Edit(Technician t) { if (Forms.Technician(t) is not null) Reload(); }

    static void ShowProductivity(Technician t)
    {
        var f = new FormDialog($"Produtividade — {t.Name}", 460, "Ver")
            .Date("from", "De", DateTime.Today.AddDays(-30)).Date("to", "Até", DateTime.Today);
        f.Submit = () =>
        {
            var p = App.S.Technicians.Productivity(t.Id, f.Dt("from"), f.Dt("to"));
            var commission = Money.Round(p.LaborRevenue * t.CommissionRate / 100m);
            Ui.Info(
                $"OS no período: {p.TotalOrders}\nConcluídas: {p.CompletedOrders}   Canceladas: {p.CancelledOrders}   Em andamento: {p.ActiveOrders}\n" +
                $"Faturamento (concluídas): {Money.Format(p.TotalRevenue)}\nMão de obra: {Money.Format(p.LaborRevenue)}\n" +
                $"Comissão sobre mão de obra ({t.CommissionRate:0.##}%): {Money.Format(commission)}\nTempo médio de reparo: {p.AvgRepairHours:0.0} h",
                $"Produtividade — {t.Name}");
        };
        f.ShowDialog();
    }
}

// ============================================================ USUÁRIOS
public sealed class UsersView : ListPage<User>
{
    protected override string CounterNoun => "usuários";
    protected override bool HasSearch => false;
    protected override IEnumerable<User> Load(string search) => App.S.Auth.List();
    protected override Brush? RowBrush(User u) => u.Active ? null : Brushes.WhiteSmoke;
    protected override void OnDoubleClick(User u) => Edit(u);

    protected override void Build()
    {
        Btn("+ Novo usuário", () => { if (Forms.User()) Reload(); }, "PrimaryButton");
        OnSelected("Editar / redefinir senha", Edit);
        Col("Nome", "Name"); Col("E-mail", "Email", 260); Col("Perfil", "RoleLabel", 130); Col("Situação", "ActiveLabel", 90);
        Col("Criado em", "CreatedAt", 110, "dd/MM/yyyy");
        Assemble();
    }

    void Edit(User u) { if (Forms.User(u)) Reload(); }
}
