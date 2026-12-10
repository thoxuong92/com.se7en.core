# Changelog

All notable changes to this package will be documented in this file.

## [1.2.0] - 2026-12-10
### Added
- Diagnostics commands over adb: while diagnostics mode is on, the game reads the system property `debug.se7en_cmd` every half second and runs the command when the value changes (`adb shell setprop debug.se7en_cmd "'7 show inter'"`; the leading number is the command id). Output lines are `[SE7EN-DIAG] Cmd | #<id> <key> = <value>`, framed by `received` and `done`. A value left in the property from an earlier launch is not run again.
- Built-in commands: `ads` (state and block reason of every ad type), `show <inter|rewarded|aoa|banner|mrec> [placement]` (ignores cooldowns, reports `displayed` / `failed: <reason>` / `closed`), `hide <banner|mrec>`, `report`, `help`.
- `DiagnosticsMode.RegisterCommand(name, help, handler)` and `DiagnosticsMode.RunCommand(line)` for packages and games to add and run their own commands.

## [1.1.0] - 2026-12-01
Existing game code and existing providers compile and run unchanged. The new API is added beside the old one: providers opt in through new interfaces (`IAdsServiceExtended`, `IRemoteConfigFetchStatus`, `IAnalyticsProviderReadiness`, `IAnalyticsCollectionControl`).

### Fixed
- `AdsService.Register` and `RemoteConfigService.Register` called `provider.Initialize()` and then `ServiceRegistry.Register`, which called it again, so every provider had to guard against a second init. `ServiceRegistry.Register` is now the only place that calls `Initialize()`. Replacing a provider logs a warning that names both providers, and the old provider's `Shutdown()` runs once (it ran twice). `ServiceRegistry.Register` also kept the replaced service in its shutdown list and never added the new one; it now swaps them.
- `RemoteConfigService.IsFetched` is `true` after a failed fetch too, and nothing said whether a value came from the server. `IsFetched` keeps its meaning ("the fetch attempt finished, `GetValue` is usable"); new `LastFetchSucceeded`, `OnFetchCompleted` and `TryGetRemoteValue(key, out value)` (returns `true` only for a value that came from the server) let the game take its fallback branch.
- `MaxRewardedPerDay` was compared with `SessionRewardedCount`, so restarting the app reset the cap. The count is now kept per device-local day in PlayerPrefs (`AdsService.RewardedCountToday`). `SessionRewardedCount` still counts the session.
- `TryShowInterstitial` and `TryShowAppOpen` recorded the show time and increased the session count before the ad was shown, so an ad that failed to display still started the cooldown. With a provider that implements `IAdsServiceExtended` they are now recorded when the ad is displayed, and the cooldown runs from the moment it closes.
- `AnalyticsService.LogEvent` passed invalid names through, and Firebase drops such events silently. Event, parameter and user-property names are now sanitized (letters, digits and `_`, starting with a letter, 40 characters at most) with one warning per changed name. Turn off with `AnalyticsService.SanitizeNames = false`.
- `AnalyticsService.SetUserProperty` / `SetUserId` did not catch provider exceptions, so one failing provider stopped the loop.
- The provider lists of `AnalyticsService` and `TrackingService`, the `ServiceRegistry` and the active providers of `AdsService` / `RemoteConfigService` are static and were not reset when domain reload is disabled: the second Play registered every provider again, and events and ad revenue were sent twice in the Editor. They are reset at `SubsystemRegistration`.
- The built-in mock ads provider (used when no ads package is installed) granted the rewarded reward in release builds. It now simulates ads only in the Editor and in development builds; in a release build every `CanShow*` is `false` and `ShowRewarded` returns `false`.

