<img src="frontend/admin/public/brand/stu-logo.png" alt="Logo STU" width="80" height="80">

# IT Management · IT Desk

**Đồ án quản lý tài sản CNTT và mô phỏng môi trường làm việc của nhân viên.**

**Trạng thái · Hoàn thành chuyển đổi sang Docker PostgreSQL và sẵn sàng triển khai ngày 03/12/2026.**

IT Desk giúp doanh nghiệp quản lý thiết bị, tài khoản, phần mềm và tài liệu trên các máy dùng chung. Admin quản lý tài sản và cấu hình máy. Employee chọn máy trên trình duyệt, đăng nhập một lần và làm việc trong Desktop/Documents của mình.

Giao diện sử dụng nhận diện STU, tông xanh dương và nền trắng. Cả cổng Admin và Employee cùng thuộc một ứng dụng React.

- [Chức năng và phân quyền](#chức-năng-và-phân-quyền)
- [Quy tắc nghiệp vụ](#quy-tắc-nghiệp-vụ)
- [Công nghệ và kiến trúc](#công-nghệ-và-kiến-trúc)
- [Cài đặt và chạy](#cài-đặt-và-chạy)
- [Kiểm thử](#kiểm-thử)
- [Vận hành và sao lưu](#vận-hành-và-sao-lưu)
- [Tài liệu tham khảo](#tài-liệu-tham-khảo)

## Chức năng và phân quyền

| Phân hệ | Khả năng đã triển khai |
| --- | --- |
| Tài sản | Admin tạo và cập nhật thiết bị, quản lý trạng thái, vị trí, bàn giao/trả máy, **khóa/mở khóa bảo mật máy** kèm mã hóa hai chiều dữ liệu nhân viên và **xuất báo cáo CSV chuẩn Excel**. |
| Tài khoản | Admin tạo, khóa, mở khóa và reset mật khẩu Employee/Technician. Cả 3 vai trò (Admin, Technician, Employee) đều chủ động đổi mật khẩu của mình; hỗ trợ chống brute-force kiểu Windows/Linux (khóa tạm thời non-Admin khi sai 5 lần, giới hạn theo IP cho Admin). |
| Máy mô phỏng | Nhân viên, Admin và Technician chọn máy, đăng nhập vào profile riêng của mình, xem cấu hình, phần mềm và làm việc với tài liệu. |
| Tài liệu | Tạo và sửa TXT/CSV, nhập tài liệu Office/PDF, đọc hoặc tải xuống, đổi tên, di chuyển, sao chép, đưa vào thùng rác (tối đa 10 file), khôi phục và xóa vĩnh viễn. |
| Quota tài khoản | Admin xem tổng số file của nhân viên trên tất cả máy, số file theo từng máy và điều chỉnh một hạn mức chung. |
| Phần mềm | Admin khai báo App/Service từng mục hoặc hàng loạt cho một hay nhiều máy. Nhân viên xem danh sách và gửi yêu cầu xóa có Admin xác nhận tại máy. |
| Nhật ký Admin | Tra cứu tập trung lịch sử thao tác file, khóa/mở khóa máy, bàn giao/thu hồi thiết bị, quản trị tài khoản và quota (hiển thị rõ đối tượng liên quan & chi tiết, hỗ trợ **xuất CSV**). |
| Metadata Admin | Tra cứu tên, phần mở rộng, thư mục, dung lượng, chủ sở hữu, máy và loại kho lưu trữ của file. |
| Yêu cầu hỗ trợ | Employee gửi và theo dõi ticket (có thể gắn thiết bị đang hoạt động); Admin quản lý, phân công cho Technician, đóng ticket và **xuất CSV**; Technician xử lý các ticket được phân công tại `/technician`. |
| Tổng quan Admin | Bảng điều hành ITAM + ITSM: theo dõi nhanh ticket mở/chưa phân công, máy khóa, cảnh báo tài khoản gần chạm quota, thanh tỷ lệ vòng đời thiết bị và top 5 ticket mới nhất. |

### Luồng Employee

```text
Mở website → Chọn máy → Đăng nhập tài khoản Employee
                              ↓
                  Desktop/Documents của mình
                       ├── Chi tiết máy và lịch sử file
                       ├── Danh sách phần mềm
                       ├── Thông tin tài khoản, đổi mật khẩu
                       └── Yêu cầu hỗ trợ
                              ↓
                 Đăng xuất → Đăng nhập lại cùng máy
                              └── Chọn máy khác
```

Đường dẫn gốc `/` đưa người dùng đến `/employee`. Trang đăng nhập hiển thị tên và mã của máy đã chọn. Mọi Employee đang hoạt động được sử dụng các máy Desktop, Laptop và Server ở trạng thái **Sẵn sàng** hoặc **Đã bàn giao** khi máy không bị khóa. Tài khoản **Admin** và **Technician** cũng có thể đăng nhập máy (vào profile riêng, miễn quota và miễn chu kỳ nhắc đổi mật khẩu 7 ngày).

### Cổng Admin

Admin đăng nhập trực tiếp tại `/admin`. Giao diện sử dụng nền navy và thẻ đăng nhập trắng. API kiểm tra vai trò cho từng chức năng quản trị.

| Đường dẫn | Nội dung |
| --- | --- |
| `/employee` | Chọn máy trước khi đăng nhập |
| `/machines/{id}/login` | Đăng nhập vào máy đã chọn |
| `/machines/{id}/desktop` | Desktop/Documents, chi tiết và phần mềm của máy |
| `/employee/tickets` | Yêu cầu hỗ trợ của nhân viên |
| `/technician` | Cổng Kỹ thuật viên: xem, trao đổi và xử lý các ticket được phân công |
| `/admin` | Đăng nhập và tổng quan quản trị |
| `/admin/assets` | Tài sản, bàn giao và cấu hình mô phỏng |
| `/admin/users` | Tài khoản nhân viên |
| `/admin/quotas` | Quota tài khoản |
| `/admin/audit-log` | Nhật ký thao tác file |
| `/admin/files-admin` | Metadata file |
| `/admin/tickets` | Xử lý yêu cầu hỗ trợ |

## Quy tắc nghiệp vụ

### Bàn giao thiết bị và phiên làm việc

Bàn giao ghi nhận người chịu trách nhiệm về tài sản. Quyền sử dụng máy mô phỏng được xác định theo trạng thái tài khoản và thiết bị.

Mỗi máy có tối đa một phiên đang sử dụng hợp lệ. F5 khôi phục đúng Desktop khi phiên và quyền truy cập còn hiệu lực. Khi tab gửi tín hiệu rời trang, máy chủ dành **60 giây** để người dùng quay lại trước khi giải phóng máy. Đổi tab hoặc thu nhỏ cửa sổ vẫn giữ phiên. Nếu tín hiệu rời trang chưa được gửi, phiên tiếp tục chịu hạn gốc tối đa **8 giờ**.

Bấm **Đăng xuất** kết thúc phiên ngay và đưa người dùng về trang đăng nhập của cùng máy. Tại đây có thể chọn **Chọn máy khác**.

### Khóa máy và mã hóa dữ liệu hai chiều

Khi nghi ngờ lộ tài khoản nhân viên hoặc ID máy, Admin có thể **Khóa máy** tại **Tài sản**:

- **Gỡ và chặn nhân viên:** kết thúc ngay mọi phiên Employee đang mở trên máy đó và chặn Employee đăng nhập lại (`423 DEVICE_LOCKED`). Trang chọn máy hiển thị nhãn **Đã khóa**.
- **Mã hóa hai chiều AES-256-GCM:** sinh khóa dữ liệu (DEK) ngẫu nhiên 256-bit cho máy, bọc bằng khóa chủ của máy chủ (`MachineLock__MasterKey`), và mã hóa toàn bộ nội dung file thuộc các profile Employee trên máy với nonce ngẫu nhiên cho từng file.
- **Duy trì quyền quản trị:** trong lúc máy đang khóa, tài khoản **Admin** và **Technician** vẫn đăng nhập được vào profile riêng của mình trên máy đó (không xem nội dung file của Employee).
- **Mở khóa và khôi phục:** khi Admin bấm **Mở khóa máy**, hệ thống giải mã toàn bộ file Employee về đúng từng byte ban đầu và cho phép Employee đăng nhập trở lại. Tiến trình theo dõi cờ mã hóa trên từng file để tự tiếp tục an toàn nếu máy chủ dừng giữa chừng.

### Quyền xem và thao tác file

| Khu vực | Phạm vi hiển thị và quyền sử dụng |
| --- | --- |
| Desktop/Documents, thùng rác | File của người đang đăng nhập trên đúng máy đó. Người dùng có thể thao tác với tài liệu của mình. |
| Chi tiết máy | Thông tin cấu hình và bảng chỉ đọc về file, lịch sử thay đổi (Employee chỉ thấy dữ liệu của chính mình; Admin và Technician thấy toàn bộ máy). |
| Metadata Admin | Thông tin mô tả file trên các máy, có bộ lọc và phân trang. |
| Phần mềm | Danh sách App/Service của máy hiện tại. Đường dẫn cài đặt được cung cấp cho Admin. |

Tên file, phần mở rộng, thư mục, dung lượng và chủ sở hữu là dữ liệu mô tả được dùng khi tra cứu. Quyền mở, sửa hoặc tải nội dung tài liệu được kiểm tra theo **tài khoản sở hữu, máy và phiên làm việc**.

Nhật ký theo dõi bảy thao tác thành công gồm **tạo, cập nhật, đổi tên, di chuyển, sao chép, đưa vào thùng rác và khôi phục**. Sự kiện lịch sử thiếu tên file hiển thị **Chưa ghi tên**.

### Quota chung theo tài khoản

Mỗi Employee có mặc định **10 file trên tất cả máy**. File của từng máy nằm trong hồ sơ riêng của nhân viên, còn số lượng được cộng dồn cho tài khoản.

| Ví dụ với hạn mức 10 file | Đã dùng trên máy | Tổng đã dùng | Còn lại cho tài khoản |
| --- | --- | --- | --- |
| An lưu 7 file trên máy A | 7 | 7 | 3 |
| An sang máy B và lưu thêm 3 file | 3 | 10 | 0 |

- Tạo, nhập, sao chép và khôi phục cần một suất trống.
- Sửa nội dung, đổi tên và di chuyển giữ nguyên số file.
- Đưa file vào thùng rác trả lại một suất quota; thùng rác giới hạn tối đa **10 file** mỗi tài khoản Employee và hỗ trợ **Xóa vĩnh viễn** để giải phóng dung lượng ngay.
- App/Service do Admin khai báo được miễn quota tài liệu.
- Khi Admin hạ hạn mức xuống dưới số đã dùng, tài khoản ở trạng thái vượt quota. Nhân viên cần giảm số file hoặc được Admin tăng hạn mức trước khi thêm file.

Các yêu cầu ghi đồng thời được kiểm soát trong giao dịch để bảo vệ hạn mức chung giữa nhiều máy. Mã yêu cầu giúp hệ thống nhận diện thao tác gửi lại khi mạng bị gián đoạn.

### Mật khẩu Employee

Tài khoản được tạo hoặc reset qua giao diện Admin dùng mật khẩu mặc định của đồ án `12345Az@`. Employee có thể đổi tại **Thông tin tài khoản** sau khi đăng nhập máy.

| Mốc thời gian | Hành vi |
| --- | --- |
| Đăng nhập đầu tiên sau tạo/reset | Bắt đầu chu kỳ bảy ngày, hiển thị nhắc đổi mật khẩu, có thể đổi ngay hoặc bỏ qua. |
| Sau 4, 5 và 6 ngày | Nhắc lại nếu chưa đổi mật khẩu, tương ứng ngày 5, 6 và 7. |
| Đủ 7 ngày | Khóa tài khoản chưa hoàn tất đổi mật khẩu. |
| Admin mở lại tài khoản bị khóa vì quá hạn | Giữ mật khẩu hiện tại và bắt đầu chu kỳ mới từ lần đăng nhập tiếp theo. |
| Đổi mật khẩu thành công | Kết thúc chu kỳ nhắc và yêu cầu đăng nhập lại bằng mật khẩu mới. |

Bỏ qua thông báo giữ nguyên thời hạn đã bắt đầu.

### App/Service và ticket

Admin khai báo phần mềm trong **Tài sản → Cấu hình mô phỏng** hoặc **Thêm phần mềm hàng loạt**. Một lượt hỗ trợ tối đa **50 máy**, mỗi máy tối đa **200 mục**. Mục đã trùng tên và phân loại trên cùng máy được bỏ qua, kèm thống kê kết quả theo máy.

Khi Employee chọn **Yêu cầu xóa**, Admin xác nhận tài khoản ngay trong hộp thoại trên máy đó. Yêu cầu gắn với đúng máy, phần mềm, phiên Employee và phiên bản cấu hình.

Ticket đi theo trạng thái **Mở → Đang xử lý → Đã xử lý → Đóng** (hỗ trợ mở lại từ Đã xử lý về Đang xử lý). Employee gửi và theo dõi ticket của mình; Admin quản trị toàn bộ và phân công cho **Technician** xử lý tại `/technician`. Ticket đã đóng (`Closed`) khóa chỉnh sửa phân công và bình luận.

## Công nghệ và kiến trúc

| Thành phần | Công nghệ |
| --- | --- |
| Giao diện | React 19, TypeScript, Vite 6, Ant Design 5 |
| API | ASP.NET Core, .NET 10 |
| Xác thực | ASP.NET Core Identity, JWT, phân quyền theo vai trò |
| Truy cập dữ liệu | Entity Framework Core 10, PostgreSQL (`Npgsql`) |
| Database & Triển khai | PostgreSQL 16 (`postgres:16-alpine`), Docker Compose, Nginx |
| Nội dung tài liệu | Kho file riêng trên máy chủ / Docker volume |
| Kiểm thử | xUnit trên PostgreSQL thật, Node.js Test Runner, Playwright |

```mermaid
flowchart LR
    Browser["Trình duyệt · Admin / Employee"] --> Web["React SPA / Nginx"]
    Web -->|"/api"| API["ASP.NET Core Web API"]
    API --> PG[("PostgreSQL 16 · metadata")]
    API --> Storage[("Kho tài liệu riêng · Volume")]
```

Backend được tổ chức thành bốn project. **Domain** chứa thực thể và quy tắc nghiệp vụ. **Application** định nghĩa hợp đồng và giao diện dịch vụ. **Infrastructure** triển khai lưu trữ, xác thực và các dịch vụ. **API** cung cấp endpoint, xác thực request và phân quyền.

```text
backend/
├── docker-compose.yml
├── ITManagement.slnx
├── src/
│   ├── ITManagement.Domain/
│   ├── ITManagement.Application/
│   ├── ITManagement.Infrastructure/
│   │   └── Persistence/PostgreSqlMigrations/
│   └── ITManagement.API/
│       └── Dockerfile
└── tests/
    └── ITManagement.IntegrationTests/

frontend/
└── admin/
    ├── Dockerfile
    ├── nginx.conf
    ├── src/
    │   ├── api/
    │   ├── pages/
    │   ├── layouts/
    │   ├── types/
    │   └── demo/
    └── public/brand/

TIEN_DO_DO_AN.md        # Tiến độ, quyết định và kết quả nghiệm thu
```

Nội dung tài liệu được lưu theo định danh máy, tài khoản và hồ sơ. PostgreSQL lưu tên file, thư mục, quyền sở hữu và tham chiếu đến nội dung. Kho mặc định khi chạy API cục bộ là `backend/src/ITManagement.API/storage/simulation` (và `/app/storage/simulation` trên volume `file_storage` khi chạy Docker Compose).

Cấu hình máy và App/Service do Admin khai báo phục vụ môi trường mô phỏng web. Cấu hình vận hành sử dụng `Simulation__UseAgent=false`.

## Cài đặt và chạy

### Yêu cầu môi trường

| Công cụ | Yêu cầu |
| --- | --- |
| Docker | Docker Desktop (hoặc Docker Engine + Compose v2) |
| .NET | SDK hỗ trợ `net10.0` (khi chạy hoặc kiểm thử trực tiếp trên máy) |
| Node.js | 22.18 trở lên kèm `npm` (khi chạy giao diện phát triển) |
| Database | Container `itmanagement_db` (`postgres:16-alpine`), database `itmanagement` |

### Cách 1: Chạy phát triển với Docker PostgreSQL

Chỉ bật PostgreSQL trong Docker, còn API và giao diện chạy trực tiếp để thuận tiện phát triển:

**Bước 1 — Khởi chạy PostgreSQL container:**

```bash
docker compose -f backend/docker-compose.yml up -d postgres
```

**Bước 2 — Terminal thứ nhất chạy API (cổng `5038`):**

```bash
dotnet restore backend/ITManagement.slnx
dotnet run --project backend/src/ITManagement.API --launch-profile http
```

**Bước 3 — Terminal thứ hai chạy giao diện (cổng `5173`):**

```bash
npm --prefix frontend/admin ci
npm --prefix frontend/admin run dev -- --host 127.0.0.1
```

| Địa chỉ | Mục đích |
| --- | --- |
| [Employee](http://127.0.0.1:5173/employee?demo=0) | Chọn máy và đăng nhập nhân viên |
| [Admin](http://127.0.0.1:5173/admin?demo=0) | Đăng nhập quản trị |
| [Swagger](http://localhost:5038/swagger) | Tra cứu API trong môi trường Development |
| [Kiểm tra kết nối](http://127.0.0.1:5173/api/machines) | Kiểm tra giao diện gọi được API và database |

### Cách 2: Triển khai trọn gói bằng Docker Compose (Chuẩn bị Deploy / Server)

File `backend/docker-compose.yml` đóng gói đầy đủ ba dịch vụ: `postgres` (PostgreSQL 16), `api` (ASP.NET Core 10) và `web` (Nginx phục vụ bản build React và reverse-proxy `/api` sang `api:8080`).

```bash
# Đặt khóa ký JWT và khóa chủ mã hóa khóa máy (bắt buộc tối thiểu 32 byte)
export JWT_SECRET='thay-bang-khoa-bi-mat-toi-thieu-32-ky-tu-an-toan'
export MACHINE_LOCK_MASTER_KEY='thay-bang-khoa-chu-ma-hoa-may-toi-thieu-32-ky-tu'

# Chỉ bắt buộc khi database hoàn toàn trống chưa có tài khoản admin
export SEED_ADMIN_PASSWORD='MatKhauAdmin@123'

docker compose -f backend/docker-compose.yml up -d --build
```

| Dịch vụ | Cổng mặc định | Mục đích |
| --- | --- | --- |
| `web` (`itmanagement_web`) | `http://127.0.0.1:8088` | Giao diện Employee/Admin và proxy `/api` |
| `api` (`itmanagement_api`) | `http://127.0.0.1:8080` | REST API trực tiếp |
| `postgres` (`itmanagement_db`) | `127.0.0.1:5432` | PostgreSQL 16 lưu trên volume `postgres_data` |

### Cách 3: Triển khai Cloud với Neon (DB) + Render (Backend) + Vercel (Frontend)

Repository đã cấu hình sẵn `render.yaml`, `backend/src/ITManagement.API/Dockerfile` (tự nhận `PORT` động + `/health`), `PostgresConnectionString` (tự đọc thẳng link `postgresql://...` của Neon) và `frontend/admin/vercel.json` (chống lỗi 404 khi F5). Sau khi push code lên Git, chỉ cần thao tác dán link trên 3 nền tảng:

1. **Neon (Database PostgreSQL):**
   - Tạo Project trên Neon (chọn region **Singapore** để gần Render) → sao chép **Connection string** dạng `postgresql://...`.
   - *(Tùy chọn nếu muốn mang toàn bộ dữ liệu đã chuẩn bị từ Docker local lên Neon)*:
     ```bash
     docker exec itmanagement_db pg_dump -U postgres -d itmanagement --clean --if-exists > itmanagement.sql
     psql "<NEON_CONNECTION_STRING>" -f itmanagement.sql
     ```
2. **Render (Backend .NET 10 Docker):**
   - Chọn **New → Blueprint** và kết nối repository (Render tự đọc `render.yaml` ở thư mục gốc), hoặc tạo **Web Service (Docker)** với `Root Directory = backend`, `Dockerfile Path = src/ITManagement.API/Dockerfile`, `Health Check Path = /health`.
   - Chỉ cần dán 3 biến môi trường (`JWT_SECRET` và `MACHINE_LOCK_MASTER_KEY` được Render tự sinh sẵn):
     - `DATABASE_URL` = dán thẳng Connection string từ Neon (`postgresql://...`)
     - `FRONTEND_URL` = dán domain Vercel sau bước 3 (ví dụ `https://it-desk.vercel.app`)
     - `SEED_ADMIN_PASSWORD` = mật khẩu admin (chỉ cần khi DB Neon đang trống; nếu đã nạp `itmanagement.sql` thì hệ thống giữ nguyên tài khoản cũ)
   - Sau khi deploy xong, sao chép URL Render (ví dụ `https://itmanagement-api.onrender.com`) và kiểm tra `GET /health` trả `{"status":"ok"}`.
3. **Vercel (Frontend React + Vite):**
   - Import repository → đặt **Root Directory** là `frontend/admin`.
   - Thêm duy nhất 1 biến môi trường:
     - `VITE_API_BASE_URL` = `https://<ten-service>.onrender.com/api` (có hoặc không có `/api` ở cuối đều được tự chuẩn hóa).
   - Deploy → lấy domain `https://<ten-app>.vercel.app` dán ngược vào `FRONTEND_URL` trên Render (và redeploy/restart nhẹ Render để áp dụng CORS).

> **Lưu trữ bền vững trên Render Free + Neon:** nội dung file mô phỏng được lưu mặc định dạng `bytea` trong bảng `profile_file_blobs` trên PostgreSQL/Neon (`Simulation__BlobStorage=Database`), đảm bảo file không bao giờ bị mất khi container Render Free ngủ sau 15 phút hoặc redeploy. Worker nền quét hết hạn mật khẩu được đặt `PasswordPolicy__ExpiryScanMinutes=0` trên Render (vì hết hạn 7 ngày vẫn được kiểm tra tức thì lúc đăng nhập và xác thực JWT), giúp Neon Free tự scale-to-zero tiết kiệm hạn mức compute.

### Cấu hình môi trường

API đọc cấu hình từ `appsettings.json`, `appsettings.Development.json` và biến môi trường.

| Biến | Ý nghĩa |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | Chuỗi kết nối PostgreSQL (`Host=...;Port=5432;Database=...;Username=...;Password=...`) |
| `Jwt__Secret` | Khóa ký JWT riêng, tối thiểu 32 byte |
| `MachineLock__MasterKey` | Khóa chủ bọc DEK khi khóa máy (AES-256-GCM), tối thiểu 32 byte hoặc Base64 32 byte (biến thay thế: `MACHINE_LOCK_MASTER_KEY`) |
| `Simulation__UseAgent` | `false` cho luồng mô phỏng web |
| `Simulation__BlobStorage` | `Database` (mặc định, lưu `bytea` bền vững trong PostgreSQL) hoặc `Disk` |
| `Simulation__StorageRoot` | Đường dẫn kho tài liệu mô phỏng khi dùng `Simulation__BlobStorage=Disk` |
| `PasswordPolicy__ExpiryScanMinutes` | Chu kỳ quét nền quá hạn mật khẩu (mặc định `15` phút; đặt `0` cho môi trường serverless/Neon) |
| `RateLimiting__LoginPermitLimit` | Số lượt gọi `/api/auth/login` tối đa mỗi phút trên một IP (mặc định `15`) |
| `FileStorage__RootPath` | Đường dẫn gốc kho lưu trữ file |
| `Database__InitializeOnStartup` | Bật tự động chạy migration và seed khi khởi động |
| `SeedAdmin__Password` | Mật khẩu Admin khi khởi tạo database trống mới |

Ví dụ cấu hình kết nối PostgreSQL trong Git Bash khi chạy API ngoài Docker:

```bash
export ConnectionStrings__DefaultConnection='Host=127.0.0.1;Port=5432;Database=itmanagement;Username=postgres;Password=postgres'
export Simulation__UseAgent=false
```

Nếu môi trường chưa có khóa JWT riêng (ngoài `Development`), nhập khóa trước khi chạy API:

```bash
read -rsp "Khóa JWT riêng, tối thiểu 32 byte: " Jwt__Secret
printf '\n'
export Jwt__Secret
```

### Khởi tạo database trống mới

Khi dựng trên một instance PostgreSQL hoàn toàn mới chưa có dữ liệu, có thể áp dụng migration bằng `dotnet ef` hoặc bật khởi tạo một lần:

```bash
docker compose -f backend/docker-compose.yml up -d postgres
dotnet restore backend/ITManagement.slnx
read -rsp "Mật khẩu Admin khởi tạo: " SeedAdmin__Password
printf '\n'
export SeedAdmin__Password
export Database__InitializeOnStartup=true
dotnet run --project backend/src/ITManagement.API --launch-profile http
```

Sau khi khởi tạo thành công, dừng API bằng **Ctrl+C**, bỏ hai biến khởi tạo và chạy lại bình thường:

```bash
unset Database__InitializeOnStartup SeedAdmin__Password
dotnet run --project backend/src/ITManagement.API --launch-profile http
```

Tài khoản quản trị khởi tạo là `admin`. Bộ migration PostgreSQL hiện hành nằm trong `backend/src/ITManagement.Infrastructure/Persistence/PostgreSqlMigrations` (`InitialPostgreSql`, `AddMachineLockAndEncryption`).

### Xem thử giao diện

Mở cổng Admin với `?demo=1` và dùng tài khoản `admin`, mật khẩu `Demo@12345`. Dữ liệu minh họa được lưu trong bộ nhớ trình duyệt và tạo lại khi tải trang. Thêm `?demo=0` để chuyển về API thật. [Mở giao diện minh họa](http://127.0.0.1:5173/admin?demo=1).

## Kiểm thử

Đảm bảo container `itmanagement_db` đang chạy, sau đó chạy từ thư mục gốc repository:

```bash
docker compose -f backend/docker-compose.yml up -d postgres
dotnet test backend/ITManagement.slnx
npm --prefix frontend/admin run build
```

Kiểm thử tích hợp backend tạo database PostgreSQL riêng (`itmanagement_test_<GUID>`) cho từng fixture, tự áp dụng migration/seed và xóa database kiểm thử sau khi chạy xong (có thể ghi đè máy chủ kiểm thử qua biến `TEST_POSTGRES`), hoàn toàn không tác động đến database `itmanagement`.

**Kết quả nghiệm thu ngày 03/12/2026.**

| Hạng mục | Kết quả |
| --- | --- |
| Backend tích hợp với Docker PostgreSQL | 128/128 kiểm thử đạt |
| Chuyển đổi & đối chiếu dữ liệu LocalDB → PostgreSQL | 200/200 bản ghi trên 24 bảng khớp 100% |
| Build backend (`net10.0`) | Thành công (0 warning, 0 error) |
| Build frontend (`React + TypeScript + Vite`) | Thành công |

Các ca nghiệp vụ được kiểm chứng trực tiếp trên PostgreSQL gồm hai máy cùng tranh suất quota cuối với khóa dòng `FOR UPDATE`, cách ly nội dung file giữa người dùng, lịch sử đổi tên, cấp mã ticket nguyên tử qua sequence `ticket_number_seq`, vòng đời mật khẩu 7 ngày, xác nhận xóa App/Service của Admin và khôi phục phiên sau F5.

## Vận hành và sao lưu

### Kiểm tra khi gặp lỗi

| Biểu hiện | Cách kiểm tra |
| --- | --- |
| Trang web mở được nhưng đăng nhập thất bại | Kiểm tra log API và địa chỉ `/api/machines` xem API có kết nối được PostgreSQL không. |
| API không kết nối được PostgreSQL | Kiểm tra `docker ps` xác nhận container `itmanagement_db` đang ở trạng thái `healthy` tại cổng `5432`. |
| API báo khóa JWT chưa hợp lệ | Cấu hình `Jwt__Secret` tối thiểu 32 byte (không để trống hoặc dùng chuỗi bắt đầu bằng `CHANGE_`). |
| Cổng 5432, 5173, 5038 hoặc 8088 đang bận | Kiểm tra container hoặc tiến trình ứng dụng đã chạy trước đó. |
| Sau F5 cần đăng nhập lại | Kiểm tra hiệu lực phiên máy và trạng thái tài khoản. |
| Giao diện báo hết quota | Xem tổng file trên tất cả máy và hạn mức tại **Quota tài khoản**. |
| Đang dùng dữ liệu minh họa | Mở lại đường dẫn có `?demo=0` để dùng API thật. |

### Sao lưu và khôi phục

Một bộ sao lưu đầy đủ gồm **bản dump database PostgreSQL và toàn bộ kho tài liệu** (`Simulation__StorageRoot` / volume `file_storage`).

1. Tạm dừng ghi dữ liệu (dừng dịch vụ `api`) để đảm bảo nhất quán giữa metadata và blob trên đĩa.
2. Sao lưu database `itmanagement` bằng `pg_dump` và sao lưu thư mục/volume lưu trữ file:
   ```bash
   docker exec itmanagement_db pg_dump -U postgres -d itmanagement --clean --if-exists > backup-itmanagement.sql
   ```
3. Khi khôi phục, nạp lại file SQL bằng `psql` và khôi phục kho file cùng thời điểm, sau đó kiểm tra mở lại tài liệu bằng tài khoản sở hữu.

Kho nội dung sử dụng blob bất biến. Khi cập nhật file, phiên bản nội dung trước có thể vẫn còn trên đĩa để phục vụ tính nhất quán và phục hồi. Việc quản lý dung lượng kho cần tính cả các phiên bản này.

## Tài liệu tham khảo

| Tài liệu | Nội dung |
| --- | --- |
| [Tiến độ đồ án](TIEN_DO_DO_AN.md) | Quyết định nghiệp vụ, kết quả nghiệm thu và quá trình chuyển đổi Docker PostgreSQL |
| [Docker Compose](backend/docker-compose.yml) | Cấu hình triển khai `postgres`, `api` và `web` |
