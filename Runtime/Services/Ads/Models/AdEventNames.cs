namespace Unity.Core.Services.Ads
{
    /// <summary>
    /// Tên các event quảng cáo <see cref="AdsService"/> tự gửi qua AnalyticsService (theo sheet Event tracking của
    /// SE7EN), mỗi event kèm tham số <see cref="PlacementParam"/>:
    /// <list type="bullet">
    /// <item>*Show: game gọi hiển thị và lượt này được phép hiện (đã qua cài đặt, thời gian chờ, giới hạn lượt), kể cả khi chưa có quảng cáo.</item>
    /// <item>*Success: quảng cáo đã lên màn hình.</item>
    /// <item>*Click: người chơi bấm vào quảng cáo.</item>
    /// </list>
    /// Game cần tên khác thì gán lại trước khi hiện quảng cáo đầu tiên; gán chuỗi rỗng để bỏ một event.
    /// Tắt hẳn bằng <see cref="AdsSettings.LogAdEvents"/>.
    /// </summary>
    public static class AdEventNames
    {
        public static string PlacementParam = "placement";

        public static string InterstitialShow = "show_interstitial_ads";
        public static string InterstitialSuccess = "show_interstitial_ads_success";
        public static string InterstitialClick = "show_interstitial_ads_click";

        public static string RewardedShow = "show_rewarded_ads";
        public static string RewardedSuccess = "show_rewarded_ads_success";
        public static string RewardedClick = "show_rewarded_ads_click";

        public static string AppOpenShow = "show_aoa_ads";
        public static string AppOpenSuccess = "show_aoa_ads_success";
        public static string AppOpenClick = "show_aoa_ads_click";
    }
}
