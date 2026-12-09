using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgsuGlobalInternalSystem.Controllers.Api;

[Route("api/employees")]
public class EmployeesController(AppDbContext db) : FactoryApiController(db)
{
    public record EmpDto(int? Id, string FirstName, string LastName, string FatherName, string Fin, string SerialNumber, string Phone, DateTime HireDate);

    [HttpGet]
    public Task<IActionResult> List() => RequireFactory(async fid =>
    {
        var rows = await Db.Employees.Where(e => e.FactoryId == fid)
            .OrderBy(e => e.LastName).ThenBy(e => e.FirstName)
            .Select(e => new
            {
                e.Id,
                e.FirstName,
                e.LastName,
                e.FatherName,
                fullName = e.LastName + " " + e.FirstName + " " + e.FatherName,
                e.Fin,
                e.SerialNumber,
                e.Phone,
                hireDate = e.HireDate.ToString("yyyy-MM-dd")
            }).ToListAsync();
        return Ok(rows);
    });

    [HttpPost]
    public Task<IActionResult> Create(EmpDto dto) => RequireFactory(async fid =>
    {
        var err = Validate(dto);
        if (err is not null) return err;
        if (await Db.Employees.IgnoreQueryFilters().AnyAsync(e => e.FactoryId == fid && e.Fin == dto.Fin && !e.IsDeleted))
            return BadRequest(new { message = "Bu FİN kod artıq mövcuddur." });

        var e = new Employee
        {
            FactoryId = fid,
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            FatherName = dto.FatherName.Trim(),
            Fin = dto.Fin.Trim().ToUpperInvariant(),
            SerialNumber = dto.SerialNumber.Trim(),
            Phone = dto.Phone.Trim(),
            HireDate = dto.HireDate.Date
        };
        Db.Employees.Add(e);
        await Db.SaveChangesAsync();
        return Ok(new { e.Id });
    });

    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, EmpDto dto) => RequireFactory(async fid =>
    {
        var err = Validate(dto);
        if (err is not null) return err;
        var e = await Db.Employees.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (e is null) return NotFound();
        if (await Db.Employees.AnyAsync(x => x.FactoryId == fid && x.Fin == dto.Fin.Trim().ToUpperInvariant() && x.Id != id))
            return BadRequest(new { message = "Bu FİN kod artıq mövcuddur." });
        e.FirstName = dto.FirstName.Trim();
        e.LastName = dto.LastName.Trim();
        e.FatherName = dto.FatherName.Trim();
        e.Fin = dto.Fin.Trim().ToUpperInvariant();
        e.SerialNumber = dto.SerialNumber.Trim();
        e.Phone = dto.Phone.Trim();
        e.HireDate = dto.HireDate.Date;
        await Db.SaveChangesAsync();
        return Ok(new { e.Id });
    });

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id) => RequireFactory(async fid =>
    {
        var e = await Db.Employees.FirstOrDefaultAsync(x => x.Id == id && x.FactoryId == fid);
        if (e is null) return NotFound();
        e.IsDeleted = true;
        await Db.SaveChangesAsync();
        return Ok(new { ok = true });
    });

    private IActionResult? Validate(EmpDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.FirstName) || string.IsNullOrWhiteSpace(dto.LastName) || string.IsNullOrWhiteSpace(dto.FatherName))
            return BadRequest(new { message = "Ad, soyad və ata adı məcburidir." });
        var fin = (dto.Fin ?? "").Trim();
        if (fin.Length != 7) return BadRequest(new { message = "FİN kod dəqiq 7 simvol olmalıdır." });
        if (string.IsNullOrWhiteSpace(dto.SerialNumber) || string.IsNullOrWhiteSpace(dto.Phone))
            return BadRequest(new { message = "Seriya nömrəsi və əlaqə nömrəsi məcburidir." });
        return null;
    }
}
