using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Core.Logging;
using Unity.Core.Services.Analytics;

namespace Unity.Core.Services.Ads
{
    /// <summary>
    /// Cổng giao tiếp quảng cáo trung tâm (Ads Service Bridge).
    /// Cho phép gọi quảng cáo ở mọi nơi trong gameplay/UI mà KHÔNG BỊ LỖI dù chưa cài đặt SDK Ads (sử dụng Mock Provider mặc định).
    /// Khi cài đặt package Ads (Max, AdMob...), adapter sẽ tự động thay thế và kích hoạt quảng cáo thật.
    /// </summary>
    public static class AdsService
    {
        private const string PrefRewardedDay = "se7en.ads.rewarded_day";
        private const string PrefRewardedCount = "se7en.ads.rewarded_count";
        private const string DefaultBannerPlacement = "default_banner";
        private const string DefaultMrecPlacement = "default_mrec";

        private static IAdsService _activeProvider = new MockAdsProvider();
        private static IAdsServiceExtended _extended;
        private static float _sessionBootTime;
        private static float _lastInterstitialShownTime = -9999f;
        private static float _lastRewardedCompletedTime = -9999f;
        private static float _lastAppOpenShownTime = -9999f;
        private static float? _simulatedNowSeconds;

        // Số lượt rewarded đã nhận thưởng trong ngày: _rewardedDay là ngày (yyyyMMdd) mà _rewardedCountToday đang đếm.
        private static int _rewardedDay = -1;
        private static int _rewardedCountToday;
        private static DateTime? _simulatedToday;

        public static AdsSettings Settings { get; set; } = new AdsSettings();

        public static bool IsBannerShowing { get; private set; }
        public static string ActiveBannerPlacement { get; private set; } = "";
        public static bool IsMrecShowing { get; private set; }
        public static string ActiveMrecPlacement { get; private set; } = "";

        /// <summary>Một quảng cáo toàn màn hình (interstitial, rewarded, app open) đang hiện hoặc đang chờ SDK hiện.</summary>
        public static bool IsFullscreenAdShowing { get; private set; }

        /// <summary>Số interstitial đã lên màn hình trong phiên này.</summary>
        public static int SessionInterstitialCount { get; private set; }

        /// <summary>Số lượt rewarded đã nhận thưởng trong phiên này.</summary>
        public static int SessionRewardedCount { get; private set; }

        /// <summary>Số app open đã lên màn hình trong phiên này.</summary>
        public static int SessionAppOpenCount { get; private set; }

        /// <summary>
        /// Số lượt rewarded đã nhận thưởng trong ngày hôm nay (theo ngày trên thiết bị, lưu qua PlayerPrefs).
        /// Đây là con số so với <see cref="AdsSettings.MaxRewardedPerDay"/>.
        /// </summary>
        public static int RewardedCountToday
        {
            get
            {
                SyncRewardedDay();
                return _rewardedCountToday;
            }
        }

        /// <summary>
        /// Sự kiện thông báo trạng thái hiển thị của Ad Banner (isVisible, placement).
        /// Cho phép UI điều chỉnh Safe Area hoặc hiển thị thanh Banner Mock trong Editor.
        /// </summary>
        public static event Action<bool, string> OnBannerVisibilityChanged;

        /// <summary>MREC được hiện hoặc ẩn (isVisible, placement).</summary>
        public static event Action<bool, string> OnMrecVisibilityChanged;

        /// <summary>Một quảng cáo toàn màn hình đã lên màn hình (loại, placement).</summary>
        public static event Action<AdType, string> OnAdDisplayed;

        /// <summary>Người chơi bấm vào quảng cáo, kể cả banner và MREC (loại, placement).</summary>
        public static event Action<AdType, string> OnAdClicked;

        /// <summary>Một quảng cáo toàn màn hình đã đóng (loại, placement).</summary>
        public static event Action<AdType, string> OnAdClosed;

        /// <summary>Một lệnh hiển thị không hiện được quảng cáo (loại, placement, lý do).</summary>
        public static event Action<AdType, string, AdShowFailReason> OnAdShowFailed;

