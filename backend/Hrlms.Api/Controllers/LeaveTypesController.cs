using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public class LeaveTypeRequest
{
    public string? Name { get; set; }
    public decimal? DaysPerYear { get; set; }
    public bool IsPaid { get; set; }
    public bool HasOwnBalance { get; set; }
}

public class AdjustRequest
{
    public decimal? NewTotal { get; set; }
    public string? Reason { get; set; }
}

[ApiController]
[Authorize]
[Route("api/leave-types")]
public class LeaveTypesController(AppDbContext db) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var items = await db.LeaveTypes.OrderBy(t => t.Id)
            .Select(t => new { t.Id, t.Name, t.DaysPerYear, t.IsPaid, t.HasOwnBalance })
            .ToListAsync();
        return base.Ok(items);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] LeaveTypeRequest req)
    {
        var error = await Validate(req, null);
        if (error != null) return Fail(error);

        var t = new LeaveType
        {
            Name = req.Name!.Trim(),
            DaysPerYear = req.DaysPerYear!.Value,
            IsPaid = req.IsPaid,
            HasOwnBalance = req.HasOwnBalance
        };
        db.LeaveTypes.Add(t);
        await db.SaveChangesAsync();

        // Loại nghỉ có số dư riêng: tạo số phép năm hiện tại cho nhân viên chưa nghỉ việc
        if (t.HasOwnBalance)
        {
            var year = DateTime.Today.Year;
            var ids = await db.Employees.Where(e => e.Status != EmployeeStatus.Resigned).Select(e => e.Id).ToListAsync();
            foreach (var eid in ids)
                db.LeaveBalances.Add(new LeaveBalance { EmployeeId = eid, LeaveTypeId = t.Id, Year = year, Total = t.DaysPerYear });
            await db.SaveChangesAsync();
        }
        return Ok("Đã lưu loại nghỉ");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] LeaveTypeRequest req)
    {
        var t = await db.LeaveTypes.FindAsync(id);
        if (t == null) return NotFound(new { message = "Loại nghỉ không còn tồn tại" });
        var error = await Validate(req, id);
        if (error != null) return Fail(error);

        // Thay đổi chỉ áp dụng cho số phép tạo sau này; số phép đã cấp điều chỉnh bằng chức năng "Điều chỉnh số phép"
        t.Name = req.Name!.Trim();
        t.DaysPerYear = req.DaysPerYear!.Value;
        t.IsPaid = req.IsPaid;
        t.HasOwnBalance = req.HasOwnBalance;
        t.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return Ok("Đã lưu loại nghỉ");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await db.LeaveTypes.FindAsync(id);
        if (t == null) return NotFound(new { message = "Loại nghỉ không còn tồn tại" });
        if (await db.LeaveRequests.AnyAsync(r => r.LeaveTypeId == id))
            return Fail("Không thể xóa: loại nghỉ đã có đơn sử dụng");

        var balances = await db.LeaveBalances.Where(b => b.LeaveTypeId == id).ToListAsync();
        var balanceIds = balances.Select(b => b.Id).ToList();
        var adjustments = await db.BalanceAdjustments.Where(a => balanceIds.Contains(a.BalanceId)).ToListAsync();
        db.BalanceAdjustments.RemoveRange(adjustments);
        db.LeaveBalances.RemoveRange(balances);
        db.LeaveTypes.Remove(t);
        await db.SaveChangesAsync();
        return Ok("Đã xóa loại nghỉ");
    }

    private async Task<string?> Validate(LeaveTypeRequest r, int? id)
    {
        var name = r.Name?.Trim() ?? "";
        if (name.Length == 0) return "Vui lòng nhập tên loại nghỉ";
        if (name.Length > 100) return "Tên loại nghỉ tối đa 100 ký tự";
        if (await db.LeaveTypes.AnyAsync(t => t.Name == name && t.Id != id)) return "Tên loại nghỉ đã tồn tại";
        if (r.DaysPerYear == null || r.DaysPerYear < 0 || r.DaysPerYear > 365 || r.DaysPerYear % 0.5m != 0)
            return "Số ngày mỗi năm phải từ 0 đến 365";
        return null;
    }
}

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/balances")]
public class BalancesController(AppDbContext db) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> List(int? leaveTypeId, string? search, int? year, int page = 1, int pageSize = 10)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 10;
        var y = year ?? DateTime.Today.Year;

        var q = db.LeaveBalances.Where(b => b.Year == y);
        if (leaveTypeId != null) q = q.Where(b => b.LeaveTypeId == leaveTypeId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(b => b.Employee!.FullName.Contains(s) || b.Employee!.Code.Contains(s));
        }

        var total = await q.CountAsync();
        var items = await q.OrderBy(b => b.Employee!.Code).ThenBy(b => b.LeaveTypeId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(b => new
            {
                b.Id, b.EmployeeId, code = b.Employee!.Code, fullName = b.Employee!.FullName,
                employeeStatus = b.Employee!.Status,
                b.LeaveTypeId, leaveTypeName = b.LeaveType!.Name,
                b.Total, b.Used, b.Held, remaining = b.Total - b.Used - b.Held
            }).ToListAsync();
        return base.Ok(new { total, year = y, items });
    }

    [HttpPost("{id:int}/adjust")]
    public async Task<IActionResult> Adjust(int id, [FromBody] AdjustRequest req)
    {
        var b = await db.LeaveBalances.Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == id);
        if (b == null) return NotFound(new { message = "Số phép không còn tồn tại" });
        if (b.Employee?.Status == EmployeeStatus.Resigned)
            return Fail("Nhân viên đã nghỉ việc, không thể điều chỉnh");

        var reason = req.Reason?.Trim() ?? "";
        if (reason.Length == 0) return Fail("Vui lòng nhập lý do điều chỉnh");
        if (reason.Length > 500) return Fail("Lý do điều chỉnh tối đa 500 ký tự");
        var nt = req.NewTotal;
        if (nt == null || nt < 0 || nt > 365 || nt % 0.5m != 0)
            return Fail("Số phép mới phải từ 0 đến 365 và là bội của 0,5");
        if (nt < b.Held) return Fail("Số phép mới thấp hơn số đang tạm giữ");
        if (nt < b.Used + b.Held) return Fail("Số phép mới thấp hơn số đã dùng và đang tạm giữ");

        db.BalanceAdjustments.Add(new BalanceAdjustment
        {
            BalanceId = b.Id,
            OldTotal = b.Total,
            NewTotal = nt.Value,
            Reason = reason,
            AdjustedBy = CurrentAccountId,
            AdjustedAt = DateTime.Now
        });
        b.Total = nt.Value;
        b.UpdatedAt = DateTime.Now;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail("Số phép vừa được thay đổi bởi thao tác khác, vui lòng tải lại và thử lại");
        }
        return Ok("Đã điều chỉnh số phép");
    }
}
