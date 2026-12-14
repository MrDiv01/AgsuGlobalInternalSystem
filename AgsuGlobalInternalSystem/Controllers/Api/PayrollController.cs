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

        var rows = emps.Where(e => ids.Contains(e.Id)).Select(e =>
        {
            var a = assigns.Where(x => x.EmployeeId == e.Id).OrderByDescending(x => x.Year).ThenByDescending(x => x.Month).FirstOrDefault();
            var fig = PeriodFigures(a, pays.Where(x => x.EmployeeId == e.Id), deds.Where(x => x.EmployeeId == e.Id));
            var snap = fig.Snap;
            return new
            {
                employeeId = e.Id,
                fullName = $"{e.LastName} {e.FirstName} {e.FatherName}",
                mode = a?.Mode.ToString(),
                year = a?.Year,
                month = a?.Month,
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
                hasAssignment = a is not null,
                assignmentId = a?.Id,
                workedDays = a?.WorkedDays ?? 0,
                salaryAzn = Money.FromQepik(a is null ? 0 : a.Mode == PayMode.Daily ? a.DailyRateQepik : a.AssignedQepik).ToAznString(),
                periodStart = a is null ? null : a.PeriodStart.ToString("yyyy-MM-dd")
            };
        }).ToList();

        var cashQ = pays.Where(p => !p.IsAdvance).Sum(p => p.CashQepik);
        var advQ = pays.Where(p => p.IsAdvance).Sum(p => p.CashQepik)
                   + assigns.Where(a => ids.Contains(a.EmployeeId)).Sum(a => a.AdvanceQepik);
        var kindQ = pays.Sum(p => p.InKindQepik);
        var totals = new
        {
            assignedAzn = Money.FromQepik(rows.Sum(r => r.assignedQepik)).ToAznString(),
            cashAzn = Money.FromQepik(cashQ).ToAznString(),
            advanceAzn = Money.FromQepik(advQ).ToAznString(),
            inKindAzn = Money.FromQepik(kindQ).ToAznString(),
            paidAzn = Money.FromQepik(cashQ + advQ + kindQ).ToAznString(),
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

        var latest = assigns.FirstOrDefault();
        var fig = PeriodFigures(latest, pays, deds);
        var snap = fig.Snap;

        return Ok(new
        {
            employee = new { e.Id, fullName = $"{e.LastName} {e.FirstName} {e.FatherName}" },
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
        if (!await Db.Employees.AnyAsync(e => e.Id == dto.EmployeeId && e.FactoryId == fid))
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
                PeriodStart = new DateTime(1900, 1, 1)
            };
            Db.SalaryAssignments.Add(existing);
        }
        existing.Mode = mode;
        existing.DailyRateQepik = daily;
        existing.WorkedDays = mode == PayMode.Daily ? Math.Max(dto.WorkedDays, 1) : 0;
        existing.AssignedQepik = assigned;
        if (mode == PayMode.Daily) existing.PeriodStart = new DateTime(1900, 1, 1);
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
        if (mode == PayMode.Daily) existing.PeriodStart = new DateTime(1900, 1, 1);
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
        TouchPeriod(assignment, dto.PaidAt, dto.IsNewMonth && assignment.Mode == PayMode.Monthly);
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
        return Ok(new
        {
            cashAzn = Money.FromQepik(cash).ToAznString(),
            inKindAzn = Money.FromQepik(inKind).ToAznString()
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
        var assignment = await Db.SalaryAssignments.FirstOrDefaultAsync(a => a.FactoryId == fid && a.EmployeeId == row.EmployeeId);
        if (assignment is not null) TouchPeriod(assignment, dto.PaidAt, newPeriod: false);
        await Db.SaveChangesAsync();
        return Ok(new
        {
            cashAzn = Money.FromQepik(cash).ToAznString(),
            inKindAzn = Money.FromQepik(inKind).ToAznString()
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
        TouchPeriod(assignment, dto.AppliedAt, newPeriod: false);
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
        var assignment = await Db.SalaryAssignments.FirstOrDefaultAsync(a => a.FactoryId == fid && a.EmployeeId == row.EmployeeId);
        if (assignment is not null) TouchPeriod(assignment, dto.AppliedAt, newPeriod: false);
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

    private static PeriodFig PeriodFigures(SalaryAssignment? a, IEnumerable<SalaryPayment> pays, IEnumerable<SalaryDeduction> deds)
    {
        var from = a is null || a.PeriodStart.Year < 1901 ? DateTime.MinValue : a.PeriodStart.Date;
        var p = pays.Where(x => x.PaidAt.Date >= from).ToList();
        var d = deds.Where(x => x.AppliedAt.Date >= from).ToList();
        var payAdv = p.Where(x => x.IsAdvance).Sum(x => x.CashQepik);
        var payCash = p.Where(x => !x.IsAdvance).Sum(x => x.CashQepik);
        var kind = p.Sum(x => x.InKindQepik);
        var legacy = from.Year < 1901 ? a?.AdvanceQepik ?? 0 : 0;
        var snap = LedgerCalculator.Payroll(
            a?.AssignedQepik ?? 0,
            legacy,
            d.Sum(x => x.AmountQepik),
            p.Sum(x => x.CashQepik),
            kind);
        return new PeriodFig(snap, payAdv, payCash, kind, legacy);
    }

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

    private static void TouchPeriod(SalaryAssignment a, DateTime at, bool newPeriod)
    {
        var day = at.Date;
        if (newPeriod)
        {
            a.PeriodStart = day;
            a.AdvanceQepik = 0;
            a.HasAdvance = false;
            return;
        }
        if (a.PeriodStart.Year >= 1901 && day < a.PeriodStart.Date)
            a.PeriodStart = day;
    }
}