        private static float CurrentTime => _simulatedNowSeconds ?? Time.realtimeSinceStartup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitSubsystemState()
        {
            // Khi tắt domain reload, provider của lần Play trước vẫn nằm trong biến static: bỏ nó đi, các package
            // quảng cáo sẽ đăng ký lại ở BeforeSceneLoad.
            UnhookProvider(_extended);
            _activeProvider = new MockAdsProvider();
            _extended = null;
            ResetSessionState();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterDiagnostics()
        {
            DiagnosticsMode.RegisterSection("Ads", s =>
            {
                s.Add("provider", _activeProvider == null ? "(không có)" : _activeProvider.GetType().Name + (_extended == null ? " (kiểu cũ, chỉ IAdsService)" : ""))
                    .Add("initialized", IsInitialized)
                    .Add("ads_enabled", Settings.IsAdsEnabled)
                    .Add("remove_ads", Settings.IsRemoveAds)
                    .Add("log_ad_events", Settings.LogAdEvents)
                    .Add("banner", GetAdState(AdType.Banner) + (IsBannerShowing ? " placement=" + ActiveBannerPlacement : ""))
                    .Add("mrec", GetAdState(AdType.Mrec) + (IsMrecShowing ? " placement=" + ActiveMrecPlacement : ""))
                    .Add("interstitial", GetAdState(AdType.Interstitial) + $" | đã hiện {SessionInterstitialCount} | chờ {GetInterstitialCooldownRemaining():0}s"
                        + $" | first_delay={Settings.InterstitialFirstDelay} interval={Settings.InterstitialInterval} rewarded_grace={Settings.RewardedInterstitialGrace}")
                    .Add("rewarded", GetAdState(AdType.Rewarded) + $" | hôm nay {RewardedCountToday}/{(Settings.MaxRewardedPerDay > 0 ? Settings.MaxRewardedPerDay.ToString() : "không giới hạn")} | phiên này {SessionRewardedCount}")
                    .Add("app_open", GetAdState(AdType.AppOpen) + $" | đã hiện {SessionAppOpenCount} | chờ {GetAppOpenCooldownRemaining():0}s | interval={Settings.AppOpenInterval}");
            });

            DiagnosticsMode.RegisterCommand("ads", "Trạng thái từng loại quảng cáo: <loại> = <Disabled|Loading|Ready|Showing> | <lý do chưa hiện được>", c =>
            {
                c.Reply("provider", _activeProvider == null ? "(không có)" : _activeProvider.GetType().Name);
                c.Reply("initialized", IsInitialized);
                foreach (AdType type in DiagnosticsAdTypes)
                {
                    var block = GetBlockReason(type);
                    c.Reply(DiagnosticsAdName(type), GetAdState(type) + " | " + (block == AdShowFailReason.None ? "ok" : block.ToString()));
                }
            });

            DiagnosticsMode.RegisterCommand("show", "show <inter|rewarded|aoa|banner|mrec> [placement]: hiện quảng cáo (bỏ qua thời gian chờ). Kết quả: result = displayed / failed: <lý do> / closed", c =>
            {
                if (!TryParseAdType(c.Arg(0), out var type))
                {
                    c.Reply("error", "loại quảng cáo: inter, rewarded, aoa, banner, mrec");
                    return;
                }

                string placement = c.Arg(1, "se7en_test");
                if (type == AdType.Banner)
                {
                    ShowBanner(placement);
                    c.Reply("result", IsBannerShowing ? "displayed" : "failed: " + GetBlockReason(type));
                }
                else if (type == AdType.Mrec)
                {
                    c.Reply("result", ShowMrec(placement) ? "displayed" : "failed: " + GetBlockReason(type));
                }
                else
                {
                    bool failed = false;
                    ShowFullscreen(type, placement, true,
                        earned => { if (!failed) c.Reply("result", type == AdType.Rewarded ? "closed | reward = " + earned : "closed"); },
                        reason => { failed = true; c.Reply("result", "failed: " + reason); },
                        () => c.Reply("result", "displayed"));
                }
            });

            DiagnosticsMode.RegisterCommand("hide", "hide <banner|mrec>", c =>
            {
                if (!TryParseAdType(c.Arg(0), out var type) || (type != AdType.Banner && type != AdType.Mrec))
                {
                    c.Reply("error", "loại quảng cáo: banner, mrec");
                    return;
                }

                if (type == AdType.Banner) HideBanner();
                else HideMrec();
                c.Reply("result", "hidden");
            });
        }

        private static readonly AdType[] DiagnosticsAdTypes = { AdType.Banner, AdType.Interstitial, AdType.Rewarded, AdType.AppOpen, AdType.Mrec };

        // Trùng tên khoá trong mục "Ads" của báo cáo chẩn đoán.
        private static string DiagnosticsAdName(AdType type)
        {
            switch (type)
            {
                case AdType.Interstitial: return "interstitial";
                case AdType.Rewarded: return "rewarded";
                case AdType.AppOpen: return "app_open";
                case AdType.Mrec: return "mrec";
                default: return "banner";
            }
        }

        private static bool TryParseAdType(string text, out AdType type)
        {
            switch ((text ?? "").ToLowerInvariant())
            {
                case "banner": type = AdType.Banner; return true;
                case "mrec": type = AdType.Mrec; return true;
                case "inter":
                case "interstitial": type = AdType.Interstitial; return true;
                case "rewarded":
                case "reward":
                case "rw": type = AdType.Rewarded; return true;
                case "aoa":
                case "appopen":
                case "app_open": type = AdType.AppOpen; return true;
                default: type = AdType.Banner; return false;
            }
        }

        /// <summary>
        /// Đặt lại bộ đếm phiên và thời gian Cooldown (hỗ trợ Enter Play Mode không reload domain hoặc Unit Test).
        /// Không đụng tới số lượt rewarded trong ngày (xem <see cref="ResetRewardedCountToday"/>).
        /// </summary>
        public static void ResetSessionState()
        {
            _simulatedNowSeconds = null;
            _simulatedToday = null;
            _rewardedDay = -1;
            _sessionBootTime = Time.realtimeSinceStartup;
            _lastInterstitialShownTime = -9999f;
            _lastRewardedCompletedTime = -9999f;
            _lastAppOpenShownTime = -9999f;
            IsBannerShowing = false;
            ActiveBannerPlacement = "";
            IsMrecShowing = false;
            ActiveMrecPlacement = "";
            IsFullscreenAdShowing = false;
            SessionInterstitialCount = 0;
            SessionRewardedCount = 0;
            SessionAppOpenCount = 0;
            ShowedFirstOpen = false;
            ShowFirstOpenDone = false;
        }

        /// <summary>
        /// Ghi đè đồng hồ thời gian thực phục vụ kiểm thử tự động Cooldown (truyền null để quay về Time.realtimeSinceStartup).
        /// </summary>
        public static void SetSimulatedTimeForTesting(float? seconds)
        {
            _simulatedNowSeconds = seconds;
        }

        /// <summary>
        /// Ghi đè ngày hiện tại phục vụ kiểm thử giới hạn rewarded theo ngày (truyền null để quay về ngày trên thiết bị).
        /// </summary>
        public static void SetSimulatedDateForTesting(DateTime? today)
        {
            _simulatedToday = today;
            _rewardedDay = -1;
        }

        /// <summary>Xoá số lượt rewarded đã đếm trong ngày hôm nay.</summary>
        public static void ResetRewardedCountToday()
        {
            _rewardedDay = TodayKey;
            _rewardedCountToday = 0;
            SaveRewardedCount();
        }

        /// <summary>
        /// Đăng ký adapter quảng cáo từ bên thứ 3 (ví dụ: MaxAdsService, AdMobAdsService).
        /// Provider được khởi tạo đúng một lần, qua ServiceRegistry.
        /// </summary>
        public static void Register(IAdsService adsProvider)
        {
            if (adsProvider == null || ReferenceEquals(adsProvider, _activeProvider)) return;

            var previous = _activeProvider;
            UnhookProvider(_extended);

            if (previous != null && !(previous is MockAdsProvider))
            {
                AppLogger.LogWarning($"[AdsService] Thay nhà cung cấp quảng cáo {previous.GetType().Name} bằng {adsProvider.GetType().Name}. " +
                    "Nếu không cố ý thì project đang có hai package quảng cáo cùng tự đăng ký.");
            }

            // Provider đang nằm trong ServiceRegistry thì để registry dừng nó khi ghi đè; còn lại (provider Mock mặc
            // định) thì tự dừng ở đây. Mỗi provider chỉ bị gọi Shutdown một lần.
            bool previousInRegistry = ServiceRegistry.TryGet<IAdsService>(out var registered) && ReferenceEquals(registered, previous);
            if (!previousInRegistry) previous?.Shutdown();

            if (IsBannerShowing) SetBannerVisible(false, ActiveBannerPlacement);
            if (IsMrecShowing) SetMrecVisible(false, ActiveMrecPlacement);
            IsFullscreenAdShowing = false;

            _activeProvider = adsProvider;
            _extended = adsProvider as IAdsServiceExtended;
            HookProvider(_extended);

            // ServiceRegistry.Register gọi Initialize(): đây là chỗ duy nhất khởi tạo provider.
            ServiceRegistry.Register<IAdsService>(adsProvider);
            AppLogger.Log($"[AdsService] Đã đăng ký nhà cung cấp quảng cáo: {adsProvider.GetType().Name}");
            DiagnosticsMode.Log("Ads", "provider = " + adsProvider.GetType().Name);
        }

        private static void HookProvider(IAdsServiceExtended provider)
        {
            if (provider != null) provider.AdViewClicked += HandleAdViewClicked;
        }

        private static void UnhookProvider(IAdsServiceExtended provider)
        {
            if (provider != null) provider.AdViewClicked -= HandleAdViewClicked;
        }

        private static void HandleAdViewClicked(AdType type, string placement)
        {
            DiagnosticsMode.Log("Ads", $"{type} '{placement}' được bấm");
            OnAdClicked?.Invoke(type, placement);
        }

        public static bool IsInitialized => _activeProvider != null && _activeProvider.IsInitialized;
        public static bool CanShowBanner => Settings.IsAdsEnabled && Settings.IsBannerEnabled && !Settings.IsRemoveAds && _activeProvider != null && _activeProvider.CanShowBanner;
        public static bool CanShowMrec => Settings.IsAdsEnabled && Settings.IsMrecEnabled && !Settings.IsRemoveAds && _extended != null && _extended.CanShowMrec;
        public static bool CanShowInterstitial => Settings.IsAdsEnabled && Settings.IsInterstitialEnabled && !Settings.IsRemoveAds && _activeProvider != null && _activeProvider.CanShowInterstitial;
        public static bool CanShowRewarded => Settings.IsAdsEnabled && Settings.IsRewardedEnabled && _activeProvider != null && _activeProvider.CanShowRewarded && !IsRewardedCapReached;
        public static bool CanShowAppOpen => Settings.IsAdsEnabled && Settings.IsAppOpenEnabled && !Settings.IsRemoveAds && _activeProvider != null && _activeProvider.CanShowAppOpen;

        /// <summary>Đã hết số lượt rewarded trong ngày (<see cref="AdsSettings.MaxRewardedPerDay"/>).</summary>
        public static bool IsRewardedCapReached => Settings.MaxRewardedPerDay > 0 && RewardedCountToday >= Settings.MaxRewardedPerDay;

        /// <summary>
        /// Trạng thái của một loại quảng cáo để UI hiện đúng: Disabled (đang tắt, đã mua bỏ quảng cáo, hết lượt trong
        /// ngày, chưa cấu hình), Loading (đang tải), Ready (gọi hiển thị được), Showing (đang hiện).
        /// </summary>
        public static AdState GetAdState(AdType type)
        {
            if (!IsEnabledInSettings(type) || IsBlockedByRemoveAds(type)) return AdState.Disabled;
            if (type == AdType.Rewarded && IsRewardedCapReached) return AdState.Disabled;
            if (_activeProvider == null) return AdState.Disabled;

            if (_extended != null) return _extended.GetAdState(type);

            // Provider kiểu cũ chỉ cho biết "hiển thị được hay chưa".
            switch (type)
            {
                case AdType.Banner: return IsBannerShowing ? AdState.Showing : (_activeProvider.CanShowBanner ? AdState.Ready : AdState.Loading);
                case AdType.Interstitial: return _activeProvider.CanShowInterstitial ? AdState.Ready : AdState.Loading;
                case AdType.Rewarded: return _activeProvider.CanShowRewarded ? AdState.Ready : AdState.Loading;
                case AdType.AppOpen: return _activeProvider.CanShowAppOpen ? AdState.Ready : AdState.Loading;
                default: return AdState.Disabled;
            }
        }

        /// <summary>
        /// Lý do loại quảng cáo này chưa hiển thị được ngay lúc này; <see cref="AdShowFailReason.None"/> nếu hiển thị được.
        /// Dùng để báo cho người chơi trước khi họ bấm (vd. nút rewarded).
        /// </summary>
        public static AdShowFailReason GetBlockReason(AdType type)
        {
            var reason = GetPolicyBlockReason(type, false);
            return reason != AdShowFailReason.None ? reason : GetAvailabilityBlockReason(type);
        }

        /// <summary>
        /// Thời gian chờ còn lại (giây) trước khi được phép hiển thị Interstitial tiếp theo
        /// (tính đủ InterstitialFirstDelay, InterstitialInterval và RewardedInterstitialGrace).
        /// </summary>
        public static float GetInterstitialCooldownRemaining()
        {
            if (!Settings.EnforceCooldowns) return 0f;
            float now = CurrentTime;
            float waitFirst = Mathf.Max(0f, (_sessionBootTime + Settings.InterstitialFirstDelay) - now);
            float waitInterval = _lastInterstitialShownTime > -1000f
                ? Mathf.Max(0f, (_lastInterstitialShownTime + Settings.InterstitialInterval) - now)
                : 0f;
            float waitRewardedGrace = _lastRewardedCompletedTime > -1000f
                ? Mathf.Max(0f, (_lastRewardedCompletedTime + Settings.RewardedInterstitialGrace) - now)
                : 0f;
            return Mathf.Max(waitFirst, Mathf.Max(waitInterval, waitRewardedGrace));
        }

        public static bool IsInterstitialCooldownReady => GetInterstitialCooldownRemaining() <= 0.001f;

        /// <summary>
        /// Thời gian chờ còn lại (giây) trước khi được phép hiển thị App Open Ad khi resume.
        /// </summary>
        public static float GetAppOpenCooldownRemaining()
        {
            if (!Settings.EnforceCooldowns || _lastAppOpenShownTime <= -1000f) return 0f;
            return Mathf.Max(0f, (_lastAppOpenShownTime + Settings.AppOpenInterval) - CurrentTime);
        }

        public static bool IsAppOpenCooldownReady => GetAppOpenCooldownRemaining() <= 0.001f;

        /// <summary>
        /// Bật/tắt gói Remove Ads (tự động ẩn Banner và MREC ngay lập tức nếu đang hiển thị).
        /// </summary>
        public static void SetRemoveAds(bool removeAds)
        {
            Settings.IsRemoveAds = removeAds;
            if (removeAds)
            {
                HideBanner();
                HideMrec();
            }
        }

        #region Banner & MREC

        /// <summary>
        /// Hiển thị Banner quảng cáo. Gọi lại với placement khác để đổi placement theo màn hình.
        /// </summary>
        public static void ShowBanner(string placement = DefaultBannerPlacement)
        {
            ShowBannerInternal(placement, null);
        }

        /// <summary>
        /// Hiển thị Banner với tuỳ chọn riêng (collapsible, adaptive, màu nền). Provider không hỗ trợ thì bỏ qua tuỳ chọn.
        /// </summary>
        public static void ShowBanner(string placement, BannerOptions options)
        {
            ShowBannerInternal(placement, options);
        }

        private static void ShowBannerInternal(string placement, BannerOptions options)
        {
            if (!CanShowBanner)
            {
                if (IsBannerShowing) HideBanner();
                return;
            }

            string resolved = string.IsNullOrEmpty(placement) ? DefaultBannerPlacement : placement;
            if (_extended != null && options != null) _extended.ShowBanner(resolved, options);
            else _activeProvider.ShowBanner(resolved);
            SetBannerVisible(true, resolved);
        }

        /// <summary>
        /// Ẩn Banner quảng cáo.
        /// </summary>
        public static void HideBanner()
        {
            _activeProvider?.HideBanner();
            if (IsBannerShowing) SetBannerVisible(false, ActiveBannerPlacement);
        }

        private static void SetBannerVisible(bool visible, string placement)
        {
            IsBannerShowing = visible;
            if (visible) ActiveBannerPlacement = placement;
            DiagnosticsMode.Log("Ads", $"Banner '{placement}' " + (visible ? "hiện" : "ẩn"));
            OnBannerVisibilityChanged?.Invoke(visible, placement);
        }

        /// <summary>
        /// Hiển thị MREC (khung 300x250) tại vị trí cho trước. Trả về false nếu không hiện được
        /// (đang tắt, đã mua bỏ quảng cáo, provider không hỗ trợ hoặc chưa cấu hình ad unit MREC).
        /// </summary>
        public static bool ShowMrec(string placement = DefaultMrecPlacement, AdPosition position = AdPosition.Centered)
        {
            if (!CanShowMrec)
            {
                if (IsMrecShowing) HideMrec();
                return false;
            }

            string resolved = string.IsNullOrEmpty(placement) ? DefaultMrecPlacement : placement;
            _extended.ShowMrec(resolved, position);
            SetMrecVisible(true, resolved);
            return true;
        }

        /// <summary>
        /// Ẩn MREC.
        /// </summary>
        public static void HideMrec()
        {
            _extended?.HideMrec();
            if (IsMrecShowing) SetMrecVisible(false, ActiveMrecPlacement);
        }

        private static void SetMrecVisible(bool visible, string placement)
        {
            IsMrecShowing = visible;
            if (visible) ActiveMrecPlacement = placement;
            DiagnosticsMode.Log("Ads", $"MREC '{placement}' " + (visible ? "hiện" : "ẩn"));
            OnMrecVisibilityChanged?.Invoke(visible, placement);
        }

        #endregion

        #region Interstitial, Rewarded, App Open

        /// <summary>
        /// Thử hiển thị quảng cáo chuyển cảnh (Interstitial) có kiểm tra Cooldown & Grace sau Rewarded Video.
        /// Trả về true nếu lệnh hiển thị đã được chuyển cho SDK, false nếu bị chặn (cài đặt, Cooldown, chưa có quảng cáo).
        /// <paramref name="onClosed"/> luôn được gọi đúng một lần, dù quảng cáo có hiện hay không.
        /// </summary>
        public static bool TryShowInterstitial(string placement, Action onClosed = null)
        {
            return TryShowInterstitial(placement, onClosed, null, null);
        }

        /// <summary>
        /// Như <see cref="TryShowInterstitial(string, Action)"/>, thêm <paramref name="onFailed"/> (gọi kèm lý do khi quảng cáo
        /// không hiện được, ngay trước <paramref name="onClosed"/>) và <paramref name="onDisplayed"/> (quảng cáo đã lên màn hình).
        /// </summary>
        public static bool TryShowInterstitial(string placement, Action onClosed, Action<AdShowFailReason> onFailed, Action onDisplayed = null)
        {
            return ShowFullscreen(AdType.Interstitial, placement, false,
                onClosed == null ? (Action<bool>)null : _ => onClosed(), onFailed, onDisplayed);
        }

        /// <summary>
        /// Hiển thị quảng cáo chuyển cảnh (Interstitial) tuân thủ cấu hình Cooldown trong AdsSettings.
        /// </summary>
        public static void ShowInterstitial(string placement, Action onClosed = null)
        {
            TryShowInterstitial(placement, onClosed, null, null);
        }

        /// <summary>
        /// Hiển thị Interstitial và nhận lý do khi không hiện được (xem <see cref="TryShowInterstitial(string, Action, Action{AdShowFailReason}, Action)"/>).
        /// </summary>
        public static void ShowInterstitial(string placement, Action onClosed, Action<AdShowFailReason> onFailed, Action onDisplayed = null)
        {
            TryShowInterstitial(placement, onClosed, onFailed, onDisplayed);
        }

        /// <summary>
        /// Hiển thị quảng cáo trả thưởng (Rewarded Video).
        /// Callback luôn được gọi đúng một lần sau khi quảng cáo đóng (hoặc ngay khi không hiện được): true nếu người
        /// chơi xem xong và nhận thưởng, đồng thời kích hoạt RewardedInterstitialGrace.
        /// </summary>
        public static void ShowRewarded(string placement, Action<bool> onRewardEarned)
        {
            ShowFullscreen(AdType.Rewarded, placement, false, onRewardEarned, null, null);
        }

        /// <summary>
        /// Như <see cref="ShowRewarded(string, Action{bool})"/>, thêm <paramref name="onFailed"/> (gọi kèm lý do khi quảng cáo
        /// không hiện được, ngay trước <paramref name="onRewardEarned"/>(false)) và <paramref name="onDisplayed"/>.
        /// </summary>
        public static void ShowRewarded(string placement, Action<bool> onRewardEarned, Action<AdShowFailReason> onFailed, Action onDisplayed = null)
        {
            ShowFullscreen(AdType.Rewarded, placement, false, onRewardEarned, onFailed, onDisplayed);
        }

        public static bool ShowedFirstOpen { get; set; } = false;
        public static bool ShowFirstOpenDone { get; set; } = false;

        /// <summary>
        /// Thử hiển thị quảng cáo mở ứng dụng (App Open Ad) có kiểm tra AppOpenInterval.
        /// </summary>
        public static bool TryShowAppOpen(string placement, Action onClosed = null)
        {
            return TryShowAppOpen(placement, onClosed, null, null);
        }

        /// <summary>
        /// Như <see cref="TryShowAppOpen(string, Action)"/>, thêm <paramref name="onFailed"/> và <paramref name="onDisplayed"/>.
        /// </summary>
        public static bool TryShowAppOpen(string placement, Action onClosed, Action<AdShowFailReason> onFailed, Action onDisplayed = null)
        {
            bool bypassInterval = string.Equals(placement, "first_open", StringComparison.OrdinalIgnoreCase);
            return ShowFullscreen(AdType.AppOpen, placement, bypassInterval,
                onClosed == null ? (Action<bool>)null : _ => onClosed(), onFailed, onDisplayed);
        }

        /// <summary>
        /// Hiển thị quảng cáo mở ứng dụng (App Open Ad).
        /// </summary>
        public static void ShowAppOpen(string placement, Action onClosed = null)
        {
            TryShowAppOpen(placement, onClosed, null, null);
        }

        /// <summary>
        /// Hiển thị App Open Ad và nhận lý do khi không hiện được.
        /// </summary>
        public static void ShowAppOpen(string placement, Action onClosed, Action<AdShowFailReason> onFailed, Action onDisplayed = null)
        {
            TryShowAppOpen(placement, onClosed, onFailed, onDisplayed);
        }

        /// <summary>
        /// Gọi hiển thị App Open Ad đầu tiên khi mở game / splash screen.
        /// Tự động cập nhật cờ ShowedFirstOpen và ShowFirstOpenDone khi quảng cáo kết thúc hoặc bị đóng.
        /// </summary>
        public static void OnAppOpenLoaded(Action onClosed = null)
        {
            if (ShowedFirstOpen)
            {
                onClosed?.Invoke();
                return;
            }

            ShowedFirstOpen = true;

            if (!CanShowAppOpen)
            {
                ShowFirstOpenDone = true;
                onClosed?.Invoke();
                return;
            }

            ShowAppOpen("first_open", () =>
            {
                ShowFirstOpenDone = true;
                onClosed?.Invoke();
            });
        }

        // Đường đi chung của ba loại quảng cáo toàn màn hình. onFinished luôn được gọi đúng một lần:
        // tham số là "được nhận thưởng" (chỉ có nghĩa với rewarded). Trả về true nếu đã chuyển lệnh cho provider.
        private static bool ShowFullscreen(AdType type, string placement, bool bypassCooldown,
            Action<bool> onFinished, Action<AdShowFailReason> onFailed, Action onDisplayed)
        {
            var reason = GetPolicyBlockReason(type, bypassCooldown);
            if (reason == AdShowFailReason.None)
            {
                // Lượt này được phép hiện: tính là một cơ hội hiển thị, kể cả khi chưa có quảng cáo.
                DiagnosticsMode.Log("Ads", $"{type} '{placement}' được gọi hiển thị");
                LogAdEvent(ShowEventName(type), placement);
                reason = GetAvailabilityBlockReason(type);
            }

            if (reason != AdShowFailReason.None)
            {
                NotifyShowFailed(type, placement, reason, null, onFailed);
                SafeInvoke(onFinished, false, type);
                return false;
            }

            IsFullscreenAdShowing = true;
            bool displayed = false;
            bool finished = false;

            Action markDisplayed = () =>
            {
                if (displayed || finished) return;
                displayed = true;
                RecordDisplayed(type);
                DiagnosticsMode.Log("Ads", $"{type} '{placement}' đã lên màn hình");
                LogAdEvent(SuccessEventName(type), placement);
                OnAdDisplayed?.Invoke(type, placement);
                try { onDisplayed?.Invoke(); }
                catch (Exception ex) { AppLogger.LogError($"[AdsService] Lỗi trong callback onDisplayed ({type}): {ex.Message}"); }
            };

            Action<bool> finish = earned =>
            {
                if (finished) return;
                finished = true;
                IsFullscreenAdShowing = false;
                RecordClosed(type, earned);
                DiagnosticsMode.Log("Ads", $"{type} '{placement}' đã đóng" + (type == AdType.Rewarded ? $" | thưởng = {earned} | hôm nay {_rewardedCountToday}" : ""));
                OnAdClosed?.Invoke(type, placement);
                SafeInvoke(onFinished, earned, type);
            };

            Action<AdShowFailReason, string> fail = (failReason, message) =>
            {
                if (finished) return;
                finished = true;
                IsFullscreenAdShowing = false;
                NotifyShowFailed(type, placement, failReason == AdShowFailReason.None ? AdShowFailReason.DisplayFailed : failReason, message, onFailed);
                SafeInvoke(onFinished, false, type);
            };

            try
            {
                if (_extended != null)
                {
                    _extended.ShowFullscreen(type, placement, new AdShowListener
                    {
                        Displayed = markDisplayed,
                        Clicked = () =>
                        {
                            DiagnosticsMode.Log("Ads", $"{type} '{placement}' được bấm");
                            LogAdEvent(ClickEventName(type), placement);
                            OnAdClicked?.Invoke(type, placement);
                        },
                        Failed = fail,
                        Closed = finish
                    });
                }
                else
                {
                    // Provider kiểu cũ không báo quảng cáo có lên màn hình hay không: coi như đã hiện ngay lúc gọi.
                    markDisplayed();
                    switch (type)
                    {
                        case AdType.Interstitial: _activeProvider.ShowInterstitial(placement, () => finish(false)); break;
                        case AdType.Rewarded: _activeProvider.ShowRewarded(placement, earned => finish(earned)); break;
                        case AdType.AppOpen: _activeProvider.ShowAppOpen(placement, () => finish(false)); break;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError($"[AdsService] Provider lỗi khi hiển thị {type}: {ex.Message}");
                fail(AdShowFailReason.DisplayFailed, ex.Message);
            }

            return true;
        }

        private static void RecordDisplayed(AdType type)
        {
            if (type == AdType.Interstitial)
            {
                _lastInterstitialShownTime = CurrentTime;
                SessionInterstitialCount++;
            }
            else if (type == AdType.AppOpen)
            {
                _lastAppOpenShownTime = CurrentTime;
                SessionAppOpenCount++;
            }
        }

        private static void RecordClosed(AdType type, bool earned)
        {
            // Thời gian chờ tính từ lúc quảng cáo đóng, không phải lúc nó mở.
            if (type == AdType.Interstitial) _lastInterstitialShownTime = CurrentTime;
            else if (type == AdType.AppOpen) _lastAppOpenShownTime = CurrentTime;
            else if (type == AdType.Rewarded && earned)
            {
                SessionRewardedCount++;
                _lastRewardedCompletedTime = CurrentTime;
                SyncRewardedDay();
                _rewardedCountToday++;
                SaveRewardedCount();
            }
        }

        private static void NotifyShowFailed(AdType type, string placement, AdShowFailReason reason, string message, Action<AdShowFailReason> onFailed)
        {
            // Bị chặn vì thời gian chờ là chuyện thường ngày (game gọi sau mỗi màn), không ghi log cho đỡ nhiễu.
            if (reason != AdShowFailReason.Cooldown)
            {
                AppLogger.Log($"[AdsService] {type} '{placement}' không hiển thị: {reason}" + (string.IsNullOrEmpty(message) ? "" : $" ({message})"));
            }

            if (DiagnosticsMode.Enabled)
            {
                DiagnosticsMode.Log("Ads", $"{type} '{placement}' KHÔNG hiển thị: {reason}" + (string.IsNullOrEmpty(message) ? "" : $" ({message})")
                    + (reason == AdShowFailReason.Cooldown && type == AdType.Interstitial ? $" còn {GetInterstitialCooldownRemaining():0.#}s" : "")
                    + (reason == AdShowFailReason.Cooldown && type == AdType.AppOpen ? $" còn {GetAppOpenCooldownRemaining():0.#}s" : ""));
            }

            OnAdShowFailed?.Invoke(type, placement, reason);
            try { onFailed?.Invoke(reason); }
            catch (Exception ex) { AppLogger.LogError($"[AdsService] Lỗi trong callback onFailed ({type}): {ex.Message}"); }
        }

        private static void SafeInvoke(Action<bool> callback, bool value, AdType type)
        {
            try { callback?.Invoke(value); }
            catch (Exception ex) { AppLogger.LogError($"[AdsService] Lỗi trong callback kết thúc quảng cáo ({type}): {ex.Message}"); }
        }

        #endregion

        #region Điều kiện hiển thị

        private static bool IsEnabledInSettings(AdType type)
        {
            if (!Settings.IsAdsEnabled) return false;
            switch (type)
            {
                case AdType.Banner: return Settings.IsBannerEnabled;
                case AdType.Mrec: return Settings.IsMrecEnabled;
                case AdType.Interstitial: return Settings.IsInterstitialEnabled;
                case AdType.Rewarded: return Settings.IsRewardedEnabled;
                case AdType.AppOpen: return Settings.IsAppOpenEnabled;
                default: return false;
            }
        }

        // Gói bỏ quảng cáo không chặn rewarded: người chơi tự chọn xem để nhận thưởng.
        private static bool IsBlockedByRemoveAds(AdType type)
        {
            return Settings.IsRemoveAds && type != AdType.Rewarded;
        }

        private static bool IsFullscreen(AdType type)
        {
            return type == AdType.Interstitial || type == AdType.Rewarded || type == AdType.AppOpen;
        }

        // Lý do thuộc về cài đặt và nhịp hiển thị của game (chưa xét quảng cáo đã tải hay chưa).
        private static AdShowFailReason GetPolicyBlockReason(AdType type, bool bypassCooldown)
        {
            if (!IsEnabledInSettings(type)) return AdShowFailReason.AdsDisabled;
            if (IsBlockedByRemoveAds(type)) return AdShowFailReason.RemoveAds;
            if (_activeProvider == null || !_activeProvider.IsInitialized) return AdShowFailReason.NotInitialized;
            if (type == AdType.Mrec && _extended == null) return AdShowFailReason.NotSupported;
            if (IsFullscreen(type) && IsFullscreenAdShowing) return AdShowFailReason.AlreadyShowing;
            if (!bypassCooldown)
            {
                if (type == AdType.Interstitial && !IsInterstitialCooldownReady) return AdShowFailReason.Cooldown;
                if (type == AdType.AppOpen && !IsAppOpenCooldownReady) return AdShowFailReason.Cooldown;
            }
            if (type == AdType.Rewarded && IsRewardedCapReached) return AdShowFailReason.DailyCapReached;
            return AdShowFailReason.None;
        }

        // Lý do thuộc về quảng cáo: chưa tải xong, hoặc mất mạng.
        private static AdShowFailReason GetAvailabilityBlockReason(AdType type)
        {
            bool canShow;
            switch (type)
            {
                case AdType.Banner: canShow = _activeProvider.CanShowBanner; break;
                case AdType.Mrec: canShow = _extended != null && _extended.CanShowMrec; break;
                case AdType.Interstitial: canShow = _activeProvider.CanShowInterstitial; break;
                case AdType.Rewarded: canShow = _activeProvider.CanShowRewarded; break;
                case AdType.AppOpen: canShow = _activeProvider.CanShowAppOpen; break;
                default: canShow = false; break;
            }

            if (canShow) return AdShowFailReason.None;
            return Application.internetReachability == NetworkReachability.NotReachable
                ? AdShowFailReason.NoInternet
                : AdShowFailReason.NotReady;
        }

        #endregion

        #region Đếm rewarded theo ngày

        private static int TodayKey
        {
            get
            {
                DateTime d = _simulatedToday ?? DateTime.Now;
                return d.Year * 10000 + d.Month * 100 + d.Day;
            }
        }

        // Nạp số lượt của hôm nay từ PlayerPrefs; sang ngày mới thì đếm lại từ 0.
        private static void SyncRewardedDay()
        {
            int today = TodayKey;
            if (_rewardedDay == today) return;

            _rewardedCountToday = PlayerPrefs.GetInt(PrefRewardedDay, 0) == today ? PlayerPrefs.GetInt(PrefRewardedCount, 0) : 0;
            _rewardedDay = today;
        }

        private static void SaveRewardedCount()
        {
            PlayerPrefs.SetInt(PrefRewardedDay, _rewardedDay);
            PlayerPrefs.SetInt(PrefRewardedCount, _rewardedCountToday);
            PlayerPrefs.Save();
        }

        #endregion

        #region Event quảng cáo

        private static string ShowEventName(AdType type)
        {
            switch (type)
            {
                case AdType.Interstitial: return AdEventNames.InterstitialShow;
                case AdType.Rewarded: return AdEventNames.RewardedShow;
                case AdType.AppOpen: return AdEventNames.AppOpenShow;
                default: return null;
            }
        }

        private static string SuccessEventName(AdType type)
        {
            switch (type)
            {
                case AdType.Interstitial: return AdEventNames.InterstitialSuccess;
                case AdType.Rewarded: return AdEventNames.RewardedSuccess;
                case AdType.AppOpen: return AdEventNames.AppOpenSuccess;
                default: return null;
            }
        }

        private static string ClickEventName(AdType type)
        {
            switch (type)
            {
                case AdType.Interstitial: return AdEventNames.InterstitialClick;
                case AdType.Rewarded: return AdEventNames.RewardedClick;
                case AdType.AppOpen: return AdEventNames.AppOpenClick;
                default: return null;
            }
        }

        private static void LogAdEvent(string eventName, string placement)
        {
            if (!Settings.LogAdEvents || string.IsNullOrEmpty(eventName)) return;

            // Không gửi event cho quảng cáo giả lập của provider Mock mặc định (project chưa có package quảng cáo).
            if (_activeProvider is MockAdsProvider) return;

            AnalyticsService.LogEvent(eventName, new Dictionary<string, object>
            {
                { AdEventNames.PlacementParam, placement ?? "" }
            });
        }

        #endregion

        #region Mock Fallback Provider

        /// <summary>
        /// Provider giả lập mặc định giúp game chạy trơn tru trong Unity Editor và khi chưa cài SDK.
        /// Chỉ giả lập quảng cáo (và trả thưởng rewarded) trong Editor và development build: ở bản release, project
        /// chưa có package quảng cáo thì mọi lệnh hiển thị trả về "không có quảng cáo", người chơi không được nhận
        /// thưởng mà không xem gì.
        /// </summary>
        private class MockAdsProvider : IAdsService
        {
            private static bool Simulate => Application.isEditor || Debug.isDebugBuild;

            public bool IsInitialized => true;
            public bool CanShowBanner => Simulate;
            public bool CanShowInterstitial => Simulate;
            public bool CanShowRewarded => Simulate;
            public bool CanShowAppOpen => Simulate;

            public void Initialize()
            {
                AppLogger.Log("[AdsService] Initialized with MockAdsProvider (Chưa có package Ads bên thứ 3).");
            }

            public void Shutdown() { }

            public void ShowBanner(string placement = null)
            {
                AppLogger.Log($"[AdsService:Mock] ShowBanner ({placement ?? "default"})");
            }

            public void HideBanner()
            {
                AppLogger.Log("[AdsService:Mock] HideBanner");
            }

            public void ShowInterstitial(string placement, Action onClosed = null)
            {
                AppLogger.Log($"[AdsService:Mock] ShowInterstitial ('{placement}') -> Hoàn tất ngay lập tức.");
                onClosed?.Invoke();
            }

            public void ShowRewarded(string placement, Action<bool> onRewardEarned)
            {
                bool earned = Simulate;
                AppLogger.Log($"[AdsService:Mock] ShowRewarded ('{placement}') -> Reward Earned = {earned}.");
                onRewardEarned?.Invoke(earned);
            }

            public void ShowAppOpen(string placement, Action onClosed = null)
            {
                AppLogger.Log($"[AdsService:Mock] ShowAppOpen ('{placement}') -> Hoàn tất.");
                onClosed?.Invoke();
            }
        }

        #endregion
    }
}
