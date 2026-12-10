---
id: requirements
title: Requirements Definition Memo
---

# Overview
This project aims to create a RimWorld mod that enables automatic cutting of
blight occurring on plants in growing zones, etc.

# Non-Functional Requirements
- Settings screen in Mod Options. Present these components to the user:
  - Delay from blight occurrence until marking for cutting (in-game ticks):
    - Display the number of elapsed ticks per in-game hour as text.
    - Provide as a numeric input rather than a slider, in units of in-game
      ticks.
    - Minimum value is 10; maximum value is 180,000.
    - Default value is 10.
    - Display the valid range, default value, and current setting converted
      to in-game hours below the input.
  - Checkbox to toggle notification messages when blight auto-cutting is
    marked:
    - Defaults to ON.
- Command palette button to toggle blight auto-cutting ON/OFF:
  - Defaults to ON.
  - Place this button on the following zones/objects:
    - Growing zones
    - Hydroponics basins
    - Bonsai pots or plant pots capable of growing plants
    - Mod-added buildings that the base game recognizes as plant-growing
      facilities
- Language definition files. Supported languages are as follows
  (falling back to English when a language file or key is missing):
  - English
  - Japanese
  - Taiwanese (Traditional Chinese)
  - Korean

# Functional Requirements
- After a plant becomes infected with blight and the wait time configured in
  Mod Options (in ticks) has elapsed, mark the blighted plants for cutting in
  growing zones and growing facilities where blight auto-cutting is ON
  (replacing any existing harvest designation and avoiding duplicate cut
  designations), so that pawns cut the marked plants and replant them.
- Track blight occurrence times across toggles and re-evaluate deferred blights
  periodically or immediately when a zone/facility is toggled ON, so overdue
  blighted plants are marked right away.
- Save and restore both the command palette toggle state and pending blight
  occurrence timers in save data.
- When multiple zones and/or facilities are selected and the command palette
  added by this mod is toggled ON/OFF, apply a uniform target state to all
  selected targets (OFF only if all are ON; otherwise ON).
- When the Mod Options notification checkbox is ON, display a batched in-game
  message with look targets indicating that blight auto-cutting is being
  performed at the timing when blighted plants are marked for auto-cutting.
