using System.Security.Claims;
using System.Security.Cryptography;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace Hrlms.Api.Controllers;

/// <summary>Lớp cha chung: lấy thông tin người đang đăng nhập, trả lỗi đúng định dạng { message }.</summary>
public abstract class ApiBase : ControllerBase
{
    protected int CurrentEmployeeId => int.Parse(User.FindFirst("eid")!.Value);
    protected int CurrentAccountId => int.Parse(User.FindFirst("aid")!.Value);
    protected string CurrentRole => User.FindFirst(ClaimTypes.Role)?.Value ?? "";

    protected IActionResult Fail(string message) => BadRequest(new { message });
    protected IActionResult Ok(string message) => base.Ok(new { message });

    /// <summary>Sinh mật khẩu tạm ngẫu nhiên 10 ký tự (có chữ hoa, thường, số, ký tự đặc biệt).</summary>
    protected static string NewTempPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", lower = "abcdefghijkmnopqrstuvwxyz",
            digit = "23456789", special = "@#$%";
        var all = upper + lower + digit;
        var chars = new List<char>
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)],
            lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digit[RandomNumberGenerator.GetInt32(digit.Length)],
            special[RandomNumberGenerator.GetInt32(special.Length)],
        };
        while (chars.Count < 10) chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);
        return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(1000)).ToArray());
    }
}

public static class EmployeeScope
{
    /// <summary>Phạm vi xem nhân viên: Quản trị xem tất cả; Quản lý xem nhân viên đơn vị mình (trưởng phòng hoặc quản lý trực tiếp); Nhân viên chỉ xem bản thân.</summary>
    public static IQueryable<Employee> VisibleTo(this IQueryable<Employee> q, string role, int eid, bool includeSelf)
    {
        if (role == Roles.Admin) return q;
        if (role == Roles.Manager)
            return includeSelf
                ? q.Where(e => e.Id == eid || e.ManagerId == eid || e.Department!.ManagerId == eid)
                : q.Where(e => e.Id != eid && (e.ManagerId == eid || e.Department!.ManagerId == eid));
        return includeSelf ? q.Where(e => e.Id == eid) : q.Where(e => false);
    }
}
