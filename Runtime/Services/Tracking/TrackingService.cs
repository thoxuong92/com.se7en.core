using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Core.Logging;
using Unity.Core.Services.Ads;

namespace Unity.Core.Services.Tracking
{
    /// <summary>
    /// Cổng theo dõi doanh thu và phân bổ quảng cáo (Tracking Service Broadcaster).
    /// Cho phép gọi TrackRevenue ở mọi nơi mà KHÔNG BỊ LỖI dù chưa cài Adjust hay AppsFlyer.
    /// </summary>
    public static class TrackingService
    {
        private static readonly List<ITrackingProvider> Providers = new List<ITrackingProvider>();

        // Khi tắt domain reload, danh sách provider của lần Play trước vẫn còn: không xoá thì lần Play sau mỗi package
        // đăng ký thêm một provider nữa và doanh thu bị báo hai lần.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Providers.Clear();
        }

        private static string DescribeProviders()
        {
            if (Providers.Count == 0) return "(chưa có provider nào, chỉ in log)";

            var names = new string[Providers.Count];
            for (int i = 0; i < Providers.Count; i++) names[i] = Providers[i].ProviderName;
            return string.Join(", ", names);
        }

        /// <summary>Provider này đang được đăng ký.</summary>
        public static bool Contains(ITrackingProvider provider)
        {
            return provider != null && Providers.Contains(provider);
        }

        /// <summary>
        /// Gỡ một provider và gọi Shutdown() của nó. Trả về false nếu provider không có trong danh sách.
        /// </summary>
        public static bool RemoveProvider(ITrackingProvider provider)
        {
            if (provider == null || !Providers.Remove(provider)) return false;

            // Một provider có thể đăng ký ở cả hai cổng (vd. Adjust): còn làm analytics thì không dừng nó.
            bool stillAnalytics = provider is Analytics.IAnalyticsProvider analytics && Analytics.AnalyticsService.Contains(analytics);
            if (!stillAnalytics)
            {
                try
                {
                    provider.Shutdown();
                }
                catch (Exception ex)
                {
                    AppLogger.LogError($"[TrackingService] Lỗi Shutdown provider '{provider.ProviderName}': {ex.Message}");
                }
            }
            AppLogger.Log($"[TrackingService] Đã gỡ Tracking Provider: {provider.ProviderName}");
            return true;
        }

        /// <summary>
        /// Thêm một nhà cung cấp Tracking (ví dụ: AdjustTrackingProvider, AppsFlyerTrackingProvider).
        /// </summary>
        public static void AddProvider(ITrackingProvider provider)
        {
            if (provider != null && !Providers.Contains(provider))
            {
                provider.Initialize();
                Providers.Add(provider);
                AppLogger.Log($"[TrackingService] Đã thêm Tracking Provider: {provider.ProviderName}");
            }
        }

        /// <summary>
        /// Theo dõi doanh thu quảng cáo (Impression-level Ad Revenue).
        /// </summary>
        public static void TrackRevenue(AdRevenueInfo revenueInfo)
        {
            if (revenueInfo == null) return;

            if (DiagnosticsMode.Enabled)
            {
                DiagnosticsMode.Log("Revenue", $"{revenueInfo.Revenue.ToString("0.########", System.Globalization.CultureInfo.InvariantCulture)} {revenueInfo.Currency}"
                    + $" | format={revenueInfo.Format} network={revenueInfo.NetworkName} ad_unit={revenueInfo.AdUnitId}"
                    + $" placement={revenueInfo.Placement} country={revenueInfo.CountryCode} source={revenueInfo.Source} -> {DescribeProviders()}");
            }

            if (Providers.Count == 0)
            {
                AppLogger.Log($"[TrackingService:Console] TrackRevenue: {revenueInfo.Revenue} {revenueInfo.Currency} from {revenueInfo.Source} ({revenueInfo.NetworkName})");
                return;
            }

            for (int i = 0; i < Providers.Count; i++)
            {
                try
                {
                    Providers[i].TrackRevenue(revenueInfo);
                }
                catch (Exception ex)
                {
                    AppLogger.LogError($"[TrackingService] Lỗi gửi revenue tới '{Providers[i].ProviderName}': {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Theo dõi sự kiện chuyển đổi hoặc doanh thu mua hàng.
        /// </summary>
        public static void TrackEvent(string eventToken, double? revenue = null, string currency = null)
        {
            if (string.IsNullOrEmpty(eventToken)) return;

            if (DiagnosticsMode.Enabled)
            {
                DiagnosticsMode.Log("TrackEvent", eventToken + (revenue.HasValue ? $" | {revenue.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)} {currency}" : "") + " -> " + DescribeProviders());
            }

            if (Providers.Count == 0)
            {
                AppLogger.Log($"[TrackingService:Console] TrackEvent: {eventToken}, Revenue: {revenue} {currency}");
                return;
            }

            for (int i = 0; i < Providers.Count; i++)
            {
                try
                {
                    Providers[i].TrackEvent(eventToken, revenue, currency);
                }
                catch (Exception ex)
                {
                    AppLogger.LogError($"[TrackingService] Lỗi gửi event tới '{Providers[i].ProviderName}': {ex.Message}");
                }
            }
        }
    }
}
