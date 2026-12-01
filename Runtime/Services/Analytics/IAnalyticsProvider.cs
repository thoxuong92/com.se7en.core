using System.Collections.Generic;

namespace Unity.Core.Services.Analytics
{
    /// <summary>
    /// Giao diện cho các nhà cung cấp phân tích người dùng (Firebase, GameAnalytics, AppsFlyer, Facebook Analytics, Mock).
    /// </summary>
    public interface IAnalyticsProvider : IService
    {
        string ProviderName { get; }
        void LogEvent(string eventName, Dictionary<string, object> parameters = null);
        void SetUserProperty(string propertyName, string propertyValue);
        void SetUserId(string userId);
    }

    /// <summary>
    /// Provider cài thêm interface này khi SDK của nó khởi tạo bất đồng bộ: lúc <see cref="IsReady"/> còn false,
    /// AnalyticsService giữ event trong hàng chờ rồi gửi lại theo đúng thứ tự khi provider sẵn sàng.
    /// Provider nên gọi <see cref="AnalyticsService.FlushPending"/> ngay khi sẵn sàng; nếu không, hàng chờ được gửi ở
    /// lần gọi LogEvent kế tiếp. Provider không cài interface này được coi là luôn sẵn sàng.
    /// </summary>
    public interface IAnalyticsProviderReadiness
    {
        bool IsReady { get; }
    }

    /// <summary>
    /// Provider cài thêm interface này để bật / tắt việc thu thập dữ liệu ở chính SDK của nó theo
    /// <see cref="AnalyticsService.Enabled"/> (vd. người chơi từ chối consent).
    /// </summary>
    public interface IAnalyticsCollectionControl
    {
        void SetCollectionEnabled(bool enabled);
    }
}
