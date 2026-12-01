using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Unity.Core.Helpers
{
    /// <summary>
    /// Đọc / ghi các khoá CẤP NGOÀI CÙNG của một object JSON (Info*.json, RemoteConfig*.json, file cache), đúng chữ hoa
    /// thường, không cần thư viện JSON ngoài. Không đụng tới object lồng bên trong: file Info*.json của game thường có
    /// dữ liệu riêng trùng tên khoá ở các tầng sâu hơn, tìm kiểu IndexOf / regex trên cả file sẽ đọc nhầm hoặc ghi đè chúng.
    /// </summary>
    public static class FlatJson
    {
        /// <summary>
        /// Đọc mọi khoá cấp ngoài cùng thành cặp tên → giá trị dạng chuỗi. Chuỗi được bỏ escape; số và true / false
        /// giữ nguyên văn; object và mảng lồng bên trong giữ nguyên văn JSON; null thành chuỗi rỗng.
        /// JSON không phải một object thì trả về dictionary rỗng.
        /// </summary>
        public static Dictionary<string, string> Parse(string json)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(json)) return result;

            int i = SkipWs(json, 0);
            if (i >= json.Length || json[i] != '{') return result;
            i++;

            while (i < json.Length)
            {
                i = SkipWs(json, i);
                if (i >= json.Length || json[i] == '}') break;
                if (json[i] == ',') { i++; continue; }
                if (json[i] != '"') break; // không phải JSON hợp lệ: dừng, giữ những gì đã đọc được

                int nameEnd = SkipString(json, i);
                string name = Unescape(json.Substring(i + 1, Math.Max(0, nameEnd - i - 2)));
                i = SkipWs(json, nameEnd);
                if (i >= json.Length || json[i] != ':') break;

                int valueStart = SkipWs(json, i + 1);
                int valueEnd = SkipValue(json, valueStart);
                result[name] = ToText(json.Substring(valueStart, valueEnd - valueStart));
                i = valueEnd;
            }

            return result;
        }

        /// <summary>Giá trị của khoá cấp ngoài cùng đầu tiên có trong <paramref name="keys"/>; "" nếu không có.
        /// Chuỗi trả về đã bỏ escape; true / false / số trả về nguyên văn; object / mảng / null trả về "".</summary>
        public static string Get(string json, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (!Find(json, key, out int start, out int end)) continue;
                string raw = json.Substring(start, end - start);
                if (raw.Length >= 2 && raw[0] == '"') return Unescape(raw.Substring(1, raw.Length - 2));
                if (raw == "null" || raw.StartsWith("{") || raw.StartsWith("[")) return "";
                return raw;
            }
            return "";
        }

        /// <summary>Nguyên văn JSON của giá trị (kể cả object / mảng lồng bên trong) của khoá cấp ngoài cùng đầu tiên
        /// có trong <paramref name="keys"/>; "" nếu không có.</summary>
        public static string GetRaw(string json, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (Find(json, key, out int start, out int end)) return json.Substring(start, end - start);
            }
            return "";
        }

        /// <summary>
        /// Giá trị dạng danh sách của một khoá cấp ngoài cùng: nhận cả mảng JSON (["a", "b"]) lẫn chuỗi ngăn cách bằng
        /// dấu phẩy ("a, b"). Phần tử rỗng bị bỏ.
        /// </summary>
        public static List<string> GetList(string json, params string[] keys)
        {
            var list = new List<string>();
            string raw = GetRaw(json, keys).Trim();
            if (raw.Length == 0 || raw == "null") return list;

            if (raw[0] == '[')
            {
                int i = 1;
                while (i < raw.Length)
                {
                    i = SkipWs(raw, i);
                    if (i >= raw.Length || raw[i] == ']') break;
                    if (raw[i] == ',') { i++; continue; }
                    int end = SkipValue(raw, i);
                    if (end <= i) break;
                    string item = ToText(raw.Substring(i, end - i)).Trim();
                    if (item.Length > 0) list.Add(item);
                    i = end;
                }
                return list;
            }

            foreach (string part in ToText(raw).Split(','))
            {
                string item = part.Trim();
                if (item.Length > 0) list.Add(item);
            }
            return list;
        }

        /// <summary>Đặt "key": "value" ở cấp ngoài cùng. Có khoá (hoặc một tên cũ trong <paramref name="aliases"/>) thì
        /// thay giá trị tại chỗ; chưa có thì thêm vào trước dấu } đóng object ngoài cùng. Phần còn lại giữ nguyên từng ký tự.</summary>
        public static string Set(string json, string key, string value, params string[] aliases)
        {
            return SetRaw(json, key, "\"" + Escape(value ?? "") + "\"", aliases);
        }

        /// <summary>Như <see cref="Set"/> nhưng <paramref name="rawJsonValue"/> là nguyên văn JSON (số, true / false, object, mảng).</summary>
        public static string SetRaw(string json, string key, string rawJsonValue, params string[] aliases)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Trim()[0] != '{') json = "{\n}\n";
            if (Find(json, key, out int s, out int e)) return json.Substring(0, s) + rawJsonValue + json.Substring(e);
            foreach (var a in aliases)
            {
                if (Find(json, a, out s, out e)) return json.Substring(0, s) + rawJsonValue + json.Substring(e);
            }

            int close = OuterClose(json);
            if (close < 0) throw new FormatException("Không phải một object JSON hợp lệ");
            string before = json.Substring(0, close).TrimEnd();
            bool hasMembers = before.Length > 0 && before[before.Length - 1] != '{';
            return before + (hasMembers ? "," : "") + "\n  \"" + Escape(key) + "\": " + rawJsonValue + "\n" + json.Substring(close);
        }

        /// <summary>Ghi các cặp tên → giá trị thành một object JSON, mọi giá trị là chuỗi (đã escape).</summary>
        public static string Serialize(IEnumerable<KeyValuePair<string, string>> pairs)
        {
            var sb = new StringBuilder("{\n");
            bool first = true;
            foreach (var kvp in pairs)
            {
                if (!first) sb.Append(",\n");
                first = false;
                sb.Append("  \"").Append(Escape(kvp.Key ?? "")).Append("\": \"").Append(Escape(kvp.Value ?? "")).Append('"');
            }
            sb.Append(first ? "}" : "\n}");
            return sb.ToString();
        }

        // Nguyên văn JSON của một giá trị → chuỗi dùng được: chuỗi thì bỏ escape, null thành rỗng, còn lại giữ nguyên.
        private static string ToText(string raw)
        {
            if (raw.Length >= 2 && raw[0] == '"') return Unescape(raw.Substring(1, raw.Length - 2));
            return raw == "null" ? "" : raw;
        }

        // Tìm khoá ở độ sâu 1 (trong object ngoài cùng); start/end là vị trí giá trị của nó.
        private static bool Find(string json, string key, out int start, out int end)
        {
            start = end = -1;
            if (string.IsNullOrEmpty(json)) return false;
            int depth = 0;
            int i = 0;
            while (i < json.Length)
            {
                char c = json[i];
                if (c == '"')
                {
                    int strEnd = SkipString(json, i);
                    if (depth == 1)
                    {
                        int j = SkipWs(json, strEnd);
                        if (j < json.Length && json[j] == ':')
                        {
                            string name = Unescape(json.Substring(i + 1, Math.Max(0, strEnd - i - 2)));
                            int v = SkipWs(json, j + 1);
                            int vEnd = SkipValue(json, v);
                            if (name == key)
                            {
                                start = v;
                                end = vEnd;
                                return true;
                            }
                            i = vEnd;
                            continue;
                        }
                    }
                    i = strEnd;
                    continue;
                }
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') depth--;
                i++;
            }
            return false;
        }

        // Vị trí dấu } đóng object ngoài cùng.
        private static int OuterClose(string json)
        {
            int depth = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') { i = SkipString(json, i) - 1; continue; }
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']')
                {
                    depth--;
                    if (depth == 0 && c == '}') return i;
                }
            }
            return -1;
        }

        // i trỏ vào dấu " mở; trả về vị trí ngay sau dấu " đóng.
        private static int SkipString(string s, int i)
        {
            i++;
            while (i < s.Length)
            {
                if (s[i] == '\\') { i += 2; continue; }
                if (s[i] == '"') return i + 1;
                i++;
            }
            return s.Length;
        }

        private static int SkipWs(string s, int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            return i;
        }

        // i trỏ vào đầu một giá trị; trả về vị trí ngay sau giá trị đó.
        private static int SkipValue(string s, int i)
        {
            if (i >= s.Length) return i;
            char c = s[i];
            if (c == '"') return SkipString(s, i);
            if (c == '{' || c == '[')
            {
                int depth = 0;
                while (i < s.Length)
                {
                    char d = s[i];
                    if (d == '"') { i = SkipString(s, i); continue; }
                    if (d == '{' || d == '[') depth++;
                    else if (d == '}' || d == ']')
                    {
                        depth--;
                        if (depth == 0) return i + 1;
                    }
                    i++;
                }
                return i;
            }
            int j = i;
            while (j < s.Length && s[j] != ',' && s[j] != '}' && s[j] != ']' && !char.IsWhiteSpace(s[j])) j++;
            return j;
        }

        private static string Escape(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char n = s[++i];
                switch (n)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 < s.Length && int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                        {
                            sb.Append((char)code);
                            i += 4;
                        }
                        else sb.Append("\\u");
                        break;
                    default: sb.Append(n); break;
                }
            }
            return sb.ToString();
        }
    }
}
