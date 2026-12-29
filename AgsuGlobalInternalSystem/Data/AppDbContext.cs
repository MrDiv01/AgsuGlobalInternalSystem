using AgsuGlobalInternalSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Factory> Factories => Set<Factory>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserFactory> UserFactories => Set<UserFactory>();
    public DbSet<OtpCode> Otps => Set<OtpCode>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<SalaryAssignment> SalaryAssignments => Set<SalaryAssignment>();
    public DbSet<SalaryPayment> SalaryPayments => Set<SalaryPayment>();
    public DbSet<SalaryDeduction> SalaryDeductions => Set<SalaryDeduction>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<CustomerDeal> CustomerDeals => Set<CustomerDeal>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<StaffWithdrawal> StaffWithdrawals => Set<StaffWithdrawal>();
    public DbSet<Party> Parties => Set<Party>();
    public DbSet<RawStock> RawStocks => Set<RawStock>();
    public DbSet<StockMove> StockMoves => Set<StockMove>();
    public DbSet<WarehouseLoan> WarehouseLoans => Set<WarehouseLoan>();
    public DbSet<ProductionOrder> ProductionOrders => Set<ProductionOrder>();
    public DbSet<FinishedStock> FinishedStocks => Set<FinishedStock>();
    public DbSet<PayablePayment> PayablePayments => Set<PayablePayment>();
    public DbSet<BlendSpiritStock> BlendSpiritStocks => Set<BlendSpiritStock>();
    public DbSet<BlendDrink> BlendDrinks => Set<BlendDrink>();
    public DbSet<BlendSpiritMove> BlendSpiritMoves => Set<BlendSpiritMove>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Factory>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
        });

        b.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(180).IsRequired();
        });

        b.Entity<UserFactory>(e =>
        {
            e.HasKey(x => new { x.UserId, x.FactoryId });
            e.HasOne(x => x.User).WithMany(x => x.Factories).HasForeignKey(x => x.UserId);
            e.HasOne(x => x.Factory).WithMany().HasForeignKey(x => x.FactoryId);
        });

        b.Entity<Employee>(e =>
        {
            e.HasIndex(x => new { x.FactoryId, x.Fin }).IsUnique();
            e.Property(x => x.Fin).HasMaxLength(7).IsRequired();
            e.Property(x => x.FirstName).HasMaxLength(80).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(80).IsRequired();
            e.Property(x => x.FatherName).HasMaxLength(80).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        b.Entity<SalaryAssignment>(e =>
        {
            e.HasIndex(x => new { x.FactoryId, x.EmployeeId }).IsUnique();
        });

        b.Entity<Expense>().Property(x => x.Quantity).HasPrecision(18, 4);
        b.Entity<SalaryPayment>().Property(x => x.ProductQty).HasPrecision(18, 4);

        b.Entity<Party>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(180).IsRequired();
            e.HasIndex(x => new { x.FactoryId, x.Name });
        });

        b.Entity<RawStock>(e =>
        {
            e.Property(x => x.Qty).HasPrecision(18, 4);
            e.Property(x => x.MinQty).HasPrecision(18, 4);
            e.Property(x => x.InnerCount).HasPrecision(18, 4);
            e.HasIndex(x => new { x.FactoryId, x.PartyId, x.Category, x.Name, x.BoxName });
        });

        b.Entity<StockMove>(e =>
        {
            e.Property(x => x.Qty).HasPrecision(18, 4);
            e.Property(x => x.DamageQty).HasPrecision(18, 4);
            e.Property(x => x.DamagePercent).HasPrecision(18, 4);
            e.Property(x => x.UsedQty).HasPrecision(18, 4);
        });

        b.Entity<ProductionOrder>(e =>
        {
            e.Property(x => x.OutputQty).HasPrecision(18, 4);
            e.HasOne(x => x.Party).WithMany().HasForeignKey(x => x.PartyId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<WarehouseLoan>(e =>
        {
            e.Property(x => x.Qty).HasPrecision(18, 4);
            e.Property(x => x.OpenQty).HasPrecision(18, 4);
            e.HasOne(x => x.Borrower).WithMany().HasForeignKey(x => x.BorrowerPartyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Lender).WithMany().HasForeignKey(x => x.LenderPartyId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FinishedStock>(e =>
        {
            e.Property(x => x.Qty).HasPrecision(18, 4);
            e.HasIndex(x => new { x.FactoryId, x.PartyId, x.Name });
        });

        b.Entity<PayablePayment>(e =>
        {
            e.Property(x => x.Qty).HasPrecision(18, 4);
            e.Property(x => x.SupplierName).HasMaxLength(180).IsRequired();
            e.Property(x => x.ProductName).HasMaxLength(180).IsRequired();
            e.Property(x => x.ReceiptPath).HasMaxLength(260);
            e.Property(x => x.Note).HasMaxLength(400);
            e.HasIndex(x => new { x.FactoryId, x.PaidAt });
        });

        b.Entity<StaffWithdrawal>().HasOne(x => x.StaffMember).WithMany().HasForeignKey(x => x.StaffMemberId);
        b.Entity<FinishedStock>().HasOne(x => x.Party).WithMany().HasForeignKey(x => x.PartyId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<BlendSpiritStock>(e =>
        {
            e.HasIndex(x => x.FactoryId).IsUnique();
            e.Property(x => x.Liter).HasPrecision(18, 4);
            e.Property(x => x.Ton).HasPrecision(18, 4);
            e.Property(x => x.ScaleMaxTon).HasPrecision(18, 4);
        });
        b.Entity<BlendDrink>(e =>
        {
            e.Property(x => x.Liter).HasPrecision(18, 4);
            e.Property(x => x.Ton).HasPrecision(18, 4);
            e.HasIndex(x => new { x.FactoryId, x.At });
        });
        b.Entity<BlendSpiritMove>(e =>
        {
            e.Property(x => x.Liter).HasPrecision(18, 4);
            e.Property(x => x.Ton).HasPrecision(18, 4);
            e.Property(x => x.BalanceLiter).HasPrecision(18, 4);
            e.Property(x => x.BalanceTon).HasPrecision(18, 4);
            e.Property(x => x.Reason).HasMaxLength(400);
            e.HasIndex(x => new { x.FactoryId, x.At });
        });
    }
}
