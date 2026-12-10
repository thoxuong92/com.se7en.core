# Unity Core Framework (`com.se7en.core`)

Framework nền tảng chuẩn hóa kiến trúc cho các dự án Unity (Mobile Android & iOS). Cung cấp giải pháp module hóa độc lập, phi tập trung (decoupled) để tích hợp các dịch vụ bên thứ ba (Firebase, AppLovin MAX, Adjust, AppsFlyer) với cơ chế tự động chuyển tiếp, fallback an toàn và không bị phụ thuộc chéo.

---

## 📦 Danh Sách Hệ Thống Package

| Package | Tên Đầy Đủ | Chức Năng Chính | Git Repository |
| :--- | :--- | :--- | :--- |
| **`com.se7en.core`** | Unity Core Services Foundation | Service Registry, Event Bus, Secure Storage, Ads/Tracking/RemoteConfig Bridges | `https://github.com/thoxuong92/com.se7en.core.git` |
| **`com.se7en.firebase`** | Unity Firebase Service | Firebase Analytics, Remote Config Cloud Sync, OAuth2 Editor Tool | `https://github.com/thoxuong92/com.se7en.firebase.git` |
| **`com.se7en.applovin`** | Unity AppLovin MAX Service | AppLovin MAX Ads (Banner, Interstitial, Rewarded, App Open), ILRD Revenue | `https://github.com/thoxuong92/com.se7en.applovin.git` |
| **`com.se7en.adjust`** | Unity Adjust Service | Adjust SDK v5, Event Attribution, ILRD Ad Revenue Tracking | `https://github.com/thoxuong92/com.se7en.adjust.git` |
| **`com.se7en.appsflyer`** | Unity AppsFlyer Service | AppsFlyer SDK v6, Event Attribution, ILRD Ad Revenue Tracking | `https://github.com/thoxuong92/com.se7en.appsflyer.git` |

---

## 🚀 Hướng Dẫn Cài Đặt

Các package `com.se7en.*` được phát hành lên **registry UPM riêng của SE7EN**: `https://upm.se7engames.com` (Verdaccio). Registry cần đăng nhập, cả khi đọc lẫn khi publish.

### Bước 0: Đăng nhập registry (một lần cho mỗi máy)
**Thành viên:** nhờ người có quyền Quản trị ở thẻ **Unity Packages (UPM)** trên https://dashboard.se7engames.com tạo tài khoản. Dashboard đưa sẵn nội dung file `.upmconfig.toml` (hoặc nút tải file): lưu thành `%USERPROFILE%\.upmconfig.toml` (macOS/Linux: `~/.upmconfig.toml`), thêm vào cuối nếu file đã có, rồi tắt hẳn Unity và mở lại. Không cần làm các bước npm bên dưới.

**Tài khoản phát hành (`admin`)** đăng nhập bằng npm như sau:
1. Lấy mật khẩu từ người quản lý registry (registry không cho tự đăng ký).
2. Đăng nhập bằng npm, token được lưu vào `%USERPROFILE%\.npmrc`:
   ```powershell
   npm login --registry https://upm.se7engames.com
   ```
3. Tạo file `%USERPROFILE%\.upmconfig.toml` (macOS/Linux: `~/.upmconfig.toml`) để Unity dùng token đó:
   ```toml
   [npmAuth."https://upm.se7engames.com"]
   token = "<token trong .npmrc, sau _authToken=>"
   alwaysAuth = true
   ```
   Trên Windows, lệnh sau tạo file từ token trong `.npmrc` mà không in token ra màn hình:
   ```powershell
   $tok = ((Get-Content "$env:USERPROFILE\.npmrc" | Where-Object { $_ -match 'upm\.se7engames\.com/:_authToken=' }) -split '_authToken=', 2)[1].Trim()
   [IO.File]::WriteAllText("$env:USERPROFILE\.upmconfig.toml", "[npmAuth.`"https://upm.se7engames.com`"]`ntoken = `"$tok`"`nalwaysAuth = true`n", (New-Object Text.UTF8Encoding $false))
   ```
4. Khởi động lại Unity để nó đọc `.upmconfig.toml`. Token hết hạn sau 365 ngày: khi đó đăng nhập lại và làm lại bước 3.

### Cách 1: Qua Package Manager Hub (Khuyên Dùng)
1. Thêm `com.se7en.core` vào dự án theo Cách 2.
2. Mở menu **`Unity Core > Package Manager Hub`**.
3. Bấm **Install** ở module cần dùng. Hub tự thêm scoped registry vào `Packages/manifest.json` nếu chưa có, rồi cài bản mới nhất trên registry. **Reload** / **Update All** lấy bản mới nhất. Dòng dưới mỗi package hiện nguồn và version Unity đang dùng, ví dụ `Đang dùng: 1.0.4 · Registry https://upm.se7engames.com`.

