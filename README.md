# AnalogClock24

A frameless, always-on-top 24-hour analog clock widget for the Windows desktop. Personal project - not affiliated with any employer or corporate repo.

Repo: https://github.com/biged220/AnalogClock24

## What it is

A single borderless WPF window styled like a watch face, showing a full 24-hour day on one dial instead of the usual 12. Drag it anywhere, resize it from any edge, right-click for options.

Features:
- **24-hour dial** with configurable major/semi tick marks (hours, 30/15/10-minute graduations, etc.)
- **Daylight arc** around the rim showing sunrise-to-sunset for a location, computed locally (no key/API dependency beyond free geocoding/IP-lookup endpoints)
- **Solar noon pip** on the daylight arc marking true solar noon, styled by whether the sun reaches 45 degrees of elevation that day - hover it for a tooltip with the peak elevation/time and the span spent at or above 45 degrees
- **Location picker** - auto-detect via IP, search by city, or enter lat/long directly
- **Date complication** (day-of-month readout)
- **Hour-hand-only mode** for a minimal single-hand look
- **Top-of-dial** choice (midnight or noon at 12 o'clock position)
- Two built-in color themes (`Trinzic`, `KBR`), swappable from the context menu

Right-click the clock face for the full options menu. Left-click-drag moves the window.

## Tech stack

- .NET (`net10.0-windows7.0`), WPF (`UseWPF`)
- No external NuGet packages - sunrise/sunset math (`SunCalculator.cs`) and geolocation (`LocationProvider.cs`, using endpoints configured in `LocationEndpoints.json`) are hand-rolled
- Single project, no solution-spanning layers (there's no API/DataAccess/Shared split here - it's one small WPF app)

## Build & run

```
dotnet build
dotnet run
```

Windows only (WPF). Requires the .NET SDK matching the `TargetFramework` in `AnalogClock24.csproj`.

## Project layout

```
AnalogClock24/
├── App.xaml(.cs)              # App entry point
├── MainWindow.xaml(.cs)       # The clock window: dial drawing, hands, context menu, drag/resize
├── LocationDialog.xaml(.cs)   # "Set location" dialog
├── LocationProvider.cs        # IP geolocation + city geocoding
├── LocationEndpoints.json     # Configured geolocation and geocoding API endpoints
├── SunCalculator.cs           # Sunrise/sunset calculation
├── Themes/                    # Trinzic.xaml, KBR.xaml - ResourceDictionary of named brushes per theme
└── ReferenceImages/           # Design reference photos/screenshots used as inspiration - not used at build/runtime
```

## ReferenceImages

Reference photos of other 24-hour watches/clocks (`Slow24.jpg`, `bottaUno24.jpg`) and a brand color reference (`TrinzicColors.png`) used as design inspiration when building the dial and themes. Kept in the repo so an agent (or future me) has visual context for "what this should look like" without needing it re-explained.

## Future enhancements

- Drop shadows on the hands, for a more three-dimensional look.
