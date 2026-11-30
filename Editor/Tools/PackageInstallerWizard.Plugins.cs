using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Networking;

namespace Unity.Core.Editor.Tools
{
    // Tab Plugins: các SDK gốc mà package com.se7en.* cần. Danh sách và version mới nhất lấy từ workflow n8n
    // "SE7EN Packages · Kiểm tra version SDK" (webhook GET), có danh sách mặc định khi không gọi được n8n.
    public partial class PackageInstallerWizard
    {
        // Các field được JsonUtility / object initializer gán: tắt cảnh báo "never assigned".
#pragma warning disable 0649
        [Serializable]
        private class RegistryRef
        {
            public string name;
            public string url;
            public string[] scopes;
        }

        [Serializable]
        private class PluginEntry
        {
            public string id;
            public string name;
            public string install;      // "registry" hoặc "bundled"
            public string latest;
            public string bundled;
            public string bundledIn;
            public bool bundledOutdated;
            public string note;
            public RegistryRef registry;
            public string[] requiredBy;

            [NonSerialized] public bool isInstalled;
            [NonSerialized] public string installedVersion;
            [NonSerialized] public string installedSource;
            [NonSerialized] public bool missingForInstalledPackage;

            public bool IsBundled => install == "bundled";
        }

        [Serializable]
        private class PluginReport
        {
            public string generatedAt;
            public PluginEntry[] plugins;
            public string[] errors;
        }

#pragma warning restore 0649

        private const string DefaultVersionsUrl = "https://n8n.se7engames.com/webhook/se7en-plugin-versions";
        private const string PrefVersionsUrl = "Se7en.PackageHub.VersionsUrl";
        private const string Se7enRegistryUrl = "https://upm.se7engames.com";

        [NonSerialized] private string _versionsUrl;
        [NonSerialized] private List<PluginEntry> _pluginCatalog;
        [NonSerialized] private string _catalogStatus = "";
        [NonSerialized] private UnityWebRequest _catalogRequest;
        [NonSerialized] private Vector2 _pluginScroll;

        private void InitPluginCatalog()
        {
            _versionsUrl = EditorPrefs.GetString(PrefVersionsUrl, DefaultVersionsUrl);
            if (_pluginCatalog == null) _pluginCatalog = DefaultPluginCatalog();
            FetchPluginVersions();
        }

        private static List<PluginEntry> DefaultPluginCatalog()
        {
            var se7en = new RegistryRef { name = "SE7EN", url = Se7enRegistryUrl, scopes = new[] { "com.google.firebase" } };
            string[] all = { "com.se7en.firebase", "com.se7en.applovin", "com.se7en.adjust", "com.se7en.appsflyer" };
            return new List<PluginEntry>
            {
                new PluginEntry
                {
                    id = "com.google.external-dependency-manager", name = "External Dependency Manager (EDM4U)", install = "registry",
                    registry = new RegistryRef { name = "package.openupm.com", url = "https://package.openupm.com", scopes = new[] { "com.google.external-dependency-manager" } },
                    requiredBy = all,
                    note = "Kéo thư viện Android (Gradle) và iOS (CocoaPods) mà các SDK khai trong *Dependencies.xml."
                },
                new PluginEntry
                {
                    id = "com.applovin.mediation.ads", name = "AppLovin MAX SDK", install = "registry",
                    registry = new RegistryRef { name = "AppLovin MAX Unity", url = "https://unity.packages.applovin.com/", scopes = new[] { "com.applovin.mediation.ads", "com.applovin.mediation.adapters", "com.applovin.mediation.dsp" } },
                    requiredBy = new[] { "com.se7en.applovin" },
                    note = "Có SDK này thì com.se7en.applovin bật APPLOVIN_MAX_ENABLED."
                },
                new PluginEntry
                {
                    id = "com.google.firebase.app", name = "Firebase App (Core)", install = "registry", registry = se7en,
                    requiredBy = new[] { "com.se7en.firebase" },
                    note = "Có SDK này thì com.se7en.firebase bật FIREBASE_AVAILABLE."
                },
                new PluginEntry
                {
                    id = "com.google.firebase.analytics", name = "Firebase Analytics", install = "registry", registry = se7en,
                    requiredBy = new[] { "com.se7en.firebase" }
                },
                new PluginEntry
                {
                    id = "com.google.firebase.remote-config", name = "Firebase Remote Config", install = "registry", registry = se7en,
                    requiredBy = new[] { "com.se7en.firebase" }
                },
                new PluginEntry
                {
                    id = "com.adjust.sdk", name = "Adjust SDK", install = "bundled", bundledIn = "com.se7en.adjust",
                    requiredBy = new[] { "com.se7en.adjust" },
                    note = "Đóng gói sẵn trong com.se7en.adjust."
                },
                new PluginEntry
                {
                    id = "com.appsflyer.unity", name = "AppsFlyer Unity Plugin", install = "bundled", bundledIn = "com.se7en.appsflyer",
                    requiredBy = new[] { "com.se7en.appsflyer" },
                    note = "Đóng gói sẵn trong com.se7en.appsflyer."
                }
            };
        }

