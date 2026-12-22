using System.Net.Http;
using System.Text.Json;
using NewStar.Core.Models;
using NewStar.Core.Services;

namespace NewStar.Desktop.Infra;

/// <summary>Formulários e buscas de cadastro compartilhados entre as telas.</summary>
public static class Forms
{
    static readonly Dictionary<string, string[]> Subtypes = new()
    {
        ["TV"] = new[] { "Smart TV LED", "LED", "OLED", "QLED", "LCD", "Plasma", "Outro" },
        ["Micro-ondas"] = new[] { "Convencional", "Grill", "Inverter", "Embutir", "Outro" },
        ["Linha Branca"] = new[] { "Lavadora de Roupas", "Geladeira / Freezer", "Lava e Seca", "Secadora", "Lava-louças", "Outro" },
        ["Linha Marrom"] = new[] { "Home Theater", "Soundbar", "Aparelho de Som", "Monitor", "Receptor / DVD", "Outro" },
    };

    // ---------- Buscas ----------
    public static Customer? PickCustomer() => PickerDialog.Pick("Escolher cliente", s => App.S.Customers.List(s, 200),
        new[] { new PickColumn("Nome", "Name"), new PickColumn("Telefone", "Phone", 130), new PickColumn("Documento", "Document", 140), new PickColumn("Cidade", "CityState", 140) });

    public static Equipment? PickEquipment(long? customerId = null) => PickerDialog.Pick("Escolher equipamento", s => App.S.Equipments.List(s, customerId, null, 200),
        new[] { new PickColumn("Equipamento", "Description"), new PickColumn("Nº de série", "SerialNumber", 130), new PickColumn("Cliente", "CustomerName", 200) });

    public static Part? PickPart(bool activeOnly = true) => PickerDialog.Pick("Escolher peça", s => App.S.Parts.List(s, null, false, activeOnly),
        new[]
        {
            new PickColumn("SKU", "Sku", 110), new PickColumn("Peça", "Name"), new PickColumn("Estoque", "StockQuantity", 70),
            new PickColumn("Preço", "SalePrice", 90, "C2"), new PickColumn("Local", "Location", 100),
        });

    // ---------- Cliente ----------
    public static Customer? Customer(Customer? existing = null)
    {
        var c = existing ?? new Customer();
        Customer? saved = null;
        var f = new FormDialog(existing is null ? "Novo cliente" : "Editar cliente", 680)
            .Combo("type", "Tipo", new[] { "PF", "PJ" }, c.PersonType)
            .Text("doc", "CPF / CNPJ (opcional)", c.Document)
            .Text("name", "Nome / Razão Social", c.Name, 2, required: true)
            .Text("trade", "Nome fantasia", c.TradeName, 2)
            .Phone("phone", "Telefone (DDD + 9 dígitos)", c.Phone, required: true)
            .Phone("phone2", "Telefone secundário (DDD + 9 dígitos)", c.SecondaryPhone)
            .Text("email", "E-mail", c.Email, 2)
            .Text("zip", "CEP", c.ZipCode)
            .Text("street", "Rua", c.Street)
            .Text("number", "Número", c.Number)
            .Text("compl", "Complemento", c.Complement)
            .Text("neigh", "Bairro", c.Neighborhood)
            .Text("city", "Cidade", c.City)
            .Combo("state", "UF", Lists.States, c.State, allowEmpty: true)
            .Text("notes", "Observações", c.Notes, 2, multiline: true);
        f.AddButton("Buscar CEP", () => LookupCep(f));
        f.Submit = () =>
        {
            c.PersonType = f.Str("type")!; c.Document = f.Str("doc"); c.Name = f.Str("name")!; c.TradeName = f.Str("trade");
            c.Phone = f.Str("phone")!; c.SecondaryPhone = f.Str("phone2"); c.Email = f.Str("email"); c.ZipCode = f.Str("zip");
            c.Street = f.Str("street"); c.Number = f.Str("number"); c.Complement = f.Str("compl"); c.Neighborhood = f.Str("neigh");
            c.City = f.Str("city"); c.State = f.Str("state"); c.Notes = f.Str("notes");
            saved = App.S.Customers.Save(c);
        };
        return f.ShowDialog() == true ? saved : null;
    }

