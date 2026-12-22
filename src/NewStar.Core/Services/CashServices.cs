using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public record PaymentTerms(int Installments, decimal ChargedTotal);

public static class PaymentRules
{
    static readonly string[] WithInstallments = { "Cartão de Crédito", "Boleto" };
    static readonly string[] Cards = { "Cartão de Crédito", "Cartão de Débito" }; // juro da maquininha mesmo à vista

    /// <summary>Confere parcelas e total com juros ANTES de gravar qualquer coisa.</summary>
    public static PaymentTerms Terms(decimal amount, string method, int? installments, decimal? chargedTotal)
    {
        if (!Lists.PaymentMethods.Contains(method)) throw new AppException("Forma de pagamento inválida.");
        var count = WithInstallments.Contains(method) ? Math.Clamp(installments ?? 1, 1, 24) : 1;
        var hasInterest = count > 1 || Cards.Contains(method);
        var total = hasInterest && chargedTotal is > 0 ? chargedTotal.Value : amount;
        if (total < amount - 0.001m) throw new AppException("O total cobrado não pode ser menor que o valor do serviço.");
        return new PaymentTerms(count, Money.Round(total));
    }

    /// <summary>Divide em centavos: as primeiras parcelas levam o centavo que sobra.</summary>
    public static List<decimal> Split(decimal total, int count)
    {
        var cents = (long)Math.Round(total * 100);
        var baseCents = cents / count;
        var extra = (int)(cents - baseCents * count);
        return Enumerable.Range(0, count).Select(i => (baseCents + (i < extra ? 1 : 0)) / 100m).ToList();
    }
}

public class CashSessionService
{
    readonly Database _db;
    public CashSessionService(Database db) { _db = db; }

    const string SessionSelect = @"
        SELECT s.*, o.name AS opened_by_name, c.name AS closed_by_name
        FROM cash_sessions s LEFT JOIN users o ON o.id = s.opened_by LEFT JOIN users c ON c.id = s.closed_by";

    internal static CashSession? FindOpen(Unit u) => u.First<CashSession>($"{SessionSelect} WHERE s.closed_at IS NULL");

    /// <summary>Recebimentos só entram com o caixa aberto. Chamar ANTES de gravar qualquer coisa.</summary>
    internal static CashSession RequireOpen(Unit u) =>
        FindOpen(u) ?? throw new AppException("O caixa está fechado. Abra o caixa na tela Caixa para continuar.");

    public bool IsOpen() => _db.Run(u => FindOpen(u) is not null);

