using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unity.Core.Logging
{
    /// <summary>
    /// Một lệnh gửi tới game lúc chế độ chẩn đoán đang bật (xem <see cref="DiagnosticsMode.RegisterCommand"/>).
    /// </summary>
    public sealed class DiagnosticsCommand
    {
        /// <summary>Mã lệnh do bên gửi đặt (số), để ghép kết quả với lệnh. Mọi dòng trả lời đều có "#Id".</summary>
        public string Id { get; }

        /// <summary>Tên lệnh, chữ thường.</summary>
        public string Name { get; }

        /// <summary>Các tham số sau tên lệnh.</summary>
        public string[] Args { get; }

        internal DiagnosticsCommand(string id, string name, string[] args)
        {
            Id = id;
            Name = name;
            Args = args;
        }

        /// <summary>Tham số thứ <paramref name="index"/>, hoặc <paramref name="fallback"/> nếu không có.</summary>
        public string Arg(int index, string fallback = null)
        {
            return index < Args.Length ? Args[index] : fallback;
        }

        /// <summary>
        /// In một dòng kết quả "[SE7EN-DIAG] Cmd | #Id key = value". Gọi được cả sau khi lệnh đã chạy xong (kết quả
        /// tới muộn, vd. quảng cáo lên màn hình).
        /// </summary>
        public void Reply(string key, object value)
        {
            DiagnosticsMode.WriteCommandLine(Id, key + " = " + (value == null ? "(null)" : value.ToString()));
        }
    }

    public static partial class DiagnosticsMode
    {
        /// <summary>
        /// Tên system property chứa lệnh: <c>adb shell setprop debug.se7en_cmd "7 show inter"</c>. Game đọc lại mỗi
        /// nửa giây khi chế độ chẩn đoán bật; giá trị đổi thì chạy lệnh. Số đầu là mã lệnh: mỗi lệnh một mã mới.
        /// </summary>
        public const string CommandKey = "se7en_cmd";

        private const float CommandPollSeconds = 0.5f;

        private static readonly Dictionary<string, KeyValuePair<string, Action<DiagnosticsCommand>>> Commands =
            new Dictionary<string, KeyValuePair<string, Action<DiagnosticsCommand>>>();
        private static readonly List<string> CommandOrder = new List<string>();
        private static GameObject _commandPoller;
        private static int _autoCommandId;

        /// <summary>
        /// Đăng ký một lệnh adb (tên không phân biệt hoa thường). <paramref name="help"/> hiện trong lệnh <c>help</c>.
        /// Lệnh chỉ chạy khi chế độ chẩn đoán bật; trả kết quả bằng <see cref="DiagnosticsCommand.Reply"/>.
        /// </summary>
        public static void RegisterCommand(string name, string help, Action<DiagnosticsCommand> run)
        {
            if (string.IsNullOrEmpty(name) || run == null) return;
            name = name.ToLowerInvariant();
            if (!Commands.ContainsKey(name)) CommandOrder.Add(name);
            Commands[name] = new KeyValuePair<string, Action<DiagnosticsCommand>>(help ?? "", run);
        }

        /// <summary>
        /// Chạy một lệnh dạng "[mã] tên tham_số...", vd. "7 show inter" hoặc "ads" (không có mã thì tự đánh số).
        /// Không làm gì khi chế độ chẩn đoán tắt. In "received", các dòng kết quả, rồi "done".
        /// </summary>
        public static void RunCommand(string line)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(line)) return;

            string[] parts = line.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            int start = 0;
            string id;
            if (parts.Length > 1 && IsDigits(parts[0]))
            {
                id = parts[0];
                start = 1;
            }
            else
            {
                id = "a" + (++_autoCommandId);
            }

            string name = parts[start].ToLowerInvariant();
            var args = new string[parts.Length - start - 1];
            Array.Copy(parts, start + 1, args, 0, args.Length);
            var command = new DiagnosticsCommand(id, name, args);

            WriteCommandLine(id, "received = " + string.Join(" ", parts, start, parts.Length - start));
            if (!Commands.TryGetValue(name, out var entry))
            {
                command.Reply("error", "không có lệnh '" + name + "' (gõ help)");
            }
            else
            {
                try
                {
                    entry.Value(command);
                }
                catch (Exception ex)
                {
                    command.Reply("error", ex.Message);
                }
            }
            WriteCommandLine(id, "done");
        }

        internal static void WriteCommandLine(string id, string text)
        {
            if (!Enabled) return;
            Write(Tag + " Cmd | #" + id + " " + text);
        }

        private static bool IsDigits(string text)
        {
            foreach (char c in text)
            {
                if (c < '0' || c > '9') return false;
            }
            return text.Length > 0;
        }

        private static void ResetCommands()
        {
            Commands.Clear();
            CommandOrder.Clear();
            _autoCommandId = 0;
            if (_commandPoller != null) UnityEngine.Object.Destroy(_commandPoller);
            _commandPoller = null;
        }

        private static void RegisterBuiltInCommands()
        {
            RegisterCommand("help", "Danh sách lệnh", c =>
            {
                foreach (string name in CommandOrder) c.Reply(name, Commands[name].Key);
            });
            RegisterCommand("report", "In lại toàn bộ báo cáo chẩn đoán", c => PrintReport());
        }

        // Chỉ Android mới gửi lệnh được (qua setprop); nơi khác gọi RunCommand từ code.
        private static void StartCommandPoller()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_commandPoller != null) return;
            _commandPoller = new GameObject("[SE7EN-DIAG] Commands") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(_commandPoller);
            _commandPoller.AddComponent<CommandPoller>();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private sealed class CommandPoller : MonoBehaviour
        {
            private string _last;
            private float _next;

            // Property giữ nguyên tới khi khởi động lại máy: lệnh còn lại từ lần mở app trước không được chạy lại.
            private void Awake()
            {
                _last = ReadAndroidSystemProperty(CommandKey);
                WriteCommandLine("0", "ready = gửi lệnh bằng: adb shell setprop debug." + CommandKey + " \"<mã> <lệnh>\" (lệnh help để xem danh sách)");
            }

            private void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + CommandPollSeconds;

                string value = ReadAndroidSystemProperty(CommandKey);
                if (value == null || value == _last) return;
                _last = value;
                RunCommand(value);
            }
        }
#endif
    }
}
