namespace NewStar.Core.Models;

public static class Roles
{
    public const string Admin = "admin", Atendente = "atendente", Tecnico = "tecnico";
    public static readonly string[] All = { Admin, Atendente, Tecnico };
    public static string Label(string role) => role switch { Admin => "Administrador", Atendente => "Atendente", Tecnico => "Técnico", _ => role };
}

public static class Lists
{
    public static readonly string[] OsStatuses =
    {
        "Aguardando diagnóstico", "Aguardando orçamento", "Aguardando aprovação", "Em reparo",
        "Aguardando peça", "Finalizado", "Entregue", "Cancelado",
    };
    public static readonly string[] Priorities = { "Baixa", "Normal", "Alta", "Urgente" };
    public static readonly string[] Specialties = { "Televisores", "Micro-ondas", "Linha Branca", "Linha Marrom", "Geral" };
    public static readonly string[] Categories = { "TV", "Micro-ondas", "Linha Branca", "Linha Marrom" };
    public static readonly string[] Voltages = { "110V", "220V", "Bivolt", "N/A" };
    public static readonly string[] PaymentMethods = { "Dinheiro", "PIX", "Cartão de Crédito", "Cartão de Débito", "Boleto" };
    public static readonly string[] ClaimStatuses = { "Aberta", "Em análise", "Procedente", "Improcedente", "Concluída" };
    public static readonly string[] States =
    {
        "AC","AL","AP","AM","BA","CE","DF","ES","GO","MA","MT","MS","MG","PA","PB","PR","PE","PI","RJ","RN","RS","RO","RR","SC","SP","SE","TO",
    };
}

public class User
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Atendente;
    public bool Active { get; set; } = true;
    public bool MustChangePassword { get; set; }
    /// <summary>Foto de perfil (PNG), opcional.</summary>
    public byte[]? Avatar { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? TechnicianId { get; set; }
    public string RoleLabel => Roles.Label(Role);
    public string ActiveLabel => Active ? "Ativo" : "Inativo";
    public bool IsAdmin => Role == Roles.Admin;
}

