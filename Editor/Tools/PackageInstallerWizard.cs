using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Unity.Core.Editor.Tools
{
    public class PackageInstallerWizard : EditorWindow
    {
        private class PackageItemInfo
        {
            public string PackageId;
            public string DisplayName;
            public string Description;
            public string RepoName;
            public string CustomGitUrl;
            public bool IsRequired;
            public bool IsSelected;
            public bool IsInstalled;
            public string InstalledVersion;
            public string InstalledSource;
        }

        // Registry UPM của SE7EN: nguồn cài mặc định cho các package com.se7en.*
        private const string DefaultRegistryUrl = "https://upm.se7engames.com";
        private const string RegistryName = "SE7EN";
        private const string RegistryScope = "com.se7en";
        private const string PrefRegistryUrl = "Se7en.PackageHub.RegistryUrl";
        private const string PrefUseGit = "Se7en.PackageHub.UseGit";
        private string _registryUrl = DefaultRegistryUrl;
        private bool _useGit;

        private static string ManifestPath => Path.Combine(Application.dataPath, "..", "Packages", "manifest.json");

        private bool IsBusy => _addRequest != null || _removeRequest != null || _batchRequest != null;

        private int _selectedTab = 0;
        private readonly string[] _tabTitles = new string[] { "📦 Packages", "🔌 Plugins" };

        // Danh sách Modular Packages
        private List<PackageItemInfo> _packages;

        // Danh sách Plugins / 3rd-Party SDKs
        private List<PackageItemInfo> _plugins;

        // Cấu hình Git chung
        private string _gitOrgUrl = "https://github.com/thoxuong92/";
        private Vector2 _scrollPos;

        // Không serialize các yêu cầu: khi Unity reload domain (sau mỗi lần cài package), field null
        // kiểu Request sẽ bị dựng lại thành object rỗng và bị coi là "Remove failed: Unknown error".
        [NonSerialized] private AddRequest _addRequest;
        [NonSerialized] private RemoveRequest _removeRequest;
        [NonSerialized] private AddAndRemoveRequest _batchRequest;
        [NonSerialized] private int _batchCount;
        [NonSerialized] private string _currentProcessingName = "";

        // Cài đặt Plugin Custom
        private string _customPluginName = "";
        private string _customPluginGitUrl = "https://github.com/thoxuong92/";

        [MenuItem("Unity Core/Package Manager Hub", false, 1)]
        public static void ShowWindow()
        {
            var window = GetWindow<PackageInstallerWizard>("Unity Core Package Hub");
            window.minSize = new Vector2(650, 520);
            window.Show();
        }

        private void OnEnable()
        {
            _registryUrl = EditorPrefs.GetString(PrefRegistryUrl, DefaultRegistryUrl);
            _useGit = EditorPrefs.GetBool(PrefUseGit, false);
            InitPackages();
            InitPlugins();
            RefreshInstalledStatus();
        }

        private void OnDisable()
        {
            EditorApplication.update -= ProgressCallback;
        }

        private void InitPackages()
        {
            _packages = new List<PackageItemInfo>
            {
                new PackageItemInfo
                {
                    PackageId = "com.se7en.core",
                    DisplayName = "Unity Core Services Foundation",
                    Description = "Service Registry, Ads/Analytics/RemoteConfig/Tracking Interfaces & Splash Loading.",
                    RepoName = "com.se7en.core.git",
                    IsRequired = true,
                    IsSelected = true
                },
                new PackageItemInfo
                {
                    PackageId = "com.se7en.firebase",
                    DisplayName = "Unity Firebase Service",
                    Description = "Firebase Analytics, Remote Config & OAuth2 Cloud Editor Sync Tooling.",
                    RepoName = "com.se7en.firebase.git",
                    IsSelected = true
                },
                new PackageItemInfo
                {
                    PackageId = "com.se7en.applovin",
                    DisplayName = "Unity AppLovin MAX Mediation",
                    Description = "AppLovin MAX Mediation Ads Adapter với ILRD Impression-Level Revenue Tracking.",
                    RepoName = "com.se7en.applovin.git",
                    IsSelected = true
                },
                new PackageItemInfo
                {
                    PackageId = "com.se7en.adjust",
                    DisplayName = "Unity Adjust MMP Service",
                    Description = "Adjust Attribution, Deep Linking, SKAdNetwork & In-App Event Tracking.",
                    RepoName = "com.se7en.adjust.git",
                    IsSelected = false
                },
                new PackageItemInfo
                {
                    PackageId = "com.se7en.appsflyer",
                    DisplayName = "Unity AppsFlyer MMP Service",
                    Description = "AppsFlyer Attribution, In-App Analytics & Ad Revenue Attribution.",
                    RepoName = "com.se7en.appsflyer.git",
                    IsSelected = false
                }
            };
        }

        private void InitPlugins()
        {
            _plugins = new List<PackageItemInfo>
            {
                new PackageItemInfo
                {
                    PackageId = "com.applovin.mediation.ads",
                    DisplayName = "AppLovin MAX SDK",
                    Description = "Bộ SDK AppLovin MAX Mediation hỗ trợ quản lý quảng cáo Interstitial, Rewarded, Banner & App Open.",
                    CustomGitUrl = "https://github.com/AppLovin/AppLovin-MAX-Unity-Plugin.git",
                    IsSelected = false
                }
            };
        }

        private void RefreshInstalledStatus()
        {
            string manifestPath = ManifestPath;
            if (!File.Exists(manifestPath)) return;

            string content = File.ReadAllText(manifestPath);

            // Nguồn và version thật mà Package Manager đang dùng (registry, git, local...)
            var registered = new Dictionary<string, UnityEditor.PackageManager.PackageInfo>();
            foreach (var info in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (info != null && !string.IsNullOrEmpty(info.name)) registered[info.name] = info;
            }

            if (_packages != null)
            {
                foreach (var pkg in _packages)
                {
                    if (registered.TryGetValue(pkg.PackageId, out var info))
                    {
                        pkg.IsInstalled = true;
                        pkg.InstalledVersion = info.version;
                        pkg.InstalledSource = DescribeSource(info);
                    }
                    else
                    {
                        pkg.IsInstalled = content.Contains($"\"{pkg.PackageId}\"");
                        pkg.InstalledVersion = null;
                        pkg.InstalledSource = null;
                    }
                }
            }

            if (_plugins != null)
            {
                foreach (var plugin in _plugins)
                {
                    plugin.IsInstalled = (!string.IsNullOrEmpty(plugin.PackageId) && content.Contains(plugin.PackageId)) ||
                                         (!string.IsNullOrEmpty(plugin.CustomGitUrl) && content.Contains(plugin.CustomGitUrl)) ||
                                         content.Contains("applovin-max");
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            GUILayout.Label("Unity Core - Modular Package & Plugin Hub", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Quản lý, cài đặt và cập nhật các module package com.se7en.* từ registry UPM của SE7EN; plugins bên thứ 3 cài từ Git.", MessageType.Info);

            // Hiển thị trạng thái đang cập nhật nếu có
            if (IsBusy && !string.IsNullOrEmpty(_currentProcessingName))
            {
                EditorGUILayout.HelpBox($"⏳ Đang xử lý: {_currentProcessingName}...", MessageType.Warning);
            }

            EditorGUILayout.Space(6);
            _selectedTab = GUILayout.Toolbar(_selectedTab, _tabTitles, GUILayout.Height(30));

            EditorGUILayout.Space(8);
            if (_selectedTab == 0)
            {
                DrawPackagesTab();
            }
            else
            {
                DrawPluginsTab();
            }
        }

        private void DrawPackagesTab()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.BeginChangeCheck();
            _useGit = EditorGUILayout.ToggleLeft("Cài từ Git thay vì registry UPM (dự phòng)", _useGit);
            if (_useGit)
            {
                _gitOrgUrl = EditorGUILayout.TextField("GitHub Base URL:", _gitOrgUrl);
            }
            else
            {
                _registryUrl = EditorGUILayout.TextField("Registry URL:", _registryUrl);
            }
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool(PrefUseGit, _useGit);
                EditorPrefs.SetString(PrefRegistryUrl, _registryUrl);
            }

            if (!_useGit && !HasRegistryAuth(_registryUrl))
            {
                EditorGUILayout.HelpBox(
                    $"Chưa thấy token cho {_registryUrl} trong {UpmConfigPath}. Registry cần đăng nhập: chạy `npm login --registry {_registryUrl}` rồi thêm khối [npmAuth.\"{_registryUrl}\"] với token vào file đó.",
                    MessageType.Warning);
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);
            GUILayout.Label("Available Modules:", EditorStyles.boldLabel);

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.Height(260));
            if (_packages != null)
            {
                foreach (var pkg in _packages)
                {
                    DrawPackageItem(pkg, false);
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(10);
            EditorGUILayout.BeginHorizontal();
            
            EditorGUI.BeginDisabledGroup(IsBusy);
            if (GUILayout.Button("Install Selected", GUILayout.Height(35)))
            {
                InstallSelectedPackages(_packages);
            }

            GUI.backgroundColor = new Color(0.35f, 0.75f, 1f);
            if (GUILayout.Button("🔄 Cập Nhật Tất Cả (Update All)", GUILayout.Height(35)))
            {
                UpdateAllInstalledPackages(_packages);
            }
            GUI.backgroundColor = Color.white;

            if (GUILayout.Button("Refresh Status", GUILayout.Height(35), GUILayout.Width(110)))
            {
                RefreshInstalledStatus();
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPluginsTab()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("Thư Viện Plugins & SDKs Bên Thứ 3", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Cài đặt nhanh các SDK ngoài (AppLovin MAX, Tracking SDKs...) kéo trực tiếp từ Git của Studio.", MessageType.None);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);
            GUILayout.Label("Studio Plugins List:", EditorStyles.boldLabel);

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.Height(200));
            if (_plugins != null)
            {
                foreach (var plugin in _plugins)
                {
                    DrawPackageItem(plugin, true);
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(8);
            // Form thêm/cài đặt plugin tùy ý từ Git URL
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("➕ Thêm / Cài Đặt Plugin Mới Từ Git URL", EditorStyles.boldLabel);
            _customPluginName = EditorGUILayout.TextField("Tên Plugin (Tùy chọn):", _customPluginName);
            _customPluginGitUrl = EditorGUILayout.TextField("Git URL:", _customPluginGitUrl);

            EditorGUILayout.Space(4);
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(_customPluginGitUrl) || _customPluginGitUrl == "https://github.com/thoxuong92/" || _addRequest != null);
            if (GUILayout.Button("⚡ Cài Đặt Plugin Qua Git URL Này", GUILayout.Height(30)))
            {
                InstallGitUrlDirectly(_customPluginGitUrl);
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);
            EditorGUILayout.BeginHorizontal();
            
            EditorGUI.BeginDisabledGroup(IsBusy);
            if (GUILayout.Button("Install Selected Plugins", GUILayout.Height(35)))
            {
                InstallSelectedPackages(_plugins);
            }

            GUI.backgroundColor = new Color(0.35f, 0.75f, 1f);
            if (GUILayout.Button("🔄 Cập Nhật Tất Cả Plugins (Update All)", GUILayout.Height(35)))
            {
                UpdateAllInstalledPackages(_plugins);
            }
            GUI.backgroundColor = Color.white;

            if (GUILayout.Button("Refresh Status", GUILayout.Height(35), GUILayout.Width(110)))
            {
                RefreshInstalledStatus();
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPackageItem(PackageItemInfo pkg, bool isPlugin)
        {
            if (pkg == null) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            GUI.enabled = !pkg.IsRequired;
            pkg.IsSelected = EditorGUILayout.Toggle(pkg.IsSelected, GUILayout.Width(20));
            GUI.enabled = true;

            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(pkg.DisplayName, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(pkg.Description, EditorStyles.wordWrappedMiniLabel);
            
            if (!isPlugin && pkg.IsInstalled && !string.IsNullOrEmpty(pkg.InstalledSource))
            {
                EditorGUILayout.LabelField($"Đang dùng: {pkg.InstalledVersion} · {pkg.InstalledSource}", EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.LabelField($"Source: {DescribeInstallTarget(pkg, isPlugin)}", EditorStyles.miniLabel);
            }
            EditorGUILayout.EndVertical();

            // Package Manager chỉ nhận một thao tác một lúc: khoá nút khi đang cài/gỡ.
            EditorGUI.BeginDisabledGroup(IsBusy);
            if (pkg.IsInstalled)
            {
                GUILayout.Label("✓ Installed", EditorStyles.boldLabel, GUILayout.Width(75));

                // Nút cập nhật riêng từng package lên bản mới nhất của nguồn đang chọn
                GUI.backgroundColor = new Color(0.4f, 0.8f, 1f);
                if (GUILayout.Button("🔄 Reload", GUILayout.Width(65)))
                {
                    UpdatePackage(pkg, isPlugin);
                }
                GUI.backgroundColor = Color.white;

                if (!pkg.IsRequired && GUILayout.Button("Remove", GUILayout.Width(65)))
                {
                    UninstallPackage(pkg);
                }
            }
            else
            {
                if (GUILayout.Button("Install", GUILayout.Width(75)))
                {
                    InstallPackage(pkg, isPlugin);
                }
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(3);
        }

        private string GetGitUrl(PackageItemInfo pkg)
        {
            if (pkg == null) return "";
            if (!string.IsNullOrEmpty(pkg.CustomGitUrl))
            {
                return pkg.CustomGitUrl.Trim();
            }
            return $"{_gitOrgUrl.TrimEnd('/')}/{pkg.RepoName}".Trim();
        }

        // Thứ truyền cho Client.Add: tên package (lấy bản mới nhất trên registry) hoặc Git URL.
        private string GetInstallTarget(PackageItemInfo pkg, bool isPlugin)
        {
            if (pkg == null) return "";
            if (isPlugin || _useGit || !string.IsNullOrEmpty(pkg.CustomGitUrl)) return GetGitUrl(pkg);
            return pkg.PackageId;
        }

        private string DescribeInstallTarget(PackageItemInfo pkg, bool isPlugin)
        {
            if (isPlugin || _useGit || !string.IsNullOrEmpty(pkg.CustomGitUrl)) return GetGitUrl(pkg);
            return $"{_registryUrl.TrimEnd('/')} ({pkg.PackageId})";
        }

        private static string DescribeSource(UnityEditor.PackageManager.PackageInfo info)
        {
            switch (info.source)
            {
                case PackageSource.Registry:
                    return info.registry != null ? $"Registry {info.registry.url}" : "Registry";
                case PackageSource.Git:
                    int at = info.packageId.IndexOf('@');
                    return at >= 0 ? $"Git {info.packageId.Substring(at + 1)}" : "Git";
                default:
                    return info.source.ToString();
            }
        }

        private static string UpmConfigPath
        {
            get
            {
                string custom = Environment.GetEnvironmentVariable("UPM_USER_CONFIG_FILE");
                if (!string.IsNullOrEmpty(custom)) return custom;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".upmconfig.toml");
            }
        }

        private static bool HasRegistryAuth(string registryUrl)
        {
            try
            {
                string path = UpmConfigPath;
                return File.Exists(path) && File.ReadAllText(path).Contains(registryUrl.Trim().TrimEnd('/'));
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Thêm scoped registry SE7EN vào manifest.json nếu chưa có, để Unity tìm được com.se7en.* trên registry.
        private bool EnsureScopedRegistry()
        {
            string manifestPath = ManifestPath;
            if (!File.Exists(manifestPath)) return false;

            string url = _registryUrl.Trim().TrimEnd('/');
            string content = File.ReadAllText(manifestPath);
            if (content.Contains($"\"{url}\"") || content.Contains($"\"{url}/\"")) return true;

            string entry =
                "    {\n" +
                $"      \"name\": \"{RegistryName}\",\n" +
                $"      \"url\": \"{url}\",\n" +
                "      \"scopes\": [\n" +
                $"        \"{RegistryScope}\"\n" +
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
            Debug.Log($"[Unity Core Package Hub] Đã thêm scoped registry {RegistryName} ({url}, scope {RegistryScope}) vào manifest.json");
            return true;
        }

        private bool PrepareSource(bool isPlugin)
        {
            if (isPlugin || _useGit) return true;
            if (EnsureScopedRegistry()) return true;
            Debug.LogError("[Unity Core Package Hub] ❌ Không thêm được scoped registry vào Packages/manifest.json");
            return false;
        }

        private void InstallPackage(PackageItemInfo pkg, bool isPlugin)
        {
            if (pkg == null || !PrepareSource(isPlugin)) return;
            InstallGitUrlDirectly(GetInstallTarget(pkg, isPlugin), pkg.DisplayName);
        }

        private void UpdatePackage(PackageItemInfo pkg, bool isPlugin)
        {
            if (pkg == null || !PrepareSource(isPlugin)) return;
            string target = GetInstallTarget(pkg, isPlugin);
            Debug.Log($"[Unity Core Package Hub] 🔄 Đang tải bản mới nhất cho: {pkg.DisplayName} ({DescribeInstallTarget(pkg, isPlugin)})...");
            InstallGitUrlDirectly(target, pkg.DisplayName);
        }

        private void UpdateAllInstalledPackages(List<PackageItemInfo> list)
        {
            if (list == null) return;
            bool isPlugin = list == _plugins;
            if (!PrepareSource(isPlugin)) return;

            var targets = new List<string>();
            foreach (var pkg in list)
            {
                if (pkg != null && pkg.IsInstalled)
                {
                    targets.Add(GetInstallTarget(pkg, isPlugin));
                }
            }

            if (targets.Count > 0)
            {
                StartBatch(targets, $"cập nhật {targets.Count} package");
            }
            else
            {
                EditorUtility.DisplayDialog("Thông báo", "Chưa có package nào được cài đặt để cập nhật.", "OK");
            }
        }

        // Cài/cập nhật nhiều package trong MỘT yêu cầu. Hàng đợi từng Client.Add sẽ đứt sau lần
        // reload domain đầu tiên, vì mỗi package cài xong là Unity biên dịch lại.
        private void StartBatch(List<string> targets, string label)
        {
            _currentProcessingName = label;
            _batchCount = targets.Count;
            Debug.Log($"[Unity Core Package Hub] 🔄 Bắt đầu {label}: {string.Join(", ", targets)}");
            _batchRequest = Client.AddAndRemove(targets.ToArray(), null);

            EditorApplication.update -= ProgressCallback;
            EditorApplication.update += ProgressCallback;
            Repaint();
        }

        private void InstallGitUrlDirectly(string gitUrl, string packageIdForLog = null)
        {
            if (string.IsNullOrEmpty(gitUrl)) return;
            string logTarget = string.IsNullOrEmpty(packageIdForLog) ? gitUrl : packageIdForLog;
            _currentProcessingName = logTarget;
            Debug.Log($"[Unity Core Package Hub] Installing/Updating {logTarget} from {gitUrl}");
            _addRequest = Client.Add(gitUrl.Trim());

            EditorApplication.update -= ProgressCallback;
            EditorApplication.update += ProgressCallback;
            Repaint();
        }

        private void UninstallPackage(PackageItemInfo pkg)
        {
            if (pkg == null) return;
            string idToRemove = !string.IsNullOrEmpty(pkg.PackageId) ? pkg.PackageId : pkg.CustomGitUrl;
            Debug.Log($"[Unity Core Package Hub] Removing {idToRemove}");
            _removeRequest = Client.Remove(idToRemove);

            EditorApplication.update -= ProgressCallback;
            EditorApplication.update += ProgressCallback;
        }

        private void InstallSelectedPackages(List<PackageItemInfo> list)
        {
            if (list == null) return;
            bool isPlugin = list == _plugins;
            if (!PrepareSource(isPlugin)) return;

            var targets = new List<string>();
            foreach (var pkg in list)
            {
                if (pkg != null && pkg.IsSelected && !pkg.IsInstalled)
                {
                    targets.Add(GetInstallTarget(pkg, isPlugin));
                }
            }
            if (targets.Count > 0) StartBatch(targets, $"cài {targets.Count} package");
        }

        private void ProgressCallback()
        {
            try
            {
                if (_addRequest != null && _addRequest.IsCompleted)
                {
                    if (_addRequest.Status == StatusCode.Success)
                    {
                        string pkgId = _addRequest.Result != null ? _addRequest.Result.packageId : _currentProcessingName;
                        Debug.Log($"[Unity Core Package Hub] ✅ Successfully updated/installed: {pkgId}");
                    }
                    else if (_addRequest.Status >= StatusCode.Failure)
                    {
                        string errorMsg = (_addRequest.Error != null && !string.IsNullOrEmpty(_addRequest.Error.message)) 
                            ? _addRequest.Error.message 
                            : "Unknown error";
                        Debug.LogError($"[Unity Core Package Hub] ❌ Update/Install failed: {errorMsg}");
                    }

                    _addRequest = null;
                    _currentProcessingName = "";
                    RefreshInstalledStatus();
                    Repaint();
                }

                if (_batchRequest != null && _batchRequest.IsCompleted)
                {
                    if (_batchRequest.Status == StatusCode.Success)
                    {
                        Debug.Log($"[Unity Core Package Hub] ✅ Đã xong {_currentProcessingName} ({_batchCount}).");
                    }
                    else if (_batchRequest.Status >= StatusCode.Failure)
                    {
                        string errorMsg = (_batchRequest.Error != null && !string.IsNullOrEmpty(_batchRequest.Error.message))
                            ? _batchRequest.Error.message
                            : "Unknown error";
                        Debug.LogError($"[Unity Core Package Hub] ❌ {_currentProcessingName} thất bại: {errorMsg}");
                    }

                    _batchRequest = null;
                    _currentProcessingName = "";
                    RefreshInstalledStatus();
                    Repaint();
                }

                if (_removeRequest != null && _removeRequest.IsCompleted)
                {
                    if (_removeRequest.Status == StatusCode.Success)
                    {
                        string removedName = !string.IsNullOrEmpty(_removeRequest.PackageIdOrName) 
                            ? _removeRequest.PackageIdOrName 
                            : "Package";
                        Debug.Log($"[Unity Core Package Hub] Successfully removed: {removedName}");
                    }
                    else if (_removeRequest.Status >= StatusCode.Failure)
                    {
                        string errorMsg = (_removeRequest.Error != null && !string.IsNullOrEmpty(_removeRequest.Error.message)) 
                            ? _removeRequest.Error.message 
                            : "Unknown error";
                        Debug.LogError($"[Unity Core Package Hub] Remove failed: {errorMsg}");
                    }

                    _removeRequest = null;
                    RefreshInstalledStatus();
                    Repaint();
                }

                if (_addRequest == null && _removeRequest == null && _batchRequest == null)
                {
                    EditorApplication.update -= ProgressCallback;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Unity Core Package Hub] Callback notice: {ex.Message}");
                _addRequest = null;
                _removeRequest = null;
                _batchRequest = null;
                _currentProcessingName = "";
                EditorApplication.update -= ProgressCallback;
            }
        }
    }
}
