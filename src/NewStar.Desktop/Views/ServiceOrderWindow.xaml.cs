using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NewStar.Core.Models;
using NewStar.Core.Reports;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

public partial class ServiceOrderWindow : Window
{
    readonly long _id;
    ServiceOrder _os = null!;
    bool _filling;
    static readonly Technician NoTechnician = new() { Id = 0, Name = "(a definir)" };

    public ServiceOrderWindow(long id)
    {
        InitializeComponent();
        _id = id;
        Owner = Ui.OwnerFor(this);
        PriorityCombo.ItemsSource = Lists.Priorities;
        var techs = App.S.Technicians.List(true);
        TechCombo.ItemsSource = new[] { NoTechnician }.Concat(techs).ToList();
        Reload();
    }

    void Reload()
    {
        _os = App.S.Orders.Get(_id);
        _filling = true;
        Title = $"{_os.OsNumber} — {_os.CustomerName}";
        OsNumber.Text = _os.OsNumber;
        StatusText.Text = _os.Status;
        var (bg, fg) = _os.Status switch
        {
            "Entregue" => ("SuccessSoft", "Success"), "Finalizado" => ("SuccessSoft", "Success"),
            "Cancelado" => ("DangerSoft", "Danger"), "Aguardando peça" or "Aguardando aprovação" => ("WarningSoft", "Warning"),
            _ => ("PrimarySoft", "PrimaryHover"),
        };
        StatusChip.Background = (Brush)FindResource(bg);
        StatusText.Foreground = (Brush)FindResource(fg);
        Summary.Text = $"{_os.CustomerName}  •  {_os.CustomerPhone}  •  {_os.EquipmentDescription}  •  aberta em {_os.CreatedAt:dd/MM/yyyy HH:mm}" +
                       (_os.IsWarrantyReturn ? "  •  RETORNO DE GARANTIA" : "") +
                       (_os.WarrantyExpiresAt is { } w ? $"  •  garantia até {w:dd/MM/yyyy}" : "");

        TechCombo.SelectedItem = ((IEnumerable<Technician>)TechCombo.ItemsSource).FirstOrDefault(t => t.Id == (_os.TechnicianId ?? 0));
        PriorityCombo.SelectedItem = _os.Priority;
        DeadlinePicker.SelectedDate = _os.EstimatedDeadline;
        WarrantyBox.Text = _os.WarrantyDays.ToString();
        DefectBox.Text = _os.ReportedDefect;
        DiagnosisBox.Text = _os.TechnicalDiagnosis ?? "";
        SolutionBox.Text = _os.SolutionApplied ?? "";
        NotesBox.Text = _os.InternalNotes ?? "";
        LaborBox.Text = Ui.Num(_os.LaborCost);
        PartsBox.Text = Ui.Num(_os.PartsCost);
        DiscountBox.Text = Ui.Num(_os.Discount);
        ApprovedCheck.IsChecked = _os.BudgetApproved;
        BudgetNotesBox.Text = _os.BudgetNotes ?? "";
        PartsGrid.ItemsSource = _os.Parts;
        HistoryGrid.ItemsSource = _os.StatusHistory;
        PhotoCount.Text = $"{_os.Photos.Count} foto(s) cadastrada(s) para este equipamento.";
        StatusCombo.ItemsSource = Lists.OsStatuses.Where(s => s != _os.Status && (s != "Entregue")).ToList();
        StatusCombo.SelectedIndex = StatusCombo.Items.Count > 0 ? 0 : -1;
        StatusNote.Clear();

        var closed = _os.IsClosed;
        foreach (var c in new Control[] { TechCombo, PriorityCombo, DeadlinePicker, WarrantyBox, DefectBox, DiagnosisBox, SolutionBox, NotesBox, LaborBox, PartsBox, DiscountBox, ApprovedCheck, BudgetNotesBox, AddPartButton, RemovePartButton, SaveButton })
            c.IsEnabled = !closed;
        // OS entregue não muda mais; cancelada pode ser reaberta
        ApplyStatusButton.IsEnabled = _os.Status != "Entregue";
        StatusCombo.IsEnabled = StatusNote.IsEnabled = ApplyStatusButton.IsEnabled;
        _filling = false;
        UpdateTotal();
        Ui.Try(() => MainWindow.Current?.UpdateCashBadge());
    }

    decimal Parse(TextBox box, string label)
    {
        if (!Ui.TryParseDecimal(box.Text, out var v)) throw new AppException($"Valor inválido em \"{label}\".");
        return v;
    }

    void UpdateTotal()
    {
        if (_filling) return;
        Ui.TryParseDecimal(LaborBox.Text, out var l); Ui.TryParseDecimal(PartsBox.Text, out var p); Ui.TryParseDecimal(DiscountBox.Text, out var d);
        TotalText.Text = Money.Format(Math.Max(0, l + p - d));
    }

