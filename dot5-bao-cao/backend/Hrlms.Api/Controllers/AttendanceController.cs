using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class AttendanceRequest
{
    public int? EmployeeId { get; set; }
    public DateOnly? WorkDate { get; set; }
    public string? CheckIn { get; set; }    // HH:mm
    public string? CheckOut { get; set; }   // HH:mm
    public string? Note { get; set; }
    public string? Reason { get; set; }     // lý do sửa (bắt buộc khi sửa)
}

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/attendance")]
public class AttendanceController(AppDbContext db) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> List(int? departmentId, string? search, DateOnly? date, int page = 1, int pageSize = 10)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 10;
        if (date != null && date > DateOnly.FromDateTime(DateTime.Today))
            return Fail("Ngày lọc không được sau ngày hiện tại");

        var q = db.Attendances.AsQueryable();
        if (departmentId != null) q = q.Where(a => a.Employee!.DepartmentId == departmentId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(a => a.Employee!.FullName.Contains(s) || a.Employee!.Code.Contains(s));
        }
        if (date != null) q = q.Where(a => a.WorkDate == date);

        var total = await q.CountAsync();
        var items = await q.OrderByDescending(a => a.WorkDate).ThenBy(a => a.Employee!.Code)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                a.Id, a.EmployeeId, code = a.Employee!.Code, fullName = a.Employee!.FullName,
                a.WorkDate, a.CheckIn, a.CheckOut, a.Hours, a.Note, a.EditReason
            }).ToListAsync();
        return base.Ok(new { total, items });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AttendanceRequest req)
    {
        if (req.EmployeeId == null || !await db.Employees.AnyAsync(e => e.Id == req.EmployeeId))
            return Fail("Vui lòng chọn nhân viên");
        if (req.WorkDate == null) return Fail("Vui lòng chọn ngày");
        if (req.WorkDate > DateOnly.FromDateTime(DateTime.Today)) return Fail("Không thể thêm bản ghi ngày chưa tới");
        if (await db.Attendances.AnyAsync(a => a.EmployeeId == req.EmployeeId && a.WorkDate == req.WorkDate))
            return Fail("Nhân viên đã có bản ghi ngày này");

        var a = new Attendance { EmployeeId = req.EmployeeId.Value, WorkDate = req.WorkDate.Value };
        var error = Apply(req, a);
        if (error != null) return Fail(error);
        db.Attendances.Add(a);
        await db.SaveChangesAsync();
        return Ok("Đã lưu giờ công");
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] AttendanceRequest req)
    {
        var a = await db.Attendances.FindAsync(id);
        if (a == null) return NotFound(new { message = "Bản ghi không còn tồn tại" });
        if (a.WorkDate > DateOnly.FromDateTime(DateTime.Today)) return Fail("Không thể sửa bản ghi ngày chưa tới");

        var reason = req.Reason?.Trim() ?? "";
        if (reason.Length == 0) return Fail("Vui lòng nhập lý do sửa");
        if (reason.Length > 255) return Fail("Lý do sửa tối đa 255 ký tự");

        var error = Apply(req, a);
        if (error != null) return Fail(error);
        a.EditReason = reason;
        a.EditedBy = CurrentAccountId;
        a.EditedAt = DateTime.Now;
        a.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã lưu giờ công");
    }

    // Gán giờ vào/ra, tính số giờ. Quy ước: số giờ = giờ ra - giờ vào (chưa trừ giờ nghỉ trưa), làm tròn 0,1
    private static string? Apply(AttendanceRequest r, Attendance a)
    {
        TimeOnly? tin = null, tout = null;
        if (!string.IsNullOrWhiteSpace(r.CheckIn))
        {
            if (!TimeOnly.TryParse(r.CheckIn, out var t)) return "Giờ vào không hợp lệ";
            tin = t;
        }
        if (!string.IsNullOrWhiteSpace(r.CheckOut))
        {
            if (!TimeOnly.TryParse(r.CheckOut, out var t)) return "Giờ ra không hợp lệ";
            tout = t;
        }
        if (tin != null && tout != null && tout <= tin) return "Giờ ra phải sau giờ vào";
        if (r.Note?.Length > 255) return "Ghi chú tối đa 255 ký tự";

        a.CheckIn = tin;
        a.CheckOut = tout;
        a.Hours = tin != null && tout != null ? Math.Round((decimal)(tout.Value - tin.Value).TotalHours, 1) : 0;
        a.Note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim();
        return null;
    }
}
