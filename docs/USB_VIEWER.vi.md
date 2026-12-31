# Xem màn hình iPhone qua USB trên Windows

Giải nén hoặc giữ nguyên thư mục bàn giao, rồi mở **PCM x IOS** (**iPhoneView.exe**). Gói Windows x64 đã kèm .NET Desktop Runtime và các DLL của đường chiếu.

1. Cắm iPhone vào PC bằng cáp Lightning truyền dữ liệu. Mở khóa iPhone và chọn **Tin cậy** nếu máy hỏi.
2. Nếu ứng dụng báo thiếu driver, bấm **nút bánh răng** bên trái **Làm mới** rồi bấm **Quét**. Nếu đang cắm nhiều iPhone, chọn máy cần cài bộ lọc. Bản có kèm bộ cài hiển thị nút **Cài driver offline**. Bấm nút và xác nhận quyền quản trị khi Windows hỏi. App cài phần còn thiếu từ bộ cài đi kèm rồi quét lại. Rút và cắm lại iPhone hoặc khởi động lại Windows nếu app báo cần. Nút **Tải driver** mở trang tải trong trình duyệt.
3. Quay lại **PCM x IOS**, bấm **Làm mới**, chọn iPhone rồi bấm **Bắt đầu** để chiếu màn hình và âm thanh qua USB.
4. Bấm **Toàn màn hình** hoặc **F11** để mở toàn màn hình. Dùng **Esc** hoặc **F11** để trở về cửa sổ. Khi rút cáp, app xóa khung hình cũ và trở về cửa sổ chờ. Cắm lại rồi bấm **Làm mới** và **Bắt đầu** để chiếu lại.

Âm thanh iPhone tự phát qua thiết bị âm thanh mặc định của Windows khi chiếu. Chỉnh âm lượng của PCM x IOS trong **Bộ trộn âm lượng** của Windows.

Số **FPS** ở góc dưới bên trái lấy từ luồng USB, kể cả khi xem toàn màn hình. Độ phân giải xuất hiện sau tên iPhone trong ô thiết bị.

Bấm **Ngắt** để về màn chờ. App tự dò lại iPhone khi phiên chiếu đã được dọn. Bấm **Bắt đầu** để chiếu lại.

Bấm **X** để đóng cửa sổ ngay. Nếu cáp vẫn cắm, app dọn phiên USB ở nền. Khi mở lại trong lúc đang dọn, cửa sổ mới sẽ chờ xong rồi tự dò iPhone.

## Điều khiển cảm ứng qua cáp USB

1. Trên iPhone, bật **Cài đặt > Quyền riêng tư & Bảo mật > Chế độ nhà phát triển**, khởi động lại máy và xác nhận. Nếu chưa thấy mục này, bấm **Bật cảm ứng** một lần rồi kiểm tra lại.
2. Bấm **Bắt đầu**, chờ hình hiện ra, rồi bấm **Bật cảm ứng**. Lần đầu có thể mất vài phút và cần internet để Apple xác thực Developer Disk Image.
3. Bấm chuột trái để chạm, giữ và kéo để vuốt. Các nút **Home**, **Khóa**, **Âm -**, **Âm +** gửi phím cứng.
4. Nếu chạm bị lệch khi xoay ngang, bấm nút **Xoay** để đổi chế độ.

Nhật ký lỗi: `%LOCALAPPDATA%\PCMxIOS\touch.log`. ### Gán phím

1. Bấm **Gán phím**, bấm vào một chỗ trên màn hình iPhone, rồi nhấn phím muốn gán. Lặp lại cho các phím khác, sau đó bấm **Xong gán phím**.
2. Bật cảm ứng. Giữ phím là giữ ngón tay tại chỗ đó, thả phím là nhấc ra. Giữ được tối đa 4 phím cùng lúc, cộng với chuột.
3. Màn hình dọc và ngang có bộ phím riêng. **Xóa phím** xóa bộ của hướng đang hiện.

Vị trí phím lưu tại `%LOCALAPPDATA%\PCMxIOS\keys.json`. Chưa có cần điều khiển WASD, xoay góc nhìn bằng chuột, gõ chữ và dấu phím trên màn hình.

## Kiểm thử

Chạy bài thử giả lập với một gói Windows x64 đã đóng gói. Khi build song song báo lỗi `CS2012` trên `iPhoneMirror.Driver.dll`, đặt `$env:BuildInParallel = 'false'` trong shell đó.

```powershell
$env:BuildInParallel = 'false'
.\tests\UsbViewer.Tests\Run-Smoke.ps1 -NativeDirectory outputs/iPhoneMirror-main
```

## Build từ mã nguồn

Từ thư mục iPhoneMirror, dùng Python 3.13 x64 (thêm `-Python <đường dẫn>` nếu `python` không phải bản này), .NET SDK 10.0.301, Visual Studio Build Tools có C++ x64, Windows SDK và CMake 4.2 trở lên.

```powershell
.\scripts\build_usb_viewer.ps1
```

Script mặc định tạo `outputs\iPhoneView-win-x64`. Có thể chạy các lệnh sau trong phiên PowerShell x64 đã cấu hình MSVC và .NET SDK:

```powershell
cmake -S . -B build/usb-viewer-native -G Ninja '-DCMAKE_BUILD_TYPE=Release' '-DIPHONEMIRROR_VERSION=1.8.5-pre6'
cmake --build build/usb-viewer-native --target iPhoneMirror.Core iPhoneMirror.UsbConfigurationSwitch
.\scripts\build_usb_viewer.ps1 -NativeDirectory build/usb-viewer-native/src/Core
```
