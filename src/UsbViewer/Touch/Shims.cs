// Small stand-ins for the full app's services, so the viewer can compile the
// shared USB bridge client from src/App without the whole application.
using System.Diagnostics;
using System.IO;

namespace IPhoneMirror.App.Localization
{
    internal static class LocalizationService
    {
        private static readonly Dictionary<string, string> Text = new()
        {
            ["ClipboardTextTooLarge"] = "Nội dung bộ nhớ tạm quá lớn.",
            ["ReverseControlNoDetail"] = "không có chi tiết",
            ["TouchBridgeAlreadyStarted"] = "Cầu điều khiển đã chạy.",
            ["TouchBridgeAuthenticationRequired"] = "iPhone chưa cho phép điều khiển. Bật Chế độ nhà phát triển rồi thử lại.",
            ["TouchBridgeInvalidBatch"] = "Gói cảm ứng không hợp lệ.",
            ["TouchBridgeInvalidCoordinates"] = "Tọa độ cảm ứng không hợp lệ.",
            ["TouchBridgeInvalidOutput"] = "Cầu điều khiển trả dữ liệu không hợp lệ.",
            ["TouchBridgeInvalidPointId"] = "Mã điểm chạm không hợp lệ.",
            ["TouchBridgeNotReady"] = "Cầu điều khiển chưa sẵn sàng.",
            ["TouchBridgeNotStarted"] = "Cầu điều khiển chưa khởi động.",
            ["TouchBridgeOutputClosed"] = "Cầu điều khiển đã đóng kết nối.",
            ["TouchBridgeOutputDisconnected"] = "Mất kết nối với cầu điều khiển.",
            ["TouchBridgeReportedError"] = "Cầu điều khiển báo lỗi.",
            ["Unavailable"] = "không có",
            ["TouchBridgeDiagnosticFormat"] = " Chi tiết: {0}",
            ["TouchBridgeErrorCodeFormat"] = " (mã {0})",
            ["TouchBridgeExitedFormat"] = "Cầu điều khiển đã thoát (mã {0}).",
            ["TouchBridgeRuntimeIncompleteFormat"] = "Thiếu hoặc hỏng thư mục tools\\iUsbBridge: {0}",
            ["TouchBridgeTargetMismatchFormat"] = "Sai thiết bị: cần {0}, nhận {1}.",
            ["TouchBridgeTimeoutFormat"] = "Quá {0} giây chưa sẵn sàng. {1}",
            ["TouchBridgeTransportMismatchFormat"] = "Sai đường kết nối: cần {0}, nhận {1}.",
        };

        internal static string Get(string key) => Text.GetValueOrDefault(key, key);
        internal static string Format(string key, params object?[] args) => string.Format(Get(key), args);
        internal static string Join(string separator, IEnumerable<string> parts) => string.Join(separator, parts);
    }
}

namespace IPhoneMirror.App.Services
{
    internal static class AppLog
    {
        internal static string Sanitize(string value) => value.ReplaceLineEndings(" ");
    }

    // Appends to %LOCALAPPDATA%\PCMxIOS\touch.log for troubleshooting.
    internal static class DiagnosticLogger
    {
        private static readonly object Gate = new();

        internal static void Warning(string category, string eventName, params (string Key, object? Value)[] fields) =>
            Write("WARN", category, eventName, fields);

        internal static void ReverseControl(string mode, string eventName, params (string Key, object? Value)[] fields) =>
            Write("INFO", mode, eventName, fields);

        internal static void Exception(string category, string eventName, Exception error,
            params (string Key, object? Value)[] fields) =>
            Write("ERROR", category, $"{eventName} {error.GetType().Name}: {error.Message}", fields);

        private static void Write(string level, string category, string eventName, (string Key, object? Value)[] fields)
        {
            var line = $"{DateTime.Now:O} {level} {category} {eventName} " +
                string.Join(' ', fields.Select(field => $"{field.Key}={field.Value}"));
            Debug.WriteLine(line);
            try
            {
                var directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCMxIOS");
                lock (Gate)
                {
                    Directory.CreateDirectory(directory);
                    var path = Path.Combine(directory, "touch.log");
                    if (File.Exists(path) && new FileInfo(path).Length > 1_000_000) File.Delete(path);
                    File.AppendAllText(path, line + Environment.NewLine);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
