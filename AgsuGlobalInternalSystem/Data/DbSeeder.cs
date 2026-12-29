using AgsuGlobalInternalSystem.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync()) return;

        var hasher = new PasswordHasher<AppUser>();
        var f1 = new Factory { Name = "Agsu", Code = "AGSU", IsActive = true };
        var f2 = new Factory { Name = "Xankendi", Code = "XANKENDI", IsActive = true };
        db.Factories.AddRange(f1, f2);
        await db.SaveChangesAsync();

        var admin = new AppUser { Email = "agsummc@gmail.com", Role = UserRole.Admin, IsActive = true };
        admin.PasswordHash = hasher.HashPassword(admin, "agsummc1");
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        db.UserFactories.AddRange(
            new UserFactory { UserId = admin.Id, FactoryId = f1.Id },
            new UserFactory { UserId = admin.Id, FactoryId = f2.Id });
        await db.SaveChangesAsync();
    }

    public static async Task CollapseSalaryAssignmentsAsync(AppDbContext db)
    {
        var all = await db.SalaryAssignments.ToListAsync();
        var extra = all.GroupBy(a => new { a.FactoryId, a.EmployeeId })
            .SelectMany(g => g.OrderByDescending(x => x.Year).ThenByDescending(x => x.Month).Skip(1))
            .ToList();
        if (extra.Count > 0)
        {
            db.SalaryAssignments.RemoveRange(extra);
            await db.SaveChangesAsync();
        }

        await db.Database.ExecuteSqlRawAsync("""
            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalaryAssignments_FactoryId_EmployeeId_Year_Month' AND object_id = OBJECT_ID('SalaryAssignments'))
                DROP INDEX IX_SalaryAssignments_FactoryId_EmployeeId_Year_Month ON SalaryAssignments;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalaryAssignments_FactoryId_EmployeeId' AND object_id = OBJECT_ID('SalaryAssignments'))
                CREATE UNIQUE INDEX IX_SalaryAssignments_FactoryId_EmployeeId ON SalaryAssignments (FactoryId, EmployeeId);
            """);
    }

    public static async Task MigrateAssignmentAdvancesAsync(AppDbContext db)
    {
        var leftover = await db.SalaryAssignments.Where(a => a.AdvanceQepik > 0).ToListAsync();
        if (leftover.Count == 0) return;
        foreach (var a in leftover)
        {
            db.SalaryPayments.Add(new SalaryPayment
            {
                FactoryId = a.FactoryId,
                EmployeeId = a.EmployeeId,
                PaidAt = new DateTime(a.Year, a.Month, Math.Min(28, DateTime.DaysInMonth(a.Year, a.Month))),
                CashQepik = a.AdvanceQepik,
                IsAdvance = true,
                Note = "Avans"
            });
            a.AdvanceQepik = 0;
            a.HasAdvance = false;
        }
        await db.SaveChangesAsync();
    }
}
