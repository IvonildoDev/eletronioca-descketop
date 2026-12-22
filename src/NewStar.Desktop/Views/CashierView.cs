using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NewStar.Core.Models;
using NewStar.Core.Reports;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

/// <summary>Caixa: abertura/fechamento da gaveta e fila de equipamentos prontos (ou sem conserto) aguardando o cliente.</summary>
public sealed class CashierView : ListPage<CashierItem>
{
    readonly TextBlock _state = new() { FontSize = 15, FontWeight = FontWeights.SemiBold };
    readonly TextBlock _details = new() { Style = (Style)Application.Current.Resources["Hint"], Margin = new Thickness(0, 4, 0, 0) };
    readonly StackPanel _sessionButtons = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    protected override string CounterNoun => "aguardando o cliente";
    protected override IEnumerable<CashierItem> Load(string search)
    {
        RefreshSession();
        return App.S.Cashier.ListPending().Where(i =>
            string.IsNullOrWhiteSpace(search) || i.CustomerName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            i.OsNumber.Contains(search, StringComparison.OrdinalIgnoreCase) || i.Equipment.Contains(search, StringComparison.OrdinalIgnoreCase));
    }

    protected override Brush? RowBrush(CashierItem i) =>
        i.IsReturn ? (Brush)Application.Current.Resources["WarningSoft"] : i.ContactedAt is null ? null : null;

    protected override void Build()
    {
        var header = new Border { Style = (Style)Application.Current.Resources["Card"], Margin = new Thickness(0, 0, 0, 12) };
        var dock = new DockPanel();
        DockPanel.SetDock(_sessionButtons, Dock.Right);
        dock.Children.Add(_sessionButtons);
        dock.Children.Add(new StackPanel { Children = { _state, _details } });
        header.Child = dock;
        HeaderPanel = header;

        SearchBox.ToolTip = "Cliente, nº da OS ou equipamento";
        OnSelected("Registrar aviso ao cliente", RegisterContact);
        OnSelected("Entregar / Receber", Deliver, "SuccessButton");
        Col("OS", "OsNumber", 110); Col("Cliente", "CustomerName", 180); Col("Telefone", "CustomerPhone", 120);
        Col("Equipamento", "Equipment"); Col("Situação", "Situation", 170); Col("Aviso", "ContactLabel", 90);
        Col("A receber", "AmountDue", 100, "C2", true); Col("Pronto em", "FinishedAt", 100, "dd/MM/yyyy");
        Assemble();
    }

    // ---------- Sessão do caixa ----------
    void RefreshSession()
    {
        _sessionButtons.Children.Clear();
        var s = App.S.CashSessions.GetCurrent();
        if (s is null)
        {
            _state.Text = "● Caixa fechado";
            _state.Foreground = (Brush)Application.Current.Resources["TextMuted"];
            _details.Text = "Abra o caixa para receber pagamentos.";
            AddSessionButton("Abrir caixa", () => { if (OpenCash()) Reload(); }, "SuccessButton");
        }
        else
        {
            _state.Text = $"● Caixa aberto desde {s.Session.OpenedAt:dd/MM HH:mm} por {s.Session.OpenedByName}";
            _state.Foreground = (Brush)Application.Current.Resources["Success"];
            _details.Text = $"Troco inicial {Money.Format(s.Session.OpeningAmount)}   •   Recebido {Money.Format(s.ReceivedTotal)}   •   " +
                            $"Suprimentos {Money.Format(s.Supplies)}   •   Sangrias {Money.Format(s.Withdrawals)}   •   Dinheiro esperado na gaveta {Money.Format(s.ExpectedCash)}";
            AddSessionButton("Suprimento", () => Movement("suprimento"));
            AddSessionButton("Sangria", () => Movement("sangria"));
            AddSessionButton("Fechar caixa", CloseCash, "DangerButton");
        }
        if (App.User.IsAdmin) AddSessionButton("Histórico de fechamentos", ShowHistory);
        MainWindow.Current?.UpdateCashBadge();
    }

    void AddSessionButton(string text, Action click, string? style = null)
    {
        var b = new Button { Content = text };
        if (style is not null) b.Style = (Style)Application.Current.Resources[style];
        b.Click += (_, _) => click();
        _sessionButtons.Children.Add(b);
    }

    public static bool OpenCash()
    {
        var f = new FormDialog("Abrir caixa", 400, "Abrir caixa")
            .Note("Informe o dinheiro de troco que está na gaveta agora.")
            .Decimal("amount", "Troco inicial (R$)", 0m, 2, required: true);
        f.Submit = () => App.S.CashSessions.Open(f.Dec("amount"), App.User.Id);
        var ok = f.ShowDialog() == true;
        if (ok) MainWindow.Current?.UpdateCashBadge();
        return ok;
    }


    void Movement(string type)
    {
        var f = new FormDialog(type == "sangria" ? "Sangria (retirada de dinheiro)" : "Suprimento (reforço de troco)", 440, "Registrar")
            .Decimal("amount", "Valor (R$)", null, 2, required: true)
            .Text("reason", "Motivo", null, 2, required: true);
        f.Submit = () => App.S.CashSessions.AddMovement(type, f.Dec("amount"), f.Str("reason")!, App.User.Id);
        if (f.ShowDialog() == true) Reload();
    }

