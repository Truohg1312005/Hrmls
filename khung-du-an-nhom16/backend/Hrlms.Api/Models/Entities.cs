using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrlms.Api.Models;

// Giá trị cố định (khớp file 09 Database Design)
public static class Roles
{
    public const string Employee = "EMPLOYEE";
    public const string Manager = "MANAGER";
    public const string Admin = "ADMIN";
}

public static class AccountStatus
{
    public const string Active = "ACTIVE";
    public const string Locked = "LOCKED";
}

public static class EmployeeStatus
{
    public const string Probation = "PROBATION";
    public const string Official = "OFFICIAL";
    public const string OnLeave = "ON_LEAVE";
    public const string Resigned = "RESIGNED";
}

public static class RequestStatus
{
    public const string PendingL1 = "PENDING_L1";
    public const string PendingL2 = "PENDING_L2";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Canceled = "CANCELED";
}

public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; }
}

public class Department : BaseEntity
{
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(255)] public string? Description { get; set; }
    public int? ManagerId { get; set; }
    public Employee? Manager { get; set; }
}

public class Position : BaseEntity
{
    [MaxLength(100)] public string Name { get; set; } = "";
}

public class Employee : BaseEntity
{
    [MaxLength(20)] public string Code { get; set; } = "";
    [MaxLength(100)] public string FullName { get; set; } = "";
    public DateOnly? BirthDate { get; set; }
    [MaxLength(10)] public string? Gender { get; set; }
    [MaxLength(100)] public string Email { get; set; } = "";
    [Column(TypeName = "varchar(10)")] public string? Phone { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int PositionId { get; set; }
    public Position? Position { get; set; }
    public int? ManagerId { get; set; }
    public Employee? Manager { get; set; }
    public DateOnly StartDate { get; set; }
    [Column(TypeName = "varchar(20)")] public string Status { get; set; } = EmployeeStatus.Official;
}

public class Account : BaseEntity
{
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    [MaxLength(50)] public string Username { get; set; } = "";
    [MaxLength(255)] public string PasswordHash { get; set; } = "";
    [Column(TypeName = "varchar(20)")] public string Role { get; set; } = Roles.Employee;
    [Column(TypeName = "varchar(20)")] public string Status { get; set; } = AccountStatus.Active;
    public bool MustChangePassword { get; set; }
    public int FailedCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public class LeaveType : BaseEntity
{
    [MaxLength(100)] public string Name { get; set; } = "";
    [Column(TypeName = "decimal(4,1)")] public decimal DaysPerYear { get; set; }
    public bool IsPaid { get; set; }
    public bool HasOwnBalance { get; set; }
}

public class LeaveBalance : BaseEntity
{
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int LeaveTypeId { get; set; }
    public LeaveType? LeaveType { get; set; }
    public int Year { get; set; }
    [Column(TypeName = "decimal(4,1)")] public decimal Total { get; set; }
    [Column(TypeName = "decimal(4,1)")] public decimal Used { get; set; }
    [Column(TypeName = "decimal(4,1)")] public decimal Held { get; set; }
    [Timestamp] public byte[]? RowVersion { get; set; }

    [NotMapped] public decimal Remaining => Total - Used - Held;
}

public class BalanceAdjustment : BaseEntity
{
    public int BalanceId { get; set; }
    public LeaveBalance? Balance { get; set; }
    [Column(TypeName = "decimal(4,1)")] public decimal OldTotal { get; set; }
    [Column(TypeName = "decimal(4,1)")] public decimal NewTotal { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    public int AdjustedBy { get; set; }
    [ForeignKey(nameof(AdjustedBy))] public Account? AdjustedByAccount { get; set; }
    public DateTime AdjustedAt { get; set; } = DateTime.Now;
}

public class Holiday : BaseEntity
{
    public DateOnly HolidayDate { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
}

public class WorkWeek : BaseEntity
{
    // 1 = thứ 2 ... 7 = chủ nhật
    public byte DayOfWeek { get; set; }
    public bool IsWorking { get; set; }
}

public class Attendance : BaseEntity
{
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public DateOnly WorkDate { get; set; }
    public TimeOnly? CheckIn { get; set; }
    public TimeOnly? CheckOut { get; set; }
    [Column(TypeName = "decimal(4,1)")] public decimal Hours { get; set; }
    [MaxLength(255)] public string? Note { get; set; }
    [MaxLength(255)] public string? EditReason { get; set; }
    public int? EditedBy { get; set; }
    [ForeignKey(nameof(EditedBy))] public Account? EditedByAccount { get; set; }
    public DateTime? EditedAt { get; set; }
}

public class LeaveRequest : BaseEntity
{
    [Column(TypeName = "varchar(10)")] public string Code { get; set; } = "";
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int LeaveTypeId { get; set; }
    public LeaveType? LeaveType { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    [Column(TypeName = "varchar(10)")] public string Session { get; set; } = "FULL";
    [Column(TypeName = "decimal(4,1)")] public decimal Days { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    [Column(TypeName = "varchar(20)")] public string Status { get; set; } = RequestStatus.PendingL1;
    public byte CurrentLevel { get; set; } = 1;
    public byte TotalLevels { get; set; } = 1;
    [Column(TypeName = "varchar(20)")] public string Approver1Role { get; set; } = "DIRECT_MANAGER";
    [Column(TypeName = "varchar(20)")] public string? Approver2Role { get; set; }
    public int? Approver1Id { get; set; }
    public Employee? Approver1 { get; set; }
    public int? Approver2Id { get; set; }
    public Employee? Approver2 { get; set; }
}

public class ApprovalRule : BaseEntity
{
    [Column(TypeName = "decimal(4,1)")] public decimal FromDays { get; set; }
    [Column(TypeName = "decimal(4,1)")] public decimal ToDays { get; set; }
    public byte Levels { get; set; } = 1;
    [Column(TypeName = "varchar(20)")] public string Approver1 { get; set; } = "DIRECT_MANAGER";
    [Column(TypeName = "varchar(20)")] public string? Approver2 { get; set; }
}

public class ApprovalHistory : BaseEntity
{
    public int RequestId { get; set; }
    public LeaveRequest? Request { get; set; }
    public int ActorId { get; set; }
    public Employee? Actor { get; set; }
    [Column(TypeName = "varchar(20)")] public string Action { get; set; } = "";
    public byte? Level { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public DateTime ActedAt { get; set; } = DateTime.Now;
}

public class Notification : BaseEntity
{
    public int RecipientId { get; set; }
    public Employee? Recipient { get; set; }
    [MaxLength(600)] public string Content { get; set; } = "";
    public int? RequestId { get; set; }
    public LeaveRequest? Request { get; set; }
    public bool IsRead { get; set; }
}
