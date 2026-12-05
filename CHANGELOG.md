# Changelog

All notable changes to **Forever Translate** will be documented in this file.
This project follows [Semantic Versioning](https://semver.org/).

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
