using System;
using UnityEngine;

namespace Unity.Core.Services.Ads
{
    /// <summary>
    /// Cấu hình thời gian hiển thị quảng cáo (Intervals, Caps, Cooldowns).
    /// </summary>
    [Serializable]
    public class AdsSettings
    {
        [Header("General")]
        public bool IsAdsEnabled = true;
        public bool IsRemoveAds = false;
        public bool EnforceCooldowns = true;

        /// <summary>
        /// AdsService tự gửi event show_*_ads / show_*_ads_success / show_*_ads_click qua AnalyticsService
        /// (tên event ở <see cref="AdEventNames"/>). Tắt khi game đã tự gửi các event này.
        /// </summary>
        public bool LogAdEvents = true;

        [Header("Banner")]
        public bool IsBannerEnabled = true;
        public int MaxClickBanner = 5;

        [Header("MREC")]
        public bool IsMrecEnabled = true;

        [Header("Interstitial")]
        public bool IsInterstitialEnabled = true;
        public float InterstitialFirstDelay = 30f;
        public float InterstitialInterval = 45f;
        public float RewardedInterstitialGrace = 18f;

        [Header("Rewarded Video")]
        public bool IsRewardedEnabled = true;

        /// <summary>
        /// Số lượt rewarded được nhận thưởng tối đa mỗi ngày (theo ngày trên thiết bị, lưu qua PlayerPrefs nên tắt
        /// app mở lại vẫn tính tiếp). 0 hoặc âm: không giới hạn.
        /// </summary>
        public int MaxRewardedPerDay = 50;

        [Header("App Open Ad")]
        public bool IsAppOpenEnabled = true;
        public float AppOpenInterval = 60f;
        public float TimeLoadAppOpen = 5f;
    }
}
