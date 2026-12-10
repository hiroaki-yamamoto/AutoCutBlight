# AutoCutBlight

> [!NOTE]
> This mod is developed with AI-assisted coding support (with code
> contributions assisted by Gemini).

## Overview

In RimWorld, nothing tests a colony's sanity quite like blight. Your
devilstrand is finally at 95% growth, your rice fields are supposed to carry
everyone through winter, and then a single infected stalk appears—while your
best planter is halfway across the map hauling a single chunk of limestone
or having a breakdown because they ate without a table. Blink for two
in-game hours, and half your harvest is gone.

**AutoCutBlight** takes that micromanagement off your plate. Whenever blight
strikes a growing zone or plant-growing facility where auto-cutting is
enabled, the mod waits for your configured delay and automatically marks the
infected plants for cutting. Your colonists can then chop down the blight
and get straight back to replanting, without you having to babysit every
sprout.

## Features

- **Automatic Blight Designation**: Automatically adds a cut designation to
  blighted plants once the configured delay after blight appears has
  elapsed, allowing pawns to cut them and replant using standard sowing
  behavior.
- **Per-Zone and Per-Facility Toggle**: Adds an **Auto-cut blight** toggle
  button (enabled by default) to:
  - Growing zones
  - Hydroponics basins
  - Plant pots and bonsai pots
  - Mod-added plant-growing buildings
- **Multi-Selection Support**: Select multiple growing zones and/or
  plant-growing buildings at once and toggle them all together.
- **Configurable Mod Options**:
  - **Cut Delay (ticks)**: Set the wait time from `10` to `180,000` ticks
    (default: `10` ticks; `2,500` ticks = 1 in-game hour, up to 72 hours /
    3 in-game days) using a numeric input field.
  - **Auto-Cut Notifications**: Toggle in-game notification messages when
    blighted plants are marked for cutting (enabled by default). Clicking
    the notification jumps to the marked plants.
- **Save-Safe Persistence**: Zone/facility toggle states and pending blight
  timers are saved with your colony. Newly built zones/facilities and
  pre-existing saves default to **ON**.
- **Localized UI**: Includes translations for English (default fallback),
  Japanese, Traditional Chinese, and Korean.

## Requirements & Compatibility

- **RimWorld**: `1.7`
- **Dependencies**:
  - [Harmony](https://github.com/pardeike/HarmonyRimWorld/releases/latest)
    (`brrainz.harmony`) — must be loaded **before** `AutoCutBlight`.

## Installation & Usage

1. Install **Harmony** and **AutoCutBlight** in your RimWorld `Mods`
   folder (or subscribe via Steam Workshop if applicable).
2. In the in-game Mods menu, enable both mods and place **Harmony** above
   **AutoCutBlight** in the load order.
3. Load an existing save or start a new colony:
   - Auto-cutting is **ON** by default for all growing zones and
     plant-growing buildings.
   - Select any zone or growing facility and click **Auto-cut blight** in
     the command bar to toggle it on or off.
4. To adjust the cut delay or notification settings, go to
   **Options -> Mod Options -> AutoCutBlight**.

## Contributing

Contributions are very welcome! Please submit **Pull Requests** directly
rather than opening **Issues**—whether you are fixing a bug, improving
compatibility, or adding a translation.

If you plan to modify the C# source code, you can verify changes with the
included .NET 10.0 test suite:

```sh
dotnet restore
dotnet test --no-restore -c Debug
```

## License

This project is licensed under the MIT License. See [LICENSE.md](LICENSE.md)
for details.
