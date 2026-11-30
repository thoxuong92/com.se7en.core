# Changelog

All notable changes to this package will be documented in this file.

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
