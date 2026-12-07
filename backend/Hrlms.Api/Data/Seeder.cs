using Hrlms.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Data;

/// <summary>
/// Nạp dữ liệu khởi tạo (file 09, mục 6) và bộ dữ liệu test (file 10, sheet "Dữ liệu test").
/// Chỉ chạy khi bảng Employee còn trống.
/// </summary>
public static class Seeder
{
    public const string TestPassword = "Test@1234";
    public const string TempPassword = "Tam@12345";
    public const int Year = 2026;

    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Employees.AnyAsync()) return;

        // ---- Phòng ban, chức vụ
        var hc = new Department { Name = "Hành chính nhân sự" };
        var kt = new Department { Name = "Kỹ thuật" };
        var kd = new Department { Name = "Kinh doanh" };
        var ht = new Department { Name = "Hỗ trợ" };
        db.Departments.AddRange(hc, kt, kd, ht);

        var truongPhong = new Position { Name = "Trưởng phòng" };
        var chuyenVien = new Position { Name = "Chuyên viên" };
        var nvHoTro = new Position { Name = "Nhân viên hỗ trợ" };
        db.Positions.AddRange(truongPhong, chuyenVien, nvHoTro);
        await db.SaveChangesAsync();

        // ---- Nhân viên
        Employee Emp(string code, string name, string email, Department d, Position p, DateOnly? birth = null) => new()
        {
            Code = code, FullName = name, Email = email, Department = d, Position = p,
            BirthDate = birth, Gender = "Khác", Phone = "0900000000".Substring(0, 7) + code.Substring(2),
            StartDate = new DateOnly(2024, 1, 15), Status = EmployeeStatus.Official
        };
        var nv1 = Emp("NV001", "Nguyễn Văn An", "an.nguyen@hrlms.test", hc, chuyenVien);
        var nv2 = Emp("NV002", "Trần Thị Bình", "binh.tran@hrlms.test", hc, chuyenVien);
        var nv3 = Emp("NV003", "Lê Văn Cường", "cuong.le@hrlms.test", kt, truongPhong);
        var nv4 = Emp("NV004", "Phạm Thị Dung", "dung.pham@hrlms.test", kd, truongPhong);
        var nv5 = Emp("NV005", "Hoàng Văn Em", "em.hoang@hrlms.test", kt, chuyenVien);
        var nv6 = Emp("NV006", "Vũ Thị Phương", "phuong.vu@hrlms.test", kt, chuyenVien);
        var nv7 = Emp("NV007", "Đặng Văn Giang", "giang.dang@hrlms.test", kd, chuyenVien);
        var nv8 = Emp("NV008", "Bùi Thị Hà", "ha.bui@hrlms.test", ht, nvHoTro);
        var nv9 = Emp("NV009", "Phan Văn Khoa", "khoa.phan@hrlms.test", hc, chuyenVien);
        var employees = new[] { nv1, nv2, nv3, nv4, nv5, nv6, nv7, nv8, nv9 };
        db.Employees.AddRange(employees);
        await db.SaveChangesAsync();

        // Quản lý trực tiếp và người phụ trách phòng ban
        nv5.ManagerId = nv3.Id; nv6.ManagerId = nv3.Id; nv7.ManagerId = nv4.Id;
        kt.ManagerId = nv3.Id; kd.ManagerId = nv4.Id;
        await db.SaveChangesAsync();

        // ---- Tài khoản (NV009 chưa có tài khoản; admin01 dùng mật khẩu tạm)
        Account Acc(Employee e, string user, string role, string pwd, bool mustChange = false) => new()
        {
            EmployeeId = e.Id, Username = user, Role = role,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(pwd), MustChangePassword = mustChange
        };
        db.Accounts.AddRange(
            Acc(nv1, "admin01", Roles.Admin, TempPassword, true),
            Acc(nv2, "admin02", Roles.Admin, TestPassword),
            Acc(nv3, "ql.cuong", Roles.Manager, TestPassword),
            Acc(nv4, "ql.dung", Roles.Manager, TestPassword),
            Acc(nv5, "nv.em", Roles.Employee, TestPassword),
            Acc(nv6, "nv.phuong", Roles.Employee, TestPassword),
            Acc(nv7, "nv.giang", Roles.Employee, TestPassword),
            Acc(nv8, "nv.ha", Roles.Employee, TestPassword));

        // ---- Loại nghỉ
        var phepNam = new LeaveType { Name = "Phép năm", DaysPerYear = 12, IsPaid = true, HasOwnBalance = true };
        var nghiOm = new LeaveType { Name = "Nghỉ ốm", DaysPerYear = 6, IsPaid = true, HasOwnBalance = true };
        var khongLuong = new LeaveType { Name = "Không lương", DaysPerYear = 0, IsPaid = false, HasOwnBalance = false };
        db.LeaveTypes.AddRange(phepNam, nghiOm, khongLuong);
        await db.SaveChangesAsync();

        // ---- Số phép năm 2026
        foreach (var e in employees)
        {
            decimal used = e.Code == "NV006" ? 9 : e.Code == "NV007" ? 12 : 0;
            db.LeaveBalances.Add(new LeaveBalance { EmployeeId = e.Id, LeaveTypeId = phepNam.Id, Year = Year, Total = 12, Used = used });
            db.LeaveBalances.Add(new LeaveBalance { EmployeeId = e.Id, LeaveTypeId = nghiOm.Id, Year = Year, Total = 6 });
        }

        // ---- Lịch làm việc: thứ 2 – thứ 6
        for (byte d = 1; d <= 7; d++)
            db.WorkWeeks.Add(new WorkWeek { DayOfWeek = d, IsWorking = d <= 5 });

        // ---- Ngày lễ
        db.Holidays.Add(new Holiday { HolidayDate = new DateOnly(2026, 9, 2), Name = "Quốc khánh" });
        db.Holidays.Add(new Holiday { HolidayDate = new DateOnly(2027, 1, 1), Name = "Tết Dương lịch" });

        // ---- Quy tắc phê duyệt mặc định
        db.ApprovalRules.Add(new ApprovalRule { FromDays = 1, ToDays = 2, Levels = 1, Approver1 = "DIRECT_MANAGER" });
        db.ApprovalRules.Add(new ApprovalRule { FromDays = 3, ToDays = 365, Levels = 2, Approver1 = "DIRECT_MANAGER", Approver2 = "ADMIN" });

        await db.SaveChangesAsync();
    }
}
