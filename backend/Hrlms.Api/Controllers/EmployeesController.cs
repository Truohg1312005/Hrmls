using System.Text.RegularExpressions;
using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class EmployeeRequest
{
    public string? Code { get; set; }
    public string? FullName { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Gender { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public int? ManagerId { get; set; }
    public DateOnly? StartDate { get; set; }
    public string? Status { get; set; }
}

[ApiController]
[Authorize]
[Route("api/employees")]
public class EmployeesController(AppDbContext db) : ApiBase
{
    private static readonly Regex EmailRx = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    private static readonly Regex PhoneRx = new(@"^0\d{9}$");
    private static readonly string[] Statuses =
        [EmployeeStatus.Probation, EmployeeStatus.Official, EmployeeStatus.OnLeave, EmployeeStatus.Resigned];

    // Danh sách nhân viên: Quản lý (đơn vị mình) và Quản trị (tất cả)
    [Authorize(Roles = $"{Roles.Manager},{Roles.Admin}")]
    [HttpGet]
    public async Task<IActionResult> List(string? search, int? departmentId, int? positionId, string? status,
        int page = 1, int pageSize = 10)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 10;

        var q = db.Employees.VisibleTo(CurrentRole, CurrentEmployeeId, includeSelf: false);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(e => e.FullName.Contains(s) || e.Code.Contains(s));
        }
        if (departmentId != null) q = q.Where(e => e.DepartmentId == departmentId);
        if (positionId != null) q = q.Where(e => e.PositionId == positionId);
        if (!string.IsNullOrEmpty(status)) q = q.Where(e => e.Status == status);

        var total = await q.CountAsync();
        var items = await q.OrderBy(e => e.Code)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(e => new
            {
                e.Id, e.Code, e.FullName, e.Email, e.Status,
                e.DepartmentId, departmentName = e.Department!.Name,
                e.PositionId, positionName = e.Position!.Name,
                hasAccount = db.Accounts.Any(a => a.EmployeeId == e.Id)
            }).ToListAsync();
        return base.Ok(new { total, items });
    }

    // Danh sách rút gọn để chọn (nhân viên làm trưởng phòng, quản lý trực tiếp, chọn khi tạo tài khoản)
    [Authorize(Roles = Roles.Admin)]
    [HttpGet("options")]
    public async Task<IActionResult> Options()
    {
        var items = await db.Employees.OrderBy(e => e.Code)
            .Select(e => new
            {
                e.Id, e.Code, e.FullName, e.Status,
                hasAccount = db.Accounts.Any(a => a.EmployeeId == e.Id)
            }).ToListAsync();
        return base.Ok(items);
    }

    // Danh sách người được phép xem ở màn hình Hồ sơ cá nhân và đơn vị
    [HttpGet("viewable")]
    public async Task<IActionResult> Viewable()
    {
        var items = await db.Employees.VisibleTo(CurrentRole, CurrentEmployeeId, includeSelf: true)
            .OrderBy(e => e.Code)
            .Select(e => new { e.Id, e.Code, e.FullName, isSelf = e.Id == CurrentEmployeeId })
            .ToListAsync();
        return base.Ok(items);
    }

    // Hồ sơ + số phép + dữ liệu công tháng hiện tại
    [HttpGet("{id:int}/profile")]
    public async Task<IActionResult> Profile(int id)
    {
        var allowed = await db.Employees.VisibleTo(CurrentRole, CurrentEmployeeId, includeSelf: true)
            .AnyAsync(e => e.Id == id);
        if (!allowed) return StatusCode(403, new { message = "Bạn không có quyền xem hồ sơ này" });

        var emp = await db.Employees
            .Where(e => e.Id == id)
            .Select(e => new
            {
                e.Id, e.Code, e.FullName, e.BirthDate, e.Gender, e.Email, e.Phone, e.StartDate, e.Status,
                e.DepartmentId, departmentName = e.Department!.Name,
                e.PositionId, positionName = e.Position!.Name,
                e.ManagerId, managerName = e.Manager != null ? e.Manager.FullName : null
            }).FirstOrDefaultAsync();
        if (emp == null) return NotFound(new { message = "Nhân viên không còn tồn tại" });

        var year = DateTime.Today.Year;
        var balances = await db.LeaveBalances
            .Where(b => b.EmployeeId == id && b.Year == year)
            .OrderBy(b => b.LeaveType!.Name)
            .Select(b => new
            {
                b.Id, leaveTypeName = b.LeaveType!.Name, b.Total, b.Used, b.Held,
                remaining = b.Total - b.Used - b.Held
            }).ToListAsync();

        var first = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1);
        var next = first.AddMonths(1);
        var attendance = await db.Attendances
            .Where(a => a.EmployeeId == id && a.WorkDate >= first && a.WorkDate < next)
            .OrderBy(a => a.WorkDate)
            .Select(a => new { a.WorkDate, a.CheckIn, a.CheckOut, a.Hours, a.Note })
            .ToListAsync();

        return base.Ok(new { employee = emp, year, balances, attendance });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var e = await db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound(new { message = "Nhân viên không còn tồn tại" });
        return base.Ok(new
        {
            e.Id, e.Code, e.FullName, e.BirthDate, e.Gender, e.Email, e.Phone,
            e.DepartmentId, e.PositionId, e.ManagerId, e.StartDate, e.Status
        });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] EmployeeRequest req)
    {
        var emp = new Employee();
        var error = await Validate(req, emp, null);
        if (error != null) return Fail(error);

        db.Employees.Add(emp);
        await db.SaveChangesAsync();

        // Tạo số phép năm hiện tại cho các loại nghỉ có số dư riêng
        var year = DateTime.Today.Year;
        var types = await db.LeaveTypes.Where(t => t.HasOwnBalance).ToListAsync();
        foreach (var t in types)
            db.LeaveBalances.Add(new LeaveBalance { EmployeeId = emp.Id, LeaveTypeId = t.Id, Year = year, Total = t.DaysPerYear });
        await db.SaveChangesAsync();

        return Ok("Đã lưu hồ sơ nhân viên");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] EmployeeRequest req)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp == null) return NotFound(new { message = "Nhân viên không còn tồn tại" });
        var error = await Validate(req, emp, id);
        if (error != null) return Fail(error);
        emp.UpdatedAt = DateTime.Now;

        // Đã nghỉ việc: khóa tài khoản, giữ lịch sử đơn và công
        if (emp.Status == EmployeeStatus.Resigned)
        {
            var acc = await db.Accounts.FirstOrDefaultAsync(a => a.EmployeeId == id);
            if (acc != null && acc.Status != AccountStatus.Locked)
            {
                acc.Status = AccountStatus.Locked;
                acc.UpdatedAt = DateTime.Now;
            }
        }
        await db.SaveChangesAsync();
        return Ok("Đã lưu hồ sơ nhân viên");
    }

    // Kiểm tra dữ liệu, gán vào đối tượng nhân viên. Trả về thông báo lỗi hoặc null nếu hợp lệ.
    private async Task<string?> Validate(EmployeeRequest r, Employee emp, int? id)
    {
        var code = r.Code?.Trim() ?? "";
        var name = r.FullName?.Trim() ?? "";
        var email = r.Email?.Trim() ?? "";
        var phone = r.Phone?.Trim() ?? "";
        var today = DateOnly.FromDateTime(DateTime.Today);

        if (code.Length == 0) return "Vui lòng nhập mã nhân viên";
        if (code.Length > 20) return "Mã nhân viên tối đa 20 ký tự";
        if (await db.Employees.AnyAsync(e => e.Code == code && e.Id != id)) return "Mã nhân viên đã tồn tại";
        if (name.Length == 0) return "Vui lòng nhập họ và tên";
        if (name.Length > 100) return "Họ và tên tối đa 100 ký tự";
        if (r.BirthDate != null && r.BirthDate > today) return "Ngày sinh không được sau ngày hôm nay";
        if (!string.IsNullOrEmpty(r.Gender) && r.Gender is not ("Nam" or "Nữ" or "Khác")) return "Giới tính không hợp lệ";
        if (email.Length == 0 || email.Length > 100 || !EmailRx.IsMatch(email)) return "Email không hợp lệ";
        if (await db.Employees.AnyAsync(e => e.Email == email && e.Id != id)) return "Email đã tồn tại";
        if (phone.Length > 0 && !PhoneRx.IsMatch(phone)) return "Số điện thoại phải gồm 10 chữ số";
        if (r.DepartmentId == null || !await db.Departments.AnyAsync(d => d.Id == r.DepartmentId)) return "Vui lòng chọn phòng ban";
        if (r.PositionId == null || !await db.Positions.AnyAsync(p => p.Id == r.PositionId)) return "Vui lòng chọn chức vụ";
        if (r.StartDate == null) return "Vui lòng chọn ngày vào làm";
        if (r.StartDate > today) return "Ngày vào làm không được sau ngày hôm nay";
        var status = string.IsNullOrEmpty(r.Status) ? EmployeeStatus.Official : r.Status;
        if (!Statuses.Contains(status)) return "Trạng thái làm việc không hợp lệ";
        if (r.ManagerId != null)
        {
            if (r.ManagerId == id) return "Nhân viên không thể là quản lý của chính mình";
            if (!await db.Employees.AnyAsync(e => e.Id == r.ManagerId)) return "Quản lý trực tiếp không tồn tại";
        }

        emp.Code = code;
        emp.FullName = name;
        emp.BirthDate = r.BirthDate;
        emp.Gender = string.IsNullOrEmpty(r.Gender) ? null : r.Gender;
        emp.Email = email;
        emp.Phone = phone.Length == 0 ? null : phone;
        emp.DepartmentId = r.DepartmentId.Value;
        emp.PositionId = r.PositionId.Value;
        emp.ManagerId = r.ManagerId;
        emp.StartDate = r.StartDate.Value;
        emp.Status = status;
        return null;
    }
}
