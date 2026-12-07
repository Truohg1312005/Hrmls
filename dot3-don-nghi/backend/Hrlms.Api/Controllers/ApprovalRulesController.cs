using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class ApprovalRuleRequest
{
    public decimal? FromDays { get; set; }
    public decimal? ToDays { get; set; }
    public int? Levels { get; set; }
    public string? Approver1 { get; set; }
    public string? Approver2 { get; set; }
}

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/approval-rules")]
public class ApprovalRulesController(AppDbContext db) : ApiBase
{
    private static readonly string[] Approvers = ["DIRECT_MANAGER", "ADMIN"];

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var items = await db.ApprovalRules.OrderBy(r => r.FromDays)
            .Select(r => new { r.Id, r.FromDays, r.ToDays, r.Levels, r.Approver1, r.Approver2 })
            .ToListAsync();
        return base.Ok(items);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ApprovalRuleRequest req)
    {
        var rule = new ApprovalRule();
        var error = await Validate(req, rule, null);
        if (error != null) return Fail(error);
        db.ApprovalRules.Add(rule);
        await db.SaveChangesAsync();
        return Ok("Đã lưu quy tắc; chỉ áp dụng cho đơn tạo sau thời điểm này");
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] ApprovalRuleRequest req)
    {
        var rule = await db.ApprovalRules.FindAsync(id);
        if (rule == null) return NotFound(new { message = "Quy tắc không còn tồn tại" });
        var error = await Validate(req, rule, id);
        if (error != null) return Fail(error);
        rule.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã lưu quy tắc; chỉ áp dụng cho đơn tạo sau thời điểm này");
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var rule = await db.ApprovalRules.FindAsync(id);
        if (rule == null) return NotFound(new { message = "Quy tắc không còn tồn tại" });
        if (await db.ApprovalRules.CountAsync() <= 1) return Fail("Phải còn ít nhất một quy tắc phê duyệt");
        db.ApprovalRules.Remove(rule);
        await db.SaveChangesAsync();
        return Ok("Đã xóa quy tắc");
    }

    private async Task<string?> Validate(ApprovalRuleRequest r, ApprovalRule rule, int? id)
    {
        if (r.FromDays == null || r.ToDays == null) return "Vui lòng nhập khoảng số ngày";
        if (r.FromDays < 0 || r.ToDays > 365 || r.FromDays % 0.5m != 0 || r.ToDays % 0.5m != 0)
            return "Số ngày phải từ 0 đến 365 và là bội của 0,5";
        if (r.FromDays > r.ToDays) return "Số ngày bắt đầu phải nhỏ hơn hoặc bằng số ngày kết thúc";
        if (r.Levels is not (1 or 2)) return "Số cấp duyệt phải là 1 hoặc 2";
        if (r.Approver1 == null || !Approvers.Contains(r.Approver1)) return "Vui lòng chọn người duyệt cấp 1";
        if (r.Levels == 2 && (r.Approver2 == null || !Approvers.Contains(r.Approver2))) return "Vui lòng chọn người duyệt cấp 2";

        var overlap = await db.ApprovalRules.AnyAsync(x => x.Id != id && x.FromDays <= r.ToDays && x.ToDays >= r.FromDays);
        if (overlap) return "Khoảng số ngày bị chồng với quy tắc đã có";

        rule.FromDays = r.FromDays.Value;
        rule.ToDays = r.ToDays.Value;
        rule.Levels = (byte)r.Levels.Value;
        rule.Approver1 = r.Approver1;
        rule.Approver2 = r.Levels == 2 ? r.Approver2 : null;
        return null;
    }
}
