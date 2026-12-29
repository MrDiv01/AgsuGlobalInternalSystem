using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using AgsuGlobalInternalSystem.Finance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/payroll")]
public class PayrollController(AppDbContext db) : FactoryApiController(db)
{
    public record AssignDto(int EmployeeId, string Mode, decimal SalaryAzn, int WorkedDays, bool HasAdvance, decimal AdvanceAzn, int Year = 0, int Month = 0);
    public record PayDto(int EmployeeId, DateTime PaidAt, decimal CashAzn, string? ProductName, decimal ProductQty, decimal ProductUnitAzn, string? Note, bool IsAdvance, bool IsNewMonth = false);
    public record DeductDto(int EmployeeId, DateTime AppliedAt, decimal AmountAzn, string Note);

    [HttpGet]
    public Task<IActionResult> List(int? employeeId, int? year, int? month, DateTime? from, DateTime? to) => RequireFactory(async fid =>
    {
        var (y, m) = ResolveMonth(year, month, from);
        var (py, pm) = PrevMonth(y, m);
        var emps = await Db.Employees.Where(e => e.FactoryId == fid).ToListAsync();
        var ids = emps.Select(e => e.Id).ToList();
        if (employeeId is > 0) ids = ids.Where(i => i == employeeId).ToList();

        var assigns = await Db.SalaryAssignments.Where(a => a.FactoryId == fid && ids.Contains(a.EmployeeId)).ToListAsync();
        var pays = await Db.SalaryPayments.Where(p => p.FactoryId == fid && ids.Contains(p.EmployeeId)).ToListAsync();
        var deds = await Db.SalaryDeductions.Where(d => d.FactoryId == fid && ids.Contains(d.EmployeeId)).ToListAsync();

        if (from is not null && year is null && month is null)
        {
            pays = pays.Where(p => p.PaidAt.Date >= from.Value.Date).ToList();
            deds = deds.Where(d => d.AppliedAt.Date >= from.Value.Date).ToList();
        }
        if (to is not null && year is null && month is null)
        {
            pays = pays.Where(p => p.PaidAt.Date <= to.Value.Date).ToList();
            deds = deds.Where(d => d.AppliedAt.Date <= to.Value.Date).ToList();
        }

        var monthPays = pays.Where(p => InMonth(p.PaidAt, y, m)).ToList();
        var monthDeds = deds.Where(d => InMonth(d.AppliedAt, y, m)).ToList();

        var rows = emps.Where(e => ids.Contains(e.Id)).Select(e =>
        {
            var a = assigns.Where(x => x.EmployeeId == e.Id).OrderByDescending(x => x.Year).ThenByDescending(x => x.Month).FirstOrDefault();
            var fig = MonthFigures(a, e.HireDate, pays.Where(x => x.EmployeeId == e.Id), deds.Where(x => x.EmployeeId == e.Id), y, m);
            var prev = MonthFigures(a, e.HireDate, pays.Where(x => x.EmployeeId == e.Id), deds.Where(x => x.EmployeeId == e.Id), py, pm);
            var snap = fig.Snap;
            return new
            {
                employeeId = e.Id,
                fullName = $"{e.LastName} {e.FirstName} {e.FatherName}",
                mode = a?.Mode.ToString(),
                year = y,
                month = m,
                assignedAzn = Money.FromQepik(snap.AssignedQepik).ToAznString(),
                advanceAzn = Money.FromQepik(fig.PayAdv + fig.LegacyAdv).ToAznString(),
                deductionsAzn = Money.FromQepik(snap.DeductionsQepik).ToAznString(),
                cashAzn = Money.FromQepik(fig.PayCash).ToAznString(),
                inKindAzn = Money.FromQepik(fig.KindAll).ToAznString(),
                paidAzn = Money.FromQepik(snap.PaidQepik).ToAznString(),
                netAzn = Money.FromQepik(snap.NetQepik).ToAznString(),
                remainingAzn = Money.FromQepik(snap.RemainingQepik).ToAznString(),
                assignedQepik = snap.AssignedQepik,
                remainingQepik = snap.RemainingQepik,
                prevYear = py,
                prevMonth = pm,
                prevRemainingAzn = Money.FromQepik(prev.Snap.RemainingQepik).ToAznString(),
                prevRemainingQepik = prev.Snap.RemainingQepik,
                hasAssignment = a is not null,
                assignmentId = a?.Id,
                workedDays = a?.WorkedDays ?? 0,
                salaryAzn = Money.FromQepik(a is null ? 0 : a.Mode == PayMode.Daily ? a.DailyRateQepik : a.AssignedQepik).ToAznString(),
                periodStart = a is null ? null : a.PeriodStart.ToString("yyyy-MM-dd")
            };
        }).ToList();

        var cashQ = monthPays.Where(p => !p.IsAdvance).Sum(p => p.CashQepik);
        var advQ = monthPays.Where(p => p.IsAdvance).Sum(p => p.CashQepik);
        var kindQ = monthPays.Sum(p => p.InKindQepik);
        var totals = new
        {
            assignedAzn = Money.FromQepik(rows.Sum(r => r.assignedQepik)).ToAznString(),
            cashAzn = Money.FromQepik(cashQ).ToAznString(),
            advanceAzn = Money.FromQepik(advQ).ToAznString(),
            inKindAzn = Money.FromQepik(kindQ).ToAznString(),
            paidAzn = Money.FromQepik(cashQ + advQ + kindQ).ToAznString(),
            deductionsAzn = Money.FromQepik(monthDeds.Sum(d => d.AmountQepik)).ToAznString(),
            remainingAzn = Money.FromQepik(rows.Sum(r => r.remainingQepik)).ToAznString()
        };
        var prevUnpaid = rows
            .Where(r => r.hasAssignment && r.prevRemainingQepik > 0)
            .Select(r => new { r.employeeId, r.fullName, remainingAzn = r.prevRemainingAzn, year = py, month = pm })
            .ToList();
        return Ok(new { year = y, month = m, rows, totals, prevUnpaid });
    });

