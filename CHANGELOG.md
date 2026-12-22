# Changelog

All notable changes to **Forever Translate** will be documented in this file.
This project follows [Semantic Versioning](https://semver.org/).

## [2.3.5] - 2026-12-23
### Changed & Fixed
- **100% Untouched Native WoW Chat:** Removed `ChatTranslateLink.lua` (`[TR]` chat prefix and `SetItemRef` / `ChatFrame_AddMessageEventFilter` hooks) so WoW's built-in chat remains completely original and native profession/item links work without interference.

## [2.3.4] - 2026-12-14
### Fixed & Added
- **Fixed Turkish/Unicode Windows Username Crash (`FTZ_OfflineEngine.exe` v4):** Fixed `SentencePieceProcessor` and `CTranslate2` C++ ANSI path crashes on Windows accounts with non-ASCII characters (e.g. `Çağrı`, `Ömer`, `Şahin`, `İbrahim`) by loading SentencePiece from Unicode byte streams in RAM and loading CTranslate2 via `SetCurrentDirectoryW` + `"."` relative ASCII paths.
- **Bundled VC++ 2022 Runtime DLLs:** Embedded `msvcp140*.dll`, `vcruntime140*.dll`, `vcomp140.dll`, and `concrt140.dll` inside `FTZ_OfflineEngine.exe` so fresh PCs need zero redistributable installs.
- **8-Step System Diagnostics & Auto-Repair Modal (`Sistem Kontrol`):** Added an interactive step-by-step health check modal (`Sistem Kontrol` header button + tray menu + in-game `/ftr kontrol`) with live `stderr` error capture, one-click `Otomatik Onar`, and one-click `Raporu Kopyala`.
- **Automatic Engine v3 → v4 Self-Upgrade:** Automatically upgrades older `FTZ_OfflineEngine.exe` builds to v4 on startup.

## [2.3.3] - 2026-12-14
### Fixed
- **Eliminated `.NET Framework` Unhandled Exception on Update:** Wrapped directory creation, cross-thread UI reads, and `SafeUI` callbacks in `ForeverHub_Updater.exe` and `ForeverTranslateZ.exe` with thread-safe guards, explicit `UnauthorizedAccessException` handling for `Program Files (x86)`, and global `Application.ThreadException` / `AppDomain.UnhandledException` handlers.
- **Antivirus-Safe Self-Update:** Replaced `%TEMP%\swap.bat` execution with direct `cmd.exe` invocation inside a guarded UI callback so Windows Defender / SmartScreen script blocks never crash the updater.

## [2.3.2] - 2026-12-14
### Fixed & Added
- **Self-Healing Auto-Setup inside `ForeverTranslateZ.exe`:** On startup, if `FTZ_OfflineEngine.exe`, HD `tc-big` models (`en_tr_big` / `tr_en_big`), or the WoW `ForeverTranslateZ` addon are missing (e.g. after updating via an older updater or sharing the `.exe` directly), `ForeverTranslateZ.exe` now automatically downloads and installs them with live `%` progress in the overlay and log.
- **Any-Drive WoW Auto-Detection:** Detects the live running `Wow.exe` path (`C:`, `D:`, `E:`, or custom folders) via `QueryFullProcessImageName` for automatic AddOns installation and chat log fallback.
- **Hub Updater Progress & Regex Fix:** `ForeverHub_Updater.exe` now displays live `%` download progress for the 208 MB model packages and matches the addon `.zip` specifically by addon folder name.

## [2.3.1] - 2026-12-13
### Improved
- **WoW-Native Translucent Chat Overlay:** Redesigned the live Turkish chat overlay with obsidian dark glass (`#06070A`), warm bronze/gold borders, slim WoW-style gold-underlined tabs, authentic Blizzard channel colors, and `60%` default resting opacity that smoothly brightens on hover.
- **Configurable Opacity Setting:** Added a persistent `Saydamlık` (`%45 / %60 / %75 / %90`) selector in the main settings window.

## [2.3.0] - 2026-12-13
### Added & Improved
- **High-Quality Offline Neural Models (`OPUS-MT tc-big`):** Upgraded `FTZ_OfflineEngine.exe` (v3) to prefer Helsinki-NLP `opus-mt-tc-big-en-tr` & `opus-mt-tc-big-tr-en` (`int8`, beam=4, hallucination & repetition guards, sentence splitting, ALL-CAPS normalization) with automatic fallback to Argos models.
- **Zone-Change Burst & Backlog Fix:** Disabled `WoWChatLog.txt` replay bursts whenever real-time `PixelBridge` is active (advances cursor silently), eliminating old-message floods and NPC/addon spam on loading screens.
- **Priority Bounded Translation Queue:** Replaced unbounded `ThreadPool` fan-out with a single bounded priority worker (`Parti`/`Raid`/`Guild`/`Whisper` high priority, `Say`/`Yell`/public low priority) so chat never stalls or replays backlogs.
- **Addon Bridge Hardening (`Bridge.lua` & `Core.lua`):** Added high/low priority queues, filtered out own messages, addon spam (`[APR]`, `Questie`, `DBM`, `Map Pin Location`, `{rt1}`, `|A:...|a`), and added `/ftr test` for instant bridge verification.
- **Expanded WoW Jargon & Noise Filtering:** Added extensive WoW acronym expansion (`oom`, `lfg`, `lfm`, `lfw`, `brb`, `omw`, `gtg`, `sry`, `ty`, `np`, `ofc`, `idk`, `rdy`, `inv`, `rez`, `mb`, etc.) and skipped non-translatable noise (`haha`, `lol`, `ggs`, etc.).
- **Hub Updater & CI Pipeline:** `ForeverHub_Updater.exe` and `.github/workflows/release.yml` now build, package, and auto-download `FTZ_Models_en_tr_big.zip` and `FTZ_Models_tr_en_big.zip` directly from GitHub Releases.

## [2.2.1] - 2026-12-13
### Fixed
- Eliminated continuous chat overlay flicker/refresh by replacing per-message `rtb.Clear()` + `Redraw()` after 60 lines with `WM_SETREDRAW`-guarded updates and batched trimming (trim at 140 → 100 entries).
- Preserved manual scroll position when reading older messages in the live chat overlay (auto-scrolls only when already near the bottom).
- Unified thread-safe 60-second message deduplication (`sender|message`) between real-time `PixelBridge` and `WoWChatLog.txt` to prevent duplicate message bursts on log flush.

## [2.2.0] - 2026-12-06
### Added & Changed
- **100% Offline, Quota-Free Local Translation Engine (`FTZ_OfflineEngine.exe`):** Replaced rate-limited online free endpoints with a standalone PyInstaller-bundled CTranslate2 + SentencePiece CPU `int8` neural translation worker (zero API keys, zero daily limits, zero internet dependency after one-time setup, zero Python required on user PCs).
- **One-Click Model & Engine Setup in `ForeverHub_Updater.exe`:** Automatically downloads `FTZ_OfflineEngine.exe` from GitHub Releases and open-source Argos `tr_en` & `en_tr` models (~90 MB total) into `%LOCALAPPDATA%\ForeverTranslateZ\` once per PC.
- **Pre-warmed Worker & Low Latency:** `ForeverTranslateZ.exe` pre-warms `FTZ_OfflineEngine.exe` at startup for ~80–100 ms EN ↔ TR translations with WoW jargon preprocessing and LRU caching.
- **GitHub Actions Release Pipeline:** Automatically builds and attaches `FTZ_OfflineEngine.exe` alongside `ForeverTranslateZ.exe`, `ForeverHub_Updater.exe`, and the addon ZIP.

## [2.1.2] - 2026-12-05
### Fixed & Added
- Embedded custom multi-size **`FTZ`** Win32 icon (`tools/ftz.ico`) into both `ForeverTranslateZ.exe` and `ForeverHub_Updater.exe`.
- Fixed `ForeverHub_Updater.exe` skipping `ForeverTranslateZ.exe` download and Desktop shortcut when clicked before GitHub API check finishes (added direct fallback download URL).
- Desktop shortcut `ForeverTranslateZ.lnk` now displays the crisp **`FTZ`** icon.

## [2.1.1] - 2026-12-05
### Added
- `ForeverHub_Updater.exe` now installs `ForeverTranslateZ.exe` to `%LOCALAPPDATA%\ForeverTranslateZ\` and automatically creates a `ForeverTranslateZ.lnk` shortcut on the Desktop for easy access (and cleans it up on uninstall).

## [2.1.0] - 2026-12-05
### Added
- Standalone ~55 KB native Windows `.exe` (`tools/ForeverTranslateApp.cs`, zero external dependencies).
- Real-time Protocol v2 visual bridge (`Bridge.lua` + `PixelBridgeWatcher`) for instant (<0.4s) incoming chat translation without `WoWChatLog.txt` flush delays.
- 4-tab clickable overlay (`Tümü | Genel | Parti | Whisper`, `Alt+1..4`) with always-clickable tabs, right-edge scrollbar, `▲`/`▼` scroll buttons, always-draggable header, and bottom-right resize grip.
- Automatic WoW-only foreground visibility (hides automatically on Alt+Tab or switching windows).
- Clickable taint-free `[TR]` hyperlink (`ChatTranslateLink.lua`) + `Alt+R` (EN->TR) and `Alt+T` / `Ctrl+T` / `F9` (TR->EN) hotkeys.
- Built-in GitHub Releases auto-updater (updates both addon and `.exe` with user confirmation) and addon/app version mismatch warning.
- GitHub Actions release pipeline (`.github/workflows/release.yml`) producing WowUp-compatible addon ZIP and Windows `.exe`.
