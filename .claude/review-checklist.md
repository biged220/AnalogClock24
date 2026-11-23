# Review Checklist - AnalogClock24

Project-specific notes for reviewing changes to this WPF desktop widget. This is deliberately short: it's a single-project solo app with no API layer, no database, no Blazor/React, so most of a typical enterprise checklist doesn't apply.

## WPF / UI

- [ ] New UI elements added to `RootCanvas` are cleaned up in `Build()` (which calls `RootCanvas.Children.Clear()`) rather than accumulating across rebuilds
- [ ] `DispatcherTimer` callbacks stay cheap - `Tick()` runs every 50ms, so avoid allocations or layout-heavy work in the hot path
- [ ] New brushes/colors come from the active `ClockTheme`, not hardcoded `Color.FromRgb` calls scattered in drawing code
- [ ] Context menu items follow the existing pattern (`IsCheckable`, closures capturing a local copy of the loop variable, `.Also(...)` for inline event wiring)
- [ ] Anything added to the always-on-top frameless window still respects the manual hit-testing in `WndProc` (edge resize) and `DragMove()` (title-less drag) - don't reintroduce a native window chrome assumption

## C# / .NET

- [ ] Nullable reference types respected (no new `null!` suppressions without a reason)
- [ ] `async void` only for UI event handlers, never for anything else
- [ ] New network calls (geolocation, geocoding, etc.) fail soft - catch and return `null`, matching `LocationProvider`'s existing pattern, rather than letting an exception surface to the UI
- [ ] File-scoped namespaces, records for immutable value types, static classes for pure logic - match existing style

## Security (narrow scope - this app makes outbound HTTP calls only)

- [ ] User-entered text (city/state/country, lat/long) is validated before use, not concatenated into a URL unescaped (`Uri.EscapeDataString` is already used in `LocationProvider.TryGeocodeAsync` - keep doing that for new query params)
- [ ] No new secrets/API keys introduced (the app currently only calls free, keyless endpoints)

## Not applicable here

SOLID "layer" architecture review (Manager/Repository/UoW), SQL review, Blazor component review, React/TypeScript review, OWASP API checklist, SonarQube gates - none of that applies to this project. Don't force it.
