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
            // Package dùng được SDK này nhưng không bắt buộc (ví dụ Crashlytics với com.se7en.firebase): không báo thiếu,
            // nhưng vẫn được hỏi gỡ cùng khi gỡ package đó.
            public string[] optionalFor;

            [NonSerialized] public bool isInstalled;
            [NonSerialized] public string installedVersion;
            [NonSerialized] public string installedSource;
            [NonSerialized] public bool missingForInstalledPackage;
            // Khác null khi SDK không có dòng riêng trong manifest.json mà do package khác kéo vào (ví dụ Firebase App
            // do Crashlytics cần): Unity không cho gỡ hay cập nhật riêng nó.
            [NonSerialized] public string pulledInBy;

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
                    requiredBy = new[] { "com.se7en.firebase" },
                    note = "Có SDK này thì com.se7en.firebase bật FIREBASE_ANALYTICS_ENABLED."
                },
                new PluginEntry
                {
                    id = "com.google.firebase.remote-config", name = "Firebase Remote Config", install = "registry", registry = se7en,
                    requiredBy = new[] { "com.se7en.firebase" },
                    note = "Có SDK này thì com.se7en.firebase bật FIREBASE_REMOTECONFIG_ENABLED."
                },
                new PluginEntry
                {
                    id = "com.google.firebase.crashlytics", name = "Firebase Crashlytics", install = "registry", registry = se7en,
                    requiredBy = new string[0], optionalFor = new[] { "com.se7en.firebase" },
                    note = "Tuỳ chọn: gửi báo cáo crash lên Firebase. Chỉ cần cài, Crashlytics tự chạy khi Firebase App khởi tạo."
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
            _catalogStatus = "Đang kiểm tra...";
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
                        _catalogStatus = $"Kiểm tra lúc {FormatLocalTime(report.generatedAt)}" +
                                         (errorCount > 0 ? $" ({errorCount} nguồn lỗi)" : "");
                    }
                    else
                    {
                        _catalogStatus = "n8n trả về rỗng.";
                    }
                }
                else
                {
                    _catalogStatus = $"Không hỏi được n8n: {req.error}";
                }
            }
            catch (Exception ex)
            {
                _catalogStatus = $"Dữ liệu n8n lỗi: {ex.Message}";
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

                p.pulledInBy = null;
                if (registered.TryGetValue(p.id, out var info))
                {
                    p.isInstalled = true;
                    p.installedVersion = info.version;
                    p.installedSource = DescribeSource(info);
                    if (!info.isDirectDependency) p.pulledInBy = FindDependents(p.id, registered);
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

        // SDK do package khác kéo vào thì phiên bản do package đó quyết định: không cập nhật riêng.
        private bool IsUpdatable(PluginEntry p) =>
            !p.IsBundled && p.isInstalled && p.pulledInBy == null && IsOlder(p.installedVersion, p.latest);

        // Tên các package đang cài có khai id trong dependencies (ưu tiên tên SDK trong danh mục, ví dụ "Firebase Crashlytics").
        private string FindDependents(string id, Dictionary<string, UnityEditor.PackageManager.PackageInfo> registered)
        {
            var names = new List<string>();
            foreach (var info in registered.Values)
            {
                if (info == null || info.dependencies == null) continue;
                foreach (var dep in info.dependencies)
                {
                    if (dep.name != id) continue;
                    string name = string.IsNullOrEmpty(info.displayName) ? info.name : info.displayName;
                    if (_pluginCatalog != null)
                    {
                        foreach (var c in _pluginCatalog)
                        {
                            if (c != null && c.id == info.name) { name = c.name; break; }
                        }
                    }
                    if (!names.Contains(name)) names.Add(name);
                    break;
                }
            }
            return names.Count > 0 ? string.Join(", ", names) : "package khác";
        }

        private static bool ListsPackage(string[] owners, string packageId) =>
            owners != null && Array.IndexOf(owners, packageId) >= 0;

        // SDK sẽ không còn ai dùng khi gỡ packageId: SDK có dòng riêng trong manifest.json, nằm trong requiredBy hoặc
        // optionalFor của packageId, và không package nào khác trong hai danh sách đó còn cài.
        // SDK không gắn với package nào và SDK đóng gói sẵn bị bỏ qua.
        private List<PluginEntry> FindOrphanPlugins(string packageId)
        {
            var result = new List<PluginEntry>();
            if (_pluginCatalog == null || string.IsNullOrEmpty(packageId)) return result;

            var direct = new Dictionary<string, bool>();
            foreach (var info in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (info != null) direct[info.name] = info.isDirectDependency;
            }

            foreach (var p in _pluginCatalog)
            {
                if (p == null || p.IsBundled) continue;
                if (!ListsPackage(p.requiredBy, packageId) && !ListsPackage(p.optionalFor, packageId)) continue;
                if (!direct.TryGetValue(p.id, out bool isDirect) || !isDirect) continue;

                bool stillUsed = false;
                foreach (var owners in new[] { p.requiredBy, p.optionalFor })
                {
                    if (owners == null) continue;
                    foreach (var owner in owners)
                    {
                        if (owner != packageId && direct.ContainsKey(owner)) { stillUsed = true; break; }
                    }
                    if (stillUsed) break;
                }
                if (!stillUsed) result.Add(p);
            }
            return result;
        }

        private void DrawPluginsTab()
        {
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

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(_catalogStatus, EditorStyles.miniLabel);
            EditorGUI.BeginDisabledGroup(_catalogRequest != null);
            if (GUILayout.Button(new GUIContent("🔄 Kiểm tra lại", "Hỏi lại version mới nhất (n8n)"), GUILayout.Width(110)))
            {
                FetchPluginVersions();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            if (missing.Count > 0)
            {
                EditorGUILayout.HelpBox($"Thiếu {missing.Count} SDK cho package đã cài.", MessageType.Warning);
            }

            EditorGUILayout.Space(2);
            _pluginScroll = EditorGUILayout.BeginScrollView(_pluginScroll, EditorStyles.helpBox, GUILayout.MaxHeight(320));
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
        }

        // Một dòng cho mỗi SDK: trạng thái, tên, version, nút. Chi tiết (id, nguồn, package cần nó, ghi chú) nằm trong tooltip.
        private void DrawPluginEntry(PluginEntry p)
        {
            if (p == null) return;

            string latest = string.IsNullOrEmpty(p.latest) ? "?" : p.latest;
            string icon;
            string version;
            if (p.IsBundled)
            {
                bool outdated = p.bundledOutdated || IsOlder(p.bundled, p.latest);
                icon = !p.isInstalled ? "–" : (outdated ? "⚠" : "✓");
                string bundled = string.IsNullOrEmpty(p.bundled) ? "?" : p.bundled;
                version = outdated ? $"{bundled} → {latest} (cập nhật repo)" : $"{bundled} · trong {p.bundledIn}";
            }
            else if (p.isInstalled && p.pulledInBy != null)
            {
                icon = "✓";
                version = $"{p.installedVersion} · do {p.pulledInBy} cần";
            }
            else if (p.isInstalled)
            {
                bool outdated = IsUpdatable(p);
                icon = outdated ? "⚠" : "✓";
                version = outdated ? $"{p.installedVersion} → {latest}" : p.installedVersion;
            }
            else
            {
                icon = p.missingForInstalledPackage ? "⚠" : "–";
                version = p.missingForInstalledPackage ? $"thiếu · {latest}" : $"chưa cài · {latest}";
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(icon, GUILayout.Width(18));
            GUILayout.Label(new GUIContent(p.name, PluginTooltip(p)), GUILayout.MinWidth(120));
            GUILayout.FlexibleSpace();
            GUILayout.Label(version, EditorStyles.miniLabel);

            EditorGUI.BeginDisabledGroup(IsBusy || p.IsBundled);
            if (p.IsBundled || (p.isInstalled && p.pulledInBy != null))
            {
                GUILayout.Space(74);
            }
            else if (!p.isInstalled)
            {
                if (GUILayout.Button("Install", GUILayout.Width(70))) InstallPlugins(new List<PluginEntry> { p }, "cài " + p.name);
            }
            else if (IsUpdatable(p))
            {
                GUI.backgroundColor = new Color(0.4f, 0.8f, 1f);
                if (GUILayout.Button("Update", GUILayout.Width(70))) InstallPlugins(new List<PluginEntry> { p }, "cập nhật " + p.name);
                GUI.backgroundColor = Color.white;
            }
            else
            {
                if (GUILayout.Button("Remove", GUILayout.Width(70))) RemovePlugin(p);
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private static string PluginTooltip(PluginEntry p)
        {
            var lines = new List<string> { p.id };
            if (p.IsBundled) lines.Add("Đóng gói sẵn trong " + p.bundledIn);
            else if (!string.IsNullOrEmpty(p.installedSource)) lines.Add("Nguồn: " + p.installedSource);
            else if (p.registry != null) lines.Add("Registry: " + p.registry.url);
            if (p.isInstalled && p.pulledInBy != null)
                lines.Add($"Cài gián tiếp vì {p.pulledInBy} cần: gỡ {p.pulledInBy} trước thì SDK này tự được gỡ.");
            if (p.requiredBy != null && p.requiredBy.Length > 0) lines.Add("Cần cho: " + string.Join(", ", p.requiredBy));
            if (p.optionalFor != null && p.optionalFor.Length > 0) lines.Add("Tuỳ chọn cho: " + string.Join(", ", p.optionalFor));
            if (!string.IsNullOrEmpty(p.note)) lines.Add(p.note);
            return string.Join("\n", lines);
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