    void Money_Changed(object sender, TextChangedEventArgs e) => UpdateTotal();

    /// <summary>Grava o que está na tela. Devolve false se algo estiver inválido (mensagem já mostrada).</summary>
    bool Persist()
    {
        if (_os.IsClosed) return true;
        return Ui.Try(() =>
        {
            if (!int.TryParse(WarrantyBox.Text.Trim(), out var warranty)) throw new AppException("Garantia deve ser um número de dias.");
            var tech = TechCombo.SelectedItem as Technician;
            App.S.Orders.Update(_id, new ServiceOrderUpdate
            {
                TechnicianId = tech is null || tech.Id == 0 ? null : tech.Id,
                Priority = (string)PriorityCombo.SelectedItem,
                ReportedDefect = DefectBox.Text, TechnicalDiagnosis = Null(DiagnosisBox.Text), SolutionApplied = Null(SolutionBox.Text),
                InternalNotes = Null(NotesBox.Text), PartsCost = Parse(PartsBox, "Peças"), LaborCost = Parse(LaborBox, "Mão de obra"),
                Discount = Parse(DiscountBox, "Desconto"), BudgetApproved = ApprovedCheck.IsChecked == true, BudgetNotes = Null(BudgetNotesBox.Text),
                EstimatedDeadline = DeadlinePicker.SelectedDate, WarrantyDays = warranty,
            }, App.User.Id);
        });
    }

    static string? Null(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!Persist()) return;
        Reload();
        Ui.Info("Alterações salvas.");
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();

    void AddPart_Click(object sender, RoutedEventArgs e)
    {
        var part = Forms.PickPart();
        if (part is null) return;
        var f = new FormDialog($"{part.Name}", 420, "Lançar na OS")
            .Note($"Em estoque: {part.StockQuantity} {part.Unit}")
            .Int("qty", "Quantidade", 1).Decimal("price", "Preço unitário (R$)", part.SalePrice);
        f.Submit = () =>
        {
            if (!Persist()) throw new AppException("Corrija os dados da OS antes de lançar a peça.");
            var result = App.S.Orders.AddPart(_id, part.Id, f.Int32("qty"), f.DecOrNull("price"), App.User.Id);
            if (result.LowStockAlert) Ui.Warn($"Estoque baixo: \"{result.PartName}\" tem agora {result.RemainingStock} unidade(s).");
        };
        if (f.ShowDialog() == true) Reload();
    }

    void RemovePart_Click(object sender, RoutedEventArgs e)
    {
        if (PartsGrid.SelectedItem is not ServiceOrderPart item) { Ui.Info("Selecione a peça na lista."); return; }
        if (!Ui.Confirm($"Remover \"{item.PartName}\" da OS? A peça volta ao estoque.")) return;
        if (Persist() && Ui.Try(() => App.S.Orders.RemovePart(_id, item.Id, App.User.Id))) Reload();
    }

    void ApplyStatus_Click(object sender, RoutedEventArgs e)
    {
        if (StatusCombo.SelectedItem is not string status) return;
        var message = status switch
        {
            "Cancelado" => "Cancelar esta OS? As peças lançadas voltam ao estoque e o equipamento vai para devolução no Caixa.",
            "Finalizado" => "Marcar como finalizada? A OS segue para o Caixa, onde será entregue e recebida.",
            _ => $"Mudar o status para \"{status}\"?",
        };
        if (!Ui.Confirm(message)) return;
        if (!Persist()) return;
        if (!Ui.Try(() => App.S.Orders.ChangeStatus(_id, status, StatusNote.Text, App.User.Id))) return;
        Reload();
        if (status == "Finalizado") Ui.Info("OS finalizada. Ela aparece na tela Caixa para entrega e recebimento.");
    }

    void PrintOs_Click(object sender, RoutedEventArgs e) => Print(false);
    void PrintBudget_Click(object sender, RoutedEventArgs e) => Print(true);

    void Print(bool budget)
    {
        if (!Persist()) return;
        Reload();
        Ui.Try(() => Ui.OpenPdf(PdfReports.ServiceOrder(_os, App.Company, budget, Ui.Logo), _os.OsNumber));
    }

    void PrintEntry_Click(object sender, RoutedEventArgs e) =>
        Ui.Try(() => Ui.OpenPdf(PdfReports.EntryReceipt(_os, App.Company), "Entrada-" + _os.OsNumber));

    void Photos_Click(object sender, RoutedEventArgs e)
    {
        new PhotosWindow(_os.EquipmentId, _os.EquipmentDescription, _id) { Owner = this }.ShowDialog();
        Reload();
    }
}
