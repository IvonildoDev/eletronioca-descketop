using NewStar.Core.Data;
using NewStar.Core.Models;
using NewStar.Core.Services;

namespace NewStar.Tests;

public class CoreFlowTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "newstar-tests-" + Guid.NewGuid().ToString("N"));
    readonly AppServices S;
    readonly long _admin;

    public CoreFlowTests()
    {
        S = new AppServices(new AppPaths(_dir));
        _admin = S.Auth.Login(AuthService.DefaultAdminEmail, AuthService.DefaultAdminPassword).Id;
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void Importar_lista_padrao_cria_20_pecas_e_nao_duplica()
    {
        Assert.Equal(20, S.Parts.ImportCatalog(_admin));
        Assert.Equal(0, S.Parts.ImportCatalog(_admin));
        Assert.Equal(20, S.Parts.List().Count);
        Assert.Equal(10, S.Parts.List(null, "TV").Count);
        Assert.Equal(10, S.Parts.List(null, "Micro-ondas").Count);
    }

    [Fact]
    public void Backup_completo_leva_fotos_e_restauracao_devolve_banco_e_fotos()
    {
        NewCustomer("Cliente do backup", "111.444.777-35");
        var foto = Path.Combine(S.Paths.PhotosDir, "os1", "entrada.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(foto)!);
        File.WriteAllText(foto, "foto-original");
        var zip = S.BackupFull(Path.Combine(_dir, "ext", "b.zip"));

        S.Customers.Save(new Customer { Name = "Depois do backup", Phone = "11987654321" });
        File.Delete(foto);

        var safety = S.Restore(zip);
        Assert.True(File.Exists(safety));
        Assert.Equal("foto-original", File.ReadAllText(foto));
        var reopened = new AppServices(new AppPaths(_dir));
        Assert.DoesNotContain(reopened.Customers.List(), c => c.Name == "Depois do backup");
        Assert.Contains(reopened.Customers.List(), c => c.Name == "Cliente do backup");
    }

    [Fact]
    public void Pasta_externa_grava_uma_copia_por_dia()
    {
        var ext = Path.Combine(_dir, "externo");
        Assert.Null(S.ExternalBackupIfDue());
        S.Settings.SetBackupFolder(ext);
        Assert.NotNull(S.ExternalBackupIfDue());
        Assert.Null(S.ExternalBackupIfDue());
        Assert.Single(Directory.GetFiles(ext, "*.zip"));
    }

    [Fact]
    public void Foto_de_perfil_grava_le_e_remove()
    {
        var png = new byte[] { 137, 80, 78, 71, 1, 2, 3 };
        S.Auth.SetAvatar(_admin, png);
        Assert.Equal(png, S.Auth.Login(AuthService.DefaultAdminEmail, AuthService.DefaultAdminPassword).Avatar);
        S.Auth.SetAvatar(_admin, null);
        Assert.Null(S.Auth.Get(_admin).Avatar);
    }

    Customer NewCustomer(string name = "Carlos Mendes", string? doc = "123.456.789-01") =>
        S.Customers.Save(new Customer { Name = name, Phone = "11987654321", Document = doc });

    Equipment NewEquipment(long customerId) =>
        S.Equipments.Save(new Equipment { CustomerId = customerId, Category = "TV", Brand = "Samsung", Model = "UN43", ReportedDefect = "Não liga" });

    Part NewPart(string sku = "TV-001", int stock = 10, decimal sale = 100m) =>
        S.Parts.Save(new Part { Sku = sku, Name = "Barra de LED", CostPrice = 50m, SalePrice = sale, StockQuantity = stock, MinStock = 2 }, _admin);

    ServiceOrder NewOrder()
    {
        var c = NewCustomer("Cliente " + Guid.NewGuid().ToString("N")[..6], null);
        var e = NewEquipment(c.Id);
        return S.Orders.Create(new NewServiceOrder { CustomerId = c.Id, EquipmentId = e.Id, ReportedDefect = "Não liga" }, _admin);
    }

    // ---------- Acesso ----------
    [Fact]
    public void Login_padrao_exige_troca_de_senha_e_rejeita_senha_errada()
    {
        var user = S.Auth.Login(AuthService.DefaultAdminEmail, AuthService.DefaultAdminPassword);
        Assert.True(user.MustChangePassword);
        Assert.Throws<AppException>(() => S.Auth.Login(AuthService.DefaultAdminEmail, "errada"));
        Assert.Throws<AppException>(() => S.Auth.ChangePassword(user.Id, "123456"));
        S.Auth.ChangePassword(user.Id, "SenhaNova1");
        Assert.False(S.Auth.Login(AuthService.DefaultAdminEmail, "SenhaNova1").MustChangePassword);
    }

    [Fact]
    public void Usuario_tecnico_cria_cadastro_de_tecnico_e_ultimo_admin_nao_pode_sair()
    {
        var tech = S.Auth.Save(new User { Name = "Roberto", Email = "roberto@x.com", Role = Roles.Tecnico }, "abc123", "Televisores", "(11) 99911-2233");
        Assert.NotNull(S.Auth.Get(tech.Id).TechnicianId);
        Assert.Single(S.Technicians.List(), t => t.Name == "Roberto" && t.Specialty == "Televisores");

        var admin = S.Auth.Get(_admin);
        admin.Active = false;
        Assert.Throws<AppException>(() => S.Auth.Save(admin, null));
    }

    // ---------- Cadastros ----------
    [Fact]
    public void Cliente_valida_telefone_documento_e_duplicidade()
    {
        Assert.Throws<AppException>(() => S.Customers.Save(new Customer { Name = "X", Phone = "123" }));
        Assert.Throws<AppException>(() => S.Customers.Save(new Customer { Name = "X", Phone = "11987654321", Document = "123" }));
        var c = NewCustomer();
        Assert.Equal("(11) 98765-4321", c.Phone);
        Assert.Throws<AppException>(() => NewCustomer("Outro"));          // mesmo CPF
        NewCustomer("Sem doc 1", null); NewCustomer("Sem doc 2", null);   // vazio pode repetir
        Assert.Equal(3, S.Customers.List().Count);
        Assert.Single(S.Customers.List("carlos"));
    }

    [Fact]
    public void Cliente_com_equipamento_nao_pode_ser_excluido()
    {
        var c = NewCustomer();
        NewEquipment(c.Id);
        Assert.Throws<AppException>(() => S.Customers.Delete(c.Id));
    }

    [Fact]
    public void Foto_so_aceita_imagem_de_verdade()
    {
        var c = NewCustomer();
        var e = NewEquipment(c.Id);
        var fake = Path.Combine(_dir, "falsa.jpg");
        File.WriteAllText(fake, "isto nao e uma imagem de verdade");
        Assert.Throws<AppException>(() => S.Equipments.AddPhotos(e.Id, new[] { fake }, "entrada", null, null, _admin));

        var real = Path.Combine(_dir, "real.png");
        File.WriteAllBytes(real, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 });
        var photos = S.Equipments.AddPhotos(e.Id, new[] { real }, "entrada", null, "frente", _admin);
        Assert.True(File.Exists(S.Equipments.PhotoFullPath(photos[0])));
        S.Equipments.DeletePhoto(photos[0].Id);
        Assert.False(File.Exists(S.Equipments.PhotoFullPath(photos[0])));
    }

    // ---------- Estoque / OS ----------
    [Fact]
    public void Peca_na_OS_baixa_estoque_recalcula_total_e_estorna_ao_remover()
    {
        var os = NewOrder();
        var part = NewPart(stock: 5, sale: 100m);

        S.Orders.Update(os.Id, new ServiceOrderUpdate { ReportedDefect = "Não liga", LaborCost = 80m, PartsCost = 0m }, _admin);
        var result = S.Orders.AddPart(os.Id, part.Id, 2, null, _admin);
        Assert.Equal(3, result.RemainingStock);
        Assert.Equal(200m, result.Order.PartsCost);
        Assert.Equal(280m, result.Order.TotalCost);
        Assert.Equal(3, S.Parts.Get(part.Id).StockQuantity);

        Assert.Throws<AppException>(() => S.Orders.AddPart(os.Id, part.Id, 99, null, _admin)); // sem estoque

        var after = S.Orders.RemovePart(os.Id, result.Order.Parts[0].Id, _admin);
        Assert.Equal(80m, after.TotalCost);
        Assert.Equal(5, S.Parts.Get(part.Id).StockQuantity);
        Assert.Contains(S.Parts.Movements(part.Id), m => m.MovementType == "estorno");
    }

    [Fact]
    public void Valor_avulso_de_pecas_soma_ao_estoque_e_nao_pode_ficar_abaixo_dele()
    {
        var os = NewOrder();
        var part = NewPart(sale: 100m);
        S.Orders.AddPart(os.Id, part.Id, 1, null, _admin);
        var upd = S.Orders.Update(os.Id, new ServiceOrderUpdate { ReportedDefect = "x", PartsCost = 130m, LaborCost = 50m, Discount = 20m }, _admin);
        Assert.Equal(130m, upd.PartsCost);
        Assert.Equal(30m, upd.PartsExtraCost);
        Assert.Equal(160m, upd.TotalCost);
        Assert.Throws<AppException>(() => S.Orders.Update(os.Id, new ServiceOrderUpdate { ReportedDefect = "x", PartsCost = 50m }, _admin));
    }

    [Fact]
    public void Cancelar_OS_devolve_pecas_ao_estoque()
    {
        var os = NewOrder();
        var part = NewPart(stock: 4);
        S.Orders.AddPart(os.Id, part.Id, 3, null, _admin);
        var cancelled = S.Orders.ChangeStatus(os.Id, "Cancelado", "Cliente desistiu", _admin);
        Assert.Empty(cancelled.Parts);
        Assert.Equal(4, S.Parts.Get(part.Id).StockQuantity);
        Assert.Equal(0m, cancelled.TotalCost);
    }

    [Fact]
    public void Entrega_so_de_OS_finalizada_e_garantia_e_calculada_ao_finalizar()
    {
        var os = NewOrder();
        Assert.Throws<AppException>(() => S.Orders.ChangeStatus(os.Id, "Entregue", null, _admin));
        var done = S.Orders.ChangeStatus(os.Id, "Finalizado", null, _admin);
        Assert.NotNull(done.FinishedAt);
        Assert.Equal(DateTime.Today.AddDays(90), done.WarrantyExpiresAt);
        Assert.Throws<AppException>(() => S.Orders.ChangeStatus(os.Id, "Finalizado", null, _admin));
    }

    [Fact]
    public void Numero_da_OS_segue_o_padrao()
    {
        var os = NewOrder();
        Assert.Matches(@"^OS-\d{4}-\d{4}$", os.OsNumber);
        Assert.Single(os.StatusHistory);
    }

    [Fact]
    public void Movimentacao_de_estoque_entrada_saida_e_ajuste()
    {
        var part = NewPart(stock: 5);
        Assert.Equal(8, S.Parts.RegisterMovement(part.Id, "entrada", 3, "compra", _admin).Part.StockQuantity);
        Assert.Equal(6, S.Parts.RegisterMovement(part.Id, "saida", 2, "venda", _admin).Part.StockQuantity);
        Assert.Throws<AppException>(() => S.Parts.RegisterMovement(part.Id, "saida", 50, "x", _admin));
        var adj = S.Parts.RegisterMovement(part.Id, "ajuste", 1, "contagem", _admin);
        Assert.Equal(1, adj.Part.StockQuantity);
        Assert.True(adj.LowStock);
        Assert.Throws<AppException>(() => NewPart("TV-001")); // SKU repetido
    }

    // ---------- Caixa ----------
    ServiceOrder FinishedOrderWithTotal(decimal labor)
    {
        var os = NewOrder();
        S.Orders.Update(os.Id, new ServiceOrderUpdate { ReportedDefect = "x", LaborCost = labor }, _admin);
        return S.Orders.ChangeStatus(os.Id, "Finalizado", null, _admin);
    }

    [Fact]
    public void Recebimento_exige_caixa_aberto_e_nada_e_gravado_se_falhar()
    {
        var os = FinishedOrderWithTotal(200m);
        var ex = Assert.Throws<AppException>(() => S.Cashier.Deliver(os.Id, 200m, "Dinheiro", null, null, _admin));
        Assert.Contains("caixa está fechado", ex.Message);
        Assert.Equal("Finalizado", S.Orders.Get(os.Id).Status); // continua no caixa
        Assert.Single(S.Cashier.ListPending());
    }

    [Fact]
    public void Entrega_com_pagamento_parcial_gera_conta_e_saldo_e_fechamento_confere()
    {
        var os = FinishedOrderWithTotal(200m);
        S.CashSessions.Open(50m, _admin);

        var pending = Assert.Single(S.Cashier.ListPending());
        Assert.Equal(200m, pending.AmountDue);
        Assert.Throws<AppException>(() => S.Cashier.Deliver(os.Id, 250m, "Dinheiro", null, null, _admin)); // acima do saldo

        var result = S.Cashier.Deliver(os.Id, 120m, "Dinheiro", null, null, _admin);
        Assert.False(result.Returned);
        var after = S.Orders.Get(os.Id);
        Assert.Equal("Entregue", after.Status);
        var account = Assert.Single(after.Receivables);
        Assert.Equal("Parcial", account.Status);
        Assert.Equal(120m, account.PaidAmount);
        Assert.Empty(S.Cashier.ListPending());

        var payment = S.Payments.Find(result.PaymentId!.Value)!;
        Assert.Equal(80m, payment.Balance);

        // Restante pelo Financeiro, no cartão parcelado com juros
        var second = S.Financial.RegisterPayment(account.Id, 80m, "Cartão de Crédito", 3, 90m, _admin);
        var p2 = S.Payments.Find(second)!;
        Assert.Equal(90m, p2.ChargedTotal);
        Assert.Equal(0m, p2.Balance);
        Assert.Equal("Pago", S.Orders.Get(os.Id).Receivables[0].Status);

        // Sangria acima do dinheiro disponível é recusada; a válida entra na conta
        S.CashSessions.AddMovement("suprimento", 30m, "troco extra", _admin);
        Assert.Throws<AppException>(() => S.CashSessions.AddMovement("sangria", 500m, "banco", _admin));
        S.CashSessions.AddMovement("sangria", 20m, "pagar entregador", _admin);

        var current = S.CashSessions.GetCurrent()!;
        Assert.Equal(210m, current.ReceivedTotal);                // 120 dinheiro + 90 cartão com juros
        Assert.Equal(180m, current.ExpectedCash);                 // 50 + 120 + 30 - 20

        var closed = S.CashSessions.Close(175m, "faltou troco", _admin);
        Assert.Equal(-5m, closed.Difference);
        Assert.Null(S.CashSessions.GetCurrent());
        Assert.Single(S.CashSessions.FindClosed(closed.Id).Payments, p => p.OsNumber == os.OsNumber && p.Amount == 120m);
    }

    [Fact]
    public void Entrega_sem_pagamento_deixa_conta_pendente_e_devolucao_sai_do_caixa()
    {
        var os = FinishedOrderWithTotal(100m);
        S.Cashier.Deliver(os.Id, 0m, null, null, null, _admin);
        Assert.Equal("Pendente", S.Orders.Get(os.Id).Receivables[0].Status);

        var cancelled = NewOrder();
        S.Orders.ChangeStatus(cancelled.Id, "Cancelado", "sem conserto", _admin);
        var item = Assert.Single(S.Cashier.ListPending());
        Assert.True(item.IsReturn);
        Assert.Equal(0m, item.AmountDue);
        S.Cashier.RegisterContact(item.Id, true, "avisado por telefone", _admin);
        Assert.Equal("Avisado", S.Cashier.ListPending()[0].ContactLabel);
        Assert.True(S.Cashier.Deliver(item.Id, 0m, null, null, null, _admin).Returned);
        Assert.Empty(S.Cashier.ListPending());
    }

    [Fact]
    public void Apenas_um_caixa_aberto_por_vez()
    {
        S.CashSessions.Open(10m, _admin);
        Assert.Throws<AppException>(() => S.CashSessions.Open(10m, _admin));
    }

    [Fact]
    public void Juros_e_parcelas_da_maquininha()
    {
        var t = PaymentRules.Terms(100m, "Cartão de Crédito", 3, 110m);
        Assert.Equal(3, t.Installments);
        Assert.Equal(110m, t.ChargedTotal);
        Assert.Throws<AppException>(() => PaymentRules.Terms(100m, "Cartão de Débito", 1, 90m));
        Assert.Equal(1, PaymentRules.Terms(100m, "PIX", 5, 120m).Installments);   // PIX nunca parcela
        Assert.Equal(100m, PaymentRules.Terms(100m, "PIX", 1, 120m).ChargedTotal); // nem cobra juro
        Assert.Equal(new[] { 33.34m, 33.33m, 33.33m }, PaymentRules.Split(100m, 3));
    }

    // ---------- Painéis ----------
    [Fact]
    public void Dashboard_relatorio_e_garantias_rodam_sobre_dados_reais()
    {
        var os = FinishedOrderWithTotal(300m);
        S.CashSessions.Open(0m, _admin);
        S.Cashier.Deliver(os.Id, 300m, "PIX", null, null, _admin);
        S.Parts.Save(new Part { Sku = "LOW", Name = "Baixa", StockQuantity = 1, MinStock = 3 }, _admin);

        var d = S.Dashboard.Get();
        Assert.Equal(1, d.TotalOs);
        Assert.Equal(1, d.CompletedOs);
        Assert.Equal(300m, d.MonthReceived);
        Assert.Single(d.LowStock);
        Assert.Equal("Entregue", Assert.Single(d.ByStatus).Status);

        var report = S.Financial.Revenue();
        Assert.Equal(300m, report.TotalReceived);
        Assert.Equal(0m, report.TotalPending);
        Assert.Single(report.ByMethod, m => m.PaymentMethod == "PIX");
        Assert.Single(report.Monthly);

        var w = S.Financial.Warranties(activeOnly: true);
        Assert.True(Assert.Single(w.Warranties).WarrantyActive);
        var claim = S.Financial.CreateClaim(os.Id, null, "voltou a falhar", _admin);
        S.Financial.UpdateClaim(claim.Id, "Procedente", "troca da peça", null);
        Assert.Equal("Procedente", Assert.Single(S.Financial.Warranties().Claims).Status);
    }

    [Fact]
    public void Backup_gera_copia_valida_do_banco()
    {
        NewCustomer();
        var file = S.Backup();
        Assert.True(new FileInfo(file).Length > 0);
        var copy = new AppServices(new AppPaths(Path.Combine(_dir, "copia")), new Database(file));
        Assert.Single(copy.Customers.List());
    }
}
