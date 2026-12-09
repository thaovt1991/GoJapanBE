# GoJapan Backend API

.NET 10 Web API với MongoDB cho hệ thống học tiếng Nhật.

## Yêu cầu

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- MongoDB (local hoặc Atlas)

## Cấu hình

Chỉnh sửa `GoJapanBE/appsettings.json`:

```json
"MongoDbSettings": {
  "ConnectionString": "mongodb://localhost:27017",
  "DatabaseName": "GoJapanDB"
}
```

## Chạy dự án

```bash
cd "BE Net/GoJapanBE/GoJapanBE"
dotnet restore
dotnet run
```

API chạy tại: http://localhost:5000  
Swagger UI: http://localhost:5000/swagger

## Tài khoản Admin mặc định


## API Endpoints

| Method | Endpoint | Quyền |
|--------|----------|-------|
| POST | /api/auth/register | Public |
| POST | /api/auth/login | Public |
| POST | /api/courses | Admin |
| GET | /api/courses | Public |
| POST | /api/courses/enroll | Student |
| GET | /api/users/my-courses/{userId} | Owner/Admin |
| GET | /api/courses/{courseId}/lessons | Enrolled Student / Admin |
| DELETE | /api/admin/users/{id} | Admin — xóa mềm (giữ 30 ngày) |
| GET | /api/admin/users/deleted | Admin — danh sách đã xóa mềm |
| PATCH | /api/admin/users/{id}/restore | Admin — khôi phục |
| DELETE | /api/admin/users/{id}/permanent | Admin — xóa vĩnh viễn kèm dữ liệu liên quan |

Job nền `DeletedStudentPurgeService` chạy mỗi 24h, tự xóa vĩnh viễn tài khoản đã xóa mềm quá 30 ngày.
Mỗi request có JWT đều kiểm tra tài khoản còn tồn tại, chưa xóa mềm, chưa bị khóa (`OnTokenValidated`); nếu không → 401.
