# Changelog – Limit Changer

## 1.0.8
- Fixed: with **TM:PE** in full mode, "Array index is out of range" simulation errors (ExtVehicleManager, CustomPathFind) and "Traffic Manager detected an error while loading saved data". Depending on mod load order, TM:PE could create its vehicle/citizen/lane tables before Limit Changer raised the limits, so they stayed at the old size. Limit Changer now resizes those TM:PE tables to the raised limits when a city is loaded.
- New: after every update the info window shows what changed, in the game's language (also if "Don't show again" was chosen before).

## 1.0.7
- Fixed: saves made with Limit Changer could not be loaded ("CitizenManager tag mismatch", simulation stopped) when **More CitizenUnits** or **More PathUnits** was enabled at the same time. Those mods forced their own entry count when reading the save. Limit Changer now handles loading of citizen units and path units itself and keeps those mods from overriding the size. Existing saves load correctly again.
- More CitizenUnits / More PathUnits are now detected reliably (their names include a version number).

## 1.0.6
- Much faster game start: the game code analysis is cached (about 1 s instead of about 20 s on every start).
- Fixed the 1.0.5 regression in full mode (MissingFieldException, simulation errors).

## 1.0.5
- Start time improvements.

## 1.0.4
- Compatible with the original Intersection Marking Tool (no separate fork needed).
- Mod language follows the game language automatically. The game language is never changed by the mod.
- Welcome window (shown once, in the game's language) with a "don't show again" option. The same info is in the mod options.

## 1.0.3
- Fixed incompatibility with Improved Public Transport 2.

## 1.0.2
- Fixed the game switching to English after enabling the mod.

## 1.0.1
- Tree limit works with Tree Control / Unlimited Trees, plus a warning in the Alt+L window when another tree mod blocks the limit.

## 1.0
- First release.
