# AnalogClock24 - Project Instructions

This is a **personal project**: a WPF desktop widget, not a corporate .NET/Blazor + Azure DevOps project.

**The parent `.claude/CLAUDE.md` template (one directory up, covering Azure DevOps/SonarQube/Figma/Blazor workflows) does NOT apply to this repo.** There is no work-item-driven workflow here, no Azure DevOps, no SonarQube, no Figma, no Telerik/Blazor. Ignore branch-naming rules like `Topics/US-*`, the mandatory post-implementation phases, and the manual-testing approval gate described there - none of that is relevant to a solo desktop app. Just work directly on the code.

## What this is

A frameless, always-on-top 24-hour analog clock widget for Windows. See `README.md` for feature details and project layout.

## Stack

- .NET (`net10.0-windows7.0`), WPF, `UseWPF`
- Single project (`AnalogClock24.csproj`), no solution-wide layering (no separate Business/DataAccess/Shared projects - everything lives in this one project)
- No external NuGet dependencies
- Nullable reference types enabled, implicit usings enabled

## Build & run

```
dotnet build
dotnet run
```

Windows only.

## Conventions already used in this codebase - keep following them

- File-scoped namespaces (`namespace AnalogClock24;`)
- `internal sealed record` for small immutable value types (see `ClockTheme`)
- Primary logic lives in `MainWindow.xaml.cs` as a single partial class; keep new UI behavior there unless it grows large enough to warrant splitting out (e.g. a new dialog gets its own `.xaml`/`.xaml.cs` pair, as `LocationDialog` does)
- Static helper classes for pure logic with no UI dependency (`SunCalculator`, `LocationProvider`)
- Comments are rare and only explain non-obvious WHY (e.g. the `WM_NCHITTEST` alpha=1 trick, the ipwho.is/ipapi.co fallback order) - don't add comments that restate what the code does
- Network calls (`LocationProvider`) fail soft: catch and return `null`/`false` rather than throwing, since this is a best-effort UI feature, not a critical path

## git

Solo project, no PR/branch workflow required. Commit directly. Keep commit messages short and in plain ASCII (no smart quotes/em dashes).

## ReferenceImages/

Contains design-reference photos of other 24-hour clocks and a brand color swatch (`TrinzicColors.png`) used as visual inspiration for the dial/theme design. These are not used at build or runtime - don't delete them, don't wire them into the app, they're just context for whoever (human or agent) is iterating on the look of the clock.

## Local `.claude/`

`.claude/review-checklist.md` has a short WPF/.NET-appropriate checklist for the built-in `/code-review` skill. It's intentionally much smaller than the corporate review checklist one directory up - there's no API/Blazor/SQL/SOLID-architecture-layer concerns here, just plain desktop-app C#.
