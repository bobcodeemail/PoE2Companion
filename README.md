# PoE2 Companion

A clean-room, local-first, privacy-respecting **Path of Exile 2** desktop overlay & crafting companion built with C# / .NET 10 WPF.

- **Zero Discord integration**
- **Zero telemetry or device fingerprinting**
- **Zero game memory access** — reads only clipboard (`Ctrl+C`), `Client.txt`, public APIs (`pathofexile.com`, `poe.ninja`, `poe2db.tw`), and optional screen capture for offline Windows WinRT OCR / OpenCV.

## Features
- **Interactive Price Checker** (`Ctrl+D` floating overlay + main tab): live GGG Trade2 API stat resolution, toggleable modifiers, editable Min/Max roll bounds, roll tolerance presets (`100%` / `85%` / `70%` / `Any Roll`), and broad class vs. exact base search.
- **Crafting Preview (`poe2db.tw/us/Modifiers`)**: 14-group item base picker + side-by-side Prefix/Suffix breakdown separated by currency (`Base`, `Thrud's Might`, `Desecrated Modifiers`, `Essence`, `Perfect Essence / Alloy`, `Corrupted`), expandable tier weights & odds, and local caching.
- **Crafting Simulator**: pick existing Prefixes & Suffixes on a virtual item, watch remaining currency outcomes & 3P/3S slot odds recalculate live, and test `Exalt`, `Greater/Perfect Exalt`, `Chaos`, `Annul`, and `Desecrate (3-Pick)`.
- **Well of Souls (OCR)** (`Alt+U`): Desecration Bone (`Gnawed` / `Preserved` / `Ancient`) + Item Level + Omen pool odds & offline WinRT OCR reveal scanner.
- **Ritual (OpenCV)** (`Alt+R`): local OpenCV multi-scale icon template matching ranked by live `poe.ninja` currency values.
- **Regex Builder & Speedrun Timer**: PoE 2 250-char regex builder with SQLite presets + automatic `Client.txt` zone split tracker.
- **Live Theme Switcher**: `Velvet Sunset`, `Antigravity` (matte black/grey), `Wraeclast Obsidian`, and `Abyssal Emerald` (persisted to SQLite).

## Build & Run
```powershell
dotnet test PoE2Companion.sln
dotnet run --project src/PoE2Companion.App/PoE2Companion.App.csproj
```