    [HttpGet("due")]
    public Task<IActionResult> Due(int employeeId, DateTime at) => RequireFactory(async fid =>
    {
        var e = await Db.Employees.FirstOrDefaultAsync(x => x.Id == employeeId && x.FactoryId == fid);
        if (e is null) return NotFound(new { message = "İşçi tapılmadı." });
        var a = await Db.SalaryAssignments.FirstOrDefaultAsync(x => x.FactoryId == fid && x.EmployeeId == employeeId);
        if (a is null) return BadRequest(new { message = "Əvvəlcə maaş təyin edin." });
        var pays = await Db.SalaryPayments.Where(p => p.FactoryId == fid && p.EmployeeId == employeeId).ToListAsync();
        var deds = await Db.SalaryDeductions.Where(d => d.FactoryId == fid && d.EmployeeId == employeeId).ToListAsync();
        var y = at.Year;
        var m = at.Month;
        var (py, pm) = PrevMonth(y, m);
        var fig = MonthFigures(a, e.HireDate, pays, deds, y, m);
        var prev = MonthFigures(a, e.HireDate, pays, deds, py, pm);
        return Ok(new
        {
            employeeId,
            fullName = $"{e.LastName} {e.FirstName} {e.FatherName}",
            year = y,
            month = m,
            assignedAzn = Money.FromQepik(fig.Snap.AssignedQepik).ToAznString(),
            assignedQepik = fig.Snap.AssignedQepik,
            remainingAzn = Money.FromQepik(fig.Snap.RemainingQepik).ToAznString(),
            remainingQepik = fig.Snap.RemainingQepik,
            paidAzn = Money.FromQepik(fig.Snap.PaidQepik).ToAznString(),
            deductionsAzn = Money.FromQepik(fig.Snap.DeductionsQepik).ToAznString(),
            prevYear = py,
            prevMonth = pm,
            prevRemainingAzn = Money.FromQepik(prev.Snap.RemainingQepik).ToAznString(),
            prevRemainingQepik = prev.Snap.RemainingQepik
        });
    });

