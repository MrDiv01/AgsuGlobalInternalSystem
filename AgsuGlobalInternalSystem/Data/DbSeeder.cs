using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync()) return;

        var hasher = new PasswordHasher<AppUser>();
        var f1 = new Factory { Name = "Ağsu Zavodu", Code = "AGSU-1", IsActive = true };
        var f2 = new Factory { Name = "Qablaşdırma Filialı", Code = "AGSU-2", IsActive = true };
        db.Factories.AddRange(f1, f2);
        await db.SaveChangesAsync();

        var admin = new AppUser { Email = "admin@agsuglobal.az", Role = UserRole.Admin, IsActive = true };
        admin.PasswordHash = hasher.HashPassword(admin, "Admin@123");
        var op = new AppUser { Email = "operator@agsuglobal.az", Role = UserRole.Operator, IsActive = true };
        op.PasswordHash = hasher.HashPassword(op, "Operator@123");
        db.Users.AddRange(admin, op);
        await db.SaveChangesAsync();
        db.UserFactories.AddRange(
            new UserFactory { UserId = admin.Id, FactoryId = f1.Id },
            new UserFactory { UserId = admin.Id, FactoryId = f2.Id },
            new UserFactory { UserId = op.Id, FactoryId = f1.Id });

        var nurlan = new Employee
        {
            FactoryId = f1.Id, FirstName = "Nurlan", LastName = "Məmmədov", FatherName = "Elçin",
            Fin = "1ABCDE2", SerialNumber = "AA1234567", Phone = "+994501112233",
            HireDate = new DateTime(2024, 3, 1)
        };
        db.Employees.AddRange(nurlan, new Employee
        {
            FactoryId = f1.Id, FirstName = "Leyla", LastName = "Hüseynova", FatherName = "Rauf",
            Fin = "7XYZAB9", SerialNumber = "AZE998877", Phone = "+994557778899",
            HireDate = new DateTime(2025, 1, 15)
        });

        var anar = new Party { FactoryId = f1.Id, Name = "Anar", Phone = "+994501000001" };
        var memmed = new Party { FactoryId = f1.Id, Name = "Məmməd", Phone = "+994501000002" };
        db.Parties.AddRange(anar, memmed);
        db.StaffMembers.Add(new StaffMember { FactoryId = f1.Id, FullName = "Rəşad Əliyev", Title = "Direktor" });
        await db.SaveChangesAsync();

        db.RawStocks.AddRange(
            new RawStock
            {
                FactoryId = f1.Id, PartyId = anar.Id, Category = MaterialCategory.Box,
                Manufacturer = "AgsuPack", Name = "Araq qutusu", BoxName = "Araq qutusu",
                InnerCount = 6, Volume = "0.5L", UnitPriceQepik = Money.FromAzn(4.50m).Qepik,
                Qty = 4, MinQty = 2
            },
            new RawStock
            {
                FactoryId = f1.Id, PartyId = memmed.Id, Category = MaterialCategory.Box,
                Manufacturer = "AgsuPack", Name = "Araq qutusu", BoxName = "Araq qutusu",
                InnerCount = 6, Volume = "0.5L", UnitPriceQepik = Money.FromAzn(4.50m).Qepik,
                Qty = 10, MinQty = 2
            },
            new RawStock
            {
                FactoryId = f1.Id, PartyId = anar.Id, Category = MaterialCategory.Bottle,
                Manufacturer = "GlassAZ", Name = "0.5 şüşə", Volume = "0.5L",
                UnitPriceQepik = Money.FromAzn(0.35m).Qepik, Qty = 200, MinQty = 50
            },
            new RawStock
            {
                FactoryId = f1.Id, PartyId = anar.Id, Category = MaterialCategory.Cap,
                Manufacturer = "CapPro", Name = "Qapaq standart", Volume = "28mm",
                UnitPriceQepik = Money.FromAzn(0.08m).Qepik, Qty = 180, MinQty = 40
            });

        var now = DateTime.Today;
        db.SalaryAssignments.Add(new SalaryAssignment
        {
            FactoryId = f1.Id, EmployeeId = nurlan.Id, Year = now.Year, Month = now.Month,
            Mode = PayMode.Monthly, AssignedQepik = Money.FromAzn(500m).Qepik
        });
        await db.SaveChangesAsync();
    }
}
