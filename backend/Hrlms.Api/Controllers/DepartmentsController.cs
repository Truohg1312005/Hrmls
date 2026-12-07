using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class NameRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public int? ManagerId { get; set; }
}

[ApiController]
[Authorize]
[Route("api/departments")]
public class DepartmentsController(AppDbContext db) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var items = await db.Departments
            .OrderBy(d => d.Name)
            .Select(d => new
            {
                d.Id, d.Name, d.Description, d.ManagerId,
                managerName = d.Manager != null ? d.Manager.FullName : null,
                employeeCount = db.Employees.Count(e => e.DepartmentId == d.Id)
            }).ToListAsync();
        return base.Ok(items);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] NameRequest req)
    {
        var name = req.Name?.Trim() ?? "";
        if (name.Length == 0) return Fail("Vui lòng nhập tên");
        if (name.Length > 100) return Fail("Tên tối đa 100 ký tự");
        if (await db.Departments.AnyAsync(d => d.Name == name)) return Fail("Tên đã tồn tại");
        if (req.ManagerId != null && !await db.Employees.AnyAsync(e => e.Id == req.ManagerId))
            return Fail("Trưởng phòng không tồn tại");

        db.Departments.Add(new Department { Name = name, Description = req.Description?.Trim(), ManagerId = req.ManagerId });
        await db.SaveChangesAsync();
        return Ok("Đã thêm phòng ban");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] NameRequest req)
    {
        var d = await db.Departments.FindAsync(id);
        if (d == null) return NotFound(new { message = "Phòng ban không còn tồn tại" });
        var name = req.Name?.Trim() ?? "";
        if (name.Length == 0) return Fail("Vui lòng nhập tên");
        if (name.Length > 100) return Fail("Tên tối đa 100 ký tự");
        if (await db.Departments.AnyAsync(x => x.Name == name && x.Id != id)) return Fail("Tên đã tồn tại");
        if (req.ManagerId != null && !await db.Employees.AnyAsync(e => e.Id == req.ManagerId))
            return Fail("Trưởng phòng không tồn tại");

        d.Name = name;
        d.Description = req.Description?.Trim();
        d.ManagerId = req.ManagerId;
        d.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã cập nhật");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var d = await db.Departments.FindAsync(id);
        if (d == null) return NotFound(new { message = "Phòng ban không còn tồn tại" });
        var count = await db.Employees.CountAsync(e => e.DepartmentId == id);
        if (count > 0) return Fail($"Không thể xóa: phòng ban \"{d.Name}\" đang có {count} nhân viên");
        db.Departments.Remove(d);
        await db.SaveChangesAsync();
        return Ok("Đã xóa");
    }
}

[ApiController]
[Authorize]
[Route("api/positions")]
public class PositionsController(AppDbContext db) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var items = await db.Positions
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, employeeCount = db.Employees.Count(e => e.PositionId == p.Id) })
            .ToListAsync();
        return base.Ok(items);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] NameRequest req)
    {
        var name = req.Name?.Trim() ?? "";
        if (name.Length == 0) return Fail("Vui lòng nhập tên");
        if (name.Length > 100) return Fail("Tên tối đa 100 ký tự");
        if (await db.Positions.AnyAsync(p => p.Name == name)) return Fail("Tên đã tồn tại");
        db.Positions.Add(new Position { Name = name });
        await db.SaveChangesAsync();
        return Ok("Đã thêm chức vụ");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] NameRequest req)
    {
        var p = await db.Positions.FindAsync(id);
        if (p == null) return NotFound(new { message = "Chức vụ không còn tồn tại" });
        var name = req.Name?.Trim() ?? "";
        if (name.Length == 0) return Fail("Vui lòng nhập tên");
        if (name.Length > 100) return Fail("Tên tối đa 100 ký tự");
        if (await db.Positions.AnyAsync(x => x.Name == name && x.Id != id)) return Fail("Tên đã tồn tại");
        p.Name = name;
        p.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã cập nhật");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await db.Positions.FindAsync(id);
        if (p == null) return NotFound(new { message = "Chức vụ không còn tồn tại" });
        var count = await db.Employees.CountAsync(e => e.PositionId == id);
        if (count > 0) return Fail($"Không thể xóa: chức vụ \"{p.Name}\" đang có {count} nhân viên");
        db.Positions.Remove(p);
        await db.SaveChangesAsync();
        return Ok("Đã xóa");
    }
}
