using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class HolidayRequest
{
    public DateOnly? HolidayDate { get; set; }
    public string? Name { get; set; }
}

public class WorkDayItem
{
    public byte DayOfWeek { get; set; }
    public bool IsWorking { get; set; }
}

[ApiController]
[Authorize]
[Route("api/calendar")]
public class CalendarController(AppDbContext db) : ApiBase
{
    [HttpGet("holidays")]
    public async Task<IActionResult> Holidays()
    {
        var items = await db.Holidays.OrderBy(h => h.HolidayDate)
            .Select(h => new { h.Id, h.HolidayDate, h.Name }).ToListAsync();
        return base.Ok(items);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("holidays")]
    public async Task<IActionResult> CreateHoliday([FromBody] HolidayRequest req)
    {
        var name = req.Name?.Trim() ?? "";
        if (name.Length == 0) return Fail("Vui lòng nhập tên ngày nghỉ");
        if (name.Length > 100) return Fail("Tên ngày nghỉ tối đa 100 ký tự");
        if (req.HolidayDate == null) return Fail("Vui lòng chọn ngày nghỉ");
        if (await db.Holidays.AnyAsync(h => h.HolidayDate == req.HolidayDate)) return Fail("Ngày nghỉ này đã tồn tại");

        db.Holidays.Add(new Holiday { HolidayDate = req.HolidayDate.Value, Name = name });
        await db.SaveChangesAsync();
        return Ok("Đã lưu ngày nghỉ");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("holidays/{id:int}")]
    public async Task<IActionResult> UpdateHoliday(int id, [FromBody] HolidayRequest req)
    {
        var h = await db.Holidays.FindAsync(id);
        if (h == null) return NotFound(new { message = "Ngày nghỉ không còn tồn tại" });
        var name = req.Name?.Trim() ?? "";
        if (name.Length == 0) return Fail("Vui lòng nhập tên ngày nghỉ");
        if (name.Length > 100) return Fail("Tên ngày nghỉ tối đa 100 ký tự");
        if (req.HolidayDate == null) return Fail("Vui lòng chọn ngày nghỉ");
        if (await db.Holidays.AnyAsync(x => x.HolidayDate == req.HolidayDate && x.Id != id)) return Fail("Ngày nghỉ này đã tồn tại");

        h.HolidayDate = req.HolidayDate.Value;
        h.Name = name;
        h.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã lưu ngày nghỉ");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("holidays/{id:int}")]
    public async Task<IActionResult> DeleteHoliday(int id)
    {
        var h = await db.Holidays.FindAsync(id);
        if (h == null) return NotFound(new { message = "Ngày nghỉ không còn tồn tại" });
        if (h.HolidayDate < DateOnly.FromDateTime(DateTime.Today)) return Fail("Không thể xóa ngày nghỉ đã qua");
        db.Holidays.Remove(h);
        await db.SaveChangesAsync();
        return Ok("Đã xóa ngày nghỉ");
    }

    [HttpGet("workweek")]
    public async Task<IActionResult> WorkWeek()
    {
        var items = await db.WorkWeeks.OrderBy(w => w.DayOfWeek)
            .Select(w => new { w.DayOfWeek, w.IsWorking }).ToListAsync();
        return base.Ok(items);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("workweek")]
    public async Task<IActionResult> UpdateWorkWeek([FromBody] List<WorkDayItem> items)
    {
        if (items == null || items.Count == 0 || !items.Any(i => i.IsWorking))
            return Fail("Phải có ít nhất một ngày làm việc trong tuần");

        var rows = await db.WorkWeeks.ToListAsync();
        foreach (var i in items)
        {
            var row = rows.FirstOrDefault(r => r.DayOfWeek == i.DayOfWeek);
            if (row == null) continue;
            row.IsWorking = i.IsWorking;
            row.UpdatedAt = DateTime.Now;
        }
        if (!rows.Any(r => r.IsWorking)) return Fail("Phải có ít nhất một ngày làm việc trong tuần");
        await db.SaveChangesAsync();
        return Ok("Đã cập nhật lịch làm việc");
    }
}