Hub cảnh báo khi không thấy token cho registry trong `.upmconfig.toml`. Ô **"Cài từ Git thay vì registry UPM (dự phòng)"** chuyển Hub sang cài từ GitHub (Cách 3).

### Cách 2: Thêm trực tiếp vào `Packages/manifest.json`
```json
{
  "scopedRegistries": [
    {
      "name": "SE7EN",
      "url": "https://upm.se7engames.com",
      "scopes": ["com.se7en"]
    }
  ],
  "dependencies": {
    "com.se7en.core": "1.0.5",
    "com.se7en.firebase": "1.0.1",
    "com.se7en.applovin": "1.0.2",
    "com.se7en.adjust": "1.0.1",
    "com.se7en.appsflyer": "1.0.3"
  }
}
```
Chỉ khai scope `com.se7en`. Không khai `com.unity`: Unity sẽ tìm cả các package chính thức (TextMeshPro, URP…) trên registry này và báo lỗi.

Sau khi sửa `manifest.json` bằng tay, Unity chỉ đọc lại khi cửa sổ Editor được focus.

### Cách 3: Qua Git URL (dự phòng, không cần đăng nhập registry)
```json
{
  "dependencies": {
    "com.se7en.core": "https://github.com/thoxuong92/com.se7en.core.git",
    "com.se7en.firebase": "https://github.com/thoxuong92/com.se7en.firebase.git",
    "com.se7en.applovin": "https://github.com/thoxuong92/com.se7en.applovin.git",
    "com.se7en.adjust": "https://github.com/thoxuong92/com.se7en.adjust.git",
    "com.se7en.appsflyer": "https://github.com/thoxuong92/com.se7en.appsflyer.git"
  }
}
```
Cách này luôn lấy commit mới nhất của nhánh `main`, không cố định version. Repo chưa có tag nào.

---

## 💡 Nguyên Tắc Thiết Kế: Zero-Crash Fallback

Mọi dịch vụ (Ads, Tracking, Remote Config, Analytics) trong `com.se7en.core` đều tuân thủ nguyên tắc **Mock Provider & Broadcaster**:
- Bạn có thể gọi code quảng cáo, tracking, remote config ở bất kỳ đâu trong gameplay/UI ngay từ ngày đầu tiên làm game.
- **Không bao giờ bị crash hoặc `NullReferenceException`**, kể cả khi dự án **chưa import** bất kỳ SDK hay package 3rd-party nào (hệ thống sẽ tự động in Console log an toàn).
- Khi cài thêm package (như `com.se7en.applovin` hay `com.se7en.firebase`), adapter thật sự sẽ tự động đăng ký vào `BeforeSceneLoad` và thay thế Mock một cách hoàn toàn trong suốt.

---

## 📖 Hướng Dẫn Sử Dụng Các Dịch Vụ

### 1. Quảng Cáo (Ads Service)

Thư viện hỗ trợ đầy đủ 4 định dạng quảng cáo chính: **Banner**, **Interstitial (Xen kẽ)**, **Rewarded (Trả thưởng)** và **App Open Ad (Mở ứng dụng)**.

```csharp
using UnityEngine;
using Unity.Core.Services;
using Unity.Core.Services.Ads;

public class AdsExample : MonoBehaviour
{
    // ==========================================
    // 1. BANNER
    // ==========================================
    public void DisplayBanner()
    {
        // Hiển thị banner (vị trí mặc định ở dưới đáy màn hình)
        AdsService.ShowBanner("main_menu_banner");
    }

    public void CloseBanner()
    {
        AdsService.HideBanner();
    }

    // ==========================================
    // 2. INTERSTITIAL (Quảng cáo xen kẽ)
    // ==========================================
    public void DisplayInterstitial()
    {
        // Kiểm tra xem quảng cáo đã sẵn sàng và người chơi chưa mua Remove Ads
        if (AdsService.CanShowInterstitial)
        {
            AdsService.ShowInterstitial("end_level", () =>
            {
                Debug.Log("Quảng cáo Interstitial đã đóng -> Chuyển sang màn hình tiếp theo.");
                ProceedToNextLevel();
            });
        }
        else
        {
            // Nếu chưa sẵn sàng hoặc đã Remove Ads, thực hiện tiếp luồng game ngay lập tức
            ProceedToNextLevel();
        }
    }

    // ==========================================
    // 3. REWARDED (Quảng cáo trả thưởng)
    // ==========================================
    public void DisplayRewarded()
    {
        if (AdsService.CanShowRewarded)
        {
            AdsService.ShowRewarded("revive_player", isRewardEarned =>
            {
                if (isRewardEarned)
                {
                    Debug.Log("Người chơi xem hết video -> Nhận 100 Vàng!");
                    AddGold(100);
                }
                else
                {
                    Debug.Log("Người chơi tắt ngang hoặc lỗi tải video.");
                }
            });
        }
        else
        {
            Debug.LogWarning("Video trả thưởng chưa tải xong.");
        }
    }

    // ==========================================
    // 4. APP OPEN AD (Quảng cáo mở app)
    // ==========================================
    public void DisplayAppOpen()
    {
        if (AdsService.CanShowAppOpen)
        {
            AdsService.ShowAppOpen("app_open", () =>
            {
                Debug.Log("App Open Ad đã hoàn thành.");
            });
        }
    }

    // ==========================================
    // 5. CẤU HÌNH REMOVE ADS
    // ==========================================
    public void OnBuyRemoveAdsSuccess()
    {
        // Tắt toàn bộ Interstitial & Banner trong game
        AdsService.Settings.IsRemoveAds = true;
        AdsService.HideBanner();
    }

    private void ProceedToNextLevel() { }
    private void AddGold(int amount) { }
}
```

