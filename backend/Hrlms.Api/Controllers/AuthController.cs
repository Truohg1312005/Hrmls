using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Hrlms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class LoginRequest
{
    public string? Username { get; set; }
    public string? Password { get; set; }
}

public class ChangePasswordRequest
{
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
    public string? ConfirmPassword { get; set; }
}

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens) : ControllerBase
{
    private const string MsgWrong = "Sai tên đăng nhập hoặc mật khẩu";

    private static object UserInfo(Account a, Employee e) => new
    {
        employeeId = e.Id,
        code = e.Code,
        fullName = e.FullName,
        role = a.Role,
        mustChangePassword = a.MustChangePassword
    };

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var username = req.Username?.Trim() ?? "";
        var password = req.Password ?? "";
        if (username.Length == 0) return BadRequest(new { message = "Vui lòng nhập tên đăng nhập" });
        if (password.Length == 0) return BadRequest(new { message = "Vui lòng nhập mật khẩu" });

        var acc = await db.Accounts.Include(a => a.Employee).FirstOrDefaultAsync(a => a.Username == username);
        if (acc?.Employee == null) return Unauthorized(new { message = MsgWrong });

        var now = DateTime.Now;
        if (acc.LockedUntil != null && acc.LockedUntil > now)
            return Unauthorized(new { message = "Tài khoản bị khóa 15 phút, vui lòng thử lại sau" });
        if (acc.LockedUntil != null)   // hết thời gian khóa: đặt lại bộ đếm
        {
            acc.FailedCount = 0;
            acc.LockedUntil = null;
        }

        if (!BCrypt.Net.BCrypt.Verify(password, acc.PasswordHash))
        {
            acc.FailedCount++;
            var message = MsgWrong;
            if (acc.FailedCount >= 5)
            {
                acc.LockedUntil = now.AddMinutes(15);
                message = "Tài khoản bị khóa 15 phút, vui lòng thử lại sau";
            }
            acc.UpdatedAt = now;
            await db.SaveChangesAsync();
            return Unauthorized(new { message });
        }

        if (acc.Status == AccountStatus.Locked)
            return Unauthorized(new { message = "Tài khoản đã bị khóa, vui lòng liên hệ quản trị" });

        acc.FailedCount = 0;
        acc.LockedUntil = null;
        acc.LastLoginAt = now;
        await db.SaveChangesAsync();

        return Ok(new { token = tokens.Create(acc, acc.Employee), user = UserInfo(acc, acc.Employee) });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var acc = await CurrentAccount();
        if (acc?.Employee == null) return Unauthorized(new { message = "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại" });
        return Ok(UserInfo(acc, acc.Employee));
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        var acc = await CurrentAccount();
        if (acc?.Employee == null) return Unauthorized(new { message = "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại" });

        var current = req.CurrentPassword ?? "";
        var next = req.NewPassword ?? "";
        var confirm = req.ConfirmPassword ?? "";

        if (!BCrypt.Net.BCrypt.Verify(current, acc.PasswordHash))
            return BadRequest(new { message = "Mật khẩu hiện tại không đúng" });
        if (next.Length < 8)
            return BadRequest(new { message = "Mật khẩu mới phải có từ 8 ký tự" });
        if (next != confirm)
            return BadRequest(new { message = "Mật khẩu nhập lại không khớp" });
        if (next == current)
            return BadRequest(new { message = "Mật khẩu mới phải khác mật khẩu hiện tại" });

        acc.PasswordHash = BCrypt.Net.BCrypt.HashPassword(next);
        acc.MustChangePassword = false;
        acc.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();

        return Ok(new
        {
            message = "Đổi mật khẩu thành công",
            token = tokens.Create(acc, acc.Employee),
            user = UserInfo(acc, acc.Employee)
        });
    }

    private async Task<Account?> CurrentAccount()
    {
        var idText = User.FindFirst("aid")?.Value;
        if (!int.TryParse(idText, out var id)) return null;
        return await db.Accounts.Include(a => a.Employee).FirstOrDefaultAsync(a => a.Id == id);
    }
}
