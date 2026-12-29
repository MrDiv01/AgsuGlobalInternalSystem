namespace AgsuGlobalInternalSystem.Domain;

public enum UserRole { Admin = 1, Operator = 2 }
public enum PayMode { Monthly = 1, Daily = 2 }
public enum ExpenseCategory { Household = 1, Business = 2 }

public class Factory
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class AppUser
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Operator;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<UserFactory> Factories { get; set; } = [];
}

public class UserFactory
{
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public int FactoryId { get; set; }
    public Factory Factory { get; set; } = null!;
}

public class OtpCode
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string Code { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public bool Used { get; set; }
}

public class Employee
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public Factory Factory { get; set; } = null!;
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string FatherName { get; set; } = "";
    public string Fin { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public string Phone { get; set; } = "";
    public DateTime HireDate { get; set; }
    public bool IsDeleted { get; set; }
}

public class SalaryAssignment
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public PayMode Mode { get; set; }
    public long DailyRateQepik { get; set; }
    public int WorkedDays { get; set; }
    public long AssignedQepik { get; set; }
    public bool HasAdvance { get; set; }
    public long AdvanceQepik { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SalaryPayment
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateTime PaidAt { get; set; }
    public long CashQepik { get; set; }
    public string ProductName { get; set; } = "";
    public decimal ProductQty { get; set; }
    public long ProductUnitQepik { get; set; }
    public long InKindQepik { get; set; }
    public string Note { get; set; } = "";
    public bool IsAdvance { get; set; }
}

public class SalaryDeduction
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateTime AppliedAt { get; set; }
    public long AmountQepik { get; set; }
    public string Note { get; set; } = "";
}

public class Expense
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public Factory Factory { get; set; } = null!;
    public ExpenseCategory Category { get; set; }
    public string Name { get; set; } = "";
    public decimal Quantity { get; set; }
    public long UnitPriceQepik { get; set; }
    public long TotalQepik { get; set; }
    public DateTime SpentAt { get; set; }
    public string Note { get; set; } = "";
}

public class CustomerDeal
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public Factory Factory { get; set; } = null!;
    public DateTime DealDate { get; set; }
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Fin { get; set; } = "";
    public string Serial { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string? InvoicePath { get; set; }
    public string? IdCardPath { get; set; }
    public long TotalQepik { get; set; }
    public long OfficialPaidQepik { get; set; }
    public long UnofficialPaidQepik { get; set; }
    public long GoodsValueQepik { get; set; }
    public long RemainingQepik { get; set; }
    public DateTime DueDate { get; set; }
    public bool ReminderSent { get; set; }
}

public class AuditLog
{
    public int Id { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Kind { get; set; } = "";
    public string Message { get; set; } = "";
}

public class StaffMember
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public string FullName { get; set; } = "";
    public string Title { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class StaffWithdrawal
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int StaffMemberId { get; set; }
    public StaffMember StaffMember { get; set; } = null!;
    public long AmountQepik { get; set; }
    public string Note { get; set; } = "";
    public DateTime TakenAt { get; set; }
}

public class Party
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Note { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public enum MaterialCategory
{
    Bottle = 1,
    Cap = 2,
    Capsule = 3,
    Box = 4,
    Label = 5,
    Excise = 6
}

public class RawStock
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public MaterialCategory Category { get; set; }
    public string Manufacturer { get; set; } = "";
    public string Name { get; set; } = "";
    public string BoxName { get; set; } = "";
    public decimal InnerCount { get; set; }
    public string Volume { get; set; } = "";
    public long UnitPriceQepik { get; set; }
    public decimal Qty { get; set; }
    public decimal MinQty { get; set; }
    public bool AlertSent { get; set; }
}

public enum StockMoveType { Receipt = 1, Issue = 2, Return = 3, Sale = 4, FinishedIn = 5, DebtUse = 6 }

public class StockMove
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int? StockId { get; set; }
    public RawStock? Stock { get; set; }
    public int? FinishedId { get; set; }
    public StockMoveType Type { get; set; }
    public decimal Qty { get; set; }
    public decimal DamageQty { get; set; }
    public decimal DamagePercent { get; set; }
    public decimal? UsedQty { get; set; }
    public DateTime At { get; set; }
    public string Note { get; set; } = "";
    public int? IssueMoveId { get; set; }
    public int? ProductionOrderId { get; set; }
}

public class WarehouseLoan
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int BorrowerPartyId { get; set; }
    public Party Borrower { get; set; } = null!;
    public int LenderPartyId { get; set; }
    public Party Lender { get; set; } = null!;
    public MaterialCategory Category { get; set; }
    public string MaterialName { get; set; } = "";
    public decimal Qty { get; set; }
    public decimal OpenQty { get; set; }
    public DateTime At { get; set; }
    public int? ProductionOrderId { get; set; }
}

public class ProductionOrder
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int PartyId { get; set; }
    public Party Party { get; set; } = null!;
    public string ProductName { get; set; } = "";
    public decimal OutputQty { get; set; }
    public DateTime At { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class FinishedStock
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public int PartyId { get; set; }
    public Party Party { get; set; } = null!;
    public string Name { get; set; } = "";
    public decimal Qty { get; set; }
}

public class PayablePayment
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public DateTime PaidAt { get; set; }
    public string SupplierName { get; set; } = "";
    public MaterialCategory Category { get; set; }
    public string ProductName { get; set; } = "";
    public decimal Qty { get; set; }
    public long UnitPriceQepik { get; set; }
    public long CashQepik { get; set; }
    public long BankQepik { get; set; }
    public string? ReceiptPath { get; set; }
    public string Note { get; set; } = "";
}

public enum BlendDrinkKind
{
    Cubus = 1,
    Araq = 2,
    Konyak = 3,
    Caxir = 4,
    Spirt = 5
}

public enum BlendSpiritMoveKind
{
    Receipt = 1,
    AraqUse = 2,
    Unexpected = 3,
    Adjust = 4
}

public class BlendSpiritStock
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public decimal Liter { get; set; }
    public decimal Ton { get; set; }
    public long? PriceQepik { get; set; }
    public decimal ScaleMaxTon { get; set; }
}

public class BlendDrink
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public BlendDrinkKind Kind { get; set; }
    public decimal? Liter { get; set; }
    public decimal? Ton { get; set; }
    public long? PriceQepik { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class BlendSpiritMove
{
    public int Id { get; set; }
    public int FactoryId { get; set; }
    public BlendSpiritMoveKind Kind { get; set; }
    public decimal Liter { get; set; }
    public decimal Ton { get; set; }
    public decimal BalanceLiter { get; set; }
    public decimal BalanceTon { get; set; }
    public string Reason { get; set; } = "";
    public int? DrinkId { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