> **Cách gọi qua Adapter dùng chung:**
> ```csharp
> API.Get<GameAds>().ShowInterstitial("placement", () => { ... });
> API.Get<GameAds>().ShowRewarded("placement", success => { ... });
> ```

#### Lý do lỗi, trạng thái, MREC và event quảng cáo (từ 1.1.0)

```csharp
// Biết vì sao quảng cáo không hiện, để báo đúng cho người chơi. Callback thường (earned) vẫn luôn được gọi đúng một lần.
AdsService.ShowRewarded("revive_player",
    earned => { if (earned) Revive(); },
    reason => ShowToast(reason == AdShowFailReason.NoInternet ? "Kiểm tra kết nối mạng" : "Chưa có quảng cáo, thử lại sau"),
    () => PauseMusic());                                   // quảng cáo đã lên màn hình

// Trạng thái để vẽ nút: Disabled / Loading / Ready / Showing.
rewardButton.interactable = AdsService.GetAdState(AdType.Rewarded) == AdState.Ready;

// MREC trong popup (provider phải hỗ trợ, vd. com.se7en.applovin 1.1.0 có khoá "MREC").
AdsService.ShowMrec("daily_gifts", AdPosition.BottomCenter);
AdsService.HideMrec();
```

| `AdShowFailReason` | Khi nào |
|---|---|
| `AdsDisabled` | Quảng cáo (hoặc loại này) đang tắt trong `AdsService.Settings` |
| `RemoveAds` | Người chơi đã mua bỏ quảng cáo (không áp dụng cho rewarded) |
| `NotInitialized` | SDK chưa khởi tạo xong |
| `NotReady` / `NoInternet` | Chưa có quảng cáo / chưa có và máy đang mất mạng |
| `AlreadyShowing` | Một quảng cáo toàn màn hình khác đang hiện |
| `Cooldown` | Chưa hết thời gian chờ (interstitial, app open) |
| `DailyCapReached` | Hết `MaxRewardedPerDay` lượt rewarded trong ngày |
| `DisplayFailed` | SDK báo lỗi khi hiển thị |

- **`MaxRewardedPerDay` đếm theo ngày** trên thiết bị và lưu qua PlayerPrefs (`AdsService.RewardedCountToday`), tắt app mở lại vẫn tính tiếp. `SessionRewardedCount` vẫn là số lượt trong phiên.
- **Lượt hiển thị và thời gian chờ chỉ tính khi quảng cáo thật sự lên màn hình**; quảng cáo lỗi không làm lượt sau bị chặn.
- **Event quảng cáo**: `AdsService` tự gửi qua `AnalyticsService` các event `show_interstitial_ads`, `show_rewarded_ads`, `show_aoa_ads` (lượt được phép hiện, kể cả khi chưa có quảng cáo), bản `_success` (đã lên màn hình) và `_click`, mỗi event kèm tham số `placement`. Đổi tên trong `AdEventNames`; game đã tự gửi các event này thì đặt `AdsService.Settings.LogAdEvents = false`.
- **Chưa cài package quảng cáo**: provider giả lập chỉ "hiện" quảng cáo và trả thưởng rewarded trong Editor và development build. Ở bản release mọi `CanShow*` là `false`.

---

### 2. Đo Lường & Tracking Doanh Thu (Tracking Service)
Dịch vụ `TrackingService` đóng vai trò là Hub phát sóng (Broadcaster). Khi gọi lệnh track, dữ liệu sẽ tự động được gửi đồng thời tới toàn bộ các provider đang kích hoạt trong dự án (**Adjust**, **AppsFlyer**, **Firebase**).

