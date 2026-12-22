// Teste de fumaça da interface: abre cada tela com dados de exemplo e grava capturas PNG.
// Uso: dotnet run --project tests/NewStar.UiSmoke -- <pasta de saída das capturas>
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NewStar.Core.Models;
using NewStar.Core.Services;
using NewStar.Desktop;
using NewStar.Desktop.Views;

var outDir = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "newstar-smoke");
Directory.CreateDirectory(outDir); Console.WriteLine("saida=" + Path.GetFullPath(outDir));
var failures = new List<string>();

var thread = new Thread(() =>
{
    var root = Path.Combine(Path.GetTempPath(), "newstar-smoke-data-" + Guid.NewGuid().ToString("N"));
    var app = new App();
    app.InitializeComponent();
    Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { })); // deixa o OnStartup agendado rodar antes de trocar o banco
    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
    foreach (Window w0 in Application.Current.Windows.OfType<Window>().ToList()) w0.Close();
    app.DispatcherUnhandledException += (_, e) => { failures.Add("Exceção: " + e.Exception); e.Handled = true; };

    var services = new AppServices(new AppPaths(root));
    typeof(App).GetProperty("S")!.SetValue(null, services);
    var admin = services.Auth.Login(AuthService.DefaultAdminEmail, AuthService.DefaultAdminPassword);
    App.User = admin;
    Seed(services, admin.Id);

    void Pump() => Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
    void Shot(FrameworkElement el, string name)
    {
        Pump();
        el.UpdateLayout();
        var w = (int)Math.Max(1, el.ActualWidth); var h = (int)Math.Max(1, el.ActualHeight);
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(el);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(Path.Combine(outDir, name + ".png")); enc.Save(fs);
    }
    void Step(string name, Action a)
    {
        try { a(); Console.WriteLine("ok   " + name); }
        catch (Exception ex) { failures.Add($"{name}: {ex}"); Console.WriteLine("FAIL " + name); }
    }

    var main = new MainWindow { Width = 1280, Height = 800 };
    main.Show();
    foreach (var route in new[] { "dashboard", "os", "caixa", "clientes", "equipamentos", "estoque", "tecnicos", "financeiro", "usuarios", "config", "sobre" })
        Step("tela " + route, () => { main.Navigate(route); Pump(); Pump(); Shot(main, "tela-" + route); });

    var os = services.Orders.List().First(); Console.WriteLine($"OS id={os.Id} num={os.OsNumber} total={services.Orders.List().Count}");
    // Diálogos modais: um temporizador captura a janela aberta e a fecha
    void Modal(string name, Action open)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var dlg = Application.Current.Windows.OfType<Window>().LastOrDefault(w => w != main && w.IsVisible);
            if (dlg is not null) { Shot(dlg, name); dlg.DialogResult = false; }
        };
        timer.Start();
        Step("dialogo " + name, open);
    }
    Modal("cliente", () => NewStar.Desktop.Infra.Forms.Customer());
    Modal("equipamento", () => NewStar.Desktop.Infra.Forms.Equipment());
    Modal("peca", () => NewStar.Desktop.Infra.Forms.Part(null, admin.Id));
    Modal("usuario", () => NewStar.Desktop.Infra.Forms.User());
    Modal("nova-os", () => ServiceOrdersView.StartNewOrder(null));
    Modal("pagamento", () => NewStar.Desktop.Infra.PaymentDialog.Ask("Entregar OS-2026-0002", "OS-2026-0002 — Restaurante Sabor Paulista\nMicro-ondas Consul CMA30", 90m, true, "Entregar"));
    Modal("abrir-caixa", () => CashierView.OpenCash());

    Step("editor de OS", () =>
    {
        var win = new ServiceOrderWindow(os.Id) { Owner = main, Width = 1020, Height = 720 };
        win.Show(); Pump(); Shot(win, "editor-os");
        var tabs = (System.Windows.Controls.TabControl)((System.Windows.Controls.Grid)win.Content).Children.OfType<System.Windows.Controls.TabControl>().First();
        tabs.SelectedIndex = 1; Pump(); Shot(win, "editor-os-orcamento");
        win.Close();
    });
    Step("fotos", () => { var w = new PhotosWindow(os.EquipmentId, "teste") { Owner = main }; w.Show(); Pump(); Shot(w, "fotos"); w.Close(); });

    Step("login", () => { var w = new LoginWindow(); w.Show(); Pump(); Shot(w, "login"); w.Close(); });
    main.Close();
    Dispatcher.CurrentDispatcher.InvokeShutdown();
    try { Directory.Delete(root, true); } catch { }
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();