### Added
- Ads: `AdShowFailReason` and overloads `ShowInterstitial` / `TryShowInterstitial` / `ShowRewarded` / `ShowAppOpen` / `TryShowAppOpen(placement, callback, onFailed, onDisplayed)`. `onFailed(reason)` runs right before the usual callback when no ad was shown (`AdsDisabled`, `RemoveAds`, `NotInitialized`, `NotReady`, `NoInternet`, `AlreadyShowing`, `Cooldown`, `DailyCapReached`, `DisplayFailed`, `NotSupported`). The usual callback is still called exactly once in every case.
- Ads: `AdsService.GetAdState(AdType)` (`Disabled` / `Loading` / `Ready` / `Showing`) and `GetBlockReason(AdType)` for UI, `IsFullscreenAdShowing` (a second fullscreen ad is refused with `AlreadyShowing`), and events `OnAdDisplayed`, `OnAdClicked`, `OnAdClosed`, `OnAdShowFailed`.
- Ads: MREC through `AdsService.ShowMrec(placement, position)` / `HideMrec()` / `CanShowMrec` / `IsMrecShowing` / `OnMrecVisibilityChanged`, and `AdsSettings.IsMrecEnabled`. `SetRemoveAds(true)` hides the MREC as well as the banner.
- Ads: `AdsService.ShowBanner(placement, BannerOptions)` (`Collapsible`, `Adaptive`, `BackgroundColor`); a provider ignores the options it does not support.
- Ads: `AdsService` sends `show_interstitial_ads`, `show_rewarded_ads`, `show_aoa_ads` and their `_success` / `_click` variants through `AnalyticsService`, each with a `placement` parameter (names from the SE7EN Event tracking sheet, changeable in `AdEventNames`). The base event is sent when a show call passes the game's own rules (settings, cooldown, daily cap), also when no ad is loaded; `_success` when the ad is displayed; `_click` on a click. **A game that already sends these events itself must set `AdsService.Settings.LogAdEvents = false`, or stop sending them.** Nothing is sent for the built-in mock provider.
- `IAdsServiceExtended` for ads providers: `ShowFullscreen(type, placement, AdShowListener)`, `GetAdState`, MREC, banner options, `AdViewClicked`. A provider that only implements `IAdsService` keeps working: its ads count as displayed when the show call is made, and MREC reports `NotSupported`.
- Analytics: a queue for providers that are not ready yet (`IAnalyticsProviderReadiness.IsReady`, `AnalyticsService.FlushPending()`, at most `MaxPendingCalls` = 500 calls), `AnalyticsService.Enabled` for consent (drops every call while `false` and tells providers that implement `IAnalyticsCollectionControl`), `RemoveProvider(provider)` / `RemoveProvider(name)`, `HasProvider`, `Contains`. `TrackingService.RemoveProvider` / `Contains` too. A provider registered in both services is shut down only when it leaves the second one.
- Diagnostics mode for testers, `Unity.Core.Logging.DiagnosticsMode`, switched on at launch without a rebuild and also on release builds (where `AppLogger` output is compiled out): `adb shell am start -n <package>/com.unity3d.player.UnityPlayerGameActivity -e se7en_debug 1`, or `adb shell setprop debug.se7en_debug 1`, or the command-line argument `-se7en_debug`, or `DiagnosticsMode.SetEnabled(true)`. While on, every line is logged with the prefix `[SE7EN-DIAG]`: a report per package (app and device, declared version of each SE7EN package, ads provider and state), every analytics event with its parameters and the providers it goes to, every ad revenue report with all its fields, every `TrackEvent`, every ad show request with its outcome or failure reason, and remote config fetch results. Packages add their own sections with `RegisterSection` / `PrintSection`; `GetLaunchArg` / `GetLaunchFlag` read any other launch argument the same way; `PrintReport()` prints everything again.
- `[assembly: Se7enPackage(name, version)]` declares a package version in code so the report can print it on a device. The core Editor warns when it differs from `package.json`.
- `Unity.Core.Helpers.FlatJson`: reads and writes the top-level keys of a JSON object (`Parse`, `Get`, `GetRaw`, `GetList`, `Set`, `SetRaw`, `Serialize`) without touching nested data. Used by the Adjust and Firebase packages for `Info*.json`, `RemoteConfig*.json` and the remote config cache.

## [1.0.11] - 2026-11-30
### Changed
- First version signed with the Se7en Game Studio Unity Cloud organization (UPM CLI `upm pack` in the `Publish UPM` workflow), so Unity 6.3+ no longer shows "Signature: Missing" for this package.

## [1.0.10] - 2026-11-30
### Changed
- `author.name` is now `SE7EN` (was `joukyuu`), so Unity Package Manager lists the package under "Packages - SE7EN".

## [1.0.9] - 2026-11-30
### Changed
- Removing `com.se7en.firebase` now also offers Firebase Crashlytics, marked "(tuỳ chọn)". Plugin entries have a new `optionalFor` list: packages that can use the SDK without requiring it. The Hub never reports such an SDK as missing, but offers it for removal together with its package.

### Fixed
- Tab **Plugins**: an SDK that is installed only because another package depends on it (for example Firebase App when only Crashlytics is left) shows "do <package> cần" instead of **Remove** / **Update**. Unity cannot remove or update such a package on its own, so the old buttons failed.
- The log line for a remove-only batch no longer prints an empty install list.