```csharp
using UnityEngine;
using Unity.Core.Services;
using Unity.Core.Services.Ads;
using Unity.Core.Services.Tracking;

public class TrackingExample : MonoBehaviour
{
    // ==========================================
    // 1. TRACK SỰ KIỆN DOANH THU HOẶC TOKEN
    // ==========================================
    public void TrackInAppPurchase()
    {
        // Gửi sự kiện thanh toán IAP kèm doanh thu và loại tiền tệ
        // Tự động chuyển tiếp đến Adjust SDK và AppsFlyer SDK
        TrackingService.TrackEvent("iap_purchase_pack_1", revenue: 4.99, currency: "USD");
    }

    // ==========================================
    // 2. TRACK IMPRESSION-LEVEL AD REVENUE (ILRD)
    // ==========================================
    // Package 'com.se7en.applovin' tự động gọi hàm này mỗi khi có quảng cáo được xem.
    // Bạn cũng có thể gọi thủ công nếu sử dụng hệ thống Ad Network ngoài:
    public void TrackCustomAdRevenue()
    {
        TrackingService.TrackRevenue(new AdRevenueInfo
        {
            Source = "Applovin",
            AdUnitId = "your_ad_unit_id",
            Format = "REWARDED",
            NetworkName = "Google AdMob",
            Placement = "daily_reward",
            Revenue = 0.0125,
            Currency = "USD"
        });
        // Lệnh trên tự động kích hoạt:
        // - Adjust.TrackAdRevenue (Adjust SDK v5)
        // - AppsFlyer.logAdRevenue (AppsFlyer SDK v6)
        // - FirebaseAnalytics.LogEvent("ad_impression", ...)
    }
}
```

> **Cách gọi qua Adapter dùng chung:**
> ```csharp
> API.Get<GameTracking>().TrackEvent("event_token", revenue: 1.99, currency: "USD");
> ```

---

### 3. Cấu Hình Từ Xa (Remote Config Service)

Tích hợp với Firebase Remote Config (qua `com.se7en.firebase`). Hỗ trợ fallback cục bộ, cache mã hóa nội bộ và không bao giờ block game nếu thiết bị mất kết nối mạng.

```csharp
using UnityEngine;
using Unity.Core.Services;
using Unity.Core.Services.RemoteConfig;

public class RemoteConfigExample : MonoBehaviour
{
    private void Start()
    {
        // Lấy giá trị cấu hình an toàn (Tự động trả về giá trị mặc định nếu offline)
        int reviveCost = RemoteConfigService.GetValue<int>("revive_cost_gem", defaultValue: 50);
        float moveSpeed = RemoteConfigService.GetValue<float>("player_speed", defaultValue: 5.5f);
        string eventTheme = RemoteConfigService.GetValue<string>("current_event_theme", defaultValue: "Halloween");
        bool isEventActive = RemoteConfigService.GetValue<bool>("enable_pvp_event", defaultValue: false);

        Debug.Log($"Config nạp thành công: Revive={reviveCost}, Theme={eventTheme}");
    }

    // Tải cấu hình mới nhất từ Firebase Server
    public void RefreshConfigFromServer()
    {
        RemoteConfigService.Fetch(isSuccess =>
        {
            if (isSuccess)
            {
                Debug.Log("Đã nạp xong cấu hình mới từ máy chủ!");
                int newCost = RemoteConfigService.GetValue<int>("revive_cost_gem", 50);
            }
            else
            {
                Debug.LogWarning("Không thể tải cấu hình mới, giữ giá trị cache/mặc định.");
            }
        });
    }
}
```

> **Cách gọi qua Adapter dùng chung:**
> ```csharp
> int gem = API.Get<GameRemoteConfig>().GetValue<int>("revive_cost_gem", 50);
> ```

#### Biết fetch thành công hay không (từ 1.1.0)

`RemoteConfigService.IsFetched` chỉ cho biết lần tải đã **kết thúc** và `GetValue` dùng được, kể cả khi tải lỗi. Để chạy nhánh dự phòng:

```csharp
if (!RemoteConfigService.LastFetchSucceeded) { /* đang dùng cache hoặc giá trị mặc định */ }
RemoteConfigService.OnFetchCompleted += success => { };

// true chỉ khi giá trị đến từ máy chủ; key thiếu trên console thì game tự quyết giá trị mặc định.
if (!RemoteConfigService.TryGetRemoteValue("inter_interval", out int interval)) interval = 45;
```

---

### 4. Phân Tích Dữ Liệu Game (Analytics Service)
Cung cấp cổng phân tích độc lập. Khi cài `com.se7en.firebase`, toàn bộ sự kiện sẽ được đồng bộ trực tiếp lên Google Firebase Analytics Dashboard.

