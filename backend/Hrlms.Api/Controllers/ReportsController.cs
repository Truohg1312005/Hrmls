using ClosedXML.Excel;
using Hrlms.Api.Data;
using Hrlms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Controllers;

public record EmpRow(string Department, int Probation, int Official, int OnLeave, int Resigned, int Total);
public record TypeCol(int Id, string Name);
public record LeaveRow(string Department, Dictionary<int, decimal> ByType, decimal Total);
public record ReportData(List<EmpRow> Employees, List<TypeCol> Types, List<LeaveRow> Leaves);

[ApiController]
[Authorize(Roles = $"{Roles.Manager},{Roles.Admin}")]
[Route("api/reports")]
public class ReportsController(AppDbContext db) : ApiBase
{
    private static string? CheckRange(DateOnly? from, DateOnly? to)
    {
        if (from == null || to == null) return "Vui lòng chọn khoảng thời gian";
        if (to < from) return "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu";
        if (to.Value.DayNumber - from.Value.DayNumber > 365) return "Khoảng thời gian tối đa 366 ngày";
        return null;
    }

    // Bảng nhân viên theo trạng thái; bảng ngày nghỉ (đơn Đã duyệt có ngày bắt đầu trong khoảng) theo phòng ban và loại nghỉ
    private async Task<ReportData> Build(DateOnly from, DateOnly to, int? departmentId, int? leaveTypeId)
    {
        var emps = db.Employees.VisibleTo(CurrentRole, CurrentEmployeeId, includeSelf: true);
        if (departmentId != null) emps = emps.Where(e => e.DepartmentId == departmentId);
        var empList = await emps
            .Select(e => new { e.Id, e.DepartmentId, DepartmentName = e.Department!.Name, e.Status })
            .ToListAsync();

        var groups = empList.GroupBy(e => new { e.DepartmentId, e.DepartmentName })
            .OrderBy(g => g.Key.DepartmentName).ToList();

        var employeeRows = groups.Select(g => new EmpRow(
            g.Key.DepartmentName,
            g.Count(x => x.Status == EmployeeStatus.Probation),
            g.Count(x => x.Status == EmployeeStatus.Official),
            g.Count(x => x.Status == EmployeeStatus.OnLeave),
            g.Count(x => x.Status == EmployeeStatus.Resigned),
            g.Count())).ToList();

        var typeQuery = db.LeaveTypes.AsQueryable();
        if (leaveTypeId != null) typeQuery = typeQuery.Where(t => t.Id == leaveTypeId);
        var types = await typeQuery.OrderBy(t => t.Id).Select(t => new TypeCol(t.Id, t.Name)).ToListAsync();

        var ids = empList.Select(e => e.Id).ToList();
        var reqs = await db.LeaveRequests
            .Where(r => r.Status == RequestStatus.Approved && r.FromDate >= from && r.FromDate <= to
                        && ids.Contains(r.EmployeeId) && (leaveTypeId == null || r.LeaveTypeId == leaveTypeId))
            .Select(r => new { r.EmployeeId, r.LeaveTypeId, r.Days })
            .ToListAsync();

        var deptOf = empList.ToDictionary(e => e.Id, e => e.DepartmentId);
        var leaveRows = new List<LeaveRow>();
        foreach (var g in groups)
        {
            var mine = reqs.Where(r => deptOf[r.EmployeeId] == g.Key.DepartmentId).ToList();
            var byType = types.ToDictionary(t => t.Id, t => mine.Where(r => r.LeaveTypeId == t.Id).Sum(r => r.Days));
            leaveRows.Add(new LeaveRow(g.Key.DepartmentName, byType, byType.Values.Sum()));
        }
        return new ReportData(employeeRows, types, leaveRows);
    }

    [HttpGet]
    public async Task<IActionResult> Get(DateOnly? fromDate, DateOnly? toDate, int? departmentId, int? leaveTypeId)
    {
        var error = CheckRange(fromDate, toDate);
        if (error != null) return Fail(error);
        var data = await Build(fromDate!.Value, toDate!.Value, departmentId, leaveTypeId);
        var hasLeave = data.Leaves.Any(l => l.Total > 0);
        return base.Ok(new
        {
            employees = data.Employees, types = data.Types, leaves = data.Leaves, hasLeave,
            empty = data.Employees.Count == 0 || !hasLeave
        });
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(DateOnly? fromDate, DateOnly? toDate, int? departmentId, int? leaveTypeId)
    {
        var error = CheckRange(fromDate, toDate);
        if (error != null) return Fail(error);
        var data = await Build(fromDate!.Value, toDate!.Value, departmentId, leaveTypeId);
        if (data.Employees.Count == 0) return Fail("Không có dữ liệu để xuất");

        using var wb = new XLWorkbook();

        var ws1 = wb.AddWorksheet("Nhan vien");
        string[] h1 = ["Phòng ban", "Thử việc", "Chính thức", "Tạm nghỉ", "Đã nghỉ việc", "Tổng"];
        for (var c = 0; c < h1.Length; c++) ws1.Cell(1, c + 1).Value = h1[c];
        var row = 2;
        foreach (var e in data.Employees)
        {
            ws1.Cell(row, 1).Value = e.Department;
            ws1.Cell(row, 2).Value = e.Probation;
            ws1.Cell(row, 3).Value = e.Official;
            ws1.Cell(row, 4).Value = e.OnLeave;
            ws1.Cell(row, 5).Value = e.Resigned;
            ws1.Cell(row, 6).Value = e.Total;
            row++;
        }
        ws1.Row(1).Style.Font.Bold = true;
        ws1.Columns().AdjustToContents();

        var ws2 = wb.AddWorksheet("Ngay nghi");
        ws2.Cell(1, 1).Value = "Phòng ban";
        for (var c = 0; c < data.Types.Count; c++) ws2.Cell(1, c + 2).Value = data.Types[c].Name;
        ws2.Cell(1, data.Types.Count + 2).Value = "Tổng";
        row = 2;
        foreach (var l in data.Leaves)
        {
            ws2.Cell(row, 1).Value = l.Department;
            for (var c = 0; c < data.Types.Count; c++) ws2.Cell(row, c + 2).Value = l.ByType[data.Types[c].Id];
            ws2.Cell(row, data.Types.Count + 2).Value = l.Total;
            row++;
        }
        ws2.Row(1).Style.Font.Bold = true;
        ws2.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        var name = $"BaoCao_{fromDate:yyyy-MM}.xlsx";
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }
}