public class Technician
{
    public long Id { get; set; }
    public long? UserId { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string Specialty { get; set; } = "Geral";
    public decimal CommissionRate { get; set; }
    public bool Active { get; set; } = true;
    public int OpenOrders { get; set; }
    public int CompletedOrders { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal AvgRepairHours { get; set; }
    public string ActiveLabel => Active ? "Ativo" : "Inativo";
    public override string ToString() => Name;
}

public class Customer
{
    public long Id { get; set; }
    public string PersonType { get; set; } = "PF";
    public string Name { get; set; } = "";
    public string? TradeName { get; set; }
    public string? Document { get; set; }
    public string Phone { get; set; } = "";
    public string? SecondaryPhone { get; set; }
    public string? Email { get; set; }
    public string? ZipCode { get; set; }
    public string? Street { get; set; }
    public string? Number { get; set; }
    public string? Complement { get; set; }
    public string? Neighborhood { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CityState => string.Join(" / ", new[] { City, State }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string Address => string.Join(", ", new[] { Street, Number, Complement, Neighborhood, CityState, ZipCode }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public override string ToString() => Name;
}

public class Equipment
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string Category { get; set; } = "TV";
    public string Subtype { get; set; } = "Outro";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public string? SerialNumber { get; set; }
    public string? Barcode { get; set; }
    public string? Voltage { get; set; } = "Bivolt";
    public string ReportedDefect { get; set; } = "";
    public string? Accessories { get; set; }
    public string? EntryCondition { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CustomerName { get; set; }
    public string Description => $"{Category} {Brand} {Model}".Trim();
    public override string ToString() => $"{Description}{(string.IsNullOrWhiteSpace(SerialNumber) ? "" : " — S/N " + SerialNumber)}";
}

public class EquipmentPhoto
{
    public long Id { get; set; }
    public long EquipmentId { get; set; }
    public long? ServiceOrderId { get; set; }
    public string PhotoType { get; set; } = "entrada";
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";   // relativo à pasta de fotos
    public string? Caption { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Part
{
    public long Id { get; set; }
    public string Sku { get; set; } = "";
    public string? Barcode { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Category { get; set; } = "Geral";
    public string? CompatibleEquipments { get; set; }
    public decimal CostPrice { get; set; }
    public decimal SalePrice { get; set; }
    public int StockQuantity { get; set; }
    public int MinStock { get; set; } = 2;
    public string Unit { get; set; } = "UN";
    public string? Location { get; set; }
    public bool Active { get; set; } = true;
    public bool IsLowStock => StockQuantity <= MinStock;
    public string ActiveLabel => Active ? "Ativa" : "Inativa";
    public override string ToString() => $"{Sku} — {Name}";
}

public class StockMovement
{
    public long Id { get; set; }
    public long PartId { get; set; }
    public long? ServiceOrderId { get; set; }
    public string MovementType { get; set; } = "";
    public int Quantity { get; set; }
    public int PreviousQuantity { get; set; }
    public int NewQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? PartName { get; set; }
    public string? Sku { get; set; }
    public string? CreatedByName { get; set; }
}

public class ServiceOrder
{
    public long Id { get; set; }
    public string OsNumber { get; set; } = "";
    public long CustomerId { get; set; }
    public long EquipmentId { get; set; }
    public long? TechnicianId { get; set; }
    public long? OpenedBy { get; set; }
    public string Status { get; set; } = "Aguardando diagnóstico";
    public string Priority { get; set; } = "Normal";
    public string ReportedDefect { get; set; } = "";
    public string? TechnicalDiagnosis { get; set; }
    public string? SolutionApplied { get; set; }
    public string? InternalNotes { get; set; }
    public decimal LaborCost { get; set; }
    public decimal PartsCost { get; set; }
    public decimal PartsExtraCost { get; set; }
    public decimal Discount { get; set; }
    public decimal TotalCost { get; set; }
    public bool BudgetApproved { get; set; }
    public DateTime? BudgetApprovedAt { get; set; }
    public string? BudgetNotes { get; set; }
    public DateTime? EstimatedDeadline { get; set; }
    public DateTime? FinishedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public int WarrantyDays { get; set; } = 90;
    public DateTime? WarrantyExpiresAt { get; set; }
    public bool IsWarrantyReturn { get; set; }
    public long? ParentOsId { get; set; }
    public DateTime? ContactedAt { get; set; }
    public long? ContactedBy { get; set; }
    public bool? ContactReached { get; set; }
    public string? ContactNotes { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public DateTime CreatedAt { get; set; }

    // Dados trazidos por JOIN
    public string? CustomerName { get; set; }
    public string? CustomerTradeName { get; set; }
    public string? CustomerType { get; set; }
    public string? CustomerDocument { get; set; }
    public string? CustomerPhone { get; set; }
    public string? CustomerEmail { get; set; }
    public string? CustomerAddress { get; set; }
    public string? EquipmentCategory { get; set; }
    public string? EquipmentSubtype { get; set; }
    public string? EquipmentBrand { get; set; }
    public string? EquipmentModel { get; set; }
    public string? EquipmentSerial { get; set; }
    public string? EquipmentVoltage { get; set; }
    public string? EquipmentAccessories { get; set; }
    public string? EquipmentEntryCondition { get; set; }
    public string? TechnicianName { get; set; }
    public string? OpenedByName { get; set; }

    public List<ServiceOrderPart> Parts { get; set; } = new();
    public List<StatusHistory> StatusHistory { get; set; } = new();
    public List<EquipmentPhoto> Photos { get; set; } = new();
    public List<Receivable> Receivables { get; set; } = new();

    public bool IsClosed => Status is "Entregue" or "Cancelado";
    public bool IsOverdue => EstimatedDeadline is { } d && d.Date < DateTime.Today && Status is not ("Finalizado" or "Entregue" or "Cancelado");
    public string EquipmentDescription => $"{EquipmentCategory} {EquipmentBrand} {EquipmentModel}".Trim();
}

public class ServiceOrderPart
{
    public long Id { get; set; }
    public long ServiceOrderId { get; set; }
    public long PartId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
    public string? Sku { get; set; }
    public string? PartName { get; set; }
    public string? Unit { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class StatusHistory
{
    public long Id { get; set; }
    public string? PreviousStatus { get; set; }
    public string NewStatus { get; set; } = "";
    public string? Notes { get; set; }
    public string? ChangedByName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Receivable
{
    public long Id { get; set; }
    public long ServiceOrderId { get; set; }
    public long CustomerId { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public string Status { get; set; } = "Pendente";
    public DateTime DueDate { get; set; }
    public DateTime? PaidAt { get; set; }
    public int Installments { get; set; } = 1;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? OsNumber { get; set; }
    public long? LastPaymentId { get; set; }
    public decimal Balance => Amount - PaidAmount;
    public bool IsOverdue => Status is "Pendente" or "Parcial" && DueDate.Date < DateTime.Today;
}

public class Payment
{
    public long Id { get; set; }
    public long ReceivableId { get; set; }
    public long ServiceOrderId { get; set; }
    public decimal Amount { get; set; }
    public decimal ChargedTotal { get; set; }
    public string PaymentMethod { get; set; } = "";
    public int Installments { get; set; } = 1;
    public long? CashSessionId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ReceivedByName { get; set; }
    public string? OsNumber { get; set; }
    public string? CustomerName { get; set; }
    /// <summary>Saldo da OS que restava logo depois deste pagamento.</summary>
    public decimal Balance { get; set; }
    public decimal Interest => ChargedTotal - Amount;
}

public class CashSession
{
    public long Id { get; set; }
    public long? OpenedBy { get; set; }
    public DateTime OpenedAt { get; set; }
    public decimal OpeningAmount { get; set; }
    public long? ClosedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? CountedCash { get; set; }
    public string? Notes { get; set; }
    public string? OpenedByName { get; set; }
    public string? ClosedByName { get; set; }
    public bool IsOpen => ClosedAt is null;
}

public class CashMovement
{
    public long Id { get; set; }
    public long SessionId { get; set; }
    public string Type { get; set; } = "";
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string? CreatedByName { get; set; }
    public string TypeLabel => Type == "sangria" ? "Sangria" : "Suprimento";
}

public class MethodTotal
{
    public string PaymentMethod { get; set; } = "";
    public decimal Total { get; set; }
}

public class CashSummary
{
    public CashSession Session { get; set; } = new();
    public List<MethodTotal> ByMethod { get; set; } = new();
    public List<CashMovement> Movements { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    public decimal ReceivedTotal { get; set; }
    public decimal CashReceived { get; set; }
    public decimal Supplies { get; set; }
    public decimal Withdrawals { get; set; }
    public decimal ExpectedCash { get; set; }
}

public class CashierItem
{
    public long Id { get; set; }
    public string OsNumber { get; set; } = "";
    public string Status { get; set; } = "";
    public decimal TotalCost { get; set; }
    public DateTime? FinishedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ContactedAt { get; set; }
    public bool? ContactReached { get; set; }
    public string? ContactNotes { get; set; }
    public string? ContactedByName { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string? CustomerSecondaryPhone { get; set; }
    public string? EquipmentCategory { get; set; }
    public string? EquipmentBrand { get; set; }
    public string? EquipmentModel { get; set; }
    public string? EquipmentAccessories { get; set; }
    public decimal OpenBalance { get; set; }
    public int ReceivablesCount { get; set; }
    public decimal AmountDue => Status == "Cancelado" ? 0 : ReceivablesCount > 0 ? OpenBalance : TotalCost;
    public bool IsReturn => Status == "Cancelado";
    public string Equipment => $"{EquipmentCategory} {EquipmentBrand} {EquipmentModel}".Trim();
    public string Situation => IsReturn ? "Devolução (sem conserto)" : "Pronto para retirada";
    public string ContactLabel => ContactedAt is null ? "Não avisado" : ContactReached == true ? "Avisado" : "Não atendeu";
}

public class WarrantyItem
{
    public long Id { get; set; }
    public string OsNumber { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime? FinishedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public int WarrantyDays { get; set; }
    public DateTime? WarrantyExpiresAt { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public long EquipmentId { get; set; }
    public string Category { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public string? TechnicianName { get; set; }
    public bool WarrantyActive => WarrantyExpiresAt is { } d && d.Date >= DateTime.Today;
    public string WarrantyLabel => WarrantyActive ? "Em garantia" : "Vencida";
    public string Equipment => $"{Category} {Brand} {Model}";
}

public class WarrantyClaim
{
    public long Id { get; set; }
    public long ServiceOrderId { get; set; }
    public long EquipmentId { get; set; }
    public long CustomerId { get; set; }
    public long? TechnicianId { get; set; }
    public DateTime ClaimDate { get; set; }
    public string ReportedIssue { get; set; } = "";
    public string? Resolution { get; set; }
    public string Status { get; set; } = "Aberta";
    public string? OsNumber { get; set; }
    public string? CustomerName { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string? TechnicianName { get; set; }
}

public class RevenueReport
{
    public decimal TotalBilled { get; set; }
    public decimal TotalReceived { get; set; }
    public decimal TotalPending { get; set; }
    public decimal TotalOverdue { get; set; }
    public List<MethodReceived> ByMethod { get; set; } = new();
    public List<CategoryRevenue> ByCategory { get; set; } = new();
    public List<MonthRevenue> Monthly { get; set; } = new();
}
public class MethodReceived { public string PaymentMethod { get; set; } = ""; public int Count { get; set; } public decimal TotalReceived { get; set; } }
public class CategoryRevenue { public string Category { get; set; } = ""; public int OrdersCount { get; set; } public decimal TotalValue { get; set; } }
public class MonthRevenue { public string Month { get; set; } = ""; public decimal Received { get; set; } public decimal Billed { get; set; } }

public class DashboardData
{
    public int TotalOs { get; set; }
    public int ActiveOs { get; set; }
    public int CompletedOs { get; set; }
    public int OverdueOs { get; set; }
    public decimal AvgRepairHours { get; set; }
    public decimal ApprovalRate { get; set; }
    public int TotalCustomers { get; set; }
    public int TotalEquipments { get; set; }
    public decimal MonthReceived { get; set; }
    public decimal MonthBilled { get; set; }
    public decimal TotalReceivable { get; set; }
    public decimal OverdueReceivable { get; set; }
    public List<StatusCount> ByStatus { get; set; } = new();
    public List<CategoryCount> ByCategory { get; set; } = new();
    public List<ServiceOrder> DeadlineAlerts { get; set; } = new();
    public List<Part> LowStock { get; set; } = new();
    public List<Technician> TechnicianPerformance { get; set; } = new();
    public List<ServiceOrder> RecentOrders { get; set; } = new();
}
public class StatusCount { public string Status { get; set; } = ""; public int Count { get; set; } }
public class CategoryCount { public string Category { get; set; } = ""; public int Count { get; set; } }

public class CompanyInfo
{
    public string Name { get; set; } = "Eletrônica New Star";
    public string LegalName { get; set; } = "";
    public string Cnpj { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string Hours { get; set; } = "";
}