```csharp
using System.Collections.Generic;
using UnityEngine;
using Unity.Core.Services;
using Unity.Core.Services.Analytics;

public class AnalyticsExample : MonoBehaviour
{
    // Bắn sự kiện đơn giản
    public void LogGameStart()
    {
        AnalyticsService.LogEvent("game_started");
    }

    // Bắn sự kiện kèm tham số chi tiết
    public void LogLevelCompleted(int levelIndex, int stars, float playDurationSeconds)
    {
        var parameters = new Dictionary<string, object>
        {
            { "level", levelIndex },
            { "stars_earned", stars },
            { "time_spent", playDurationSeconds },
            { "platform", Application.platform.ToString() }
        };

        AnalyticsService.LogEvent("level_completed", parameters);
    }

    // Gán thông tin người chơi (User Property & ID)
    public void SetupUserProfile(string userId, string vipStatus)
    {
        AnalyticsService.SetUserId(userId);
        AnalyticsService.SetUserProperty("vip_rank", vipStatus);
    }
}
```

> **Cách gọi qua Adapter dùng chung:**
> ```csharp
> API.Get<GameAnalytics>().Log("event_name", parameters);
> ```

#### Tên event, consent và hàng chờ (từ 1.1.0)

- Tên event, tên tham số và tên user property được tự sửa cho hợp lệ với Firebase (chỉ chữ, số, `_`; bắt đầu bằng chữ; tối đa 40 ký tự), kèm một cảnh báo cho mỗi tên bị sửa. Tắt bằng `AnalyticsService.SanitizeNames = false`.
- `AnalyticsService.Enabled = false` (người chơi từ chối consent) bỏ mọi lệnh gửi và báo cho provider tắt thu thập ở SDK.
- Provider chưa sẵn sàng (`IAnalyticsProviderReadiness`) thì event được giữ trong hàng chờ (tối đa `MaxPendingCalls`) và gửi lại đúng thứ tự.
- `AnalyticsService.RemoveProvider("Adjust")` gỡ một provider.

---

### 5. Lưu Trữ Dữ Liệu An Toàn Chống Hack (`SecurePlayerPrefs`)
Thay thế cho `PlayerPrefs` thông thường để bảo vệ các chỉ số nhạy cảm (Tiền, Vàng, Level, Thời gian) khỏi các ứng dụng can thiệp bộ nhớ hoặc chỉnh sửa file Save trên Android/iOS:
- Mã hóa dữ liệu bằng thuật toán mã hóa khóa động.
- Kiểm tra tính toàn vẹn (Integrity Check MD5 Tamper-Proof). Nếu dữ liệu bị chỉnh sửa từ bên ngoài, hệ thống sẽ phát hiện và tự động trả về giá trị mặc định.

```csharp
using UnityEngine;
using Unity.Core.Protected;

public class StorageExample : MonoBehaviour
{
    public void SaveGameData()
    {
        SecurePlayerPrefs.SetInt("PlayerCoins", 9999);
        SecurePlayerPrefs.SetFloat("HighScore", 1250.5f);
        SecurePlayerPrefs.SetString("AuthToken", "secure_secret_token_123");
        SecurePlayerPrefs.SetBool("SoundEnabled", true);

        // Lưu xuống đĩa (nếu SecurePlayerPrefs.AutoSave = true thì không cần gọi Save thủ công)
        SecurePlayerPrefs.Save();
    }

    public void LoadGameData()
    {
        int coins = SecurePlayerPrefs.GetInt("PlayerCoins", defaultValue: 0);
        float score = SecurePlayerPrefs.GetFloat("HighScore", defaultValue: 0f);
        string token = SecurePlayerPrefs.GetString("AuthToken", defaultValue: "");
        bool sound = SecurePlayerPrefs.GetBool("SoundEnabled", defaultValue: true);

        Debug.Log($"Data đã nạp: Coins = {coins}, Score = {score}");
    }
}
```

---

### 6. Khởi Động Game & Splash Flow (`Splash.cs`)

Script `Unity.Core.Boot.Splash` (hoặc `GameFramework.Splash`) điều phối toàn bộ quy trình khởi chạy game chuẩn hóa:
1. Kiểm tra kết nối Internet.
2. Tải Firebase Remote Config.
3. Kích hoạt App Open Ad đầu tiên (First-Open Ad) nếu được bật.
4. Tự động hiển thị Banner quảng cáo sau khi nạp xong.
5. Chuyển scene sang màn hình chính (`MainMenu`).

Gắn component `Splash` vào GameObject trong scene khởi đầu và lắng nghe sự kiện từ UI Slider / Text:

```csharp
using UnityEngine;
using UnityEngine.UI;
using Unity.Core.Boot;

public class GameSplashUI : MonoBehaviour
{
    [SerializeField] private Slider progressBar;
    [SerializeField] private Text statusText;

    private void OnEnable()
    {
        // Lắng nghe sự kiện nạp tĩnh từ Splash (không phụ thuộc Singleton)
        Splash.OnProgress += UpdateProgressBar;
        Splash.OnCompleted += OnLoadFinished;
    }

    private void OnDisable()
    {
        Splash.OnProgress -= UpdateProgressBar;
        Splash.OnCompleted -= OnLoadFinished;
    }

    private void UpdateProgressBar(float percent)
    {
        if (progressBar != null) progressBar.value = percent;
        if (statusText != null) statusText.text = $"Đang tải... {(int)(percent * 100)}%";
    }

    private void OnLoadFinished()
    {
        Debug.Log("Splash hoàn tất! Chuẩn bị vào game.");
    }
}
```