## [1.0.8] - 2026-11-30
### Added
- Package Manager Hub: removing a package now asks whether to also remove the SDKs that only that package needs (SDKs listed in `manifest.json` whose `requiredBy` packages are no longer installed, for example Firebase App / Analytics / Remote Config when removing `com.se7en.firebase`). Choices: **Gỡ cả SDK** removes the package and those SDKs in one `Client.AddAndRemove` request, **Chỉ gỡ package** removes only the package, **Huỷ** does nothing. Optional SDKs (Crashlytics), SDKs another installed package still needs (EDM4U) and bundled SDKs (Adjust, AppsFlyer) are never offered.

## [1.0.7] - 2026-11-30
### Added
- Package Manager Hub, tab **Plugins**: Firebase Crashlytics (`com.google.firebase.crashlytics`, SE7EN registry). It is optional: no `com.se7en.*` package needs it, so the Hub never reports it as missing.

## [1.0.6] - 2026-11-30
### Changed
- Package Manager Hub, tab **Plugins**: each SDK takes one row (status ✓ / ⚠ / –, version, button). The package id, source, the packages that need it and the note moved into the tooltip on the SDK name. The header is one line with **Kiểm tra lại**; the n8n webhook field is gone (the URL stays in EditorPrefs `Se7en.PackageHub.VersionsUrl`).

### Removed
- The "Cài Plugin Khác Từ Git URL" form.

## [1.0.5] - 2026-11-30
### Changed
- Package Manager Hub, tab **Plugins**: lists the native SDKs the `com.se7en.*` packages need (EDM4U, AppLovin MAX, Firebase App / Analytics / Remote Config, and the Adjust / AppsFlyer SDKs bundled in their packages) with installed and latest versions. Latest versions come from the n8n workflow "SE7EN Packages · Kiểm tra version SDK" (webhook `https://n8n.se7engames.com/webhook/se7en-plugin-versions`), with a built-in list when n8n is unreachable.
- The Hub warns when an installed package is missing its SDK; **Install / Update** add the SDK's own scoped registry (AppLovin, OpenUPM, or SE7EN for Firebase) to `manifest.json`, or the missing scopes to an existing entry.

### Fixed
- Removed the AppLovin MAX entry that installed from `https://github.com/AppLovin/AppLovin-MAX-Unity-Plugin.git`; that repository has no `package.json` at its root, so the install always failed. AppLovin MAX now installs from `https://unity.packages.applovin.com/`.

## [1.0.4] - 2026-11-30
### Fixed
- Package Manager Hub no longer logs a false "Remove failed: Unknown error" when installing or reloading a package. The window's `AddRequest`/`RemoveRequest` fields were serialized across domain reloads, so a null field came back as an empty request that looked failed; they are now `[NonSerialized]`.

### Changed
- **Install Selected** and **Update All** install all packages in a single `Client.AddAndRemove` request. The previous one-by-one queue was lost after the first domain reload, so some selected packages were skipped.
- Install, Reload and Remove buttons are disabled while an operation is running.

## [1.0.3] - 2026-11-30
### Changed
- Package Manager Hub installs, reloads and updates `com.se7en.*` packages from the SE7EN UPM registry `https://upm.se7engames.com`, adding the `SE7EN` scoped registry (scope `com.se7en`) to `Packages/manifest.json` when missing. Git is an opt-in fallback.
- Each package row shows the version and source Unity is actually using.
- The Hub warns when `.upmconfig.toml` has no token for the registry.

### Fixed
- Added `.meta` files for 20 files and folders (`Splash.cs`, `SafeArea.cs`, `SecurePlayerPrefs.cs`, `Runtime/Extensions`, ...) that Unity ignored when the package was installed from a registry or Git. `Splash.cs.meta` keeps the GUID referenced by the Splash sample scene.

## [1.0.2] - 2026-11-30
### Changed
- GitHub repositories renamed from `com.unity.*` to `com.se7en.*`. The Hub installs sub-packages from the new repositories; `HelpURL`, README and `package.json` point to the new names.

## [1.0.1] - 2026-11-30
### Changed
- Package renamed from `com.unity.core` to `com.se7en.core`. Unity reserves the `com.unity` prefix, and a `com.unity` scope on a private registry would shadow Unity's own packages. The Hub lists sub-packages as `com.se7en.*`.
- README documents installing from the SE7EN UPM registry.
- The `Publish UPM` workflow publishes every new version pushed to `main`.

## [1.0.0] - 2026-11-30
### Added
- First version published to the SE7EN UPM registry, as `com.se7en.core`.
