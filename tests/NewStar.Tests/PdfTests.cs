using System.Text;
using NewStar.Core.Models;
using NewStar.Core.Reports;
using NewStar.Core.Services;

namespace NewStar.Tests;

public class PdfTests
{
    static void AssertPdf(byte[] bytes)
    {
        Assert.True(bytes.Length > 800);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Gera_todos_os_pdfs()
    {
        var dir = Path.Combine(Path.GetTempPath(), "newstar-pdf-" + Guid.NewGuid().ToString("N"));
        var s = new AppServices(new AppPaths(dir));
        var admin = s.Auth.Login(AuthService.DefaultAdminEmail, AuthService.DefaultAdminPassword).Id;
        var c = s.Customers.Save(new Customer { Name = "Maria Souza", Phone = "11987654321", Street = "Rua A", City = "Pilar", State = "al" });
        var e = s.Equipments.Save(new Equipment { CustomerId = c.Id, Category = "Micro-ondas", Brand = "Consul", Model = "CMA20", ReportedDefect = "Não esquenta" });
        var part = s.Parts.Save(new Part { Sku = "MO-1", Name = "Diodo AT", SalePrice = 25m, StockQuantity = 3 }, admin);
        var os = s.Orders.Create(new NewServiceOrder { CustomerId = c.Id, EquipmentId = e.Id, ReportedDefect = "Não esquenta" }, admin);
        s.Orders.AddPart(os.Id, part.Id, 1, null, admin);
        s.Orders.Update(os.Id, new ServiceOrderUpdate { ReportedDefect = "Não esquenta", PartsCost = 25m, LaborCost = 75m, Discount = 5m, TechnicalDiagnosis = "Diodo queimado" }, admin);
        s.Orders.ChangeStatus(os.Id, "Finalizado", null, admin);
        s.CashSessions.Open(20m, admin);
        var delivered = s.Cashier.Deliver(os.Id, 95m, "Cartão de Crédito", 3, 100m, admin);

        var company = s.Settings.GetCompany();
        var full = s.Orders.Get(os.Id);
        AssertPdf(PdfReports.ServiceOrder(full, company, budget: false));
        AssertPdf(PdfReports.ServiceOrder(full, company, budget: true));
        AssertPdf(PdfReports.EntryReceipt(full, company));
        AssertPdf(PdfReports.PaymentReceipt(full, s.Payments.Find(delivered.PaymentId!.Value)!, company));
        s.CashSessions.Close(20m, null, admin);
        var closed = s.CashSessions.History()[0];
        AssertPdf(PdfReports.CashClosing(s.CashSessions.FindClosed(closed.Session.Id), company));
        try { Directory.Delete(dir, true); } catch { }
    }
}
