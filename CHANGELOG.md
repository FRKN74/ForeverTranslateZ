# Changelog

All notable changes to **Forever Translate** will be documented in this file.
This project follows [Semantic Versioning](https://semver.org/).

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
