using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class AccountRequest
{
    public int? EmployeeId { get; set; }
    public string? Username { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }
    public string? TempPassword { get; set; }
}

public class ResetPasswordRequest
{
    public string? TempPassword { get; set; }
}

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/accounts")]
public class AccountsController(AppDbContext db) : ApiBase
{
    private static readonly string[] RoleList = [Roles.Employee, Roles.Manager, Roles.Admin];

    [HttpGet]
    public async Task<IActionResult> List(string? search, string? role, string? status, int page = 1, int pageSize = 10)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 10;

        var q = db.Accounts.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(a => a.Username.Contains(s) || a.Employee!.Code.Contains(s) || a.Employee!.FullName.Contains(s));
        }
        if (!string.IsNullOrEmpty(role)) q = q.Where(a => a.Role == role);
        if (!string.IsNullOrEmpty(status)) q = q.Where(a => a.Status == status);

        var total = await q.CountAsync();
        var items = await q.OrderBy(a => a.Employee!.Code)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                a.Id, a.EmployeeId, code = a.Employee!.Code, fullName = a.Employee!.FullName,
                a.Username, a.Role, a.Status, a.MustChangePassword
            }).ToListAsync();
        return base.Ok(new { total, items });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AccountRequest req)
    {
        if (req.EmployeeId == null || !await db.Employees.AnyAsync(e => e.Id == req.EmployeeId))
            return Fail("Vui lòng chọn mã nhân viên");
        if (await db.Accounts.AnyAsync(a => a.EmployeeId == req.EmployeeId)) return Fail("Nhân viên này đã có tài khoản");

        var username = req.Username?.Trim() ?? "";
        if (username.Length < 4 || username.Length > 50) return Fail("Tên đăng nhập phải từ 4 đến 50 ký tự");
        if (await db.Accounts.AnyAsync(a => a.Username == username)) return Fail("Tên đăng nhập đã tồn tại");

        var role = string.IsNullOrEmpty(req.Role) ? Roles.Employee : req.Role;
        if (!RoleList.Contains(role)) return Fail("Vai trò không hợp lệ");
        var status = string.IsNullOrEmpty(req.Status) ? AccountStatus.Active : req.Status;
        if (status != AccountStatus.Active && status != AccountStatus.Locked) return Fail("Trạng thái tài khoản không hợp lệ");

        var temp = req.TempPassword ?? "";
        if (temp.Length == 0) temp = NewTempPassword();
        else if (temp.Length < 8) return Fail("Mật khẩu tạm phải có từ 8 ký tự");

        db.Accounts.Add(new Account
        {
            EmployeeId = req.EmployeeId.Value,
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(temp),
            Role = role,
            Status = status,
            MustChangePassword = true
        });
        await db.SaveChangesAsync();
        return base.Ok(new { message = "Đã lưu tài khoản", tempPassword = temp });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] AccountRequest req)
    {
        var acc = await db.Accounts.FindAsync(id);
        if (acc == null) return NotFound(new { message = "Tài khoản không còn tồn tại" });

        var role = string.IsNullOrEmpty(req.Role) ? acc.Role : req.Role;
        if (!RoleList.Contains(role)) return Fail("Vai trò không hợp lệ");
        var status = string.IsNullOrEmpty(req.Status) ? acc.Status : req.Status;
        if (status != AccountStatus.Active && status != AccountStatus.Locked) return Fail("Trạng thái tài khoản không hợp lệ");

        if (id == CurrentAccountId)
        {
            if (status == AccountStatus.Locked) return Fail("Không thể khóa tài khoản của chính bạn");
            if (role != acc.Role) return Fail("Không thể đổi vai trò của chính bạn");
        }

        acc.Role = role;
        acc.Status = status;
        if (status == AccountStatus.Active) { acc.FailedCount = 0; acc.LockedUntil = null; }
        acc.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã lưu tài khoản");
    }

    [HttpPost("{id:int}/lock")]
    public async Task<IActionResult> Lock(int id)
    {
        var acc = await db.Accounts.FindAsync(id);
        if (acc == null) return NotFound(new { message = "Tài khoản không còn tồn tại" });
        if (id == CurrentAccountId) return Fail("Không thể khóa tài khoản của chính bạn");
        acc.Status = AccountStatus.Locked;
        acc.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã khóa tài khoản");
    }

    [HttpPost("{id:int}/unlock")]
    public async Task<IActionResult> Unlock(int id)
    {
        var acc = await db.Accounts.Include(a => a.Employee).FirstOrDefaultAsync(a => a.Id == id);
        if (acc == null) return NotFound(new { message = "Tài khoản không còn tồn tại" });
        if (acc.Employee?.Status == EmployeeStatus.Resigned)
            return Fail("Nhân viên đã nghỉ việc, không thể mở khóa tài khoản");
        acc.Status = AccountStatus.Active;
        acc.FailedCount = 0;
        acc.LockedUntil = null;
        acc.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã mở khóa tài khoản");
    }

    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest? req)
    {
        var acc = await db.Accounts.FindAsync(id);
        if (acc == null) return NotFound(new { message = "Tài khoản không còn tồn tại" });

        var temp = req?.TempPassword ?? "";
        if (temp.Length == 0) temp = NewTempPassword();
        else if (temp.Length < 8) return Fail("Mật khẩu tạm phải có từ 8 ký tự");

        acc.PasswordHash = BCrypt.Net.BCrypt.HashPassword(temp);
        acc.MustChangePassword = true;
        acc.FailedCount = 0;
        acc.LockedUntil = null;
        acc.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return base.Ok(new
        {
            message = "Đã cấp mật khẩu tạm, người dùng phải đổi khi đăng nhập",
            tempPassword = temp
        });
    }
}
