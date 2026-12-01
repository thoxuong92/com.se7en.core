using System;

namespace Unity.Core.Services.RemoteConfig
{
    /// <summary>
    /// Giao diện cho các nhà cung cấp cấu hình từ xa (Firebase Remote Config, Unity Remote Config, Mock).
    /// </summary>
    public interface IRemoteConfigProvider : IService
    {
        /// <summary>
        /// true khi lần tải cấu hình đã kết thúc và GetValue dùng được, DÙ THÀNH CÔNG HAY THẤT BẠI. Muốn biết có lấy
        /// được cấu hình từ máy chủ hay không thì xem <see cref="IRemoteConfigFetchStatus.LastFetchSucceeded"/>.
        /// </summary>
        bool IsFetched { get; }

        T GetValue<T>(string key, T defaultValue = default);
        void FetchAsync(Action<bool> onComplete = null);
    }

    /// <summary>
    /// Provider cài thêm interface này để game phân biệt được "đã tải cấu hình từ máy chủ" với "đang chạy bằng giá
    /// trị mặc định / cache". Tách riêng để các provider viết cho <see cref="IRemoteConfigProvider"/> cũ vẫn chạy được.
    /// </summary>
    public interface IRemoteConfigFetchStatus
    {
        /// <summary>Lần tải gần nhất đã lấy được cấu hình từ máy chủ.</summary>
        bool LastFetchSucceeded { get; }

        /// <summary>Một lần tải vừa kết thúc; tham số là thành công hay thất bại.</summary>
        event Action<bool> FetchCompleted;

        /// <summary>
        /// Lấy giá trị của key CHỈ KHI nó đến từ máy chủ (kể cả bản đã lưu từ lần tải trước). Trả về false khi key
        /// không có trên máy chủ hoặc chưa tải được lần nào, để game tự dùng giá trị mặc định của mình.
        /// </summary>
        bool TryGetRemoteValue<T>(string key, out T value);
    }
}