---

## 🔎 Chế Độ Chẩn Đoán Cho Người Test (`se7en_debug`)

Bật bằng tham số lúc mở app, **không cần build lại và chạy được trên bản release** (log thường của package bị loại khỏi bản release; log chẩn đoán thì không). Có từ bản 1.1.0.

```powershell
# Cách 1: truyền tham số khi mở app (phải tắt app trước để nó nhận tham số mới)
adb shell am force-stop com.company.game
adb shell am start -n com.company.game/com.unity3d.player.UnityPlayerGameActivity -e se7en_debug 1

# Cách 2: đặt system property, rồi mở app bằng tay như bình thường (giữ tới khi khởi động lại máy)
adb shell setprop debug.se7en_debug 1

# Đọc log (macOS / Linux: thay findstr bằng grep)
adb logcat -s Unity | findstr SE7EN-DIAG
```

Activity của game Unity 6 là `com.unity3d.player.UnityPlayerGameActivity`; game dùng Activity kiểu cũ thì là `com.unity3d.player.UnityPlayerActivity`. Tắt cách 2 bằng `adb shell setprop debug.se7en_debug 0`.

Khi bật, mỗi dòng log bắt đầu bằng `[SE7EN-DIAG]`:

| Mục | Nội dung |
|---|---|
| `App` | Package name, version, bản Unity, development hay release, máy, hệ điều hành |
| `Packages` | Phiên bản từng package SE7EN có trong bản build |
| `Ads` | Provider quảng cáo, trạng thái từng loại, số lượt đã hiện, thời gian chờ, giới hạn rewarded trong ngày; mỗi lượt gọi hiển thị kèm kết quả hoặc lý do không hiện |
| `AppLovin MAX` | Package đang điều khiển MAX thật hay giả lập và vì sao, SDK key (che bớt), từng ad unit ID, phiên bản MAX, quốc gia, test mode, từng mạng mediation kèm phiên bản adapter và SDK; mỗi lượt tải xong / tải lỗi |
| `Adjust` | SDK có chạy không, App Token (che bớt), môi trường, bảng event token, phiên bản SDK, adid, Google Advertising ID, attribution; mỗi lượt gửi doanh thu / event |
| `Firebase`, `Firebase RemoteConfig` | Module Firebase nào có trong bản build, phiên bản SDK, project ID, app ID, analytics instance ID; kết quả fetch và từng key kèm nguồn giá trị (máy chủ hay mặc định) |
| `Event` | Từng event analytics kèm tham số và các provider nhận nó; tên bị sửa cho hợp lệ; event bị bỏ vì consent |
| `Revenue`, `TrackEvent` | Từng lượt báo doanh thu quảng cáo với đủ các trường, và các provider nhận nó |

Tham số khác: `-e se7en_max_debugger 1` tự mở Mediation Debugger của MAX sau khi khởi tạo xong.

#### Gửi lệnh cho game bằng adb (từ 1.2.0)

Khi chế độ chẩn đoán bật, game đọc system property `debug.se7en_cmd` mỗi nửa giây và chạy lệnh mỗi khi giá trị đổi. Số đầu là mã lệnh, mỗi lần gửi dùng một mã mới (gửi lại đúng giá trị cũ thì game bỏ qua). Lệnh còn lại trong property từ lần mở app trước không được chạy lại.

```powershell
adb shell setprop debug.se7en_cmd "'1 ads'"             # trạng thái từng loại quảng cáo
adb shell setprop debug.se7en_cmd "'2 show inter'"      # hiện interstitial (bỏ qua thời gian chờ)
adb shell setprop debug.se7en_cmd "'3 show rewarded'"
adb shell setprop debug.se7en_cmd "'4 help'"            # danh sách lệnh
adb logcat -s Unity | findstr "Cmd"
```

Dấu nháy đơn bên trong để `adb shell` giữ nguyên dấu cách. Mỗi lệnh in `Cmd | #<mã> received = ...`, các dòng kết quả `Cmd | #<mã> <khoá> = <giá trị>`, rồi `Cmd | #<mã> done`. Lúc bắt đầu nhận lệnh, game in `Cmd | #0 ready = ...`.

