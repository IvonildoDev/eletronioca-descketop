using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class ReceivableFilter
{
    public string? Status { get; set; }
    public string? Search { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Limit { get; set; } = 500;
}

public class WarrantyData
{
    public List<WarrantyItem> Warranties { get; set; } = new();
    public List<WarrantyClaim> Claims { get; set; } = new();
}

public class FinancialService
{
    readonly Database _db;
    public FinancialService(Database db) { _db = db; }

    public List<Receivable> List(ReceivableFilter? f = null) => _db.Run(u =>
    {
        f ??= new ReceivableFilter();
        var like = $"%{f.Search?.Trim()}%";
        return u.Query<Receivable>(
            @"SELECT ar.*, c.name AS customer_name, c.phone AS customer_phone, os.os_number,
                     (SELECT MAX(p.id) FROM payments p WHERE p.receivable_id = ar.id) AS last_payment_id
              FROM accounts_receivable ar JOIN customers c ON c.id=ar.customer_id JOIN service_orders os ON os.id=ar.service_order_id
              WHERE (@status IS NULL OR ar.status=@status)
                AND (@s='' OR c.name LIKE @like OR os.os_number LIKE @like OR ar.description LIKE @like)
                AND (@from IS NULL OR date(ar.due_date) >= date(@from)) AND (@to IS NULL OR date(ar.due_date) <= date(@to))
              ORDER BY CASE ar.status WHEN 'Pendente' THEN 1 WHEN 'Parcial' THEN 2 WHEN 'Pago' THEN 3 ELSE 4 END, ar.due_date
              LIMIT @limit",
            new { status = f.Status, s = f.Search?.Trim() ?? "", like, from = f.From?.ToString("yyyy-MM-dd"), to = f.To?.ToString("yyyy-MM-dd"), limit = f.Limit });
    });

    public Receivable Create(long osId, string description, decimal amount, DateTime dueDate, string? notes, long userId)
    {
        Validate.Required(description, "Descrição é obrigatória.");
        if (amount <= 0) throw new AppException("Valor deve ser maior que zero.");
        return _db.Run(u =>
        {
            var os = u.First<ServiceOrder>("SELECT * FROM service_orders WHERE id=@osId", new { osId }) ?? throw new AppException("Ordem de Serviço não encontrada.");
            var id = u.Insert(
                "INSERT INTO accounts_receivable (service_order_id,customer_id,description,amount,due_date,notes,created_by) VALUES (@osId,@c,@d,@a,@due,@n,@userId)",
                new { osId, c = os.CustomerId, d = description.Trim(), a = Money.Round(amount), due = dueDate.Date, n = Validate.Empty(notes), userId });
            return u.First<Receivable>("SELECT * FROM accounts_receivable WHERE id=@id", new { id })!;
        });
    }

    internal static void ApplyToReceivable(Unit u, long id, decimal paidAmount, string method, int installments, string status) =>
        u.Exec(
            @"UPDATE accounts_receivable SET paid_amount=@paidAmount, payment_method=@method, status=@status, paid_at=datetime('now','localtime'),
                installments=@installments, updated_at=datetime('now','localtime') WHERE id=@id",
            new { paidAmount, method, status, installments, id });

    /// <summary>Recebe um valor de uma conta (exige caixa aberto). Devolve o id do pagamento, para a nota.</summary>
    public long RegisterPayment(long receivableId, decimal paidAmount, string method, int? installments, decimal? chargedTotal, long userId) => _db.Run(u =>
    {
        paidAmount = Money.Round(paidAmount);
        if (paidAmount <= 0) throw new AppException("Valor pago deve ser maior que zero.");
        var existing = u.First<Receivable>("SELECT * FROM accounts_receivable WHERE id=@receivableId", new { receivableId })
                       ?? throw new AppException("Conta a receber não encontrada.");
        if (existing.Status == "Cancelado") throw new AppException("Conta cancelada não pode receber pagamento.");
        if (existing.PaidAmount + paidAmount > existing.Amount + 0.01m)
            throw new AppException($"O valor pago ({Money.Format(existing.PaidAmount + paidAmount)}) ultrapassa o valor total da conta ({Money.Format(existing.Amount)}).");

        var terms = PaymentRules.Terms(paidAmount, method, installments, chargedTotal);
        var session = CashSessionService.RequireOpen(u);
        var finalPaid = Math.Min(existing.PaidAmount + paidAmount, existing.Amount);
        ApplyToReceivable(u, receivableId, finalPaid, method, terms.Installments, finalPaid >= existing.Amount - 0.01m ? "Pago" : "Parcial");
        return PaymentService.Record(u, receivableId, existing.ServiceOrderId, paidAmount, method, terms, userId, session.Id).Id;
    });

    public void Cancel(long receivableId)
    {
        _db.Run(u =>
        {
            var r = u.First<Receivable>("SELECT * FROM accounts_receivable WHERE id=@receivableId", new { receivableId }) ?? throw new AppException("Conta a receber não encontrada.");
            if (r.PaidAmount > 0) throw new AppException("Conta com pagamento registrado não pode ser cancelada.");
            u.Exec("UPDATE accounts_receivable SET status='Cancelado', updated_at=datetime('now','localtime') WHERE id=@receivableId", new { receivableId });
        });
    }

    public RevenueReport Revenue(DateTime? from = null, DateTime? to = null) => _db.Run(u =>
    {
        var p = new { from = from?.ToString("yyyy-MM-dd"), to = to?.ToString("yyyy-MM-dd") };
        const string arDate = "date(COALESCE(ar.paid_at, ar.due_date))";
        var ar = $"(@from IS NULL OR {arDate} >= date(@from)) AND (@to IS NULL OR {arDate} <= date(@to))";
        var osDate = "(@from IS NULL OR date(os.created_at) >= date(@from)) AND (@to IS NULL OR date(os.created_at) <= date(@to))";

        var r = new RevenueReport();
        var t = u.First<dynamic>(
            $@"SELECT COALESCE(SUM(amount) FILTER (WHERE status<>'Cancelado'),0) AS billed,
                      COALESCE(SUM(paid_amount) FILTER (WHERE status IN ('Pago','Parcial')),0) AS received,
                      COALESCE(SUM(amount-paid_amount) FILTER (WHERE status IN ('Pendente','Parcial')),0) AS pending,
                      COALESCE(SUM(amount-paid_amount) FILTER (WHERE status IN ('Pendente','Parcial') AND date(due_date) < date('now','localtime')),0) AS overdue
               FROM accounts_receivable ar WHERE {ar}", p)!;
        r.TotalBilled = Money.Round((decimal)Convert.ToDecimal(t.billed)); r.TotalReceived = Money.Round((decimal)Convert.ToDecimal(t.received));
        r.TotalPending = Money.Round((decimal)Convert.ToDecimal(t.pending)); r.TotalOverdue = Money.Round((decimal)Convert.ToDecimal(t.overdue));
        r.ByMethod = u.Query<MethodReceived>(
            $@"SELECT COALESCE(payment_method,'Não definido') AS payment_method, COUNT(*) AS count, COALESCE(SUM(paid_amount),0) AS total_received
               FROM accounts_receivable ar WHERE {ar} AND ar.status IN ('Pago','Parcial')
               GROUP BY COALESCE(payment_method,'Não definido') ORDER BY total_received DESC", p);
        r.ByCategory = u.Query<CategoryRevenue>(
            $@"SELECT e.category, COUNT(os.id) AS orders_count, COALESCE(SUM(os.total_cost),0) AS total_value
               FROM service_orders os JOIN equipments e ON e.id=os.equipment_id
               WHERE {osDate} AND os.status IN ('Finalizado','Entregue') GROUP BY e.category ORDER BY total_value DESC", p);
        r.Monthly = u.Query<MonthRevenue>(
            @"SELECT strftime('%Y-%m', COALESCE(paid_at, created_at)) AS month,
                     COALESCE(SUM(paid_amount) FILTER (WHERE status IN ('Pago','Parcial')),0) AS received,
                     COALESCE(SUM(amount) FILTER (WHERE status<>'Cancelado'),0) AS billed
              FROM accounts_receivable GROUP BY month ORDER BY month DESC LIMIT 12");
        r.Monthly.Reverse();
        return r;
    });

    // ---------- Garantias ----------
    public WarrantyData Warranties(bool activeOnly = false, string? search = null) => _db.Run(u =>
    {
        var like = $"%{search?.Trim()}%";
        return new WarrantyData
        {
            Warranties = u.Query<WarrantyItem>(
                @"SELECT os.id, os.os_number, os.status, os.finished_at, os.delivered_at, os.warranty_days, os.warranty_expires_at,
                         c.id AS customer_id, c.name AS customer_name, c.phone AS customer_phone,
                         e.id AS equipment_id, e.category, e.brand, e.model, t.name AS technician_name
                  FROM service_orders os JOIN customers c ON c.id=os.customer_id JOIN equipments e ON e.id=os.equipment_id
                  LEFT JOIN technicians t ON t.id=os.technician_id
                  WHERE os.status IN ('Finalizado','Entregue') AND os.warranty_days>0
                    AND (@active=0 OR date(os.warranty_expires_at) >= date('now','localtime'))
                    AND (@s='' OR os.os_number LIKE @like OR c.name LIKE @like OR e.model LIKE @like)
                  ORDER BY os.warranty_expires_at DESC", new { active = activeOnly ? 1 : 0, s = search?.Trim() ?? "", like }),
            Claims = u.Query<WarrantyClaim>(
                @"SELECT wc.*, os.os_number, c.name AS customer_name, e.brand, e.model, t.name AS technician_name
                  FROM warranty_claims wc JOIN service_orders os ON os.id=wc.service_order_id JOIN customers c ON c.id=wc.customer_id
                  JOIN equipments e ON e.id=wc.equipment_id LEFT JOIN technicians t ON t.id=wc.technician_id ORDER BY wc.id DESC"),
        };
    });

    public WarrantyClaim CreateClaim(long osId, long? technicianId, string issue, long userId)
    {
        Validate.Required(issue, "Descreva o problema relatado na garantia.");
        return _db.Run(u =>
        {
            var os = u.First<ServiceOrder>("SELECT * FROM service_orders WHERE id=@osId", new { osId }) ?? throw new AppException("Ordem de Serviço não encontrada.");
            var id = u.Insert(
                "INSERT INTO warranty_claims (service_order_id,equipment_id,customer_id,technician_id,reported_issue,created_by) VALUES (@osId,@e,@c,@t,@i,@userId)",
                new { osId, e = os.EquipmentId, c = os.CustomerId, t = technicianId ?? os.TechnicianId, i = issue.Trim(), userId });
            return u.First<WarrantyClaim>("SELECT * FROM warranty_claims WHERE id=@id", new { id })!;
        });
    }

    public void UpdateClaim(long id, string status, string? resolution, long? technicianId)
    {
        if (!Lists.ClaimStatuses.Contains(status)) throw new AppException("Status inválido.");
        _db.Run(u =>
        {
            if (u.Exec(
                @"UPDATE warranty_claims SET status=@status, resolution=COALESCE(@resolution, resolution), technician_id=COALESCE(@technicianId, technician_id),
                    updated_at=datetime('now','localtime') WHERE id=@id", new { status, resolution = Validate.Empty(resolution), technicianId, id }) == 0)
                throw new AppException("Chamado de garantia não encontrado.");
        });
    }
}

public class DashboardService
{
    readonly Database _db;
    public DashboardService(Database db) { _db = db; }

    public DashboardData Get() => _db.Run(u =>
    {
        var d = new DashboardData();
        var k = u.First<dynamic>(
            @"SELECT COUNT(*) AS total_os,
                COUNT(*) FILTER (WHERE status NOT IN ('Finalizado','Entregue','Cancelado')) AS active_os,
                COUNT(*) FILTER (WHERE status IN ('Finalizado','Entregue')) AS completed_os,
                COUNT(*) FILTER (WHERE budget_approved=1) AS approved_budgets,
                COUNT(*) FILTER (WHERE status<>'Cancelado' AND (labor_cost+parts_cost)>0) AS total_budgets,
                COUNT(*) FILTER (WHERE estimated_deadline IS NOT NULL AND date(estimated_deadline) < date('now','localtime') AND status NOT IN ('Finalizado','Entregue','Cancelado')) AS overdue_os,
                COALESCE(AVG((julianday(finished_at)-julianday(created_at))*24) FILTER (WHERE finished_at IS NOT NULL),0) AS avg_hours,
                (SELECT COUNT(*) FROM customers) AS customers, (SELECT COUNT(*) FROM equipments) AS equipments
              FROM service_orders")!;
        d.TotalOs = (int)k.total_os; d.ActiveOs = (int)k.active_os; d.CompletedOs = (int)k.completed_os; d.OverdueOs = (int)k.overdue_os;
        d.TotalCustomers = (int)k.customers; d.TotalEquipments = (int)k.equipments;
        d.AvgRepairHours = Math.Round(Convert.ToDecimal(k.avg_hours), 1);
        d.ApprovalRate = (long)k.total_budgets > 0 ? Math.Round((decimal)(long)k.approved_budgets / (long)k.total_budgets * 100, 1) : 0;

        var f = u.First<dynamic>(
            @"SELECT
                COALESCE(SUM(paid_amount) FILTER (WHERE status IN ('Pago','Parcial') AND strftime('%Y-%m',COALESCE(paid_at,created_at))=strftime('%Y-%m','now','localtime')),0) AS month_received,
                COALESCE(SUM(amount) FILTER (WHERE status<>'Cancelado' AND strftime('%Y-%m',created_at)=strftime('%Y-%m','now','localtime')),0) AS month_billed,
                COALESCE(SUM(amount-paid_amount) FILTER (WHERE status IN ('Pendente','Parcial')),0) AS total_receivable,
                COALESCE(SUM(amount-paid_amount) FILTER (WHERE status IN ('Pendente','Parcial') AND date(due_date)<date('now','localtime')),0) AS overdue_receivable
              FROM accounts_receivable")!;
        d.MonthReceived = Money.Round(Convert.ToDecimal(f.month_received)); d.MonthBilled = Money.Round(Convert.ToDecimal(f.month_billed));
        d.TotalReceivable = Money.Round(Convert.ToDecimal(f.total_receivable)); d.OverdueReceivable = Money.Round(Convert.ToDecimal(f.overdue_receivable));

        d.ByStatus = u.Query<StatusCount>("SELECT status, COUNT(*) AS count FROM service_orders GROUP BY status");
        d.ByCategory = u.Query<CategoryCount>("SELECT e.category, COUNT(os.id) AS count FROM service_orders os JOIN equipments e ON e.id=os.equipment_id GROUP BY e.category ORDER BY count DESC");
        d.DeadlineAlerts = u.Query<ServiceOrder>(
            @"SELECT os.id, os.os_number, os.status, os.priority, os.estimated_deadline, c.name AS customer_name, c.phone AS customer_phone,
                     e.category AS equipment_category, e.brand AS equipment_brand, e.model AS equipment_model, t.name AS technician_name
              FROM service_orders os JOIN customers c ON c.id=os.customer_id JOIN equipments e ON e.id=os.equipment_id LEFT JOIN technicians t ON t.id=os.technician_id
              WHERE os.estimated_deadline IS NOT NULL AND date(os.estimated_deadline) <= date('now','localtime','+3 days') AND os.status NOT IN ('Finalizado','Entregue','Cancelado')
              ORDER BY os.estimated_deadline LIMIT 10");
        d.LowStock = u.Query<Part>("SELECT * FROM parts WHERE active=1 AND stock_quantity<=min_stock ORDER BY (min_stock-stock_quantity) DESC, stock_quantity LIMIT 10");
        d.TechnicianPerformance = u.Query<Technician>(
            @"SELECT t.*, COUNT(os.id) FILTER (WHERE os.status IN ('Finalizado','Entregue')) AS completed_orders,
                COUNT(os.id) FILTER (WHERE os.status NOT IN ('Finalizado','Entregue','Cancelado')) AS open_orders,
                COALESCE(SUM(os.total_cost) FILTER (WHERE os.status IN ('Finalizado','Entregue')),0) AS total_revenue
              FROM technicians t LEFT JOIN service_orders os ON os.technician_id=t.id WHERE t.active=1 GROUP BY t.id ORDER BY completed_orders DESC, total_revenue DESC");
        d.RecentOrders = u.Query<ServiceOrder>(
            @"SELECT os.id, os.os_number, os.status, os.priority, os.total_cost, os.created_at, c.name AS customer_name,
                     e.category AS equipment_category, e.brand AS equipment_brand, e.model AS equipment_model, t.name AS technician_name
              FROM service_orders os JOIN customers c ON c.id=os.customer_id JOIN equipments e ON e.id=os.equipment_id LEFT JOIN technicians t ON t.id=os.technician_id
              ORDER BY os.created_at DESC LIMIT 8");
        return d;
    });
}
