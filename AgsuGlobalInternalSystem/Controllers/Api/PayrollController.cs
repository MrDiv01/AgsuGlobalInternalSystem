using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/payroll")]
public class PayrollController(AppDbContext db) : FactoryApiController(db)
{
    public record AssignDto(int EmployeeId, int Year, int Month, string Mode, decimal SalaryAzn, int WorkedDays, bool HasAdvance, decimal AdvanceAzn);
    public record PayDto(int EmployeeId, DateTime PaidAt, decimal CashAzn, string? ProductName, decimal ProductQty, decimal ProductUnitAzn, string? Note);
    public record DeductDto(int EmployeeId, DateTime AppliedAt, decimal AmountAzn, string Note);

    [HttpGet]
    public Task<IActionResult> List(int? employeeId, DateTime? from, DateTime? to) => RequireFactory(async fid =>
    {
        var emps = await Db.Employees.Where(e => e.FactoryId == fid).ToListAsync();
        var ids = emps.Select(e => e.Id).ToList();
        if (employeeId is > 0) ids = ids.Where(i => i == employeeId).ToList();

        var assigns = await Db.SalaryAssignments.Where(a => a.FactoryId == fid && ids.Contains(a.EmployeeId)).ToListAsync();
        var pays = await Db.SalaryPayments.Where(p => p.FactoryId == fid && ids.Contains(p.EmployeeId)).ToListAsync();
        var deds = await Db.SalaryDeductions.Where(d => d.FactoryId == fid && ids.Contains(d.EmployeeId)).ToListAsync();

        if (from is not null)
        {
            pays = pays.Where(p => p.PaidAt.Date >= from.Value.Date).ToList();
            deds = deds.Where(d => d.AppliedAt.Date >= from.Value.Date).ToList();
        }
        if (to is not null)
        {
            pays = pays.Where(p => p.PaidAt.Date <= to.Value.Date).ToList();
            deds = deds.Where(d => d.AppliedAt.Date <= to.Value.Date).ToList();
        }

        var now = DateTime.Now;
        var rows = emps.Where(e => ids.Contains(e.Id)).Select(e =>
        {
            var a = assigns.Where(x => x.EmployeeId == e.Id).OrderByDescending(x => x.Year).ThenByDescending(x => x.Month).FirstOrDefault()
                    ?? assigns.FirstOrDefault(x => x.EmployeeId == e.Id && x.Year == now.Year && x.Month == now.Month);
            var p = pays.Where(x => x.EmployeeId == e.Id).ToList();
            var d = deds.Where(x => x.EmployeeId == e.Id).ToList();
            var snap = LedgerCalculator.Payroll(
                a?.AssignedQepik ?? 0,
                a?.AdvanceQepik ?? 0,
                d.Sum(x => x.AmountQepik),
                p.Sum(x => x.CashQepik),
                p.Sum(x => x.InKindQepik));
            return new
            {
                employeeId = e.Id,
                fullName = $"{e.LastName} {e.FirstName} {e.FatherName}",
                mode = a?.Mode.ToString(),
                year = a?.Year,
                month = a?.Month,
                assignedAzn = Money.FromQepik(snap.AssignedQepik).ToAznString(),
                advanceAzn = Money.FromQepik(snap.AdvanceQepik).ToAznString(),
                deductionsAzn = Money.FromQepik(snap.DeductionsQepik).ToAznString(),
                cashAzn = Money.FromQepik(snap.CashPaidQepik).ToAznString(),
                inKindAzn = Money.FromQepik(snap.InKindQepik).ToAznString(),
                paidAzn = Money.FromQepik(snap.PaidQepik).ToAznString(),
                netAzn = Money.FromQepik(snap.NetQepik).ToAznString(),
                remainingAzn = Money.FromQepik(snap.RemainingQepik).ToAznString(),
                assignedQepik = snap.AssignedQepik,
                remainingQepik = snap.RemainingQepik
            };
        }).ToList();

        var totals = new
        {
            assignedAzn = Money.FromQepik(rows.Sum(r => r.assignedQepik)).ToAznString(),
            paidAzn = Money.FromQepik(pays.Sum(p => p.CashQepik + p.InKindQepik) + assigns.Where(a => ids.Contains(a.EmployeeId)).Sum(a => a.AdvanceQepik)).ToAznString(),
            deductionsAzn = Money.FromQepik(deds.Sum(d => d.AmountQepik)).ToAznString()
        };
        return Ok(new { rows, totals });
    });

