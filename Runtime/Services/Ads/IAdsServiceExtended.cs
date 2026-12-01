using System;

namespace Unity.Core.Services.Ads
{
    /// <summary>
    /// Phần mở rộng của <see cref="IAdsService"/>: lý do lỗi, thời điểm quảng cáo lên màn hình, lượt bấm, MREC,
    /// trạng thái từng loại quảng cáo và tuỳ chọn banner. Tách thành interface riêng để các provider viết cho
    /// <see cref="IAdsService"/> cũ vẫn biên dịch và chạy được: provider không cài interface này thì
    /// <see cref="AdsService"/> dùng các hàm cũ và coi quảng cáo là đã hiện ngay lúc gọi.
    /// </summary>
    public interface IAdsServiceExtended : IAdsService
    {
        bool CanShowMrec { get; }

        /// <summary>Trạng thái của loại quảng cáo, chưa xét cài đặt của game (<see cref="AdsService"/> tự xét phần đó).</summary>
        AdState GetAdState(AdType type);

        /// <summary>
        /// Hiển thị quảng cáo toàn màn hình (<see cref="AdType.Interstitial"/>, <see cref="AdType.Rewarded"/>,
        /// <see cref="AdType.AppOpen"/>) và báo kết quả qua <paramref name="listener"/>.
        /// </summary>
        void ShowFullscreen(AdType type, string placement, AdShowListener listener);

        void ShowBanner(string placement, BannerOptions options);

        void ShowMrec(string placement, AdPosition position);
        void HideMrec();

        /// <summary>Người chơi bấm vào banner hoặc MREC: loại quảng cáo và placement đang hiện.</summary>
        event Action<AdType, string> AdViewClicked;
    }
}
