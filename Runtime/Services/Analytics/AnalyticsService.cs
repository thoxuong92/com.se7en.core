using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Unity.Core.Logging;

namespace Unity.Core.Services.Analytics
{
    /// <summary>
    /// Cổng phân tích dữ liệu người dùng (Analytics Service Broadcaster).
    /// Cho phép gọi LogEvent ở mọi nơi mà KHÔNG BỊ LỖI dù chưa cài Firebase / GameAnalytics (tự động in Console log).
    /// Hỗ trợ gửi đồng thời tới nhiều Provider cùng lúc (ví dụ: Firebase + GameAnalytics).
    /// </summary>
    public static class AnalyticsService
    {
        /// <summary>Độ dài tối đa của tên event và tên tham số (giới hạn của Firebase Analytics).</summary>
        public const int MaxNameLength = 40;

        private enum CallKind { Event, UserProperty, UserId }

        private sealed class PendingCall
        {
            public IAnalyticsProvider Provider;
            public CallKind Kind;
            public string Name;
            public string Value;
            public Dictionary<string, object> Parameters;
        }

        private static readonly List<IAnalyticsProvider> Providers = new List<IAnalyticsProvider>();
        private static readonly List<PendingCall> Pending = new List<PendingCall>();
        private static readonly HashSet<string> WarnedNames = new HashSet<string>();
        private static bool _enabled = true;
        private static bool _flushing;

        /// <summary>
        /// Tự sửa tên event và tên tham số cho hợp lệ trước khi gửi (xem <see cref="SanitizeName"/>). Mặc định bật:
        /// Firebase lặng lẽ bỏ event có tên sai.
        /// </summary>
        public static bool SanitizeNames { get; set; } = true;

        /// <summary>Số lệnh tối đa giữ trong hàng chờ khi provider chưa sẵn sàng; vượt quá thì bỏ lệnh cũ nhất.</summary>
        public static int MaxPendingCalls { get; set; } = 500;

        /// <summary>
        /// Bật / tắt toàn bộ việc gửi dữ liệu phân tích (vd. theo consent của người chơi). Khi tắt, mọi lệnh
        /// LogEvent / SetUserProperty / SetUserId bị bỏ qua (không xếp hàng chờ), và các provider cài
        /// <see cref="IAnalyticsCollectionControl"/> được báo để tắt thu thập ở chính SDK của chúng.
        /// </summary>
        public static bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                if (!value) Pending.Clear();

