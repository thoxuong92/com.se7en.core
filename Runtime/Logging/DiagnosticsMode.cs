using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Unity.Core.Logging
{
    /// <summary>
    /// Khai báo một assembly là một package SE7EN và phiên bản của nó, để chế độ chẩn đoán in ra được lúc chạy
    /// (Unity không cho đọc package.json trên thiết bị). Đặt trong AssemblyInfo.cs của package:
    /// <c>[assembly: Unity.Core.Logging.Se7enPackage("com.se7en.applovin", "1.1.0")]</c>.
    /// Editor của core cảnh báo khi số này lệch với package.json.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class Se7enPackageAttribute : Attribute
    {
        public string Name { get; }
        public string Version { get; }

        public Se7enPackageAttribute(string name, string version)
        {
            Name = name;
            Version = version;
        }
    }

    /// <summary>Một mục của báo cáo chẩn đoán: danh sách cặp tên → giá trị.</summary>
    public sealed class DiagnosticsSection
    {
        internal readonly List<KeyValuePair<string, string>> Items = new List<KeyValuePair<string, string>>();

        public DiagnosticsSection Add(string key, object value)
        {
            Items.Add(new KeyValuePair<string, string>(key, value == null ? "(null)" : value.ToString()));
            return this;
        }
    }

    /// <summary>
    /// Chế độ chẩn đoán cho người test: bật bằng tham số lúc mở app (không cần build lại, chạy được cả trên bản
    /// release), khi bật thì các package SE7EN in ra log mọi thông tin cần đối chiếu: phiên bản package và SDK, các
    /// ID đang dùng, từng event analytics kèm tham số, từng lượt báo doanh thu, từng lượt hiển thị quảng cáo.
    ///
    /// Bật trên Android bằng một trong hai cách:
    /// <code>
    /// adb shell am start -n &lt;package&gt;/com.unity3d.player.UnityPlayerGameActivity -e se7en_debug 1
    /// adb shell setprop debug.se7en_debug 1     (giữ tới khi khởi động lại máy; mở app như bình thường)
    /// </code>
    /// Đọc log: <c>adb logcat -s Unity | findstr SE7EN-DIAG</c> (macOS / Linux: <c>grep SE7EN-DIAG</c>).
    /// Editor / desktop: thêm tham số dòng lệnh <c>-se7en_debug</c>. Bằng code: <see cref="SetEnabled"/>.
    ///
    /// Log thường của package (AppLogger) bị loại khỏi bản release; log chẩn đoán thì không, nên đây là cách duy
    /// nhất để xem package làm gì trên một bản release.
    /// </summary>
    public static partial class DiagnosticsMode
    {
        /// <summary>Tiền tố của mọi dòng log chẩn đoán.</summary>
        public const string Tag = "[SE7EN-DIAG]";

        /// <summary>Tên tham số bật chế độ chẩn đoán.</summary>
        public const string EnableKey = "se7en_debug";

        private const string PrefRemember = "se7en.diag.enabled";

        private static readonly Dictionary<string, string> ArgCache = new Dictionary<string, string>();
        private static readonly List<string> SectionOrder = new List<string>();
        private static readonly Dictionary<string, Action<DiagnosticsSection>> Sections = new Dictionary<string, Action<DiagnosticsSection>>();
        private static bool _resolved;
        private static bool _enabled;

        /// <summary>Chế độ chẩn đoán đang bật.</summary>
        public static bool Enabled
        {
            get
            {
                if (!_resolved) Resolve();
                return _enabled;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            _resolved = false;
            _enabled = false;
            ArgCache.Clear();
            SectionOrder.Clear();
            Sections.Clear();
            ResetCommands();
        }

        // Sau khi scene đầu tiên nạp xong, mọi package đã đăng ký: in mục Ads (provider nào đang chạy, cài đặt nào).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterBoot()
        {
            PrintSection("Ads");
            if (Enabled) StartCommandPoller();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            RegisterSection("App", FillAppSection);
            RegisterSection("Packages", FillPackagesSection);
            RegisterBuiltInCommands();
            if (!Enabled) return;

            Write(Tag + " ===== Chế độ chẩn đoán SE7EN đang bật (tham số " + EnableKey + "). Lọc log theo \"SE7EN-DIAG\". =====");
            PrintSection("App");
            PrintSection("Packages");
        }

        private static void Resolve()
        {
            _resolved = true;
            _enabled = GetLaunchFlag(EnableKey) || PlayerPrefs.GetInt(PrefRemember, 0) == 1;
        }

        /// <summary>
        /// Bật / tắt bằng code (vd. từ menu debug của game). <paramref name="remember"/> = true thì lưu lại cho các
        /// lần mở app sau.
        /// </summary>
        public static void SetEnabled(bool enabled, bool remember = false)
        {
            _resolved = true;
            bool wasEnabled = _enabled;
            _enabled = enabled;

            if (remember || !enabled)
            {
                if (enabled) PlayerPrefs.SetInt(PrefRemember, 1);
                else PlayerPrefs.DeleteKey(PrefRemember);
                PlayerPrefs.Save();
            }

            if (enabled && !wasEnabled)
            {
                PrintReport();
                StartCommandPoller();
            }
        }

        /// <summary>
        /// Giá trị của một tham số truyền vào lúc mở app; null nếu không có. Thứ tự tìm:
        /// Android: extra của Intent (<c>am start ... -e key value</c>), rồi system property <c>debug.&lt;key&gt;</c>
        /// (<c>setprop debug.key value</c>); mọi nền tảng: tham số dòng lệnh <c>-key value</c>, <c>-key=value</c> hoặc
        /// <c>-key</c> (trả về chuỗi rỗng).
        /// </summary>
        public static string GetLaunchArg(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (ArgCache.TryGetValue(key, out string cached)) return cached;

            string value = ReadAndroidIntentExtra(key) ?? ReadAndroidSystemProperty(key) ?? ReadCommandLine(key);
            ArgCache[key] = value;
            return value;
        }

        /// <summary>
        /// true khi tham số có mặt với giá trị bật: "1", "true", "yes", "on", hoặc có mặt mà không kèm giá trị.
        /// </summary>
        public static bool GetLaunchFlag(string key)
        {
            string value = GetLaunchArg(key);
            if (value == null) return false;

            value = value.Trim();
            return value.Length == 0 || value == "1"
                || value.Equals("true", StringComparison.OrdinalIgnoreCase)
                || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
                || value.Equals("on", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// In một dòng chẩn đoán "[SE7EN-DIAG] mục | nội dung". Không làm gì khi chế độ chẩn đoán tắt, nên gọi được ở
        /// mọi chỗ; chuỗi tốn công tạo thì kiểm tra <see cref="Enabled"/> trước.
        /// </summary>
        public static void Log(string section, string message)
        {
            if (!Enabled) return;
            Write(Tag + " " + section + " | " + message);
        }

        /// <summary>
        /// Đăng ký một mục của báo cáo. <paramref name="fill"/> được gọi mỗi lần mục được in, để lấy giá trị hiện tại.
        /// </summary>
        public static void RegisterSection(string name, Action<DiagnosticsSection> fill)
        {
            if (string.IsNullOrEmpty(name) || fill == null) return;
            if (!Sections.ContainsKey(name)) SectionOrder.Add(name);
            Sections[name] = fill;
        }

        /// <summary>In một mục đã đăng ký (khi chế độ chẩn đoán đang bật). Package gọi lúc dữ liệu của nó đã sẵn sàng.</summary>
        public static void PrintSection(string name)
        {
            if (!Enabled || !Sections.TryGetValue(name, out var fill)) return;

            var section = new DiagnosticsSection();
            try
            {
                fill(section);
            }
            catch (Exception ex)
            {
                section.Add("error", ex.Message);
            }

            // Mỗi giá trị một lệnh log riêng: Unity trên Android cắt một lệnh log ở khoảng 1000 byte, gộp cả mục vào
            // một lệnh thì phần cuối (vd. danh sách mạng mediation) bị mất.
            Write(Tag + " ----- " + name + " -----");
            foreach (var item in section.Items)
            {
                Write(Tag + " " + name + " | " + item.Key + " = " + item.Value);
            }
        }

        /// <summary>In lại toàn bộ báo cáo (mọi mục đã đăng ký) với giá trị hiện tại.</summary>
        public static void PrintReport()
        {
            if (!Enabled) return;
            foreach (string name in SectionOrder.ToArray()) PrintSection(name);
        }

        /// <summary>
        /// Che một giá trị nhạy cảm (SDK key, app token) khi in ra log: giữ vài ký tự đầu và cuối để người test đối
        /// chiếu được, kèm độ dài. Chuỗi quá ngắn thì che hết.
        /// </summary>
        public static string Mask(string secret, int head = 4, int tail = 2)
        {
            if (string.IsNullOrEmpty(secret)) return "(trống)";
            if (secret.Length <= head + tail + 2) return "*** (" + secret.Length + " ký tự)";
            return secret.Substring(0, head) + "***" + secret.Substring(secret.Length - tail) + " (" + secret.Length + " ký tự)";
        }

        /// <summary>Phiên bản khai báo của các package SE7EN có trong bản build (đọc từ <see cref="Se7enPackageAttribute"/>).</summary>
        public static List<KeyValuePair<string, string>> GetPackageVersions()
        {
            var result = new List<KeyValuePair<string, string>>();
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var info = assembly.GetCustomAttribute<Se7enPackageAttribute>();
                    if (info != null) result.Add(new KeyValuePair<string, string>(info.Name, info.Version));
                }
                catch (Exception)
                {
                    // Assembly không đọc được attribute: bỏ qua.
                }
            }
            result.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            return result;
        }

        private static void FillAppSection(DiagnosticsSection s)
        {
            s.Add("identifier", Application.identifier)
                .Add("version", Application.version)
                .Add("unity", Application.unityVersion)
                .Add("platform", Application.platform)
                .Add("build", Debug.isDebugBuild ? "development" : "release")
                .Add("installer", string.IsNullOrEmpty(Application.installerName) ? "(không rõ)" : Application.installerName)
                .Add("device", SystemInfo.deviceModel)
                .Add("os", SystemInfo.operatingSystem)
                .Add("language", Application.systemLanguage)
                .Add("internet", Application.internetReachability);
        }

        private static void FillPackagesSection(DiagnosticsSection s)
        {
            var packages = GetPackageVersions();
            if (packages.Count == 0) s.Add("packages", "(không package nào khai báo phiên bản)");
            foreach (var package in packages) s.Add(package.Key, package.Value);
        }

        // Không kèm stack trace: mỗi dòng chẩn đoán là một dòng logcat, lọc bằng grep là đủ.
        private static void Write(string message)
        {
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", message);
        }

        private static string ReadCommandLine(string key)
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string flag = "-" + key;
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i];
                    if (arg.Equals(flag, StringComparison.OrdinalIgnoreCase))
                    {
                        bool hasValue = i + 1 < args.Length && !args[i + 1].StartsWith("-");
                        return hasValue ? args[i + 1] : "";
                    }
                    if (arg.StartsWith(flag + "=", StringComparison.OrdinalIgnoreCase)) return arg.Substring(flag.Length + 1);
                }
            }
            catch (Exception)
            {
                // Nền tảng không có tham số dòng lệnh.
            }
            return null;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // adb shell am start -n <package>/<activity> -e key value   (cũng nhận --ez / --ei)
        private static string ReadAndroidIntentExtra(string key)
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) return null;
                    using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                    {
                        if (intent == null || !intent.Call<bool>("hasExtra", key)) return null;
                        using (var extras = intent.Call<AndroidJavaObject>("getExtras"))
                        using (var value = extras.Call<AndroidJavaObject>("get", key))
                        {
                            return value == null ? "" : value.Call<string>("toString");
                        }
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        // adb shell setprop debug.<key> <value>
        private static string ReadAndroidSystemProperty(string key)
        {
            try
            {
                using (var properties = new AndroidJavaClass("android.os.SystemProperties"))
                {
                    string value = properties.CallStatic<string>("get", "debug." + key);
                    return string.IsNullOrEmpty(value) ? null : value;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
#else
        private static string ReadAndroidIntentExtra(string key) => null;
        private static string ReadAndroidSystemProperty(string key) => null;
#endif
    }
}