        private void FetchPluginVersions()
        {
            if (_catalogRequest != null || string.IsNullOrEmpty(_versionsUrl)) return;
            _catalogStatus = "Đang hỏi version mới nhất từ n8n...";
            _catalogRequest = UnityWebRequest.Get(_versionsUrl);
            _catalogRequest.timeout = 60;
            var op = _catalogRequest.SendWebRequest();
            op.completed += _ => OnPluginVersionsFetched();
        }

        private void OnPluginVersionsFetched()
        {
            var req = _catalogRequest;
            _catalogRequest = null;
            if (req == null) return;
            try
            {
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var report = JsonUtility.FromJson<PluginReport>(req.downloadHandler.text);
                    if (report != null && report.plugins != null && report.plugins.Length > 0)
                    {
                        _pluginCatalog = new List<PluginEntry>(report.plugins);
                        int errorCount = report.errors != null ? report.errors.Length : 0;
                        _catalogStatus = $"Version mới nhất kiểm tra lúc {FormatLocalTime(report.generatedAt)}" +
                                         (errorCount > 0 ? $" ({errorCount} nguồn không đọc được)." : ".");
                    }
                    else
                    {
                        _catalogStatus = "n8n trả về dữ liệu rỗng: đang dùng danh sách mặc định.";
                    }
                }
                else
                {
                    _catalogStatus = $"Không hỏi được n8n ({req.error}): đang dùng danh sách mặc định, chưa có version mới nhất.";
                }
            }
            catch (Exception ex)
            {
                _catalogStatus = $"Không đọc được dữ liệu từ n8n ({ex.Message}): đang dùng danh sách mặc định.";
            }
            finally
            {
                req.Dispose();
            }

            RefreshInstalledStatus();
            Repaint();
        }