                for (int i = 0; i < Providers.Count; i++)
                {
                    ApplyCollectionEnabled(Providers[i]);
                }
                AppLogger.Log($"[AnalyticsService] Enabled = {value}");
            }
        }

        /// <summary>Số lệnh đang nằm trong hàng chờ vì provider chưa sẵn sàng.</summary>
        public static int PendingCount => Pending.Count;

        // Khi tắt domain reload, danh sách provider của lần Play trước vẫn còn: không xoá thì lần Play sau mỗi package
        // đăng ký thêm một provider nữa và mọi event bị gửi hai lần.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Providers.Clear();
            Pending.Clear();
            WarnedNames.Clear();
            _enabled = true;
            _flushing = false;
        }

        /// <summary>
        /// Thêm một nhà cung cấp phân tích (ví dụ: FirebaseAnalyticsProvider).
        /// </summary>
        public static void AddProvider(IAnalyticsProvider provider)
        {
            if (provider != null && !Providers.Contains(provider))
            {
                provider.Initialize();
                Providers.Add(provider);
                ApplyCollectionEnabled(provider);
                AppLogger.Log($"[AnalyticsService] Đã thêm Analytics Provider: {provider.ProviderName}");
            }
        }

        /// <summary>
        /// Gỡ một provider: không gửi event tới nó nữa, bỏ các lệnh đang chờ của nó và gọi Shutdown().
        /// Trả về false nếu provider không có trong danh sách.
        /// </summary>
        public static bool RemoveProvider(IAnalyticsProvider provider)
        {
            if (provider == null || !Providers.Remove(provider)) return false;

            Pending.RemoveAll(call => ReferenceEquals(call.Provider, provider));

            // Một provider có thể đăng ký ở cả hai cổng (vd. Adjust): còn làm tracking thì không dừng nó.
            bool stillTracking = provider is Tracking.ITrackingProvider tracking && Tracking.TrackingService.Contains(tracking);
            if (!stillTracking)
            {
                try
                {
                    provider.Shutdown();
                }
                catch (Exception ex)
                {
                    AppLogger.LogError($"[AnalyticsService] Lỗi Shutdown provider '{provider.ProviderName}': {ex.Message}");
                }
            }
            AppLogger.Log($"[AnalyticsService] Đã gỡ Analytics Provider: {provider.ProviderName}");
            return true;
        }

        /// <summary>
        /// Gỡ mọi provider có <see cref="IAnalyticsProvider.ProviderName"/> trùng tên (vd. "Adjust"). Trả về số provider đã gỡ.
        /// </summary>
        public static int RemoveProvider(string providerName)
        {
            int removed = 0;
            for (int i = Providers.Count - 1; i >= 0; i--)
            {
                if (string.Equals(Providers[i].ProviderName, providerName, StringComparison.OrdinalIgnoreCase) && RemoveProvider(Providers[i]))
                {
                    removed++;
                }
            }
            return removed;
        }

        /// <summary>Provider này đang được đăng ký.</summary>
        public static bool Contains(IAnalyticsProvider provider)
        {
            return provider != null && Providers.Contains(provider);
        }

        /// <summary>Đang có provider với tên này.</summary>
        public static bool HasProvider(string providerName)
        {
            for (int i = 0; i < Providers.Count; i++)
            {
                if (string.Equals(Providers[i].ProviderName, providerName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// Gửi sự kiện phân tích kèm tham số dữ liệu.
        /// </summary>
        public static void LogEvent(string eventName, Dictionary<string, object> parameters = null)
        {
            if (string.IsNullOrEmpty(eventName)) return;
            if (!_enabled)
            {
                DiagnosticsMode.Log("Event", eventName + " -> BỎ QUA (AnalyticsService.Enabled = false)");
                return;
            }

            if (SanitizeNames)
            {
                eventName = SanitizeAndWarn(eventName, "e_", "event");
                parameters = SanitizeParameterNames(parameters);
            }

            if (DiagnosticsMode.Enabled)
            {
                DiagnosticsMode.Log("Event", eventName + " " + FormatParams(parameters) + " -> " + DescribeProviders());
            }

            if (Providers.Count == 0)
            {
                // Fallback in Console khi chưa cài package
                string paramsSummary = FormatParams(parameters);
                AppLogger.Log($"[AnalyticsService:Console] LogEvent: '{eventName}' {paramsSummary}");
                return;
            }

            FlushPending();
            for (int i = 0; i < Providers.Count; i++)
            {
                Dispatch(Providers[i], CallKind.Event, eventName, null, parameters);
            }
        }

        /// <summary>
        /// Gửi sự kiện đơn giản không có tham số.
        /// </summary>
        public static void LogEvent(string eventName)
        {
            LogEvent(eventName, null);
        }

        /// <summary>
        /// Gán thuộc tính người chơi (User Property).
        /// </summary>
        public static void SetUserProperty(string name, string value)
        {
            if (string.IsNullOrEmpty(name) || !_enabled) return;
            if (SanitizeNames) name = SanitizeAndWarn(name, "p_", "user property");
            if (DiagnosticsMode.Enabled) DiagnosticsMode.Log("UserProperty", name + " = " + value + " -> " + DescribeProviders());

            if (Providers.Count == 0)
            {
                AppLogger.Log($"[AnalyticsService:Console] SetUserProperty: {name} = {value}");
                return;
            }

            FlushPending();
            for (int i = 0; i < Providers.Count; i++)
            {
                Dispatch(Providers[i], CallKind.UserProperty, name, value, null);
            }
        }

        /// <summary>
        /// Gán định danh người chơi (User ID).
        /// </summary>
        public static void SetUserId(string userId)
        {
            if (!_enabled) return;
            if (DiagnosticsMode.Enabled) DiagnosticsMode.Log("UserId", userId + " -> " + DescribeProviders());

            if (Providers.Count == 0)
            {
                AppLogger.Log($"[AnalyticsService:Console] SetUserId: {userId}");
                return;
            }

            FlushPending();
            for (int i = 0; i < Providers.Count; i++)
            {
                Dispatch(Providers[i], CallKind.UserId, null, userId, null);
            }
        }

        /// <summary>
        /// Gửi các lệnh đang chờ tới những provider đã sẵn sàng, theo đúng thứ tự lúc gọi. Provider khởi tạo bất đồng
        /// bộ nên gọi hàm này ngay khi SDK của nó sẵn sàng.
        /// </summary>
        public static void FlushPending()
        {
            if (_flushing || Pending.Count == 0) return;

            _flushing = true;
            try
            {
                int kept = 0;
                for (int i = 0; i < Pending.Count; i++)
                {
                    var call = Pending[i];
                    if (IsReady(call.Provider)) Send(call.Provider, call.Kind, call.Name, call.Value, call.Parameters);
                    else Pending[kept++] = call;
                }
                Pending.RemoveRange(kept, Pending.Count - kept);
            }
            finally
            {
                _flushing = false;
            }
        }

        /// <summary>
        /// Sửa một tên event / tham số cho hợp lệ với Firebase Analytics: chỉ gồm chữ, số và dấu gạch dưới, bắt đầu
        /// bằng chữ, dài tối đa <see cref="MaxNameLength"/> ký tự. Ký tự không hợp lệ được thay bằng "_"; tên không bắt đầu
        /// bằng chữ được thêm <paramref name="letterPrefix"/> ở đầu. Tên đã hợp lệ được trả về nguyên vẹn.
        /// </summary>
        public static string SanitizeName(string name, string letterPrefix = "e_")
        {
            if (string.IsNullOrEmpty(name)) return name;

            bool valid = name.Length <= MaxNameLength && char.IsLetter(name[0]);
            for (int i = 0; valid && i < name.Length; i++)
            {
                char c = name[i];
                valid = c == '_' || char.IsLetterOrDigit(c);
            }
            if (valid) return name;

            var sb = new StringBuilder(name.Length + 2);
            if (!char.IsLetter(name[0])) sb.Append(letterPrefix);
            for (int i = 0; i < name.Length && sb.Length < MaxNameLength; i++)
            {
                char c = name[i];
                sb.Append(c == '_' || char.IsLetterOrDigit(c) ? c : '_');
            }
            return sb.ToString();
        }

        private static string SanitizeAndWarn(string name, string letterPrefix, string what)
        {
            string sanitized = SanitizeName(name, letterPrefix);
            if (!ReferenceEquals(sanitized, name) && WarnedNames.Count < 200 && WarnedNames.Add(name))
            {
                AppLogger.LogWarning($"[AnalyticsService] Tên {what} '{name}' không hợp lệ (chỉ chữ, số, '_', bắt đầu bằng chữ, tối đa {MaxNameLength} ký tự). Đã gửi thành '{sanitized}'.");
                DiagnosticsMode.Log("Event", $"TÊN KHÔNG HỢP LỆ: {what} '{name}' được gửi thành '{sanitized}'");
            }
            return sanitized;
        }

        // Chỉ tạo dictionary mới khi có tên tham số phải sửa.
        private static Dictionary<string, object> SanitizeParameterNames(Dictionary<string, object> parameters)
        {
            if (parameters == null || parameters.Count == 0) return parameters;

            Dictionary<string, object> fixedParams = null;
            foreach (var kvp in parameters)
            {
                string key = SanitizeAndWarn(kvp.Key, "p_", "tham số");
                if (fixedParams == null && !ReferenceEquals(key, kvp.Key))
                {
                    fixedParams = new Dictionary<string, object>(parameters.Count);
                    foreach (var done in parameters)
                    {
                        if (ReferenceEquals(done.Key, kvp.Key)) break;
                        fixedParams[done.Key] = done.Value;
                    }
                }
                if (fixedParams != null) fixedParams[key] = kvp.Value;
            }
            return fixedParams ?? parameters;
        }

        private static bool IsReady(IAnalyticsProvider provider)
        {
            return !(provider is IAnalyticsProviderReadiness readiness) || readiness.IsReady;
        }

        private static void Dispatch(IAnalyticsProvider provider, CallKind kind, string name, string value, Dictionary<string, object> parameters)
        {
            if (IsReady(provider))
            {
                Send(provider, kind, name, value, parameters);
                return;
            }

            if (Pending.Count >= Mathf.Max(1, MaxPendingCalls)) Pending.RemoveAt(0);
            Pending.Add(new PendingCall
            {
                Provider = provider,
                Kind = kind,
                Name = name,
                Value = value,
                // Chép lại: nơi gọi có thể dùng lại dictionary này cho event khác trước khi hàng chờ được gửi.
                Parameters = parameters == null ? null : new Dictionary<string, object>(parameters)
            });
        }

        private static void Send(IAnalyticsProvider provider, CallKind kind, string name, string value, Dictionary<string, object> parameters)
        {
            try
            {
                switch (kind)
                {
                    case CallKind.Event: provider.LogEvent(name, parameters); break;
                    case CallKind.UserProperty: provider.SetUserProperty(name, value); break;
                    case CallKind.UserId: provider.SetUserId(value); break;
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError($"[AnalyticsService] Lỗi gửi {kind} '{name}' tới '{provider.ProviderName}': {ex.Message}");
            }
        }

        private static void ApplyCollectionEnabled(IAnalyticsProvider provider)
        {
            if (!(provider is IAnalyticsCollectionControl control)) return;
            try
            {
                control.SetCollectionEnabled(_enabled);
            }
            catch (Exception ex)
            {
                AppLogger.LogError($"[AnalyticsService] Lỗi đặt trạng thái thu thập cho '{provider.ProviderName}': {ex.Message}");
            }
        }

        // Danh sách provider sẽ nhận lệnh, cho log chẩn đoán: "FirebaseAnalytics, Adjust (đang chờ sẵn sàng)".
        private static string DescribeProviders()
        {
            if (Providers.Count == 0) return "(chưa có provider nào, chỉ in log)";

            var sb = new StringBuilder();
            for (int i = 0; i < Providers.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(Providers[i].ProviderName);
                if (!IsReady(Providers[i])) sb.Append(" (đang chờ sẵn sàng)");
            }
            return sb.ToString();
        }

        private static string FormatParams(Dictionary<string, object> parameters)
        {
            if (parameters == null || parameters.Count == 0) return "{}";

            var sb = new StringBuilder("{ ");
            foreach (var kvp in parameters)
            {
                sb.Append($"{kvp.Key}: {kvp.Value}, ");
            }
            if (sb.Length > 2) sb.Length -= 2;
            sb.Append(" }");
            return sb.ToString();
        }
    }
}
