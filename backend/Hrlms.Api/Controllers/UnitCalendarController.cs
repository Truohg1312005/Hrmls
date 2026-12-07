using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public record DayPerson(string Name, string Session);
public record DayEntry(DateOnly Date, List<DayPerson> People);

[ApiController]
[Authorize]
[Route("api/unit-calendar")]
public class UnitCalendarController(AppDbContext db) : ApiBase
{
    // Lịch nghỉ đã duyệt của một phòng ban trong tháng (không hiện lý do). Mặc định là phòng ban của người đăng nhập.
    [HttpGet]
    public async Task<IActionResult> Get(int? year, int? month, int? departmentId)
    {
        var today = DateTime.Today;
        var y = year ?? today.Year;
        var m = month ?? today.Month;
        if (m < 1 || m > 12 || y < 2000 || y > 2100) return Fail("Không tải được lịch, vui lòng thử lại");

        var me = CurrentEmployeeId;
        var deptId = departmentId ?? await db.Employees.Where(e => e.Id == me).Select(e => e.DepartmentId).FirstAsync();

        var first = new DateOnly(y, m, 1);
        var last = first.AddMonths(1).AddDays(-1);

        var reqs = await db.LeaveRequests
            .Where(r => r.Status == RequestStatus.Approved && r.Employee!.DepartmentId == deptId
                        && r.FromDate <= last && r.ToDate >= first)
            .Select(r => new { name = r.Employee!.FullName, r.FromDate, r.ToDate, r.Session })
            .ToListAsync();

        var working = await db.WorkWeeks.Where(w => w.IsWorking).Select(w => (int)w.DayOfWeek).ToListAsync();
        var holidays = await db.Holidays.Where(h => h.HolidayDate >= first && h.HolidayDate <= last)
            .Select(h => new { h.HolidayDate, h.Name }).ToListAsync();
        var holidayDates = holidays.Select(h => h.HolidayDate).ToHashSet();

        var days = new List<DayEntry>();
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            var dow = d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;
            if (!working.Contains(dow) || holidayDates.Contains(d)) continue;   // không tính ngày nghỉ cố định, ngày lễ
            var people = reqs.Where(r => r.FromDate <= d && r.ToDate >= d)
                .Select(r => new DayPerson(r.name, r.Session)).ToList();
            if (people.Count > 0) days.Add(new DayEntry(d, people));
        }

        return base.Ok(new { year = y, month = m, departmentId = deptId, days, holidays });
    }
}