| Lệnh | Kết quả |
|---|---|
| `ads` | `provider`, `initialized`, rồi mỗi loại `banner`, `interstitial`, `rewarded`, `app_open`, `mrec` = `<Disabled\|Loading\|Ready\|Showing> \| <ok hoặc lý do chưa hiện được>` |
| `show <inter\|rewarded\|aoa\|banner\|mrec> [placement]` | `result = displayed`, `failed: <lý do>`, rồi `closed` (rewarded: `closed \| reward = True`). Kết quả của quảng cáo toàn màn hình tới sau `done`. Bỏ qua thời gian chờ nhưng vẫn theo cài đặt (tắt, bỏ quảng cáo, giới hạn trong ngày). Placement mặc định `se7en_test` |
| `hide <banner\|mrec>` | `result = hidden` |
| `report` | In lại toàn bộ báo cáo |
| `help` | Mỗi lệnh một dòng kèm mô tả |

Quảng cáo hiện bằng lệnh vẫn đi qua `AdsService` như trong game: gửi event `show_*_ads` với placement `se7en_test` và báo doanh thu thật nếu máy không ở test mode.

Package khác hoặc game thêm lệnh riêng bằng `DiagnosticsMode.RegisterCommand(tên, mô tả, c => c.Reply("khoá", giá_trị))`; chạy lệnh từ code (vd. Editor) bằng `DiagnosticsMode.RunCommand("show inter")`.

Có sẵn script làm cả ba bước (tắt app, mở lại với tham số, lọc log) trong package: `Tools~/se7en-diag.ps1`.

```powershell
.\se7en-diag.ps1 com.company.game                      # bật chẩn đoán và theo dõi log
.\se7en-diag.ps1 com.company.game -MaxDebugger         # kèm mở Mediation Debugger
.\se7en-diag.ps1 com.company.game -OutFile diag.txt    # ghi thêm ra file
```

Bằng code: `DiagnosticsMode.SetEnabled(true)` (vd. từ menu debug của game) và `DiagnosticsMode.PrintReport()` để in lại toàn bộ báo cáo. Game đọc tham số riêng của mình bằng `DiagnosticsMode.GetLaunchArg("ten_tham_so")`. Trong Editor và bản desktop: thêm tham số dòng lệnh `-se7en_debug`.

Xem event trên Firebase DebugView thì bật thêm chế độ debug của Firebase (không liên quan tới package): `adb shell setprop debug.firebase.analytics.app com.company.game`.

SDK key và App Token chỉ được in dạng che bớt (vài ký tự đầu, cuối và độ dài). Lưu ý ai có adb trên máy cũng bật được chế độ này, nên đừng đưa thông tin bí mật vào các mục tự đăng ký bằng `RegisterSection`.

---

## 🛠 Hỗ Trợ Công Cụ Editor
- **Package Manager Hub**: Truy cập tại menu `Unity Core > Package Manager Hub` để quản lý các package dịch vụ.
  - **Remove** một package chỉ gỡ đúng package đó. Nếu có SDK cài riêng mà không package `com.se7en.*` nào khác còn dùng (ví dụ gỡ `com.se7en.firebase` thì Firebase App / Analytics / Remote Config, và Crashlytics nếu đã cài, ghi "tuỳ chọn"), Hub hỏi: **Gỡ cả SDK**, **Chỉ gỡ package** hoặc **Huỷ**. SDK package khác còn dùng (EDM4U) và SDK đóng gói sẵn (Adjust, AppsFlyer) không nằm trong danh sách hỏi.
  - SDK không có dòng riêng trong `manifest.json` mà do SDK khác kéo vào (ví dụ Firebase App khi chỉ còn Crashlytics) hiện "do Firebase Crashlytics cần" thay cho nút Remove / Update: Unity không cho gỡ hay cập nhật riêng nó; gỡ SDK kéo nó vào thì nó tự được gỡ.
  - Tab **Plugins** liệt kê SDK gốc mà các package cần, kèm version đang dùng và version mới nhất: External Dependency Manager (EDM4U, OpenUPM), AppLovin MAX (registry của AppLovin), Firebase App / Analytics / Remote Config và Firebase Crashlytics tuỳ chọn (registry SE7EN), và Adjust / AppsFlyer (đóng gói sẵn trong package). Mỗi SDK chiếm một dòng (trạng thái ✓ / ⚠ / –, version, nút); rê chuột lên tên SDK để xem id, nguồn, package cần nó và ghi chú. Hub cảnh báo khi một package đã cài đang thiếu SDK; **Install / Update** cài từ đúng registry và tự thêm scope vào `manifest.json`.
  - Version mới nhất lấy từ workflow n8n **SE7EN Packages · Kiểm tra version SDK** (`https://n8n.se7engames.com/webhook/se7en-plugin-versions`). Workflow chạy mỗi sáng 8:00 và mỗi lần có người gọi webhook (nút **Kiểm tra lại** trong Hub, hoặc lệnh `/sdk-versions` của bot Discord Se7ens). Khi một SDK có bản mới, bot Se7ens báo vào kênh #thông-báo của server AI BOT. Không gọi được n8n thì Hub dùng danh sách mặc định, chỉ thiếu cột "mới nhất".
  - Firebase không có registry công khai: bản mới phải tải `.tgz` từ `dl.google.com/games/registry/unity/...` rồi `npm publish` lên registry SE7EN trước khi Hub cài được. Firebase 14.x cần Unity 2022.1 trở lên.
