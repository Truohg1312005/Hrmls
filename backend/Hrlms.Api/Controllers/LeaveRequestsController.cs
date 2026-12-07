using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class LeaveRequestInput
{
    public int? LeaveTypeId { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public string? Session { get; set; }   // FULL | MORNING | AFTERNOON
    public string? Reason { get; set; }
}

public class NoteRequest
{
    public string? Note { get; set; }
}

public record FlowStep(int Level, string Role, int? ApproverId, string? ApproverName);

[ApiController]
[Authorize]
[Route("api/leave-requests")]
public class LeaveRequestsController(AppDbContext db) : ApiBase
{
    private const string RoleDirect = "DIRECT_MANAGER";

    // Kết quả kiểm tra một đơn (dùng cho xem trước và cho gửi đơn)
    private class Evaluation
    {
        public decimal? Days;
        public decimal? Remaining;
        public LeaveBalance? Balance;
        public List<FlowStep> Steps = new();
        public string? Error;
    }

    // ---------- Tính toán ----------

    // Số ngày nghỉ: bỏ ngày không làm việc trong tuần và ngày lễ; nửa ngày khi Từ ngày = Đến ngày
    private async Task<decimal> CountDays(DateOnly from, DateOnly to, string session)
    {
        var working = await db.WorkWeeks.Where(w => w.IsWorking).Select(w => (int)w.DayOfWeek).ToListAsync();
        var holidays = (await db.Holidays.Where(h => h.HolidayDate >= from && h.HolidayDate <= to)
            .Select(h => h.HolidayDate).ToListAsync()).ToHashSet();
        decimal days = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var dow = d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;
            if (working.Contains(dow) && !holidays.Contains(d)) days += 1;
        }
        if (from == to && session != "FULL" && days > 0) days = 0.5m;
        return days;
    }

    private Task<Employee?> FindAdmin(int excludeEmployeeId) =>
        db.Accounts
            .Where(a => a.Role == Roles.Admin && a.Status == AccountStatus.Active
                        && a.EmployeeId != excludeEmployeeId && a.Employee!.Status != EmployeeStatus.Resigned)
            .OrderBy(a => a.Id)
            .Select(a => a.Employee)
            .FirstOrDefaultAsync();

    // Chọn quy tắc theo số ngày và tìm người duyệt từng cấp
    private async Task<(List<FlowStep> steps, string? error)> BuildFlow(Employee emp, decimal days)
    {
        var steps = new List<FlowStep>();
        var rules = await db.ApprovalRules.OrderBy(r => r.FromDays).ToListAsync();
        if (rules.Count == 0)
            return (steps, "Chưa có cấu hình phê duyệt cho số ngày này, vui lòng liên hệ quản trị");

        // Quy tắc có "từ ngày" lớn nhất không vượt quá số ngày; nhỏ hơn mọi quy tắc thì dùng quy tắc đầu (đơn dưới 3 ngày: 1 cấp)
        var rule = rules.LastOrDefault(r => r.FromDays <= days) ?? rules[0];
        var roles = new List<string> { rule.Approver1 };
        if (rule.Levels >= 2) roles.Add(rule.Approver2 ?? Roles.Admin);

        var deptManagerId = await db.Departments.Where(d => d.Id == emp.DepartmentId)
            .Select(d => d.ManagerId).FirstOrDefaultAsync();

        for (var i = 0; i < roles.Count; i++)
        {
            var role = roles[i];
            Employee? approver = null;
            if (role == RoleDirect)
            {
                var mid = emp.ManagerId ?? deptManagerId;
                if (mid != null && mid != emp.Id)
                    approver = await db.Employees.FirstOrDefaultAsync(e => e.Id == mid && e.Status != EmployeeStatus.Resigned);
                if (approver == null) role = Roles.Admin;   // không có quản lý hợp lệ: chuyển cho Quản trị khác
            }
            if (role == Roles.Admin) approver = await FindAdmin(emp.Id);
            if (approver == null) return (steps, "Chưa có người duyệt hợp lệ");
            steps.Add(new FlowStep(i + 1, role, approver.Id, approver.FullName));
        }
        return (steps, null);
    }

    private async Task<Evaluation> Evaluate(LeaveRequestInput req, Employee emp, bool requireReason)
    {
        var ev = new Evaluation();
        if (req.LeaveTypeId == null) { ev.Error = "Vui lòng chọn loại nghỉ"; return ev; }
        var type = await db.LeaveTypes.FindAsync(req.LeaveTypeId);
        if (type == null) { ev.Error = "Loại nghỉ không còn tồn tại"; return ev; }
        if (req.FromDate == null || req.ToDate == null) { ev.Error = "Vui lòng chọn ngày nghỉ"; return ev; }

        var from = req.FromDate.Value;
        var to = req.ToDate.Value;
        var session = string.IsNullOrEmpty(req.Session) ? "FULL" : req.Session;
        if (session is not ("FULL" or "MORNING" or "AFTERNOON")) { ev.Error = "Buổi nghỉ không hợp lệ"; return ev; }
        if (to < from) { ev.Error = "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu"; return ev; }
        if (from < DateOnly.FromDateTime(DateTime.Today)) { ev.Error = "Từ ngày không được trước ngày hiện tại"; return ev; }
        if (session != "FULL" && from != to) { ev.Error = "Chỉ được chọn nửa ngày khi Từ ngày bằng Đến ngày"; return ev; }
        if (requireReason)
        {
            var reason = req.Reason?.Trim() ?? "";
            if (reason.Length == 0) { ev.Error = "Vui lòng nhập lý do"; return ev; }
            if (reason.Length > 500) { ev.Error = "Lý do tối đa 500 ký tự"; return ev; }
        }

        ev.Days = await CountDays(from, to, session);

        // Trùng lịch với đơn đang chờ hoặc đã duyệt (cho phép 1 đơn sáng + 1 đơn chiều cùng ngày)
        var others = await db.LeaveRequests
            .Where(r => r.EmployeeId == emp.Id && r.Status != RequestStatus.Rejected && r.Status != RequestStatus.Canceled
                        && r.FromDate <= to && r.ToDate >= from)
            .ToListAsync();
        foreach (var o in others)
        {
            var halfBoth = from == to && o.FromDate == from && o.ToDate == from
                           && session != "FULL" && o.Session != "FULL" && session != o.Session;
            if (!halfBoth)
            {
                ev.Error = $"Trùng lịch với đơn đã gửi ({o.FromDate:dd/MM} – {o.ToDate:dd/MM})";
                return ev;
            }
        }

        if (ev.Days == 0) { ev.Error = "Khoảng thời gian đã chọn không có ngày làm việc nào"; return ev; }

        if (type.HasOwnBalance)
        {
            var year = from.Year;   // đơn vắt qua năm tính theo năm bắt đầu
            var bal = await db.LeaveBalances.FirstOrDefaultAsync(b => b.EmployeeId == emp.Id && b.LeaveTypeId == type.Id && b.Year == year);
            if (bal == null) { ev.Error = $"Chưa có số phép năm {year} cho loại nghỉ này, vui lòng liên hệ quản trị"; return ev; }
            ev.Balance = bal;
            ev.Remaining = bal.Total - bal.Used - bal.Held;
            if (ev.Days > ev.Remaining) { ev.Error = "Vượt số phép còn lại"; return ev; }
        }

        var (steps, error) = await BuildFlow(emp, ev.Days.Value);
        ev.Steps = steps;
        ev.Error = error;
        return ev;
    }

    private async Task<string> NextCode()
    {
        var last = await db.LeaveRequests.OrderByDescending(r => r.Id).Select(r => r.Code).FirstOrDefaultAsync();
        var n = 0;
        if (last != null && last.Length > 2 && int.TryParse(last[2..], out var v)) n = v;
        return $"DN{n + 1:D4}";
    }

    private void Notify(int recipientId, string content, int? requestId = null, LeaveRequest? request = null)
    {
        db.Notifications.Add(new Notification { RecipientId = recipientId, Content = content, RequestId = requestId, Request = request });
    }

    private bool CanAct(LeaveRequest r)
    {
        var me = CurrentEmployeeId;
        if (r.EmployeeId == me) return false;   // không tự duyệt đơn của mình
        var isAdmin = CurrentRole == Roles.Admin;
        if (r.Status == RequestStatus.PendingL1) return r.Approver1Id == me || (r.Approver1Role == Roles.Admin && isAdmin);
        if (r.Status == RequestStatus.PendingL2) return r.Approver2Id == me || (r.Approver2Role == Roles.Admin && isAdmin);
        return false;
    }

    private Task<LeaveBalance?> GetBalance(LeaveRequest r) =>
        db.LeaveBalances.FirstOrDefaultAsync(b => b.EmployeeId == r.EmployeeId && b.LeaveTypeId == r.LeaveTypeId && b.Year == r.FromDate.Year);

    private static string Range(LeaveRequest r) =>
        r.FromDate == r.ToDate ? r.FromDate.ToString("dd/MM/yyyy") : $"{r.FromDate:dd/MM/yyyy} – {r.ToDate:dd/MM/yyyy}";

    // ---------- Xem trước khi gửi ----------

    [HttpGet("preview")]
    public async Task<IActionResult> Preview(int? leaveTypeId, DateOnly? fromDate, DateOnly? toDate, string? session)
    {
        var myId = CurrentEmployeeId;
        var emp = await db.Employees.FirstAsync(e => e.Id == myId);
        var input = new LeaveRequestInput { LeaveTypeId = leaveTypeId, FromDate = fromDate, ToDate = toDate, Session = session };

        // Chưa chọn đủ thông tin: chỉ trả số phép còn lại (nếu có)
        if (leaveTypeId == null || fromDate == null || toDate == null)
        {
            decimal? remaining = null;
            if (leaveTypeId != null)
            {
                var year = (fromDate ?? DateOnly.FromDateTime(DateTime.Today)).Year;
                var bal = await db.LeaveBalances.Where(b => b.EmployeeId == emp.Id && b.LeaveTypeId == leaveTypeId && b.Year == year).FirstOrDefaultAsync();
                if (bal != null) remaining = bal.Total - bal.Used - bal.Held;
            }
            return base.Ok(new { days = (decimal?)null, remaining, error = (string?)null, flow = new List<object>() });
        }

        var ev = await Evaluate(input, emp, false);
        // Lấy số phép còn lại để hiển thị kể cả khi đơn có lỗi khác
        if (ev.Remaining == null)
        {
            var bal = await db.LeaveBalances.Where(b => b.EmployeeId == emp.Id && b.LeaveTypeId == leaveTypeId && b.Year == fromDate.Value.Year).FirstOrDefaultAsync();
            if (bal != null) ev.Remaining = bal.Total - bal.Used - bal.Held;
        }
        var flow = ev.Steps.Select(s => new { s.Level, s.Role, s.ApproverName }).ToList();
        return base.Ok(new { days = ev.Days, remaining = ev.Remaining, error = ev.Error, flow });
    }

    // ---------- Gửi đơn ----------

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] LeaveRequestInput req)
    {
        var myId = CurrentEmployeeId;
        var emp = await db.Employees.FirstAsync(e => e.Id == myId);
        var ev = await Evaluate(req, emp, true);
        if (ev.Error != null) return Fail(ev.Error);

        var steps = ev.Steps;
        var r = new LeaveRequest
        {
            Code = await NextCode(),
            EmployeeId = emp.Id,
            LeaveTypeId = req.LeaveTypeId!.Value,
            FromDate = req.FromDate!.Value,
            ToDate = req.ToDate!.Value,
            Session = string.IsNullOrEmpty(req.Session) ? "FULL" : req.Session,
            Days = ev.Days!.Value,
            Reason = req.Reason!.Trim(),
            Status = RequestStatus.PendingL1,
            CurrentLevel = 1,
            TotalLevels = (byte)steps.Count,
            Approver1Role = steps[0].Role,
            Approver1Id = steps[0].ApproverId,
            Approver2Role = steps.Count > 1 ? steps[1].Role : null,
            Approver2Id = steps.Count > 1 ? steps[1].ApproverId : null
        };
        db.LeaveRequests.Add(r);

        if (ev.Balance != null)   // tạm giữ phép
        {
            ev.Balance.Held += r.Days;
            ev.Balance.UpdatedAt = DateTime.Now;
        }
        db.ApprovalHistories.Add(new ApprovalHistory { Request = r, ActorId = emp.Id, Action = "SUBMIT" });
        Notify(steps[0].ApproverId!.Value, $"Có đơn nghỉ {r.Code} của {emp.FullName} ({Range(r)}) đang chờ bạn duyệt", request: r);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail("Số phép vừa được thay đổi, vui lòng thử lại");
        }
        return base.Ok(new { message = "Đã gửi đơn, đang chờ duyệt cấp 1", id = r.Id });
    }

    // ---------- Danh sách ----------

    [HttpGet("mine")]
    public async Task<IActionResult> Mine(string? status, int? leaveTypeId, int page = 1, int pageSize = 10)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 10;
        var me = CurrentEmployeeId;
        var q = db.LeaveRequests.Where(r => r.EmployeeId == me);
        if (!string.IsNullOrEmpty(status)) q = q.Where(r => r.Status == status);
        if (leaveTypeId != null) q = q.Where(r => r.LeaveTypeId == leaveTypeId);

        var total = await q.CountAsync();
        var items = await q.OrderByDescending(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new
            {
                r.Id, r.Code, leaveTypeName = r.LeaveType!.Name, r.FromDate, r.ToDate, r.Session,
                r.Days, r.Status, r.CurrentLevel, r.TotalLevels
            }).ToListAsync();
        return base.Ok(new { total, items });
    }

    [Authorize(Roles = $"{Roles.Manager},{Roles.Admin}")]
    [HttpGet("pending")]
    public async Task<IActionResult> Pending(string? search, int? departmentId, int? leaveTypeId, int page = 1, int pageSize = 10)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 10;
        var me = CurrentEmployeeId;
        var isAdmin = CurrentRole == Roles.Admin;

        var q = db.LeaveRequests.Where(r => r.EmployeeId != me &&
            ((r.Status == RequestStatus.PendingL1 && (r.Approver1Id == me || (r.Approver1Role == Roles.Admin && isAdmin)))
             || (r.Status == RequestStatus.PendingL2 && (r.Approver2Id == me || (r.Approver2Role == Roles.Admin && isAdmin)))));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(r => r.Employee!.FullName.Contains(s) || r.Employee!.Code.Contains(s) || r.Code.Contains(s));
        }
        if (departmentId != null) q = q.Where(r => r.Employee!.DepartmentId == departmentId);
        if (leaveTypeId != null) q = q.Where(r => r.LeaveTypeId == leaveTypeId);

        var total = await q.CountAsync();
        var items = await q.OrderBy(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new
            {
                r.Id, r.Code, employeeName = r.Employee!.FullName, departmentName = r.Employee!.Department!.Name,
                leaveTypeName = r.LeaveType!.Name, r.FromDate, r.ToDate, r.Session, r.Days, r.CurrentLevel, r.TotalLevels
            }).ToListAsync();
        return base.Ok(new { total, items });
    }

    // ---------- Chi tiết ----------

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var r = await db.LeaveRequests
            .Include(x => x.Employee).ThenInclude(e => e!.Department)
            .Include(x => x.LeaveType)
            .Include(x => x.Approver1).Include(x => x.Approver2)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound(new { message = "Đơn không còn tồn tại" });

        var me = CurrentEmployeeId;
        var canAct = CanAct(r);
        var allowed = r.EmployeeId == me || r.Approver1Id == me || r.Approver2Id == me || canAct
                      || CurrentRole == Roles.Admin
                      || await db.Employees.VisibleTo(CurrentRole, me, false).AnyAsync(e => e.Id == r.EmployeeId);
        if (!allowed) return StatusCode(403, new { message = "Bạn không có quyền xem đơn này" });

        var history = await db.ApprovalHistories.Where(h => h.RequestId == id)
            .OrderBy(h => h.ActedAt).ThenBy(h => h.Id)
            .Select(h => new { h.ActedAt, actorName = h.Actor!.FullName, h.Action, h.Level, h.Note })
            .ToListAsync();

        var deptId = r.Employee!.DepartmentId;
        var coLeavers = await db.LeaveRequests
            .Where(x => x.Id != id && x.Status == RequestStatus.Approved && x.Employee!.DepartmentId == deptId
                        && x.FromDate <= r.ToDate && x.ToDate >= r.FromDate)
            .Select(x => new { employeeName = x.Employee!.FullName, x.FromDate, x.ToDate })
            .ToListAsync();

        return base.Ok(new
        {
            r.Id, r.Code, r.Status, r.CurrentLevel, r.TotalLevels, r.FromDate, r.ToDate, r.Session, r.Days, r.Reason,
            employeeId = r.EmployeeId, employeeCode = r.Employee!.Code, employeeName = r.Employee!.FullName,
            departmentName = r.Employee!.Department!.Name,
            leaveTypeName = r.LeaveType!.Name,
            approver1Name = r.Approver1?.FullName, r.Approver1Role,
            approver2Name = r.Approver2?.FullName, r.Approver2Role,
            canAct,
            canCancel = r.EmployeeId == me && (r.Status == RequestStatus.PendingL1 || r.Status == RequestStatus.PendingL2),
            history, coLeavers
        });
    }

    // ---------- Xử lý ----------

    [HttpPost("{id:int}/approve")]
    public async Task<IActionResult> Approve(int id)
    {
        var r = await db.LeaveRequests.Include(x => x.LeaveType).Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound(new { message = "Đơn không còn tồn tại" });
        if (r.EmployeeId == CurrentEmployeeId) return Fail("Bạn không thể duyệt đơn của chính mình");
        if (r.Status is not (RequestStatus.PendingL1 or RequestStatus.PendingL2)) return Fail("Đơn đã được xử lý bởi người khác");
        if (!CanAct(r)) return StatusCode(403, new { message = "Bạn không có quyền xử lý đơn này ở cấp hiện tại" });

        var me = CurrentEmployeeId;
        var level = r.CurrentLevel;
        db.ApprovalHistories.Add(new ApprovalHistory { RequestId = r.Id, ActorId = me, Action = "APPROVE", Level = level });

        if (level < r.TotalLevels)
        {
            r.CurrentLevel = (byte)(level + 1);
            r.Status = RequestStatus.PendingL2;
            Notify(r.EmployeeId, $"Đơn nghỉ {r.Code} đã được duyệt cấp {level}, đang chờ duyệt cấp {level + 1}", r.Id);
            if (r.Approver2Id != null)
                Notify(r.Approver2Id.Value, $"Có đơn nghỉ {r.Code} của {r.Employee!.FullName} ({Range(r)}) đang chờ bạn duyệt", r.Id);
        }
        else
        {
            r.Status = RequestStatus.Approved;
            var bal = r.LeaveType!.HasOwnBalance ? await GetBalance(r) : null;
            if (bal != null)   // chuyển từ tạm giữ sang đã dùng
            {
                bal.Held = Math.Max(0, bal.Held - r.Days);
                bal.Used += r.Days;
                bal.UpdatedAt = DateTime.Now;
            }
            Notify(r.EmployeeId, $"Đơn nghỉ {r.Code} ({Range(r)}) đã được duyệt", r.Id);
        }
        r.UpdatedAt = DateTime.Now;

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Fail("Đơn đã được xử lý bởi người khác"); }
        return Ok("Đã duyệt đơn");
    }

    [HttpPost("{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, [FromBody] NoteRequest req)
    {
        var r = await db.LeaveRequests.Include(x => x.LeaveType).FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound(new { message = "Đơn không còn tồn tại" });
        if (r.EmployeeId == CurrentEmployeeId) return Fail("Bạn không thể từ chối đơn của chính mình");
        if (r.Status is not (RequestStatus.PendingL1 or RequestStatus.PendingL2)) return Fail("Đơn đã được xử lý bởi người khác");
        if (!CanAct(r)) return StatusCode(403, new { message = "Bạn không có quyền xử lý đơn này ở cấp hiện tại" });

        var note = req.Note?.Trim() ?? "";
        if (note.Length == 0) return Fail("Vui lòng nhập lý do từ chối");
        if (note.Length > 500) return Fail("Lý do từ chối tối đa 500 ký tự");

        r.Status = RequestStatus.Rejected;
        r.UpdatedAt = DateTime.Now;
        await ReturnHeld(r);
        db.ApprovalHistories.Add(new ApprovalHistory { RequestId = r.Id, ActorId = CurrentEmployeeId, Action = "REJECT", Level = r.CurrentLevel, Note = note });
        Notify(r.EmployeeId, $"Đơn nghỉ {r.Code} ({Range(r)}) bị từ chối. Lý do: {note}", r.Id);

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Fail("Đơn đã được xử lý bởi người khác"); }
        return Ok("Đã từ chối đơn");
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var r = await db.LeaveRequests.Include(x => x.LeaveType).FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound(new { message = "Đơn không còn tồn tại" });
        if (r.EmployeeId != CurrentEmployeeId) return StatusCode(403, new { message = "Bạn không có quyền hủy đơn này" });
        if (r.Status is not (RequestStatus.PendingL1 or RequestStatus.PendingL2))
            return Fail("Đơn đã được xử lý xong, không thể hủy");

        r.Status = RequestStatus.Canceled;
        r.UpdatedAt = DateTime.Now;
        await ReturnHeld(r);
        db.ApprovalHistories.Add(new ApprovalHistory { RequestId = r.Id, ActorId = CurrentEmployeeId, Action = "CANCEL" });

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Fail("Số phép vừa được thay đổi, vui lòng thử lại"); }
        return Ok("Đã hủy đơn, số phép tạm giữ đã được hoàn lại");
    }

    // Hoàn lại số phép đang tạm giữ
    private async Task ReturnHeld(LeaveRequest r)
    {
        if (r.LeaveType?.HasOwnBalance != true) return;
        var bal = await GetBalance(r);
        if (bal == null) return;
        bal.Held = Math.Max(0, bal.Held - r.Days);
        bal.UpdatedAt = DateTime.Now;
    }
}