    [HttpGet("{employeeId:int}/history")]
    public Task<IActionResult> History(int employeeId) => RequireFactory(async fid =>
    {
        var e = await Db.Employees.FirstOrDefaultAsync(x => x.Id == employeeId && x.FactoryId == fid);
        if (e is null) return NotFound();
        var assigns = await Db.SalaryAssignments.Where(a => a.EmployeeId == employeeId && a.FactoryId == fid)
            .OrderByDescending(a => a.Year).ThenByDescending(a => a.Month).ToListAsync();
        var pays = await Db.SalaryPayments.Where(p => p.EmployeeId == employeeId && p.FactoryId == fid)
            .OrderByDescending(p => p.PaidAt).ToListAsync();
        var deds = await Db.SalaryDeductions.Where(d => d.EmployeeId == employeeId && d.FactoryId == fid)
            .OrderByDescending(d => d.AppliedAt).ToListAsync();

        return Ok(new
        {
            employee = new { e.Id, fullName = $"{e.LastName} {e.FirstName} {e.FatherName}" },
            assignments = assigns.Select(a => new
            {
                a.Id, a.Year, a.Month, mode = a.Mode.ToString(),
                assignedAzn = Money.FromQepik(a.AssignedQepik).ToAznString(),
                hasAdvance = a.HasAdvance,
                advanceAzn = Money.FromQepik(a.AdvanceQepik).ToAznString()
            }),
            payments = pays.Select(p => new
            {
                p.Id, paidAt = p.PaidAt.ToString("yyyy-MM-dd"),
                cashAzn = Money.FromQepik(p.CashQepik).ToAznString(),
                p.ProductName, productQty = p.ProductQty,
                productUnitAzn = Money.FromQepik(p.ProductUnitQepik).ToAznString(),
                inKindAzn = Money.FromQepik(p.InKindQepik).ToAznString(),
                p.Note
            }),
            deductions = deds.Select(d => new
            {
                d.Id, appliedAt = d.AppliedAt.ToString("yyyy-MM-dd"),
                amountAzn = Money.FromQepik(d.AmountQepik).ToAznString(),
                d.Note
            })
        });
    });

    [HttpPost("assign")]
    public Task<IActionResult> Assign(AssignDto dto) => RequireFactory(async fid =>
    {
        if (!await Db.Employees.AnyAsync(e => e.Id == dto.EmployeeId && e.FactoryId == fid))
            return BadRequest(new { message = "İşçi tapılmadı." });
        if (dto.Month is < 1 or > 12) return BadRequest(new { message = "Ay yanlışdır." });

        var mode = dto.Mode == "Daily" ? PayMode.Daily : PayMode.Monthly;
        long assigned;
        long daily = 0;
        if (mode == PayMode.Daily)
        {
            daily = Money.FromAzn(dto.SalaryAzn).Qepik;
            assigned = LedgerCalculator.DailyAssigned(daily, dto.WorkedDays);
        }
        else assigned = Money.FromAzn(dto.SalaryAzn).Qepik;

        long adv = 0;
        if (dto.HasAdvance) adv = Money.FromAzn(dto.AdvanceAzn).Qepik;

        var existing = await Db.SalaryAssignments.FirstOrDefaultAsync(a =>
            a.FactoryId == fid && a.EmployeeId == dto.EmployeeId && a.Year == dto.Year && a.Month == dto.Month);
        if (existing is null)
        {
            existing = new SalaryAssignment { FactoryId = fid, EmployeeId = dto.EmployeeId };
            Db.SalaryAssignments.Add(existing);
        }
        existing.Year = dto.Year;
        existing.Month = dto.Month;
        existing.Mode = mode;
        existing.DailyRateQepik = daily;
        existing.WorkedDays = dto.WorkedDays;
        existing.AssignedQepik = assigned;
        existing.HasAdvance = dto.HasAdvance;
        existing.AdvanceQepik = adv;
        await Db.SaveChangesAsync();
        return Ok(new { existing.Id, assignedAzn = Money.FromQepik(assigned).ToAznString() });
    });

    [HttpPost("pay")]
    public Task<IActionResult> Pay(PayDto dto) => RequireFactory(async fid =>
    {
        if (!await Db.Employees.AnyAsync(e => e.Id == dto.EmployeeId && e.FactoryId == fid))
            return BadRequest(new { message = "İşçi tapılmadı." });
        var cash = Money.FromAzn(dto.CashAzn).Qepik;
        var unit = Money.FromAzn(dto.ProductUnitAzn).Qepik;
        var inKind = LedgerCalculator.LineTotal(unit, dto.ProductQty);
        if (cash == 0 && inKind == 0) return BadRequest(new { message = "Nağd və ya məhsul ödənişi daxil edin." });

        Db.SalaryPayments.Add(new SalaryPayment
        {
            FactoryId = fid,
            EmployeeId = dto.EmployeeId,
            PaidAt = dto.PaidAt.Date,
            CashQepik = cash,
            ProductName = dto.ProductName?.Trim() ?? "",
            ProductQty = dto.ProductQty,
            ProductUnitQepik = unit,
            InKindQepik = inKind,
            Note = dto.Note?.Trim() ?? ""
        });
        await Db.SaveChangesAsync();
        return Ok(new
        {
            cashAzn = Money.FromQepik(cash).ToAznString(),
            inKindAzn = Money.FromQepik(inKind).ToAznString()
        });
    });

    [HttpPost("deduct")]
    public Task<IActionResult> Deduct(DeductDto dto) => RequireFactory(async fid =>
    {
        if (string.IsNullOrWhiteSpace(dto.Note)) return BadRequest(new { message = "Kəsim səbəbi məcburidir." });
        var amt = Money.FromAzn(dto.AmountAzn).Qepik;
        if (amt <= 0) return BadRequest(new { message = "Kəsim məbləği 0-dan böyük olmalıdır." });
        if (!await Db.Employees.AnyAsync(e => e.Id == dto.EmployeeId && e.FactoryId == fid))
            return BadRequest(new { message = "İşçi tapılmadı." });
        Db.SalaryDeductions.Add(new SalaryDeduction
        {
            FactoryId = fid,
            EmployeeId = dto.EmployeeId,
            AppliedAt = dto.AppliedAt.Date,
            AmountQepik = amt,
            Note = dto.Note.Trim()
        });
        await Db.SaveChangesAsync();
        return Ok(new { amountAzn = Money.FromQepik(amt).ToAznString() });
    });
}