    void CloseCash()
    {
        var s = App.S.CashSessions.GetCurrent()!;
        var pending = App.S.Cashier.ListPending().Count;
        var f = new FormDialog("Fechar caixa", 480, "Fechar caixa")
            .Note($"Dinheiro esperado na gaveta: {Money.Format(s.ExpectedCash)} (troco {Money.Format(s.Session.OpeningAmount)} + dinheiro recebido {Money.Format(s.CashReceived)} + suprimentos {Money.Format(s.Supplies)} − sangrias {Money.Format(s.Withdrawals)}). " +
                  $"Total recebido no dia, todas as formas: {Money.Format(s.ReceivedTotal)}.")
            .Decimal("counted", "Dinheiro contado na gaveta (R$)", null, 2, required: true)
            .Text("notes", "Observações", null, 2);
        (long Id, decimal Expected, decimal Counted, decimal Difference) result = default;
        f.Submit = () => result = App.S.CashSessions.Close(f.Dec("counted"), f.Str("notes"), App.User.Id);
        if (f.ShowDialog() != true) return;
        var msg = Math.Abs(result.Difference) < 0.005m ? "Caixa conferido, sem diferença."
            : result.Difference > 0 ? $"Sobra de {Money.Format(result.Difference)} no caixa." : $"Falta de {Money.Format(-result.Difference)} no caixa.";
        if (Ui.Confirm($"Caixa fechado. {msg}\n\nImprimir o comprovante de fechamento?"))
            PrintClosing(result.Id);
        Reload();
    }

    static void PrintClosing(long id) =>
        Ui.Try(() => Ui.OpenPdf(PdfReports.CashClosing(App.S.CashSessions.FindClosed(id), App.Company), $"Fechamento-{id}"));

    void ShowHistory()
    {
        var sessions = App.S.CashSessions.History();
        var picked = PickerDialog.Pick("Histórico de fechamentos (escolha para imprimir)", s => sessions.Select(x => new
        {
            x.Session.Id, Aberto = x.Session.OpenedAt, Fechado = x.Session.ClosedAt, Operador = x.Session.ClosedByName,
            Recebido = x.ReceivedTotal, Esperado = x.ExpectedCash, Contado = x.Session.CountedCash,
            Diferenca = (x.Session.CountedCash ?? 0) - x.ExpectedCash,
        }).Cast<object>(),
            new[]
            {
                new PickColumn("Nº", "Id", 50), new PickColumn("Aberto", "Aberto", 120, "dd/MM/yy HH:mm"), new PickColumn("Fechado", "Fechado", 120, "dd/MM/yy HH:mm"),
                new PickColumn("Operador", "Operador"), new PickColumn("Recebido", "Recebido", 90, "C2"), new PickColumn("Esperado", "Esperado", 90, "C2"),
                new PickColumn("Contado", "Contado", 90, "C2"), new PickColumn("Diferença", "Diferenca", 90, "C2"),
            });
        if (picked is null) return;
        PrintClosing((long)picked.GetType().GetProperty("Id")!.GetValue(picked)!);
    }

    // ---------- Fila ----------
    void RegisterContact(CashierItem item)
    {
        var f = new FormDialog($"Avisar cliente — {item.OsNumber}", 480, "Registrar")
            .Note($"{item.CustomerName}: {item.CustomerPhone}{(string.IsNullOrWhiteSpace(item.CustomerSecondaryPhone) ? "" : " / " + item.CustomerSecondaryPhone)}")
            .Combo("reached", "Resultado", new[] { "Cliente avisado", "Não atendeu" }, "Cliente avisado", 2)
            .Text("notes", "Observação", item.ContactNotes, 2);
        f.Submit = () => App.S.Cashier.RegisterContact(item.Id, f.Str("reached") == "Cliente avisado", f.Str("notes"), App.User.Id);
        if (f.ShowDialog() == true) Reload();
    }

    void Deliver(CashierItem item)
    {
        if (item.IsReturn)
        {
            if (!Ui.Confirm($"Registrar a devolução do equipamento sem conserto ({item.Equipment}) ao cliente {item.CustomerName}?\n\nAcessórios: {item.EquipmentAccessories ?? "nenhum informado"}")) return;
            if (Ui.Try(() => App.S.Cashier.Deliver(item.Id, 0, null, null, null, App.User.Id))) Reload();
            return;
        }

        decimal amount = 0; string? method = null; int? installments = null; decimal? charged = null;
        if (item.AmountDue > 0)
        {
            if (!App.S.CashSessions.IsOpen() && Ui.Confirm("O caixa está fechado. Abrir o caixa agora para poder receber?"))
            {
                if (!OpenCash()) return;
                RefreshSession();
            }
            var summary = $"{item.OsNumber} — {item.CustomerName}\n{item.Equipment}\nAcessórios: {item.EquipmentAccessories ?? "nenhum informado"}";
            var choice = PaymentDialog.Ask($"Entregar {item.OsNumber}", summary, item.AmountDue, allowZero: true, okText: "Entregar");
            if (choice is null) return;
            (amount, method, installments, charged) = (choice.Amount, choice.Method, choice.Installments, choice.ChargedTotal);
        }
        else if (!Ui.Confirm($"Entregar {item.Equipment} ao cliente {item.CustomerName}? (nada a receber)")) return;

        CashierService.DeliverResult? result = null;
        if (!Ui.Try(() => result = App.S.Cashier.Deliver(item.Id, amount, method, installments, charged, App.User.Id))) return;
        if (result?.PaymentId is { } paymentId && Ui.Confirm("Entrega registrada. Imprimir a nota de pagamento?"))
            PrintPayment(paymentId);
        else if (result?.PaymentId is null) Ui.Info(amount > 0 ? "Entrega registrada." : "Entrega registrada. O valor ficou em Contas a Receber.");
        Reload();
    }

    public static void PrintPayment(long paymentId) => Ui.Try(() =>
    {
        var payment = App.S.Payments.Find(paymentId) ?? throw new AppException("Pagamento não encontrado.");
        var os = App.S.Orders.Get(payment.ServiceOrderId);
        Ui.OpenPdf(PdfReports.PaymentReceipt(os, payment, App.Company), $"Pagamento-{os.OsNumber}");
    });
}