    internal static CashSummary Summarize(Unit u, CashSession session, bool withPayments = false)
    {
        var byMethod = u.Query<MethodTotal>(
            "SELECT payment_method, SUM(charged_total) AS total FROM payments WHERE cash_session_id=@id GROUP BY payment_method ORDER BY payment_method", new { id = session.Id });
        var movements = u.Query<CashMovement>(
            "SELECT m.*, u.name AS created_by_name FROM cash_movements m LEFT JOIN users u ON u.id=m.created_by WHERE m.session_id=@id ORDER BY m.id", new { id = session.Id });
        var cash = Money.Round(byMethod.Where(m => m.PaymentMethod == "Dinheiro").Sum(m => m.Total));
        var supplies = Money.Round(movements.Where(m => m.Type == "suprimento").Sum(m => m.Amount));
        var withdrawals = Money.Round(movements.Where(m => m.Type == "sangria").Sum(m => m.Amount));
        var summary = new CashSummary
        {
            Session = session, ByMethod = byMethod, Movements = movements,
            ReceivedTotal = Money.Round(byMethod.Sum(m => m.Total)), CashReceived = cash, Supplies = supplies, Withdrawals = withdrawals,
            // Depois de fechado, vale o valor gravado no fechamento
            ExpectedCash = session.ClosedAt is not null ? session.ExpectedCash ?? 0 : Money.Round(session.OpeningAmount + cash + supplies - withdrawals),
        };
        if (withPayments)
            summary.Payments = u.Query<Payment>(
                @"SELECT p.*, os.os_number, c.name AS customer_name FROM payments p
                  JOIN service_orders os ON os.id=p.service_order_id JOIN customers c ON c.id=os.customer_id
                  WHERE p.cash_session_id=@id ORDER BY p.id", new { id = session.Id });
        return summary;
    }

    public CashSummary? GetCurrent() => _db.Run(u => FindOpen(u) is { } s ? Summarize(u, s) : null);

    public CashSummary Open(decimal openingAmount, long userId)
    {
        if (openingAmount < 0) throw new AppException("Valor de abertura inválido.");
        return _db.Run(u =>
        {
            if (FindOpen(u) is not null) throw new AppException("Já existe um caixa aberto.");
            u.Exec("INSERT INTO cash_sessions (opened_by, opening_amount) VALUES (@userId, @a)", new { userId, a = Money.Round(openingAmount) });
            return Summarize(u, FindOpen(u)!);
        });
    }

    public CashSummary AddMovement(string type, decimal amount, string reason, long userId)
    {
        if (type is not ("sangria" or "suprimento")) throw new AppException("Tipo inválido.");
        if (amount <= 0) throw new AppException("Valor deve ser maior que zero.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3) throw new AppException("Informe o motivo.");
        return _db.Run(u =>
        {
            var current = Summarize(u, RequireOpen(u));
            if (type == "sangria" && amount > current.ExpectedCash + 0.001m)
                throw new AppException("A sangria é maior que o dinheiro disponível no caixa.");
            u.Exec("INSERT INTO cash_movements (session_id,type,amount,reason,created_by) VALUES (@s,@type,@a,@r,@userId)",
                new { s = current.Session.Id, type, a = Money.Round(amount), r = reason.Trim(), userId });
            return Summarize(u, FindOpen(u)!);
        });
    }

    public (long Id, decimal Expected, decimal Counted, decimal Difference) Close(decimal countedCash, string? notes, long userId)
    {
        if (countedCash < 0) throw new AppException("Valor contado inválido.");
        return _db.Run(u =>
        {
            var current = Summarize(u, RequireOpen(u));
            u.Exec("UPDATE cash_sessions SET closed_by=@userId, closed_at=datetime('now','localtime'), expected_cash=@e, counted_cash=@c, notes=@n WHERE id=@id",
                new { userId, e = current.ExpectedCash, c = Money.Round(countedCash), n = Validate.Empty(notes), id = current.Session.Id });
            return (current.Session.Id, current.ExpectedCash, Money.Round(countedCash), Money.Round(countedCash - current.ExpectedCash));
        });
    }

    public List<CashSummary> History(int limit = 60) => _db.Run(u =>
        u.Query<CashSession>($"{SessionSelect} WHERE s.closed_at IS NOT NULL ORDER BY s.closed_at DESC LIMIT @limit", new { limit })
         .Select(s => Summarize(u, s)).ToList());

    public CashSummary FindClosed(long id) => _db.Run(u =>
    {
        var s = u.First<CashSession>($"{SessionSelect} WHERE s.id=@id AND s.closed_at IS NOT NULL", new { id })
                ?? throw new AppException("Fechamento de caixa não encontrado.");
        return Summarize(u, s, withPayments: true);
    });
}

public class PaymentService
{
    readonly Database _db;
    public PaymentService(Database db) { _db = db; }

    internal static Payment Record(Unit u, long receivableId, long osId, decimal amount, string method, PaymentTerms terms, long userId, long sessionId)
    {
        var id = u.Insert(
            @"INSERT INTO payments (receivable_id,service_order_id,amount,charged_total,payment_method,installments,created_by,cash_session_id)
              VALUES (@receivableId,@osId,@amount,@total,@method,@inst,@userId,@sessionId)",
            new { receivableId, osId, amount = Money.Round(amount), total = terms.ChargedTotal, method, inst = terms.Installments, userId, sessionId });
        return u.First<Payment>("SELECT * FROM payments WHERE id=@id", new { id })!;
    }

    /// <summary>Pagamento + saldo que ainda restava em aberto logo depois dele (base da nota).</summary>
    public Payment? Find(long id) => _db.Run(u => u.First<Payment>(
        @"SELECT p.*, u.name AS received_by_name,
            (SELECT COALESCE(SUM(amount),0) FROM accounts_receivable WHERE service_order_id=p.service_order_id AND status<>'Cancelado')
            - (SELECT COALESCE(SUM(amount),0) FROM payments WHERE service_order_id=p.service_order_id AND id<=p.id) AS balance
          FROM payments p LEFT JOIN users u ON u.id=p.created_by WHERE p.id=@id", new { id }));
}

public class CashierService
{
    readonly Database _db;
    public CashierService(Database db) { _db = db; }

    // No caixa ficam: serviços finalizados e cancelados cujo equipamento ainda não foi devolvido
    const string Pending = "(os.status = 'Finalizado' OR (os.status = 'Cancelado' AND os.returned_at IS NULL))";

    public List<CashierItem> ListPending() => _db.Run(u => ListPending(u));

    static List<CashierItem> ListPending(Unit u) => u.Query<CashierItem>(
        $@"SELECT os.id, os.os_number, os.status, os.total_cost, os.finished_at, os.updated_at,
                  os.contacted_at, os.contact_reached, os.contact_notes, uc.name AS contacted_by_name,
                  c.name AS customer_name, c.phone AS customer_phone, c.secondary_phone AS customer_secondary_phone,
                  e.category AS equipment_category, e.brand AS equipment_brand, e.model AS equipment_model, e.accessories AS equipment_accessories,
                  COALESCE(ar.balance, 0) AS open_balance, COALESCE(ar.total, 0) AS receivables_count
           FROM service_orders os
           JOIN customers c ON c.id = os.customer_id
           JOIN equipments e ON e.id = os.equipment_id
           LEFT JOIN users uc ON uc.id = os.contacted_by
           LEFT JOIN (SELECT service_order_id, COUNT(*) AS total, SUM(amount - paid_amount) AS balance
                      FROM accounts_receivable WHERE status <> 'Cancelado' GROUP BY service_order_id) ar ON ar.service_order_id = os.id
           WHERE {Pending}
           ORDER BY (os.contact_reached IS 1), COALESCE(os.finished_at, os.updated_at)");

    static CashierItem FindPending(Unit u, long id) =>
        ListPending(u).FirstOrDefault(r => r.Id == id) ?? throw new AppException("Esta OS não está aguardando no caixa.");

    public CashierItem RegisterContact(long id, bool reached, string? notes, long userId) => _db.Run(u =>
    {
        FindPending(u, id);
        u.Exec("UPDATE service_orders SET contacted_at=datetime('now','localtime'), contacted_by=@userId, contact_reached=@reached, contact_notes=@notes WHERE id=@id",
            new { userId, reached, notes = Validate.Empty(notes), id });
        return FindPending(u, id);
    });

    public record DeliverResult(string OsNumber, bool Returned, long? PaymentId);

    /// <summary>Finalizado: entrega o equipamento (e recebe, se informado). Cancelado: registra a devolução. Tudo numa transação.</summary>
    public DeliverResult Deliver(long id, decimal amount, string? method, int? installments, decimal? chargedTotal, long userId) => _db.Run(u =>
    {
        var item = FindPending(u, id);
        if (item.IsReturn)
        {
            u.Exec("UPDATE service_orders SET returned_at=datetime('now','localtime') WHERE id=@id", new { id });
            return new DeliverResult(item.OsNumber, true, null);
        }

        amount = Money.Round(amount);
        if (amount < 0) throw new AppException("Valor recebido inválido.");
        PaymentTerms? terms = null;
        CashSession? session = null;
        if (amount > 0)
        {
            session = CashSessionService.RequireOpen(u);
            if (string.IsNullOrWhiteSpace(method)) throw new AppException("Informe a forma de pagamento.");
            if (amount > item.AmountDue + 0.001m) throw new AppException("O valor recebido é maior que o saldo da OS.");
            terms = PaymentRules.Terms(amount, method, installments, chargedTotal);
        }

        var order = ServiceOrderService.ChangeStatus(u, id, "Entregue", "Entregue pelo caixa", userId);

        long? paymentId = null;
        if (amount > 0)
        {
            long? firstAccount = null;
            var remaining = amount;
            foreach (var account in order.Receivables.OrderBy(r => r.Id))
            {
                if (remaining <= 0) break;
                if (account.Status is "Cancelado" or "Pago") continue;
                var part = Math.Min(account.Balance, remaining);
                var paid = Money.Round(account.PaidAmount + part);
                FinancialService.ApplyToReceivable(u, account.Id, paid, method!, terms!.Installments, paid >= account.Amount - 0.01m ? "Pago" : "Parcial");
                remaining = Money.Round(remaining - part);
                firstAccount ??= account.Id;
            }
            if (firstAccount is null) throw new AppException("Não há conta a receber para registrar o pagamento.");
            paymentId = PaymentService.Record(u, firstAccount.Value, id, amount, method!, terms!, userId, session!.Id).Id;
        }
        return new DeliverResult(item.OsNumber, false, paymentId);
    });
}