    /// <summary>Preenche rua, bairro, cidade e UF pelo ViaCEP. Se a internet falhar, o cadastro segue manual.</summary>
    static void LookupCep(FormDialog f)
    {
        var cep = Validate.Digits(f.Str("zip"));
        if (cep.Length != 8) { Ui.Warn("Digite um CEP com 8 dígitos."); return; }
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var json = http.GetStringAsync($"https://viacep.com.br/ws/{cep}/json/").GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("erro", out _)) { Ui.Warn("CEP não encontrado. Preencha o endereço manualmente."); return; }
            string Get(string key) => root.TryGetProperty(key, out var v) ? v.GetString() ?? "" : "";
            if (Get("logradouro") != "") f.SetText("street", Get("logradouro"));
            if (Get("bairro") != "") f.SetText("neigh", Get("bairro"));
            f.SetText("city", Get("localidade"));
            f.SetText("state", Get("uf"));
        }
        catch { Ui.Warn("Não foi possível consultar o CEP agora (sem internet?). Preencha o endereço manualmente."); }
    }

    // ---------- Equipamento ----------
    public static Equipment? Equipment(Equipment? existing = null, Customer? customer = null)
    {
        var e = existing ?? new Equipment();
        Customer? selected = customer ?? (existing is null ? null : App.S.Customers.Get(existing.CustomerId));
        Equipment? saved = null;
        FormDialog f = null!;
        f = new FormDialog(existing is null ? "Novo equipamento" : "Editar equipamento", 680)
            .Lookup("customer", "Cliente", selected, () => PickCustomer(), 2, required: true)
            .Combo("cat", "Categoria", Lists.Categories, e.Category)
            .Combo("sub", "Tipo", Subtypes[e.Category], e.Subtype, editable: true)
            .Text("brand", "Marca", e.Brand, required: true)
            .Text("model", "Modelo", e.Model, required: true)
            .Text("serial", "Nº de série", e.SerialNumber)
            .Text("barcode", "Código de barras", e.Barcode)
            .Combo("volt", "Voltagem", Lists.Voltages, e.Voltage)
            .Text("defect", "Defeito relatado", e.ReportedDefect, 2, required: true, multiline: true)
            .Text("acc", "Acessórios que acompanham", e.Accessories, 2)
            .Text("cond", "Condições de entrada", e.EntryCondition, 2)
            .Text("notes", "Observações", e.Notes, 2)
            .OnComboChanged("cat", c => { if (c is not null && Subtypes.TryGetValue(c, out var list)) f.SetItems("sub", list); });
        f.Submit = () =>
        {
            var cust = f.Obj<Customer>("customer") ?? throw new AppException("Selecione o cliente.");
            e.CustomerId = cust.Id; e.Category = f.Str("cat")!; e.Subtype = f.Str("sub") ?? "Outro"; e.Brand = f.Str("brand")!; e.Model = f.Str("model")!;
            e.SerialNumber = f.Str("serial"); e.Barcode = f.Str("barcode"); e.Voltage = f.Str("volt"); e.ReportedDefect = f.Str("defect")!;
            e.Accessories = f.Str("acc"); e.EntryCondition = f.Str("cond"); e.Notes = f.Str("notes");
            saved = App.S.Equipments.Save(e);
        };
        return f.ShowDialog() == true ? saved : null;
    }

    // ---------- Peça ----------
    public static Part? Part(Part? existing = null, long userId = 0)
    {
        var p = existing ?? new Part();
        Part? saved = null;
        var f = new FormDialog(existing is null ? "Nova peça" : "Editar peça", 680)
            .Text("sku", "SKU / código interno", p.Sku, required: true)
            .Text("barcode", "Código de barras", p.Barcode)
            .Text("name", "Nome da peça", p.Name, 2, required: true)
            .Text("desc", "Descrição", p.Description, 2)
            .Combo("cat", "Categoria", App.S.Parts.Categories().Concat(new[] { "Geral", "Televisores", "Micro-ondas", "Linha Branca", "Componentes" }).Distinct(), p.Category, editable: true)
            .Text("compat", "Equipamentos compatíveis", p.CompatibleEquipments)
            .Decimal("cost", "Preço de custo (R$)", p.CostPrice)
            .Decimal("sale", "Preço de venda (R$)", p.SalePrice)
            .Int("min", "Estoque mínimo", p.MinStock)
            .Text("unit", "Unidade", p.Unit)
            .Text("loc", "Localização", p.Location)
            .Check("active", "Peça ativa", p.Active);
        if (existing is null) f.Int("stock", "Estoque inicial", 0);
        else f.Note("A quantidade em estoque muda por movimentação (entrada, saída ou ajuste).");
        f.Submit = () =>
        {
            p.Sku = f.Str("sku")!; p.Barcode = f.Str("barcode"); p.Name = f.Str("name")!; p.Description = f.Str("desc");
            p.Category = f.Str("cat") ?? "Geral"; p.CompatibleEquipments = f.Str("compat");
            p.CostPrice = f.Dec("cost"); p.SalePrice = f.Dec("sale"); p.MinStock = f.Int32("min"); p.Unit = f.Str("unit") ?? "UN";
            p.Location = f.Str("loc"); p.Active = f.Bool("active");
            if (existing is null) p.StockQuantity = f.Int32("stock");
            saved = App.S.Parts.Save(p, userId);
        };
        return f.ShowDialog() == true ? saved : null;
    }

    public static bool StockMovement(Part part)
    {
        var f = new FormDialog($"Movimentar estoque — {part.Name}", 480, "Registrar")
            .Note($"Estoque atual: {part.StockQuantity} {part.Unit}. No ajuste, informe a quantidade contada (ela vira o novo estoque).")
            .Combo("type", "Tipo", new[] { "entrada", "saida", "ajuste" }, "entrada")
            .Int("qty", "Quantidade", 1)
            .Decimal("cost", "Custo unitário (opcional)", null, 2)
            .Text("reason", "Motivo", null, 2, required: true);
        f.Submit = () =>
        {
            var (updated, low) = App.S.Parts.RegisterMovement(part.Id, f.Str("type")!, f.Int32("qty"), f.Str("reason")!, App.User.Id, f.DecOrNull("cost"));
            if (low) Ui.Warn($"Atenção: \"{updated.Name}\" está com estoque baixo ({updated.StockQuantity} {updated.Unit}, mínimo {updated.MinStock}).");
        };
        return f.ShowDialog() == true;
    }

    // ---------- Técnico ----------
    public static Technician? Technician(Technician existing)
    {
        Technician? saved = null;
        var f = new FormDialog("Editar técnico", 520)
            .Text("name", "Nome", existing.Name, 2, required: true)
            .Phone("phone", "Telefone (DDD + 9 dígitos)", existing.Phone)
            .Text("email", "E-mail", existing.Email)
            .Combo("spec", "Especialidade", Lists.Specialties, existing.Specialty)
            .Decimal("comm", "Comissão (%)", existing.CommissionRate)
            .Check("active", "Técnico ativo", existing.Active);
        f.Submit = () =>
        {
            existing.Name = f.Str("name")!; existing.Phone = f.Str("phone"); existing.Email = f.Str("email");
            existing.Specialty = f.Str("spec")!; existing.CommissionRate = f.Dec("comm"); existing.Active = f.Bool("active");
            saved = App.S.Technicians.Save(existing);
        };
        return f.ShowDialog() == true ? saved : null;
    }

    public static Technician? NewTechnician()
    {
        Technician? saved = null;
        var f = new FormDialog("Novo técnico (sem acesso ao sistema)", 520)
            .Note("Para um técnico que também entra no sistema, crie um usuário com perfil Técnico em Usuários & Acessos.")
            .Text("name", "Nome", null, 2, required: true)
            .Phone("phone", "Telefone (DDD + 9 dígitos)").Text("email", "E-mail")
            .Combo("spec", "Especialidade", Lists.Specialties, "Geral")
            .Decimal("comm", "Comissão (%)", 0m);
        f.Submit = () => saved = App.S.Technicians.Save(new Technician { Name = f.Str("name")!, Phone = f.Str("phone"), Email = f.Str("email"), Specialty = f.Str("spec")!, CommissionRate = f.Dec("comm") });
        return f.ShowDialog() == true ? saved : null;
    }

    // ---------- Usuário ----------
    public static bool User(User? existing = null)
    {
        var u = existing ?? new User();
        var f = new FormDialog(existing is null ? "Novo usuário" : "Editar usuário", 540)
            .Text("name", "Nome", u.Name, 2, required: true)
            .Text("email", "E-mail (login)", u.Email, 2, required: true)
            .Combo("role", "Perfil", Roles.All.Select(Roles.Label), Roles.Label(u.Role))
            .Password("pass", existing is null ? "Senha inicial" : "Nova senha (deixe vazio para manter)")
            .Check("active", "Usuário ativo", u.Active);
        if (existing is null)
            f.Combo("spec", "Especialidade (técnico)", Lists.Specialties, "Geral").Phone("phone", "Telefone do técnico (DDD + 9 dígitos)");
        f.Note("O usuário será obrigado a trocar a senha no primeiro acesso.");
        f.Submit = () =>
        {
            u.Name = f.Str("name")!; u.Email = f.Str("email")!; u.Active = f.Bool("active");
            u.Role = Roles.All.First(r => Roles.Label(r) == f.Str("role"));
            App.S.Auth.Save(u, f.Str("pass"), existing is null ? f.Str("spec") : null, existing is null ? f.Str("phone") : null);
        };
        return f.ShowDialog() == true;
    }
}
