using NewStar.Core.Models;
using NewStar.Core.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NewStar.Core.Reports;

/// <summary>PDFs do sistema: OS/orçamento em A4 e notas em bobina térmica de 80 mm. Retornam os bytes do arquivo.</summary>
public static class PdfReports
{
    static PdfReports()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.EnableCaching = false;
        // Desde a 2026.9 o QuestPDF não usa fontes do sistema por padrão e a Lato embutida não vai junto no .exe único.
        // Windows sempre tem Segoe UI/Arial, então usamos as fontes do sistema.
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false; // a Lato reserva do QuestPDF pode faltar; usa Segoe UI/Arial
    }

    const string Font = "Segoe UI";
    static readonly string Dark = "#0F172A", Muted = "#475569", Accent = "#0284C7";

    static string Date(DateTime? d) => d?.ToString("dd/MM/yyyy") ?? "—";
    static string DateTime_(DateTime? d) => d?.ToString("dd/MM/yyyy HH:mm") ?? "—";

    // ============================================================ OS / ORÇAMENTO (A4)
    public static byte[] ServiceOrder(ServiceOrder os, CompanyInfo company, bool budget, byte[]? logo = null) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontFamily(Font, "Arial").FontSize(9).FontColor(Dark));

            page.Header().Column(col =>
            {
                col.Item().Row(row =>
                {
                    if (logo is not null) row.ConstantItem(52).Image(logo).FitArea();
                    row.RelativeItem().PaddingLeft(8).Column(c =>
                    {
                        c.Item().Text(company.Name).FontSize(15).Bold();
                        c.Item().Text($"{company.LegalName} - CNPJ: {company.Cnpj}").FontSize(8).FontColor(Muted);
                        c.Item().Text($"Tel: {company.Phone}   E-mail: {company.Email}").FontSize(8).FontColor(Muted);
                        c.Item().Text(company.Address).FontSize(8).FontColor(Muted);
                        c.Item().Text($"Atendimento: {company.Hours}").FontSize(8).FontColor(Muted);
                    });
                    row.ConstantItem(165).Border(1.2f).BorderColor(Accent).Background("#F0F9FF").Padding(6).Column(c =>
                    {
                        c.Item().AlignCenter().Text(budget ? "ORÇAMENTO DE SERVIÇO" : "ORDEM DE SERVIÇO").FontSize(10).Bold().FontColor("#0369A1");
                        c.Item().AlignCenter().Text(os.OsNumber).FontSize(14).Bold();
                        c.Item().AlignCenter().Text($"Emissão: {DateTime_(DateTime.Now)}").FontSize(8).FontColor(Muted);
                    });
                });
                col.Item().PaddingTop(6).AlignRight().Element(e => Code128.Draw(e, os.OsNumber, 220, 30));
                col.Item().PaddingTop(6).Text(t =>
                {
                    t.Span("Status: ").Bold(); t.Span(os.Status);
                    t.Span("   |   Prioridade: ").Bold(); t.Span(os.Priority);
                    t.Span("   |   Abertura: ").Bold(); t.Span(DateTime_(os.CreatedAt));
                    t.Span("   |   Prazo: ").Bold(); t.Span(Date(os.EstimatedDeadline));
                });
            });

            page.Content().PaddingTop(10).Column(col =>
            {
                col.Spacing(8);
                col.Item().Element(c => Section(c, "Dados do Cliente", s =>
                {
                    s.Item().Text(t => { t.Span($"Cliente ({os.CustomerType}): ").Bold(); t.Span(os.CustomerName); });
                    s.Item().Text(t =>
                    {
                        t.Span("CPF/CNPJ: ").Bold(); t.Span(os.CustomerDocument ?? "Não informado");
                        t.Span("   |   Telefone: ").Bold(); t.Span(os.CustomerPhone);
                        if (!string.IsNullOrWhiteSpace(os.CustomerEmail)) { t.Span("   |   E-mail: ").Bold(); t.Span(os.CustomerEmail); }
                    });
                    s.Item().Text(t => { t.Span("Endereço: ").Bold(); t.Span(string.IsNullOrWhiteSpace(os.CustomerAddress) ? "Não informado" : os.CustomerAddress); });
                }));

                col.Item().Element(c => Section(c, "Equipamento", s =>
                {
                    s.Item().Text(t =>
                    {
                        t.Span("Categoria / Tipo: ").Bold(); t.Span($"{os.EquipmentCategory} ({os.EquipmentSubtype ?? "Padrão"})");
                        t.Span("   |   Marca / Modelo: ").Bold(); t.Span($"{os.EquipmentBrand} - {os.EquipmentModel}");
                    });
                    s.Item().Text(t =>
                    {
                        t.Span("Nº de Série: ").Bold(); t.Span(os.EquipmentSerial ?? "Não informado");
                        t.Span("   |   Voltagem: ").Bold(); t.Span(os.EquipmentVoltage ?? "Bivolt");
                        t.Span("   |   Técnico: ").Bold(); t.Span(os.TechnicianName ?? "A definir");
                    });
                    s.Item().Text(t => { t.Span("Acessórios: ").Bold(); t.Span(os.EquipmentAccessories ?? "Nenhum informado"); });
                    s.Item().Text(t => { t.Span("Condições de Entrada: ").Bold(); t.Span(os.EquipmentEntryCondition ?? "Sem avarias aparentes relatadas"); });
                }));

                col.Item().Element(c => Section(c, "Defeito Relatado e Laudo Técnico", s =>
                {
                    s.Item().Text("Defeito Relatado pelo Cliente:").Bold();
                    s.Item().Text(os.ReportedDefect);
                    s.Item().PaddingTop(4).Text("Diagnóstico Técnico:").Bold();
                    s.Item().Text(string.IsNullOrWhiteSpace(os.TechnicalDiagnosis) ? "Aguardando avaliação técnica detalhada." : os.TechnicalDiagnosis);
                    if (!budget && !string.IsNullOrWhiteSpace(os.SolutionApplied))
                    {
                        s.Item().PaddingTop(4).Text("Serviço / Solução Executada:").Bold();
                        s.Item().Text(os.SolutionApplied);
                    }
                }));

                col.Item().Element(c => Section(c, "Peças, Mão de Obra e Valores", s =>
                {
                    if (os.Parts.Count == 0) s.Item().Text("Nenhuma peça aplicada até o momento.").Italic().FontColor(Muted);
                    else s.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cd =>
                        {
                            cd.ConstantColumn(70); cd.RelativeColumn(); cd.ConstantColumn(45); cd.ConstantColumn(70); cd.ConstantColumn(70);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Text("Código").Bold(); h.Cell().Text("Descrição da Peça").Bold();
                            h.Cell().AlignRight().Text("Qtd").Bold(); h.Cell().AlignRight().Text("Vlr. Unit.").Bold(); h.Cell().AlignRight().Text("Subtotal").Bold();
                        });
                        foreach (var p in os.Parts)
                        {
                            table.Cell().BorderTop(0.5f).BorderColor("#CBD5E1").PaddingVertical(2).Text(p.Sku);
                            table.Cell().BorderTop(0.5f).BorderColor("#CBD5E1").PaddingVertical(2).Text(p.PartName);
                            table.Cell().BorderTop(0.5f).BorderColor("#CBD5E1").PaddingVertical(2).AlignRight().Text($"{p.Quantity} {p.Unit}");
                            table.Cell().BorderTop(0.5f).BorderColor("#CBD5E1").PaddingVertical(2).AlignRight().Text(Money.Format(p.UnitPrice));
                            table.Cell().BorderTop(0.5f).BorderColor("#CBD5E1").PaddingVertical(2).AlignRight().Text(Money.Format(p.TotalPrice));
                        }
                    });
                    s.Item().PaddingTop(6).AlignRight().Width(230).Column(t =>
                    {
                        void Line(string label, string value, bool bold = false) => t.Item().Row(r =>
                        {
                            r.RelativeItem().AlignRight().Text(label).Style(bold ? TextStyle.Default.Bold() : TextStyle.Default);
                            r.ConstantItem(90).AlignRight().Text(value).Style(bold ? TextStyle.Default.Bold() : TextStyle.Default);
                        });
                        Line("Peças / Componentes:", Money.Format(os.PartsCost));
                        Line("Mão de Obra Técnica:", Money.Format(os.LaborCost));
                        if (os.Discount > 0) Line("Desconto:", "- " + Money.Format(os.Discount));
                        Line("VALOR TOTAL:", Money.Format(os.TotalCost), true);
                    });
                    if (budget)
                        s.Item().PaddingTop(4).Text($"Status da Aprovação: {(os.BudgetApproved ? "APROVADO" : "AGUARDANDO APROVAÇÃO DO CLIENTE")}{(string.IsNullOrWhiteSpace(os.BudgetNotes) ? "" : " | Obs.: " + os.BudgetNotes)}").FontColor(Muted);
                }));

                col.Item().PaddingTop(4).Column(w =>
                {
                    w.Item().Text("TERMOS DE GARANTIA E CONDIÇÕES DO SERVIÇO").Bold();
                    var validity = os.WarrantyExpiresAt is { } e ? $" (válida até {Date(e)})" : "";
                    void Clause(string number, string title, string text) =>
                        w.Item().PaddingTop(2).Text(t =>
                        {
                            t.DefaultTextStyle(x => x.FontSize(8).FontColor(Muted));
                            t.Span($"{number} {title}: ").Bold();
                            t.Span(text);
                        });
                    Clause("1.", "Da garantia", $"A garantia contratual é de {os.WarrantyDays} ({os.WarrantyDays}) dias, contados da data da entrega do equipamento{validity}, e abrange exclusivamente o serviço executado e as peças substituídas nesta Ordem de Serviço, nos termos do art. 26 do Código de Defesa do Consumidor.");
                    Clause("2.", "Da exclusão da garantia", "A garantia não cobre defeitos decorrentes de mau uso, quedas, impactos, contato com líquidos ou umidade, oscilações ou descargas de energia, instalação inadequada, violação do lacre ou intervenção de terceiros não autorizados, nem defeitos diversos daquele objeto desta OS.");
                    Clause("3.", "Da retirada do equipamento", "Concluído o serviço (ou recusado o orçamento), o CLIENTE será comunicado por telefone, WhatsApp, e-mail ou outro meio de contato informado no cadastro, e disporá do prazo de 90 (noventa) dias, contados da data desse aviso, para retirar o equipamento, mediante apresentação deste documento e pagamento dos valores devidos.");
                    Clause("4.", "Do equipamento não retirado", "Expirado o prazo do item 3 sem a retirada, o equipamento será considerado abandonado, ficando a EMPRESA autorizada a lhe dar a destinação legal cabível, inclusive venda, descarte ou aproveitamento de peças, para ressarcimento do serviço prestado, das despesas de guarda e dos demais custos, sem que caiba ao CLIENTE qualquer indenização, ressalvado o direito ao saldo eventualmente apurado, se houver.");
                    Clause("5.", "Da ciência", "O CLIENTE declara ter lido e concordado com as condições acima ao assinar este documento ou ao retirar o equipamento.");
                });
            });

            page.Footer().PaddingTop(10).Row(r =>
            {
                r.RelativeItem().PaddingHorizontal(10).Column(c => { c.Item().PaddingTop(28).LineHorizontal(0.8f).LineColor("#64748B"); c.Item().AlignCenter().Text("Assinatura do Cliente").FontSize(8).FontColor(Muted); });
                r.RelativeItem().PaddingHorizontal(10).Column(c => { c.Item().PaddingTop(28).LineHorizontal(0.8f).LineColor("#64748B"); c.Item().AlignCenter().Text("Responsável Técnico / Atendimento").FontSize(8).FontColor(Muted); });
            });
        })).GeneratePdf();

    static void Section(IContainer c, string title, Action<ColumnDescriptor> body) => c.Column(col =>
    {
        col.Item().Background(Dark).PaddingVertical(4).PaddingHorizontal(8).Text(title.ToUpperInvariant()).FontColor("#FFFFFF").FontSize(10).Bold();
        col.Item().PaddingTop(4).PaddingHorizontal(2).Column(inner => { inner.Spacing(2); body(inner); });
    });

    // ============================================================ BOBINA TÉRMICA 80 mm
    static byte[] Thermal(Action<ColumnDescriptor> content) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.ContinuousSize(76, Unit.Millimetre);
            page.Margin(8);
            page.DefaultTextStyle(t => t.FontFamily(Font, "Arial").FontSize(8).FontColor("#000000"));
            page.Content().Column(col => { col.Spacing(2); content(col); });
        })).GeneratePdf();

    static void CompanyHeader(ColumnDescriptor c, CompanyInfo co, bool full)
    {
        c.Item().AlignCenter().Text(co.Name).FontSize(12).Bold();
        c.Item().AlignCenter().Text(co.LegalName).FontSize(7);
        c.Item().AlignCenter().Text($"CNPJ: {co.Cnpj}").FontSize(7);
        if (full)
        {
            c.Item().AlignCenter().Text(co.Address).FontSize(7);
            c.Item().AlignCenter().Text($"Tel: {co.Phone}").FontSize(7);
        }
    }

    static void Rule(ColumnDescriptor c) => c.Item().PaddingVertical(2).LineHorizontal(0.6f).LineColor("#000000");
    static void KeyValue(ColumnDescriptor c, string key, string? value) =>
        c.Item().Text(t => { t.Span(key + ": ").Bold(); t.Span(string.IsNullOrWhiteSpace(value) ? "Não informado" : value); });

    /// <summary>Comprovante de entrada do equipamento, entregue ao cliente na abertura da OS.</summary>
    public static byte[] EntryReceipt(ServiceOrder os, CompanyInfo co) => Thermal(c =>
    {
        CompanyHeader(c, co, true);
        c.Item().AlignCenter().Text(co.Hours).FontSize(7);
        Rule(c);
        c.Item().AlignCenter().Text("COMPROVANTE DE ENTRADA").FontSize(10).Bold();
        c.Item().AlignCenter().Text(os.OsNumber).FontSize(14).Bold();
        c.Item().AlignCenter().Text($"Entrada: {DateTime_(os.CreatedAt)}");
        c.Item().PaddingTop(4).Element(e => Code128.Draw(e, os.OsNumber, 196, 40));
        c.Item().AlignCenter().Text(os.OsNumber).FontSize(7);
        Rule(c);
        c.Item().Text("CLIENTE").Bold();
        KeyValue(c, "Nome", os.CustomerName); KeyValue(c, "Telefone", os.CustomerPhone);
        Rule(c);
        c.Item().Text("EQUIPAMENTO").Bold();
        KeyValue(c, "Equipamento", os.EquipmentDescription); KeyValue(c, "Nº de série", os.EquipmentSerial);
        KeyValue(c, "Acessórios", os.EquipmentAccessories); KeyValue(c, "Defeito relatado", os.ReportedDefect);
        KeyValue(c, "Condições", os.EquipmentEntryCondition ?? "Sem avarias aparentes relatadas");
        KeyValue(c, "Previsão", Date(os.EstimatedDeadline));
        Rule(c);
        c.Item().Text("Apresente este comprovante para retirar o equipamento. Orçamento sujeito à aprovação do cliente.").FontSize(7);
        c.Item().PaddingTop(16).LineHorizontal(0.6f);
        c.Item().AlignCenter().Text("Assinatura do cliente").FontSize(7);
    });

    public static byte[] PaymentReceipt(ServiceOrder os, Payment p, CompanyInfo co) => Thermal(c =>
    {
        CompanyHeader(c, co, true);
        Rule(c);
        c.Item().AlignCenter().Text("NOTA DE PAGAMENTO").FontSize(11).Bold();
        c.Item().AlignCenter().Text("Não é documento fiscal").FontSize(7);
        c.Item().AlignCenter().Text($"{os.OsNumber}  -  Nº {p.Id}").FontSize(9).Bold();
        c.Item().AlignCenter().Text(DateTime_(p.CreatedAt));
        Rule(c);
        KeyValue(c, "Cliente", os.CustomerName); KeyValue(c, "Equipamento", os.EquipmentDescription);
        Rule(c);
        c.Item().Text("VALORES DO SERVIÇO").Bold();
        KeyValue(c, "Peças", Money.Format(os.PartsCost)); KeyValue(c, "Mão de obra", Money.Format(os.LaborCost));
        if (os.Discount > 0) KeyValue(c, "Desconto", "- " + Money.Format(os.Discount));
        KeyValue(c, "Total do serviço", Money.Format(os.TotalCost));
        Rule(c);
        c.Item().Text("PAGAMENTO").Bold();
        KeyValue(c, "Forma", p.PaymentMethod);
        if (p.Installments > 1)
        {
            var parts = PaymentRules.Split(p.ChargedTotal, p.Installments);
            KeyValue(c, "Parcelas", $"{p.Installments}x (" + string.Join(" + ", parts.GroupBy(x => x).Select(g => $"{g.Count()}x {Money.Format(g.Key)}")) + ")");
        }
        KeyValue(c, "Valor do serviço pago", Money.Format(p.Amount));
        if (p.Interest > 0.001m) KeyValue(c, "Juro da maquininha", Money.Format(p.Interest));
        c.Item().PaddingVertical(2).AlignCenter().Text($"TOTAL PAGO: {Money.Format(p.ChargedTotal)}").FontSize(12).Bold();
        KeyValue(c, "Saldo restante da OS", Money.Format(Math.Max(0, p.Balance)));
        KeyValue(c, "Recebido por", p.ReceivedByName);
        Rule(c);
        c.Item().AlignCenter().Text("Obrigado pela preferência!").FontSize(7);
    });

    public static byte[] CashClosing(CashSummary s, CompanyInfo co) => Thermal(c =>
    {
        CompanyHeader(c, co, false);
        Rule(c);
        c.Item().AlignCenter().Text("FECHAMENTO DE CAIXA").FontSize(11).Bold();
        c.Item().AlignCenter().Text($"Nº {s.Session.Id}").FontSize(9).Bold();
        KeyValue(c, "Aberto", $"{DateTime_(s.Session.OpenedAt)} por {s.Session.OpenedByName}");
        KeyValue(c, "Fechado", $"{DateTime_(s.Session.ClosedAt)} por {s.Session.ClosedByName}");
        KeyValue(c, "Troco inicial", Money.Format(s.Session.OpeningAmount));
        Rule(c);
        c.Item().Text("RECEBIMENTOS POR FORMA").Bold();
        if (s.ByMethod.Count == 0) c.Item().Text("Nenhum recebimento.");
        foreach (var m in s.ByMethod) KeyValue(c, m.PaymentMethod, Money.Format(m.Total));
        c.Item().PaddingVertical(2).AlignCenter().Text($"TOTAL RECEBIDO: {Money.Format(s.ReceivedTotal)}").FontSize(11).Bold();
        Rule(c);
        c.Item().Text($"LANÇAMENTOS ({s.Payments.Count})").Bold();
        foreach (var p in s.Payments)
        {
            c.Item().Text($"{DateTime_(p.CreatedAt)}  {p.OsNumber}").Bold();
            c.Item().Text(p.CustomerName);
            c.Item().PaddingBottom(3).Text($"{p.PaymentMethod}{(p.Installments > 1 ? $" {p.Installments}x" : "")}: {Money.Format(p.ChargedTotal)}");
        }
        if (s.Movements.Count > 0)
        {
            Rule(c);
            c.Item().Text("SANGRIAS E SUPRIMENTOS").Bold();
            foreach (var m in s.Movements)
            {
                c.Item().Text($"{DateTime_(m.CreatedAt)}  {m.TypeLabel}: {Money.Format(m.Amount)}");
                c.Item().PaddingBottom(3).Text(m.Reason).FontSize(7);
            }
        }
        Rule(c);
        c.Item().Text("CONFERÊNCIA DO DINHEIRO").Bold();
        KeyValue(c, "Esperado na gaveta", Money.Format(s.ExpectedCash));
        KeyValue(c, "Contado", Money.Format(s.Session.CountedCash ?? 0));
        var diff = (s.Session.CountedCash ?? 0) - s.ExpectedCash;
        c.Item().AlignCenter().Text(Math.Abs(diff) < 0.005m ? "CAIXA CONFERIDO" : diff > 0 ? $"SOBRA: {Money.Format(diff)}" : $"FALTA: {Money.Format(-diff)}").FontSize(11).Bold();
        if (!string.IsNullOrWhiteSpace(s.Session.Notes)) KeyValue(c, "Obs.", s.Session.Notes);
    });

    /// <summary>Abre o PDF no leitor padrão do Windows.</summary>
    public static void Open(byte[] pdf, string namePrefix)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{namePrefix}-{DateTime.Now:HHmmssfff}.pdf");
        File.WriteAllBytes(path, pdf);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
    }
}
