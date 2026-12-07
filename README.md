# Xây dựng hệ thống quản lý nhân sự và nghỉ phép cho VNPT Kiến An, Hải Phòng trên nền tảng Web

Công nghệ: ReactJS (Vite) · ASP.NET Core 10 · SQL Server · Entity Framework Core.

## Cấu trúc thư mục

| Thư mục | Nội dung |
|---|---|
| `backend/Hrlms.Api` | Web API ASP.NET Core (14 bảng theo file 09, đăng nhập JWT) |
| `frontend` | Giao diện React + Ant Design |
| `docs` | Tài liệu dự án (file 01 – 10) |

## Chạy backend

1. Mở `backend/Hrlms.Api/appsettings.json`, sửa `ConnectionStrings:Default` cho đúng tên máy chủ SQL Server của bạn
   (mặc định `.\\SQLEXPRESS01`, dùng Windows Authentication).
2. Mở Terminal tại thư mục `backend/Hrlms.Api` và chạy:
   ```
   dotnet run
   ```
3. Lần chạy đầu tiên hệ thống tự **tạo cơ sở dữ liệu `HRLMS`** và nạp dữ liệu mẫu.
   Mở Swagger tại http://localhost:5080/swagger để thử API.
4. Muốn xóa sạch và tạo lại dữ liệu: đặt `Database:Recreate` = `true`, chạy một lần, rồi đặt lại `false`.

## Chạy frontend

```
cd frontend
npm install
npm run dev
```
Mở http://localhost:5173. Nếu backend chạy ở địa chỉ khác, sao chép `.env.example` thành `.env` và sửa `VITE_API_URL`.

## Tài khoản mẫu (mật khẩu chung `Test@1234`)

| Tên đăng nhập | Vai trò | Ghi chú |
|---|---|---|
| `admin01` | Quản trị | Lần đầu dùng mật khẩu tạm `Tam@12345`, hệ thống buộc đổi mật khẩu |
| `admin02` | Quản trị | |
| `ql.cuong` | Quản lý | Phụ trách phòng Kỹ thuật |
| `ql.dung` | Quản lý | Phụ trách phòng Kinh doanh |
| `nv.em`, `nv.phuong`, `nv.giang`, `nv.ha` | Nhân viên | `nv.phuong` còn 3 ngày phép, `nv.giang` hết phép, `nv.ha` không có quản lý trực tiếp |

Dữ liệu mẫu trùng với sheet "Dữ liệu test" của file 10 Testcase.
