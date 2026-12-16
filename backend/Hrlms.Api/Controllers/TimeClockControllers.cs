using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

/// <summary>Nhân viên tự vào ca / ra ca. Giờ do máy chủ ghi, không nhận giờ từ người dùng.</summary>
[ApiController]
[Authorize]
[Route("api/my-attendance")]
public class MyAttendanceController(AppDbContext db) : ApiBase
{
    private static TimeOnly NowTime() { var n = DateTime.Now; return new TimeOnly(n.Hour, n.Minute); }
    private static string Hm(TimeOnly t) => t.ToString("HH:mm");

    [HttpGet("today")]
    public async Task<IActionResult> Today()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var a = await db.Attendances.AsNoTracking()
            .Where(x => x.EmployeeId == CurrentEmployeeId && x.WorkDate == today)
            .Select(x => new { x.CheckIn, x.CheckOut, x.Hours }).FirstOrDefaultAsync();
        return base.Ok(new { date = today, serverTime = Hm(NowTime()), attendance = a });
    }

    [HttpPost("check-in")]
    public async Task<IActionResult> CheckIn()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var a = await db.Attendances.FirstOrDefaultAsync(x => x.EmployeeId == CurrentEmployeeId && x.WorkDate == today);
        if (a?.CheckIn != null) return Fail("Bạn đã vào ca lúc " + Hm(a.CheckIn.Value));
        if (a == null)
        {
            a = new Attendance { EmployeeId = CurrentEmployeeId, WorkDate = today };
            db.Attendances.Add(a);
        }
        var now = NowTime();
        a.CheckIn = now;
        a.CheckOut = null;
        a.Hours = 0;
        await db.SaveChangesAsync();
        return Ok("Đã vào ca lúc " + Hm(now));
    }

    [HttpPost("check-out")]
    public async Task<IActionResult> CheckOut()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var a = await db.Attendances.FirstOrDefaultAsync(x => x.EmployeeId == CurrentEmployeeId && x.WorkDate == today);
        if (a?.CheckIn == null) return Fail("Bạn chưa vào ca hôm nay");
        if (a.CheckOut != null) return Fail("Bạn đã ra ca lúc " + Hm(a.CheckOut.Value));
        var now = NowTime();
        if (now <= a.CheckIn.Value) return Fail("Bạn vừa vào ca, hãy đợi ít nhất một phút rồi ra ca");
        a.CheckOut = now;
        a.Hours = Math.Round((decimal)(now - a.CheckIn.Value).TotalHours, 1);
        a.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã ra ca lúc " + Hm(now) + ", tổng " + a.Hours.ToString("0.0") + " giờ");
    }

    [HttpGet("month")]
    public async Task<IActionResult> Month(int? year, int? month)
    {
        var y = year ?? DateTime.Today.Year;
        var m = month ?? DateTime.Today.Month;
        if (m < 1 || m > 12 || y < 2000 || y > 2100) return Fail("Tháng không hợp lệ");
        var first = new DateOnly(y, m, 1);
        var next = first.AddMonths(1);
        var items = await db.Attendances.AsNoTracking()
            .Where(a => a.EmployeeId == CurrentEmployeeId && a.WorkDate >= first && a.WorkDate < next)
            .OrderByDescending(a => a.WorkDate)
            .Select(a => new { a.WorkDate, a.CheckIn, a.CheckOut, a.Hours, a.Note })
            .ToListAsync();
        return base.Ok(new { items, totalHours = items.Sum(i => i.Hours), days = items.Count(i => i.Hours > 0) });
    }
}

/// <summary>Tổng hợp công tháng cho Quản lý (nhân viên thuộc phạm vi mình) và Quản trị (tất cả).</summary>
[ApiController]
[Authorize(Roles = Roles.Manager + "," + Roles.Admin)]
[Route("api/attendance-summary")]
public class AttendanceSummaryController(AppDbContext db) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> Get(int year, int month, int? departmentId)
    {
        if (month < 1 || month > 12 || year < 2000 || year > 2100) return Fail("Tháng không hợp lệ");
        var first = new DateOnly(year, month, 1);
        var next = first.AddMonths(1);

        var emps = db.Employees.AsNoTracking()
            .VisibleTo(CurrentRole, CurrentEmployeeId, true)
            .Where(e => e.Status != EmployeeStatus.Resigned);
        if (departmentId != null) emps = emps.Where(e => e.DepartmentId == departmentId);
        var people = await emps.OrderBy(e => e.Code)
            .Select(e => new { e.Id, e.Code, e.FullName, dept = e.Department!.Name }).ToListAsync();
        var ids = people.Select(p => p.Id).ToList();

        var att = await db.Attendances.AsNoTracking()
            .Where(a => ids.Contains(a.EmployeeId) && a.WorkDate >= first && a.WorkDate < next)
            .Select(a => new { a.EmployeeId, a.CheckIn, a.CheckOut, a.Hours }).ToListAsync();
        // Ngày nghỉ phép: đơn đã duyệt có ngày bắt đầu nằm trong tháng (giống báo cáo nghỉ phép)
        var leaves = await db.LeaveRequests.AsNoTracking()
            .Where(r => ids.Contains(r.EmployeeId) && r.Status == RequestStatus.Approved && r.FromDate >= first && r.FromDate < next)
            .Select(r => new { r.EmployeeId, r.Days }).ToListAsync();

        // Số ngày làm việc chuẩn của tháng theo lịch làm việc và ngày lễ
        var working = await db.WorkWeeks.AsNoTracking().Where(w => w.IsWorking).Select(w => (int)w.DayOfWeek).ToListAsync();
        if (working.Count == 0) working = new List<int> { 1, 2, 3, 4, 5 };
        var holidays = (await db.Holidays.AsNoTracking()
            .Where(h => h.HolidayDate >= first && h.HolidayDate < next).Select(h => h.HolidayDate).ToListAsync()).ToHashSet();
        var standard = 0;
        for (var d = first; d < next; d = d.AddDays(1))
        {
            var dw = d.DayOfWeek == System.DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;
            if (working.Contains(dw) && !holidays.Contains(d)) standard++;
        }

        var rows = people.Select(p =>
        {
            var mine = att.Where(a => a.EmployeeId == p.Id).ToList();
            return new
            {
                p.Id, p.Code, p.FullName, department = p.dept,
                workDays = mine.Count(a => a.Hours > 0),
                totalHours = mine.Sum(a => a.Hours),
                missingCheckOut = mine.Count(a => a.CheckIn != null && a.CheckOut == null),
                leaveDays = leaves.Where(l => l.EmployeeId == p.Id).Sum(l => l.Days)
            };
        }).ToList();
        return base.Ok(new { year, month, standardDays = standard, items = rows });
    }
}