Console.WriteLine(failures.Count == 0 ? "TUDO OK" : "FALHAS:\n" + string.Join("\n---\n", failures));
return failures.Count == 0 ? 0 : 1;

static void Seed(AppServices s, long admin)
{
    var tech = s.Auth.Save(new User { Name = "Roberto Técnico", Email = "roberto@x.com", Role = Roles.Tecnico }, "abc123", "Televisores", "(82) 99911-2233");
    var c1 = s.Customers.Save(new Customer { Name = "Carlos Eduardo Mendes", Phone = "82987654321", Document = "123.456.789-01", City = "Pilar", State = "AL", Email = "carlos@x.com" });
    var c2 = s.Customers.Save(new Customer { PersonType = "PJ", Name = "Restaurante Sabor Paulista Ltda", Phone = "82933224455", Document = "12.345.678/0001-99", City = "Maceió", State = "AL" });
    var e1 = s.Equipments.Save(new Equipment { CustomerId = c1.Id, Category = "TV", Subtype = "Smart TV LED", Brand = "Samsung", Model = "UN43T5300", SerialNumber = "SN123", ReportedDefect = "Não liga, luz vermelha piscando" });
    var e2 = s.Equipments.Save(new Equipment { CustomerId = c2.Id, Category = "Micro-ondas", Brand = "Consul", Model = "CMA30", ReportedDefect = "Não esquenta" });
    var p1 = s.Parts.Save(new Part { Sku = "TV-LED-001", Name = "Barra de LED 43\" Universal", Category = "Televisores", CostPrice = 65, SalePrice = 145, StockQuantity = 12, MinStock = 4, Location = "A1" }, admin);
    s.Parts.Save(new Part { Sku = "MO-CAP-003", Name = "Capacitor Alta Tensão 0.95uF", Category = "Micro-ondas", CostPrice = 22, SalePrice = 58, StockQuantity = 2, MinStock = 4 }, admin);
    var techId = s.Technicians.List().First().Id;

    var o1 = s.Orders.Create(new NewServiceOrder { CustomerId = c1.Id, EquipmentId = e1.Id, TechnicianId = techId, Priority = "Alta", ReportedDefect = "Não liga", EstimatedDeadline = DateTime.Today.AddDays(-2) }, admin);
    s.Orders.AddPart(o1.Id, p1.Id, 1, null, admin);
    s.Orders.Update(o1.Id, new ServiceOrderUpdate { ReportedDefect = "Não liga", TechnicalDiagnosis = "Barra de LED queimada", PartsCost = 145, LaborCost = 120, TechnicianId = techId, EstimatedDeadline = DateTime.Today.AddDays(-2), Priority = "Alta" }, admin);
    var o2 = s.Orders.Create(new NewServiceOrder { CustomerId = c2.Id, EquipmentId = e2.Id, ReportedDefect = "Não esquenta", EstimatedDeadline = DateTime.Today.AddDays(5) }, admin);
    s.Orders.Update(o2.Id, new ServiceOrderUpdate { ReportedDefect = "Não esquenta", LaborCost = 90 }, admin);
    s.Orders.ChangeStatus(o2.Id, "Finalizado", null, admin);
    var o3 = s.Orders.Create(new NewServiceOrder { CustomerId = c1.Id, EquipmentId = e1.Id, ReportedDefect = "Imagem com listras" }, admin);
    s.Orders.Update(o3.Id, new ServiceOrderUpdate { ReportedDefect = "Imagem com listras", LaborCost = 200 }, admin);
    s.Orders.ChangeStatus(o3.Id, "Finalizado", null, admin);
    s.CashSessions.Open(50, admin);
    s.Cashier.Deliver(o3.Id, 200, "PIX", null, null, admin);
}
