# Kiểm thử trên trình duyệt (34 test case)

Thư mục này chứa kịch bản chạy 34 test case của báo cáo trên trình duyệt Chrome thật. Kịch bản dùng Playwright, thư viện của Microsoft để viết mã điều khiển trình duyệt: mã tự mở trang, gõ dữ liệu, bấm nút như người dùng, so kết quả hiện trên màn hình với kết quả mong đợi rồi chụp ảnh làm minh chứng.

- `cases.cjs`: 34 test case. Mỗi ca có mã (TC01…TC34), kịch bản (KB01…KB11), tác nhân, tiền điều kiện, các bước, dữ liệu, kết quả mong đợi và hàm `run` thực hiện các bước đó.
- `lib.cjs`: phần dùng chung: mở Chrome, đăng nhập theo vai trò, chụp ảnh có ghi mã ca và giờ chạy.
- `run.cjs`: chạy các ca, in ĐẠT hoặc KHÔNG ĐẠT, ghi kết quả và ảnh vào thư mục `ket-qua`.

## Cần có

- Node.js 18 trở lên và Google Chrome.
- Ứng dụng đang chạy trên máy với dữ liệu mẫu: tài khoản thử trong `App_Data/dev-accounts.txt` và lớp mẫu tạo bằng nút ở trang Quản trị (`App_Data/demo-accounts-lop-mau.txt`).
- Chỉ chạy trên CSDL của máy phát triển: một số ca tạo tài khoản, bộ học, bài giao mới.

## Cách chạy

```
cd MindSprintAI_ASP.NET_MVC
dotnet run --launch-profile http

cd tests/KiemThuTrinhDuyet
npm install
node run.cjs TC07 TC26
npm test
```

`node run.cjs TC07 TC26` chỉ chạy các ca được ghi tên; `npm test` chạy cả 34 ca theo thứ tự. Để xem Chrome tự bấm từng bước, đặt biến `HIEN` trước khi chạy (PowerShell: `$env:HIEN=1`). Ứng dụng chạy ở cổng khác thì đặt `BASE_URL`, ví dụ `$env:BASE_URL="http://localhost:5199"`.
