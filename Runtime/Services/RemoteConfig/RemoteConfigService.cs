using System;
using UnityEngine;
using Unity.Core.Logging;

namespace Unity.Core.Services.RemoteConfig
{
    /// <summary>
    /// Cổng cấu hình từ xa (Remote Config Service Bridge).
    /// Cho phép truy xuất các tham số cân bằng game động (A/B Testing, Giá tiền, Tỷ lệ rơi đồ) từ xa.
    /// Hoạt động an toàn với giá trị mặc định khi chưa kết nối mạng hoặc chưa cài SDK.
    /// </summary>
    public static class RemoteConfigService
    {
        private static IRemoteConfigProvider _provider;
        private static IRemoteConfigFetchStatus _status;

        // Kết quả lần Fetch gần nhất, dùng cho provider không cài IRemoteConfigFetchStatus.
        private static bool _lastFetchSucceeded;

        /// <summary>
        /// Một lần tải cấu hình vừa kết thúc; tham số là thành công (đã lấy được từ máy chủ) hay thất bại.
        /// </summary>
        public static event Action<bool> OnFetchCompleted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            if (_status != null) _status.FetchCompleted -= HandleFetchCompleted;
            _provider = null;
            _status = null;
            _lastFetchSucceeded = false;
        }

        /// <summary>
        /// Đăng ký nhà cung cấp cấu hình từ xa (ví dụ: FirebaseRemoteConfigProvider).
        /// Provider được khởi tạo đúng một lần, qua ServiceRegistry.
        /// </summary>
        public static void Register(IRemoteConfigProvider provider)
        {
            if (provider == null || ReferenceEquals(provider, _provider)) return;

            if (_status != null) _status.FetchCompleted -= HandleFetchCompleted;
            if (_provider != null)
            {
                AppLogger.LogWarning($"[RemoteConfigService] Thay Remote Config Provider {_provider.GetType().Name} bằng {provider.GetType().Name}.");
            }

            // Provider cũ đang nằm trong ServiceRegistry: registry dừng nó khi ghi đè.
            _provider = provider;
            _status = provider as IRemoteConfigFetchStatus;
            _lastFetchSucceeded = false;
            if (_status != null) _status.FetchCompleted += HandleFetchCompleted;

            // ServiceRegistry.Register gọi Initialize(): đây là chỗ duy nhất khởi tạo provider.
            ServiceRegistry.Register<IRemoteConfigProvider>(provider);
            AppLogger.Log($"[RemoteConfigService] Đã đăng ký Remote Config Provider: {provider.GetType().Name}");
        }

        /// <summary>
        /// true khi lần tải cấu hình đã KẾT THÚC và GetValue dùng được, dù thành công hay thất bại (thất bại thì
        /// GetValue trả về cache hoặc giá trị mặc định). Dùng để biết lúc nào thôi chờ ở màn loading; muốn biết có
        /// lấy được cấu hình từ máy chủ hay không thì xem <see cref="LastFetchSucceeded"/>.
        /// </summary>
        public static bool IsFetched => _provider != null && _provider.IsFetched;
        public static bool IsRemoteConfigInitialized => IsFetched;
        public static bool IsInitialized => IsFetched;

        /// <summary>
        /// Lần tải gần nhất đã lấy được cấu hình từ máy chủ. false khi chưa tải xong, tải lỗi, mất mạng hoặc chưa có provider.
        /// </summary>
        public static bool LastFetchSucceeded => _status != null ? _status.LastFetchSucceeded : _lastFetchSucceeded;

        /// <summary>
        /// Lấy giá trị cấu hình theo key, tự động trả về defaultValue nếu chưa tải được hoặc chưa có cấu hình.
        /// </summary>
        public static T GetValue<T>(string key, T defaultValue = default)
        {
            if (_provider == null)
            {
                return defaultValue;
            }

            try
            {
                return _provider.GetValue(key, defaultValue);
            }
            catch (Exception ex)
            {
                AppLogger.LogError($"[RemoteConfigService] Lỗi đọc key '{key}': {ex.Message}");
                return defaultValue;
            }
        }

        /// <summary>
        /// Lấy giá trị của key CHỈ KHI nó đến từ máy chủ (kể cả bản đã lưu từ lần tải trước). Trả về false khi key
        /// không có trên máy chủ, chưa tải được lần nào, chưa có provider hoặc provider không phân biệt được nguồn giá
        /// trị. Dùng khi game muốn tự quyết giá trị mặc định thay vì nhận giá trị mặc định của provider.
        /// </summary>
        public static bool TryGetRemoteValue<T>(string key, out T value)
        {
            value = default;
            if (_status == null) return false;

            try
            {
                return _status.TryGetRemoteValue(key, out value);
            }
            catch (Exception ex)
            {
                AppLogger.LogError($"[RemoteConfigService] Lỗi đọc key '{key}': {ex.Message}");
                value = default;
                return false;
            }
        }

        /// <summary>
        /// Tải cấu hình mới nhất từ máy chủ từ xa. <paramref name="onComplete"/> nhận true khi lấy được cấu hình từ máy chủ.
        /// </summary>
        public static void Fetch(Action<bool> onComplete = null)
        {
            if (_provider == null)
            {
                AppLogger.Log("[RemoteConfigService] Chưa có Provider. Giữ nguyên giá trị mặc định.");
                onComplete?.Invoke(true);
                return;
            }

            _provider.FetchAsync(success =>
            {
                // Provider có IRemoteConfigFetchStatus thì tự báo qua FetchCompleted.
                if (_status == null)
                {
                    _lastFetchSucceeded = success;
                    OnFetchCompleted?.Invoke(success);
                }
                onComplete?.Invoke(success);
            });
        }

        private static void HandleFetchCompleted(bool success)
        {
            DiagnosticsMode.Log("RemoteConfig", "fetch kết thúc: " + (success ? "đã lấy được cấu hình từ máy chủ" : "KHÔNG lấy được từ máy chủ, dùng cache / giá trị mặc định"));
            OnFetchCompleted?.Invoke(success);
        }
    }
}
