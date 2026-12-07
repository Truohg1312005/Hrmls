using Hrlms.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Hrlms.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<BalanceAdjustment> BalanceAdjustments => Set<BalanceAdjustment>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<WorkWeek> WorkWeeks => Set<WorkWeek>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<ApprovalRule> ApprovalRules => Set<ApprovalRule>();
    public DbSet<ApprovalHistory> ApprovalHistories => Set<ApprovalHistory>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Không xóa dây chuyền: tránh lỗi "multiple cascade paths" của SQL Server
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;

        // Quan hệ tường minh để EF không bị nhầm giữa Department.Manager và Employee.Department
        b.Entity<Employee>().HasOne(e => e.Department).WithMany().HasForeignKey(e => e.DepartmentId);
        b.Entity<Department>().HasOne(d => d.Manager).WithMany().HasForeignKey(d => d.ManagerId);
        b.Entity<Employee>().HasOne(e => e.Manager).WithMany().HasForeignKey(e => e.ManagerId);
        
                // Ràng buộc duy nhất (file 09, mục 3)
        b.Entity<Department>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Position>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Employee>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Employee>().HasIndex(x => x.Email).IsUnique();
        b.Entity<Account>().HasIndex(x => x.Username).IsUnique();
        b.Entity<Account>().HasIndex(x => x.EmployeeId).IsUnique();
        b.Entity<LeaveType>().HasIndex(x => x.Name).IsUnique();
        b.Entity<LeaveBalance>().HasIndex(x => new { x.EmployeeId, x.LeaveTypeId, x.Year }).IsUnique();
        b.Entity<Holiday>().HasIndex(x => x.HolidayDate).IsUnique();
        b.Entity<WorkWeek>().HasIndex(x => x.DayOfWeek).IsUnique();
        b.Entity<Attendance>().HasIndex(x => new { x.EmployeeId, x.WorkDate }).IsUnique();
        b.Entity<LeaveRequest>().HasIndex(x => x.Code).IsUnique();

        // Chỉ mục phục vụ truy vấn nhiều
        b.Entity<LeaveRequest>().HasIndex(x => new { x.EmployeeId, x.Status });
        b.Entity<LeaveRequest>().HasIndex(x => new { x.FromDate, x.ToDate });
        b.Entity<Notification>().HasIndex(x => new { x.RecipientId, x.IsRead });

        // Ràng buộc CHECK
        b.Entity<LeaveRequest>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_LeaveRequest_Dates", "[ToDate] >= [FromDate]");
            t.HasCheckConstraint("CK_LeaveRequest_Days", "[Days] > 0");
        });
        b.Entity<LeaveBalance>().ToTable(t =>
            t.HasCheckConstraint("CK_LeaveBalance_Amounts", "[Total] >= 0 AND [Used] >= 0 AND [Held] >= 0 AND [Total] >= [Used] + [Held]"));
        b.Entity<ApprovalRule>().ToTable(t =>
            t.HasCheckConstraint("CK_ApprovalRule_Days", "[FromDays] <= [ToDays]"));
    }
}
