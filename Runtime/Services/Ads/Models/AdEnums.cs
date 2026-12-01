namespace Unity.Core.Services.Ads
{
    /// <summary>Loại quảng cáo.</summary>
    public enum AdType
    {
        Banner = 0,
        Interstitial = 1,
        Rewarded = 2,
        AppOpen = 3,
        Mrec = 4
    }

    /// <summary>
    /// Lý do một lệnh hiển thị quảng cáo không hiện được quảng cáo. Game dùng để báo đúng cho người chơi
    /// (vd. "chưa có quảng cáo, thử lại sau" khác với "mất mạng").
    /// </summary>
    public enum AdShowFailReason
    {
        None = 0,

        /// <summary>Quảng cáo (hoặc loại quảng cáo này) đang tắt trong <see cref="AdsSettings"/>, thường do remote config.</summary>
        AdsDisabled = 1,

        /// <summary>Người chơi đã mua gói bỏ quảng cáo.</summary>
        RemoveAds = 2,

        /// <summary>SDK quảng cáo chưa khởi tạo xong.</summary>
        NotInitialized = 3,

        /// <summary>Chưa có quảng cáo nào tải xong.</summary>
        NotReady = 4,

        /// <summary>Chưa có quảng cáo và thiết bị đang mất mạng.</summary>
        NoInternet = 5,

        /// <summary>Một quảng cáo toàn màn hình khác đang hiện.</summary>
        AlreadyShowing = 6,

        /// <summary>Chưa hết thời gian chờ giữa hai lượt (interstitial, app open).</summary>
        Cooldown = 7,

        /// <summary>Đã hết số lượt rewarded trong ngày (<see cref="AdsSettings.MaxRewardedPerDay"/>).</summary>
        DailyCapReached = 8,

        /// <summary>SDK đã nhận lệnh nhưng báo lỗi khi hiển thị.</summary>
        DisplayFailed = 9,

        /// <summary>Provider hiện tại không hỗ trợ loại quảng cáo này.</summary>
        NotSupported = 10
    }

    /// <summary>Trạng thái của một loại quảng cáo, để UI hiện đúng (vd. nút rewarded ghi "đang tải").</summary>
    public enum AdState
    {
        /// <summary>Không dùng được: đang tắt trong cài đặt, đã mua bỏ quảng cáo, chưa cấu hình ad unit hoặc provider không hỗ trợ.</summary>
        Disabled = 0,

        /// <summary>Đang tải, chưa hiển thị được.</summary>
        Loading = 1,

        /// <summary>Đã tải xong, gọi hiển thị được.</summary>
        Ready = 2,

        /// <summary>Đang hiện trên màn hình.</summary>
        Showing = 3
    }

    /// <summary>Vị trí đặt quảng cáo dạng khung (MREC).</summary>
    public enum AdPosition
    {
        TopLeft = 0,
        TopCenter = 1,
        TopRight = 2,
        CenterLeft = 3,
        Centered = 4,
        CenterRight = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8
    }
}
