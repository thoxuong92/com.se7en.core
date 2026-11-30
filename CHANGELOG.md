# Changelog

All notable changes to this package will be documented in this file.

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
