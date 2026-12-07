using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController(AppDbContext db) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> List(bool unreadOnly = false, int page = 1, int pageSize = 10)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 10;
        var me = CurrentEmployeeId;
        var q = db.Notifications.Where(n => n.RecipientId == me);
        if (unreadOnly) q = q.Where(n => !n.IsRead);

        var total = await q.CountAsync();
        var items = await q.OrderByDescending(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(n => new { n.Id, n.Content, n.RequestId, n.IsRead, n.CreatedAt })
            .ToListAsync();
        return base.Ok(new { total, items });
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount()
    {
        var me = CurrentEmployeeId;
        var count = await db.Notifications.CountAsync(n => n.RecipientId == me && !n.IsRead);
        return base.Ok(new { count });
    }

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> Read(int id)
    {
        var me = CurrentEmployeeId;
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.RecipientId == me);
        if (n == null) return NotFound(new { message = "Thông báo không còn tồn tại" });
        n.IsRead = true;
        n.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã đánh dấu đã đọc");
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll()
    {
        var me = CurrentEmployeeId;
        await db.Notifications.Where(n => n.RecipientId == me && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.UpdatedAt, (DateTime?)DateTime.Now));
        return Ok("Đã đánh dấu tất cả là đã đọc");
    }
}