        private static string FormatLocalTime(string iso)
        {
            if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t))
            {
                return t.ToLocalTime().ToString("HH:mm dd/MM/yyyy");
            }
            return iso;
        }

        private void RefreshPluginStatus(Dictionary<string, UnityEditor.PackageManager.PackageInfo> registered)
        {
            if (_pluginCatalog == null) return;
            foreach (var p in _pluginCatalog)
            {
                if (p == null) continue;
                if (p.IsBundled)
                {
                    p.isInstalled = !string.IsNullOrEmpty(p.bundledIn) && registered.ContainsKey(p.bundledIn);
                    p.installedVersion = p.bundled;
                    p.installedSource = p.bundledIn;
                    p.missingForInstalledPackage = false;
                    continue;
                }

                if (registered.TryGetValue(p.id, out var info))
                {
                    p.isInstalled = true;
                    p.installedVersion = info.version;
                    p.installedSource = DescribeSource(info);
                }
                else
                {
                    p.isInstalled = false;
                    p.installedVersion = null;
                    p.installedSource = null;
                }

                p.missingForInstalledPackage = false;
                if (!p.isInstalled && p.requiredBy != null)
                {
                    foreach (var owner in p.requiredBy)
                    {
                        if (registered.ContainsKey(owner)) { p.missingForInstalledPackage = true; break; }
                    }
                }
            }
        }

        private static bool IsOlder(string current, string latest)
        {
            if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(latest)) return false;
            string[] a = current.Split('.', '-');
            string[] b = latest.Split('.', '-');
            int n = Math.Max(a.Length, b.Length);
            for (int i = 0; i < n; i++)
            {
                int x = i < a.Length && int.TryParse(a[i], out var xa) ? xa : 0;
                int y = i < b.Length && int.TryParse(b[i], out var yb) ? yb : 0;
                if (x != y) return x < y;
            }
            return false;
        }

        private bool IsUpdatable(PluginEntry p) => !p.IsBundled && p.isInstalled && IsOlder(p.installedVersion, p.latest);

        private void DrawPluginsTab()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("SDK gốc cho các package com.se7en.*", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Version mới nhất do n8n kiểm tra (mỗi sáng 8:00, và mỗi lần bấm Kiểm tra lại). Install/Update cài từ registry chính thức của từng SDK; Firebase cài từ registry SE7EN.",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(_catalogStatus, EditorStyles.wordWrappedMiniLabel);
            EditorGUI.BeginDisabledGroup(_catalogRequest != null);
            if (GUILayout.Button("🔄 Kiểm tra lại", GUILayout.Width(110)))
            {
                FetchPluginVersions();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            _versionsUrl = EditorGUILayout.TextField("Webhook n8n:", _versionsUrl);
            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(PrefVersionsUrl, _versionsUrl);
            EditorGUILayout.EndVertical();

            var missing = new List<PluginEntry>();
            var updatable = new List<PluginEntry>();
            if (_pluginCatalog != null)
            {
                foreach (var p in _pluginCatalog)
                {
                    if (p == null) continue;
                    if (p.missingForInstalledPackage) missing.Add(p);
                    if (IsUpdatable(p)) updatable.Add(p);
                }
            }

            if (missing.Count > 0)
            {
                var names = new List<string>();
                foreach (var p in missing) names.Add(p.name);
                EditorGUILayout.HelpBox($"Các package đã cài đang thiếu {missing.Count} SDK: {string.Join(", ", names)}. Thiếu SDK thì package chạy bằng bản giả lập (mock) và bản build thiếu thư viện native.", MessageType.Warning);
            }

            EditorGUILayout.Space(4);
            _pluginScroll = EditorGUILayout.BeginScrollView(_pluginScroll, GUILayout.Height(300));
            if (_pluginCatalog != null)
            {
                foreach (var p in _pluginCatalog)
                {
                    DrawPluginEntry(p);
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(IsBusy);
            EditorGUI.BeginDisabledGroup(missing.Count == 0);
            if (GUILayout.Button($"Cài SDK còn thiếu ({missing.Count})", GUILayout.Height(32)))
            {
                InstallPlugins(missing, $"cài {missing.Count} SDK còn thiếu");
            }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(updatable.Count == 0);
            GUI.backgroundColor = new Color(0.35f, 0.75f, 1f);
            if (GUILayout.Button($"🔄 Cập nhật SDK ({updatable.Count})", GUILayout.Height(32)))
            {
                InstallPlugins(updatable, $"cập nhật {updatable.Count} SDK");
            }
            GUI.backgroundColor = Color.white;
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Refresh Status", GUILayout.Height(32), GUILayout.Width(110)))
            {
                RefreshInstalledStatus();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            // Form cài plugin tuỳ ý từ Git URL
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("➕ Cài Plugin Khác Từ Git URL", EditorStyles.boldLabel);
            _customPluginName = EditorGUILayout.TextField("Tên Plugin (Tùy chọn):", _customPluginName);
            _customPluginGitUrl = EditorGUILayout.TextField("Git URL:", _customPluginGitUrl);
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(_customPluginGitUrl) || _customPluginGitUrl == "https://github.com/thoxuong92/" || IsBusy);
            if (GUILayout.Button("⚡ Cài Đặt Plugin Qua Git URL Này", GUILayout.Height(26)))
            {
                InstallGitUrlDirectly(_customPluginGitUrl, string.IsNullOrEmpty(_customPluginName) ? null : _customPluginName);
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
        }

        private void DrawPluginEntry(PluginEntry p)
        {
            if (p == null) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField($"{p.name}   ({p.id})", EditorStyles.boldLabel);

            string latest = string.IsNullOrEmpty(p.latest) ? "?" : p.latest;
            if (p.IsBundled)
            {
                string bundled = string.IsNullOrEmpty(p.bundled) ? "?" : p.bundled;
                string state = p.bundledOutdated || IsOlder(p.bundled, p.latest) ? "  ⚠ có bản mới: cập nhật SDK trong repo " + p.bundledIn : "  ✓ mới nhất";
                EditorGUILayout.LabelField($"Đóng gói sẵn trong {p.bundledIn}: {bundled} · Mới nhất: {latest}{state}", EditorStyles.miniLabel);
            }
            else if (p.isInstalled)
            {
                string state = IsUpdatable(p) ? "  ⚠ có bản mới" : (string.IsNullOrEmpty(p.latest) ? "" : "  ✓ mới nhất");
                EditorGUILayout.LabelField($"Đang dùng: {p.installedVersion} · Mới nhất: {latest}{state}", EditorStyles.miniLabel);
                if (!string.IsNullOrEmpty(p.installedSource)) EditorGUILayout.LabelField($"Nguồn: {p.installedSource}", EditorStyles.miniLabel);
            }
            else
            {
                string from = p.registry != null ? p.registry.url : "?";
                EditorGUILayout.LabelField($"Chưa cài · Mới nhất: {latest} · Nguồn: {from}", EditorStyles.miniLabel);
            }

            if (p.requiredBy != null && p.requiredBy.Length > 0)
            {
                string owners = "Cần cho: " + string.Join(", ", p.requiredBy);
                if (p.missingForInstalledPackage) owners += "  ⚠ package đã cài nhưng thiếu SDK này";
                EditorGUILayout.LabelField(owners, p.missingForInstalledPackage ? EditorStyles.miniBoldLabel : EditorStyles.miniLabel);
            }
            if (!string.IsNullOrEmpty(p.note)) EditorGUILayout.LabelField(p.note, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();

            if (!p.IsBundled)
            {
                EditorGUI.BeginDisabledGroup(IsBusy);
                if (!p.isInstalled)
                {
                    if (GUILayout.Button("Install", GUILayout.Width(75))) InstallPlugins(new List<PluginEntry> { p }, "cài " + p.name);
                }
                else
                {
                    EditorGUI.BeginDisabledGroup(!IsUpdatable(p));
                    GUI.backgroundColor = new Color(0.4f, 0.8f, 1f);
                    if (GUILayout.Button("Update", GUILayout.Width(65))) InstallPlugins(new List<PluginEntry> { p }, "cập nhật " + p.name);
                    GUI.backgroundColor = Color.white;
                    EditorGUI.EndDisabledGroup();
                    if (GUILayout.Button("Remove", GUILayout.Width(65))) RemovePlugin(p);
                }
                EditorGUI.EndDisabledGroup();
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(3);
        }

        // Tên truyền cho Client.Add: id@latest với registry công khai; riêng registry SE7EN thì để Unity tự lấy bản
        // mới nhất đang có trên đó (bản mới của Firebase có thể chưa được đưa lên).
        private static string PluginInstallTarget(PluginEntry p)
        {
            bool onSe7en = p.registry != null && p.registry.url.Trim().TrimEnd('/') == Se7enRegistryUrl;
            if (!onSe7en && !string.IsNullOrEmpty(p.latest)) return $"{p.id}@{p.latest}";
            return p.id;
        }

        private void InstallPlugins(List<PluginEntry> plugins, string label)
        {
            if (plugins == null || plugins.Count == 0) return;
            var targets = new List<string>();
            foreach (var p in plugins)
            {
                if (p == null || p.IsBundled) continue;
                if (p.registry != null && !EnsureRegistry(p.registry.name, p.registry.url, p.registry.scopes))
                {
                    Debug.LogError($"[Unity Core Package Hub] ❌ Không thêm được scoped registry {p.registry.url} cho {p.id} vào Packages/manifest.json");
                    return;
                }
                targets.Add(PluginInstallTarget(p));
            }
            if (targets.Count == 1) InstallGitUrlDirectly(targets[0], label);
            else if (targets.Count > 1) StartBatch(targets, label);
        }

        private void RemovePlugin(PluginEntry p)
        {
            if (p == null) return;
            Debug.Log($"[Unity Core Package Hub] Removing {p.id}");
            _currentProcessingName = "gỡ " + p.name;
            _removeRequest = Client.Remove(p.id);
            EditorApplication.update -= ProgressCallback;
            EditorApplication.update += ProgressCallback;
        }

        // Thêm scoped registry vào manifest.json, hoặc bổ sung scope còn thiếu nếu registry đã có.
        private static bool EnsureRegistry(string name, string url, string[] scopes)
        {
            string manifestPath = ManifestPath;
            if (!File.Exists(manifestPath) || string.IsNullOrEmpty(url)) return false;

            string normalized = url.Trim().TrimEnd('/');
            string content = File.ReadAllText(manifestPath);
            scopes = scopes ?? new string[0];

            int at = content.IndexOf($"\"{normalized}\"", StringComparison.Ordinal);
            if (at < 0) at = content.IndexOf($"\"{normalized}/\"", StringComparison.Ordinal);

            if (at >= 0)
            {
                int objStart = content.LastIndexOf('{', at);
                int objEnd = content.IndexOf('}', at);
                int scopesKey = content.IndexOf("\"scopes\"", Math.Max(0, objStart), StringComparison.Ordinal);
                if (objStart < 0 || objEnd < 0 || scopesKey < 0 || scopesKey > objEnd) return true;
                int open = content.IndexOf('[', scopesKey);
                int close = open >= 0 ? content.IndexOf(']', open) : -1;
                if (open < 0 || close < 0 || close > objEnd) return true;

                string inner = content.Substring(open + 1, close - open - 1);
                var toAdd = new List<string>();
                foreach (var s in scopes)
                {
                    if (!string.IsNullOrEmpty(s) && !inner.Contains($"\"{s}\"")) toAdd.Add($"\"{s}\"");
                }
                if (toAdd.Count == 0) return true;

                string insert = (inner.Trim().Length == 0 ? "" : ", ") + string.Join(", ", toAdd);
                content = content.Insert(close, insert);
                File.WriteAllText(manifestPath, content);
                Debug.Log($"[Unity Core Package Hub] Đã thêm scope {string.Join(", ", toAdd)} vào registry {normalized} trong manifest.json");
                return true;
            }

            var quoted = new List<string>();
            foreach (var s in scopes) quoted.Add($"        \"{s}\"");
            string entry =
                "    {\n" +
                $"      \"name\": \"{name}\",\n" +
                $"      \"url\": \"{url.Trim()}\",\n" +
                "      \"scopes\": [\n" +
                string.Join(",\n", quoted) + "\n" +
                "      ]\n" +
                "    }";

            int key = content.IndexOf("\"scopedRegistries\"", StringComparison.Ordinal);
            if (key >= 0)
            {
                int bracket = content.IndexOf('[', key);
                if (bracket < 0) return false;
                int next = bracket + 1;
                while (next < content.Length && char.IsWhiteSpace(content[next])) next++;
                bool empty = next < content.Length && content[next] == ']';
                content = content.Insert(bracket + 1, "\n" + entry + (empty ? "\n  " : ","));
            }
            else
            {
                int brace = content.IndexOf('{');
                if (brace < 0) return false;
                content = content.Insert(brace + 1, "\n  \"scopedRegistries\": [\n" + entry + "\n  ],");
            }

            File.WriteAllText(manifestPath, content);
            Debug.Log($"[Unity Core Package Hub] Đã thêm scoped registry {name} ({url.Trim()}) vào manifest.json");
            return true;
        }
    }
}
