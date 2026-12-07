// Nhãn tiếng Việt cho các giá trị trạng thái, vai trò (khớp file 09)
export const EMP_STATUS = {
  PROBATION: { text: "Thử việc", color: "gold" },
  OFFICIAL: { text: "Chính thức", color: "green" },
  ON_LEAVE: { text: "Tạm nghỉ", color: "blue" },
  RESIGNED: { text: "Đã nghỉ việc", color: "default" },
};
export const EMP_STATUS_OPTIONS = Object.entries(EMP_STATUS).map(([value, v]) => ({ value, label: v.text }));

export const ACC_STATUS = {
  ACTIVE: { text: "Hoạt động", color: "green" },
  LOCKED: { text: "Bị khóa", color: "red" },
};
export const ACC_STATUS_OPTIONS = Object.entries(ACC_STATUS).map(([value, v]) => ({ value, label: v.text }));

export const ROLE_OPTIONS = [
  { value: "EMPLOYEE", label: "Nhân viên" },
  { value: "MANAGER", label: "Quản lý" },
  { value: "ADMIN", label: "Quản trị" },
];

export const GENDER_OPTIONS = ["Nam", "Nữ", "Khác"].map((v) => ({ value: v, label: v }));

export const DAY_NAMES = { 1: "Thứ 2", 2: "Thứ 3", 3: "Thứ 4", 4: "Thứ 5", 5: "Thứ 6", 6: "Thứ 7", 7: "Chủ nhật" };