- **Firebase OAuth2 Remote Config Sync**: Truy cập tại menu `Unity Firebase > Remote Config Tool` để chỉnh sửa và đồng bộ cấu hình từ xa trực tiếp từ Unity Editor.
- **AppLovin Settings Window**: Truy cập tại menu `Unity AppLovin > Settings` để cấu hình Ad Unit ID và mạng quảng cáo trung gian.
- **Adjust Window**: Truy cập tại menu `Unity Adjust > Settings` để cấu hình App Token và môi trường (Sandbox / Production).
- **AppsFlyer Window**: Truy cập tại menu `Unity AppsFlyer > Settings` để nhập Dev Key và App ID.

---

## 🚢 Phát Hành Phiên Bản Mới

Áp dụng cho cả 5 repo `com.se7en.*`. Mỗi repo có workflow `.github/workflows/publish-upm.yml`.

1. Sửa mã, rồi **tăng `version`** trong `package.json` (registry không cho ghi đè một version đã có).
2. Ghi thay đổi vào `CHANGELOG.md`.
3. Commit và push lên nhánh `main`.
4. Workflow chạy khi `package.json` đổi trên `main`: nếu version chưa có trên registry thì `npm publish`, có rồi thì bỏ qua. Có thể chạy tay ở tab **Actions → Publish UPM → Run workflow**.
5. Trong Unity: **Reload** / **Update All** ở Package Manager Hub, hoặc sửa version trong `manifest.json`.

Commit nào không muốn kích hoạt workflow thì thêm `[skip ci]` vào message.

**Secret `UPM_TOKEN`**: mỗi repo cần secret này (Settings → Secrets and variables → Actions), giá trị là token npm của registry trong `.npmrc`. Token hiện tại hết hạn khoảng **30/11/2027**: khi đó đăng nhập lại registry và cập nhật secret ở cả 5 repo.

**Publish bằng tay** (khi cần):
```powershell
npm publish --registry https://upm.se7engames.com
```
Qua tên miền, Cloudflare chỉ nhận mỗi lần tải lên tối đa 100 MB. Package lớn hơn thì publish từ mạng LAN tới `http://192.168.0.211:4873`.

### Quy tắc nội dung package
- **Mọi file và thư mục phải có `.meta` được commit.** Package cài từ registry hay Git nằm trong thư mục chỉ-đọc, nên Unity bỏ qua file thiếu `.meta` ("has no meta file, but it's in an immutable folder").
- **Thư mục kết thúc bằng `~`** (`Samples~`, `Lib~`, `LibAar~`) bị Unity bỏ qua, nên **không** được có `.meta`. Nếu có, Unity cảnh báo "A meta data file (.meta) exists but its folder ... can't be found".
- **Không commit `.meta` của file bị `.gitignore` chặn** (ví dụ `*.pdb`), vì đó là `.meta` mồ côi.
- `.npmignore` quyết định những gì vào gói npm. Khi có file này, npm **không** đọc `.gitignore` nữa, nên các mục build (`bin/`, `obj/`, `*.pdb`…) được ghi lại trong `.npmignore`.
- Mã Editor trỏ tới file trong package phải dùng đúng tên package: `Packages/com.se7en.<tên>/...`.

---

## 🩺 Xử Lý Sự Cố

| Hiện tượng | Nguyên nhân và cách xử lý |
| :--- | :--- |
| Unity báo `401` / không tải được package | Thiếu hoặc sai token trong `.upmconfig.toml`, hoặc token đã hết hạn. Làm lại Bước 0 rồi khởi động lại Unity. |
| Sửa `manifest.json` mà Unity không đổi | Unity chỉ đọc lại manifest khi cửa sổ Editor được focus. |
| `has no meta file, but it's in an immutable folder` | File thiếu `.meta` trong repo: thêm `.meta`, tăng version, push. |
| `A meta data file (.meta) exists but its folder/asset ... can't be found` | `.meta` của thư mục `~` hoặc của file không có trong repo: xoá `.meta` đó, tăng version, push. |
| Workflow Publish UPM lỗi | Kiểm tra secret `UPM_TOKEN` còn hạn; xem log ở tab Actions. |
| Package Manager báo package `com.unity.*` không tìm thấy | Scope trong `scopedRegistries` khai rộng quá (`com.unity`): chỉ để `com.se7en`. |

Tài liệu về server registry (VPS, Verdaccio, thêm tài khoản) nằm ở repo [thoxuong92/se7en-packages](https://github.com/thoxuong92/se7en-packages).

---

## 📄 Bản Quyền
Phát triển và bảo trì bởi **joukyuu**. Phát hành dưới giấy phép MIT.
