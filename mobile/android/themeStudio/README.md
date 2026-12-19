# Zurvan Theme Studio for Android

Standalone Android port of the Windows Forms Theme Studio in `tools/Zurvan.ThemeStudio`.

- Native Kotlin + Jetpack Compose application; separate package: `com.bdfr.zurvan.themestudio`.
- Edits the same 13 palette keys and seven base presets.
- Includes HSV colour wheel, brightness control, colour harmony suggestions, platform/layout selection, multi-wallpaper selection and rotation mode.
- Live calendar preview for desktop and mobile targets.
- Reads and writes the shared `zurvan-android-theme` schema v1 JSON/ZIP format used by Windows Theme Studio.
- ZIP image paths follow the Windows editor convention: `wallpapers/background-001.<ext>`.

Build from the repository root:

```bash
gradle -p mobile/android :themeStudio:assembleDebug
```

The Android interface is adapted to touch and narrow screens rather than copying the Windows two-pane layout pixel-for-pixel. Theme data, palette keys and interchange format remain shared.