    [HttpGet("{employeeId:int}/history")]
    public Task<IActionResult> History(int employeeId, int? year, int? month) => RequireFactory(async fid =>
    {
        var e = await Db.Employees.FirstOrDefaultAsync(x => x.Id == employeeId && x.FactoryId == fid);
        if (e is null) return NotFound();
        var assigns = await Db.SalaryAssignments.Where(a => a.EmployeeId == employeeId && a.FactoryId == fid)
            .OrderByDescending(a => a.Year).ThenByDescending(a => a.Month).ToListAsync();
        var pays = await Db.SalaryPayments.Where(p => p.EmployeeId == employeeId && p.FactoryId == fid)
            .OrderByDescending(p => p.PaidAt).ToListAsync();
        var deds = await Db.SalaryDeductions.Where(d => d.EmployeeId == employeeId && d.FactoryId == fid)
            .OrderByDescending(d => d.AppliedAt).ToListAsync();

        var latest = assigns.FirstOrDefault();
        var (y, m) = ResolveMonth(year, month, null);
        var fig = MonthFigures(latest, e.HireDate, pays, deds, y, m);
        var snap = fig.Snap;

        return Ok(new
        {
            employee = new { e.Id, fullName = $"{e.LastName} {e.FirstName} {e.FatherName}" },
            year = y,
            month = m,
            summary = new
            {
                assignedAzn = Money.FromQepik(snap.AssignedQepik).ToAznString(),
                cashAzn = Money.FromQepik(fig.PayCash).ToAznString(),
                advanceAzn = Money.FromQepik(fig.PayAdv + fig.LegacyAdv).ToAznString(),
                inKindAzn = Money.FromQepik(snap.InKindQepik).ToAznString(),
                paidAzn = Money.FromQepik(snap.PaidQepik).ToAznString(),
                deductionsAzn = Money.FromQepik(snap.DeductionsQepik).ToAznString(),
                remainingAzn = Money.FromQepik(snap.RemainingQepik).ToAznString(),
                remainingQepik = snap.RemainingQepik,
                periodStart = latest is null ? null : latest.PeriodStart.ToString("yyyy-MM-dd")
            },
            assignments = assigns.Select(a => new
            {
                a.Id, a.Year, a.Month, mode = a.Mode.ToString(),
                a.WorkedDays,
                assignedAzn = Money.FromQepik(a.AssignedQepik).ToAznString(),
                salaryAzn = Money.FromQepik(a.AssignedQepik).ToAznString(),
                dailyRateAzn = Money.FromQepik(a.DailyRateQepik).ToAznString(),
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
                p.Note,
                isAdvance = p.IsAdvance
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
        var emp = await Db.Employees.FirstOrDefaultAsync(e => e.Id == dto.EmployeeId && e.FactoryId == fid);
        if (emp is null)
            return BadRequest(new { message = "İşçi tapılmadı." });

        var (mode, assigned, daily) = AssignedFrom(dto);

        var existing = await Db.SalaryAssignments.FirstOrDefaultAsync(a =>
            a.FactoryId == fid && a.EmployeeId == dto.EmployeeId);
        if (existing is null)
        {
            var today = DateTime.Today;
            existing = new SalaryAssignment
            {
                FactoryId = fid,
                EmployeeId = dto.EmployeeId,
                Year = today.Year,
                Month = today.Month,
                PeriodStart = SalaryStartOnAssign(emp.HireDate, today)
            };
            Db.SalaryAssignments.Add(existing);
        }
        existing.Mode = mode;
        existing.DailyRateQepik = daily;
        existing.WorkedDays = mode == PayMode.Daily ? Math.Max(dto.WorkedDays, 1) : 0;
        existing.AssignedQepik = assigned;
        await Db.SaveChangesAsync();
        return Ok(new { existing.Id, assignedAzn = Money.FromQepik(assigned).ToAznString() });
    });

    [HttpPut("assignments/{id:int}")]
    public Task<IActionResult> UpdateAssign(int id, AssignDto dto) => RequireFactory(async fid =>
    {
        var existing = await Db.SalaryAssignments.FirstOrDefaultAsync(a => a.Id == id && a.FactoryId == fid);
        if (existing is null) return NotFound(new { message = "Maaş tapılmadı." });

        var (mode, assigned, daily) = AssignedFrom(dto);

        existing.Mode = mode;
        existing.DailyRateQepik = daily;
        existing.WorkedDays = mode == PayMode.Daily ? Math.Max(dto.WorkedDays, 1) : 0;
        existing.AssignedQepik = assigned;
        await Db.SaveChangesAsync();
        return Ok(new { existing.Id, assignedAzn = Money.FromQepik(assigned).ToAznString() });
    });

    [HttpDelete("assignments/{id:int}")]
    public Task<IActionResult> DeleteAssign(int id) => RequireFactory(async fid =>
    {
        var row = await Db.SalaryAssignments.FirstOrDefaultAsync(a => a.Id == id && a.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Maaş tapılmadı." });
        Db.SalaryAssignments.Remove(row);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });

    [HttpPost("pay")]
    public Task<IActionResult> Pay(PayDto dto) => RequireFactory(async fid =>
    {
        if (!await Db.Employees.AnyAsync(e => e.Id == dto.EmployeeId && e.FactoryId == fid))
            return BadRequest(new { message = "İşçi tapılmadı." });
        var assignment = await Db.SalaryAssignments.FirstOrDefaultAsync(a => a.FactoryId == fid && a.EmployeeId == dto.EmployeeId);
        if (assignment is null) return BadRequest(new { message = "Əvvəlcə maaş təyin edin." });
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
            Note = dto.Note?.Trim() ?? "",
            IsAdvance = dto.IsAdvance
        });
        await Db.SaveChangesAsync();
        var pays = await Db.SalaryPayments.Where(p => p.FactoryId == fid && p.EmployeeId == dto.EmployeeId).ToListAsync();
        var deds = await Db.SalaryDeductions.Where(d => d.FactoryId == fid && d.EmployeeId == dto.EmployeeId).ToListAsync();
        var hired = await Db.Employees.Where(e => e.Id == dto.EmployeeId && e.FactoryId == fid).Select(e => e.HireDate).FirstAsync();
        var fig = MonthFigures(assignment, hired, pays, deds, dto.PaidAt.Year, dto.PaidAt.Month);
        return Ok(new
        {
            cashAzn = Money.FromQepik(cash).ToAznString(),
            inKindAzn = Money.FromQepik(inKind).ToAznString(),
            year = dto.PaidAt.Year,
            month = dto.PaidAt.Month,
            remainingAzn = Money.FromQepik(fig.Snap.RemainingQepik).ToAznString(),
            remainingQepik = fig.Snap.RemainingQepik
        });
    });

    [HttpPut("payments/{id:int}")]
    public Task<IActionResult> UpdatePay(int id, PayDto dto) => RequireFactory(async fid =>
    {
        var row = await Db.SalaryPayments.FirstOrDefaultAsync(p => p.Id == id && p.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Ödəniş tapılmadı." });
        var cash = Money.FromAzn(dto.CashAzn).Qepik;
        var unit = Money.FromAzn(dto.ProductUnitAzn).Qepik;
        var inKind = LedgerCalculator.LineTotal(unit, dto.ProductQty);
        if (cash == 0 && inKind == 0) return BadRequest(new { message = "Nağd və ya məhsul ödənişi daxil edin." });
        row.PaidAt = dto.PaidAt.Date;
        row.CashQepik = cash;
        row.ProductName = dto.ProductName?.Trim() ?? "";
        row.ProductQty = dto.ProductQty;
        row.ProductUnitQepik = unit;
        row.InKindQepik = inKind;
        row.Note = dto.Note?.Trim() ?? "";
        row.IsAdvance = dto.IsAdvance;
        await Db.SaveChangesAsync();
        var assignment = await Db.SalaryAssignments.FirstOrDefaultAsync(a => a.FactoryId == fid && a.EmployeeId == row.EmployeeId);
        var pays = await Db.SalaryPayments.Where(p => p.FactoryId == fid && p.EmployeeId == row.EmployeeId).ToListAsync();
        var deds = await Db.SalaryDeductions.Where(d => d.FactoryId == fid && d.EmployeeId == row.EmployeeId).ToListAsync();
        var hired = await Db.Employees.Where(e => e.Id == row.EmployeeId && e.FactoryId == fid).Select(e => e.HireDate).FirstAsync();
        var fig = MonthFigures(assignment, hired, pays, deds, row.PaidAt.Year, row.PaidAt.Month);
        return Ok(new
        {
            cashAzn = Money.FromQepik(cash).ToAznString(),
            inKindAzn = Money.FromQepik(inKind).ToAznString(),
            remainingAzn = Money.FromQepik(fig.Snap.RemainingQepik).ToAznString()
        });
    });

    [HttpDelete("payments/{id:int}")]
    public Task<IActionResult> DeletePay(int id) => RequireFactory(async fid =>
    {
        var row = await Db.SalaryPayments.FirstOrDefaultAsync(p => p.Id == id && p.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Ödəniş tapılmadı." });
        Db.SalaryPayments.Remove(row);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });

    [HttpPost("deduct")]
    public Task<IActionResult> Deduct(DeductDto dto) => RequireFactory(async fid =>
    {
        if (string.IsNullOrWhiteSpace(dto.Note)) return BadRequest(new { message = "Kəsim səbəbi məcburidir." });
        var amt = Money.FromAzn(dto.AmountAzn).Qepik;
        if (amt <= 0) return BadRequest(new { message = "Kəsim məbləği 0-dan böyük olmalıdır." });
        if (!await Db.Employees.AnyAsync(e => e.Id == dto.EmployeeId && e.FactoryId == fid))
            return BadRequest(new { message = "İşçi tapılmadı." });
        var assignment = await Db.SalaryAssignments.FirstOrDefaultAsync(a => a.FactoryId == fid && a.EmployeeId == dto.EmployeeId);
        if (assignment is null) return BadRequest(new { message = "Əvvəlcə maaş təyin edin." });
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

    [HttpPut("deductions/{id:int}")]
    public Task<IActionResult> UpdateDeduct(int id, DeductDto dto) => RequireFactory(async fid =>
    {
        var row = await Db.SalaryDeductions.FirstOrDefaultAsync(d => d.Id == id && d.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Kəsim tapılmadı." });
        if (string.IsNullOrWhiteSpace(dto.Note)) return BadRequest(new { message = "Kəsim səbəbi məcburidir." });
        var amt = Money.FromAzn(dto.AmountAzn).Qepik;
        if (amt <= 0) return BadRequest(new { message = "Kəsim məbləği 0-dan böyük olmalıdır." });
        row.AppliedAt = dto.AppliedAt.Date;
        row.AmountQepik = amt;
        row.Note = dto.Note.Trim();
        await Db.SaveChangesAsync();
        return Ok(new { amountAzn = Money.FromQepik(amt).ToAznString() });
    });

    [HttpDelete("deductions/{id:int}")]
    public Task<IActionResult> DeleteDeduct(int id) => RequireFactory(async fid =>
    {
        var row = await Db.SalaryDeductions.FirstOrDefaultAsync(d => d.Id == id && d.FactoryId == fid);
        if (row is null) return NotFound(new { message = "Kəsim tapılmadı." });
        Db.SalaryDeductions.Remove(row);
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });

    private readonly record struct PeriodFig(PayrollSnapshot Snap, long PayAdv, long PayCash, long KindAll, long LegacyAdv);

    private static PeriodFig MonthFigures(SalaryAssignment? a, DateTime hireDate, IEnumerable<SalaryPayment> pays, IEnumerable<SalaryDeduction> deds, int year, int month)
    {
        var p = pays.Where(x => InMonth(x.PaidAt, year, month)).ToList();
        var d = deds.Where(x => InMonth(x.AppliedAt, year, month)).ToList();
        var payAdv = p.Where(x => x.IsAdvance).Sum(x => x.CashQepik);
        var payCash = p.Where(x => !x.IsAdvance).Sum(x => x.CashQepik);
        var kind = p.Sum(x => x.InKindQepik);
        var assigned = a is not null && SalaryApplies(a, hireDate, year, month) ? a.AssignedQepik : 0;
        var snap = LedgerCalculator.Payroll(
            assigned,
            0,
            d.Sum(x => x.AmountQepik),
            p.Sum(x => x.CashQepik),
            kind);
        return new PeriodFig(snap, payAdv, payCash, kind, 0);
    }

    private static bool SalaryApplies(SalaryAssignment a, DateTime hireDate, int year, int month)
    {
        var monthEnd = new DateTime(year, month, DateTime.DaysInMonth(year, month));
        if (hireDate.Date > monthEnd) return false;
        return SalaryStart(a, hireDate) <= monthEnd;
    }

    private static DateTime SalaryStart(SalaryAssignment a, DateTime hireDate)
    {
        DateTime start;
        if (a.PeriodStart.Year >= 2000)
            start = a.PeriodStart.Date;
        else if (a.Year >= 2000 && a.Month is >= 1 and <= 12)
            start = new DateTime(a.Year, a.Month, 1);
        else
            start = a.CreatedAt == default ? hireDate.Date : a.CreatedAt.Date;

        return hireDate.Date > start ? hireDate.Date : start;
    }

    private static DateTime SalaryStartOnAssign(DateTime hireDate, DateTime today)
    {
        var monthStart = new DateTime(today.Year, today.Month, 1);
        return hireDate.Date > monthStart ? hireDate.Date : monthStart;
    }

    private static bool InMonth(DateTime at, int year, int month) => at.Year == year && at.Month == month;

    private static (int Year, int Month) ResolveMonth(int? year, int? month, DateTime? from)
    {
        if (year is > 0 && month is >= 1 and <= 12) return (year.Value, month.Value);
        if (from is not null) return (from.Value.Year, from.Value.Month);
        var today = DateTime.Today;
        return (year is > 0 ? year.Value : today.Year, month is >= 1 and <= 12 ? month.Value : today.Month);
    }

    private static (int Year, int Month) PrevMonth(int year, int month) =>
        month == 1 ? (year - 1, 12) : (year, month - 1);

    private static (PayMode Mode, long Assigned, long Daily) AssignedFrom(AssignDto dto)
    {
        var mode = dto.Mode == "Daily" ? PayMode.Daily : PayMode.Monthly;
        if (mode == PayMode.Daily)
        {
            var daily = Money.FromAzn(dto.SalaryAzn).Qepik;
            var days = Math.Max(dto.WorkedDays, 1);
            return (mode, LedgerCalculator.DailyAssigned(daily, days), daily);
        }
        return (mode, Money.FromAzn(dto.SalaryAzn).Qepik, 0L);
    }
}
