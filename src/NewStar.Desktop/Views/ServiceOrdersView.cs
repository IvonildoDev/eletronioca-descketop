using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NewStar.Core.Models;
using NewStar.Core.Reports;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

public sealed class ServiceOrdersView : ListPage<ServiceOrder>
{
    ComboBox _status = null!, _priority = null!;
    CheckBox _openOnly = null!, _overdue = null!, _mine = null!;

    protected override string CounterNoun => "ordens de serviço";

    protected override IEnumerable<ServiceOrder> Load(string search) => App.S.Orders.List(new ServiceOrderFilter
    {
        Search = search, Status = FilterValue(_status), Priority = FilterValue(_priority),
        OpenOnly = _openOnly.IsChecked == true && FilterValue(_status) is null,
        OverdueOnly = _overdue.IsChecked == true,
        TechnicianId = _mine?.IsChecked == true ? App.User.TechnicianId : null,
    });

    protected override Brush? RowBrush(ServiceOrder o) =>
        o.IsOverdue ? (Brush)Application.Current.Resources["DangerSoft"]
        : o.Status == "Cancelado" ? Brushes.WhiteSmoke
        : o.Status == "Finalizado" ? (Brush)Application.Current.Resources["SuccessSoft"]
        : null;

    protected override void OnDoubleClick(ServiceOrder o) => Open(o);

    protected override void Build()
    {
        SearchBox.ToolTip = "Nº da OS, cliente, marca, modelo, série ou código de barras";
        if (App.User.Role != Roles.Tecnico) Btn("+ Nova OS", () => StartNewOrder(null), "PrimaryButton").Tag = "new";
        OnSelected("Abrir / editar", Open, App.User.Role == Roles.Tecnico ? "PrimaryButton" : null);
        OnSelected("Imprimir", o => Ui.Try(() => Ui.OpenPdf(PdfReports.ServiceOrder(App.S.Orders.Get(o.Id), App.Company, false, Ui.Logo), o.OsNumber)));
        _status = Filter(Lists.OsStatuses, "Todos os status");
        _priority = Filter(Lists.Priorities, "Todas as prioridades", 160);
        _openOnly = FilterCheck("Ocultar entregues e canceladas");
        _openOnly.IsChecked = true;
        _overdue = FilterCheck("Só atrasadas");
        if (App.User.Role == Roles.Tecnico && App.User.TechnicianId is not null)
        {
            _mine = FilterCheck("Só as minhas");
            _mine.IsChecked = true;
        }
        Col("Nº", "OsNumber", 110); Col("Cliente", "CustomerName", 190); Col("Equipamento", "EquipmentDescription", 0);
        Col("Técnico", "TechnicianName", 130); Col("Status", "Status", 160); Col("Prioridade", "Priority", 90);
        Col("Prazo", "EstimatedDeadline", 90, "dd/MM/yyyy"); Col("Total", "TotalCost", 100, "C2", true);
        Assemble();
    }

    void Open(ServiceOrder o)
    {
        new ServiceOrderWindow(o.Id).ShowDialog();
        Reload();
    }

    /// <summary>Abre uma OS nova: escolhe cliente e equipamento, cria, oferece o comprovante e abre a edição.</summary>
    public static void StartNewOrder(Customer? customer, Equipment? equipment = null)
    {
        ServiceOrder? created = null;
        FormDialog f = null!;
        var techs = App.S.Technicians.List(true);
        f = new FormDialog("Nova ordem de serviço", 640, "Abrir OS")
            .Lookup("customer", "Cliente", customer, () => Forms.PickCustomer(), 2, required: true,
                extraText: "Novo cliente…", extra: () => Forms.Customer())
            .Lookup("equipment", "Equipamento", equipment,
                () => Forms.PickEquipment(f.Obj<Customer>("customer")?.Id), 2, required: true,
                extraText: "Novo equipamento…", extra: () =>
                {
                    var c = f.Obj<Customer>("customer");
                    if (c is null) { Ui.Warn("Escolha o cliente primeiro."); return null; }
                    return Forms.Equipment(null, c);
                })
            .ComboObj("tech", "Técnico", techs, null, 1, "(a definir)")
            .Combo("prio", "Prioridade", Lists.Priorities, "Normal")
            .Date("deadline", "Prazo estimado", DateTime.Today.AddDays(7))
            .Int("warranty", "Garantia (dias)", 90)
            .Text("defect", "Defeito relatado", equipment?.ReportedDefect, 2, required: true, multiline: true)
            .Text("notes", "Observações internas", null, 2);
        f.Changed += (key, item) =>
        {
            if (key == "customer") return;
            if (key == "equipment" && item is Equipment eq && string.IsNullOrWhiteSpace(f.Str("defect"))) f.SetText("defect", eq.ReportedDefect);
        };
        f.Submit = () =>
        {
            var c = f.Obj<Customer>("customer") ?? throw new AppException("Escolha o cliente.");
            var e = f.Obj<Equipment>("equipment") ?? throw new AppException("Escolha o equipamento.");
            var tech = f.Obj<Technician>("tech");
            created = App.S.Orders.Create(new NewServiceOrder
            {
                CustomerId = c.Id, EquipmentId = e.Id, TechnicianId = tech?.Id, Priority = f.Str("prio")!, ReportedDefect = f.Str("defect")!,
                EstimatedDeadline = f.Dt("deadline"), WarrantyDays = f.Int32("warranty"), InternalNotes = f.Str("notes"),
            }, App.User.Id);
        };
        if (f.ShowDialog() != true || created is null) return;

        if (Ui.Confirm($"{created.OsNumber} aberta. Imprimir o comprovante de entrada para o cliente?"))
            Ui.Try(() => Ui.OpenPdf(PdfReports.EntryReceipt(created, App.Company), "Entrada-" + created.OsNumber));
        MainWindow.Current?.Navigate("os");
        new ServiceOrderWindow(created.Id).ShowDialog();
        MainWindow.Current?.Navigate("os");
    }
}
