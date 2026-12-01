using System;
using UnityEngine;

namespace Unity.Core.Services.Ads
{
    /// <summary>
    /// Bộ callback <see cref="AdsService"/> đưa cho provider khi gọi hiển thị một quảng cáo toàn màn hình.
    /// Provider phải gọi đúng một trong hai nhánh, mỗi nhánh đúng một lần:
    /// <list type="bullet">
    /// <item><see cref="Failed"/>: quảng cáo không hiện được.</item>
    /// <item><see cref="Displayed"/> khi quảng cáo lên màn hình, rồi <see cref="Closed"/> khi nó đóng.</item>
    /// </list>
    /// </summary>
    public sealed class AdShowListener
    {
        /// <summary>Quảng cáo đã lên màn hình.</summary>
        public Action Displayed;

        /// <summary>Người chơi bấm vào quảng cáo (có thể nhiều lần).</summary>
        public Action Clicked;

        /// <summary>Quảng cáo không hiện được: lý do và thông báo lỗi của SDK (có thể rỗng).</summary>
        public Action<AdShowFailReason, string> Failed;

        /// <summary>Quảng cáo đã đóng. Tham số chỉ có nghĩa với rewarded: true khi người chơi được nhận thưởng.</summary>
        public Action<bool> Closed;
    }

    /// <summary>Tuỳ chọn khi hiện banner. Trường nào để null thì provider dùng cấu hình mặc định của nó.</summary>
    public sealed class BannerOptions
    {
        /// <summary>
        /// Banner thu gọn được (collapsible): lúc đầu hiện khung lớn, người chơi bấm thu lại thành banner thường.
        /// Chỉ có tác dụng với mạng quảng cáo hỗ trợ.
        /// </summary>
        public bool? Collapsible;

        /// <summary>Banner tự co theo chiều rộng màn hình (adaptive).</summary>
        public bool? Adaptive;

        /// <summary>Màu nền phía sau banner.</summary>
        public Color? BackgroundColor;
    }
}
