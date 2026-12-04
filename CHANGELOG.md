# Changelog – Limit Changer

## 1.0.13
- Steam Cloud: saving a big city to the cloud failed with "An error occurred while packaging to the save file" (local saves worked). Cause: the game writes the whole city data to Steam Cloud in one CloudStream write (one WriteStreamWrite call), and Steam rejects a single write larger than about 100 MB; with raised limits a big city's save exceeds that. Fix: a Harmony prefix on CloudStream.WriteInternal splits writes above 32 MB into 32 MB parts. Verified in game: 150 MB written through CloudStream and read back with the correct size.

## 1.0.12
- Full mode + TM:PE: roads with an ID above 65,535 were not processed by TM:PE (GeometryManager rebuilt the segment ID from its updated-segments bitmap into a ushort) - new roads got speed limit 0, no lane arrows and speed limits could not be changed. The patcher now widens such bitmap-index variables to uint in every mod (1 place in TM:PE, 4 in Adaptive Roads).
- Verified with an automated in-game TM:PE test on a 1.3M city (speed limits, lane arrows, lane connections, priority signs, junction restrictions, traffic lights, parking, vehicle restrictions; old and new roads).

## 1.0.11
- Full mode: segments and nodes always use the raised limit, also with Node Controller Renewal / Stops & Stations (fixes 'Array index is out of range' in TM:PE CalculateCorners / PrioritySignsTool and Hide Crosswalks).
- Old Extended Managers Library prop data is read only once and removed from the save (it was re-read on every load, changing prop types and duplicating props).
- Mods reading game fields through reflection as ushort (Extra Landscaping Tools tree tool) no longer throw InvalidCastException in full mode.

## 1.0.10
- Fixed: **Adaptive Networks** errors while building roads ("Array index is out of range" in NetworkExtensionManager.UpdateNode). Bitmaps of updated segments/nodes (
ew ulong[576], 
ew ulong[512]…) are now resized generically in every mod.
- Fixed: **Adaptive Networks** "Assertion failed: expected 1048576 > 4294967295 | LaneBuffer.Length > n" when loading. Adaptive Networks data saved with the old sizes (36,864 segments) is detected and read correctly.
- Fixed: **Real Time** failed to start after loading a city ("RealTime.dll has caused an error", ArrayTypeMismatchException in RealTimeBuildingAI).
- TM:PE: the same bitmap fix is now applied by the patcher as well.
- Fixed: some mods (e.g. Network Skins via ImageOverlayRenewal) create the game's LocaleManager before settings are loaded, so the game started in English. Limit Changer now restores the language chosen in Options.
## 1.0.9
- Fixed: remaining **TM:PE** "Array index is out of range" errors after unpausing and while building roads. TM:PE keeps some tables as auto-properties and caches the path-unit array in its path-finding threads; Limit Changer now resizes those as well (vehicles, road/node update bitmaps, path units) and re-syncs TM:PE's path-finding with the raised path limit.
- Fixed: "Traffic Manager detected an error while loading saved data" (GeometryManager / RoutingManager tables had the old segment and node sizes).
- **Adaptive Networks**, **Network Skins** and other mods: game sizes hard-coded in mods (segments, nodes, segment ends, buildings, lanes, vehicles) are now adapted generically, including their ushort loop counters.
- Fixed: mod patches that look up game methods with long parameter lists (e.g. Network Skins NetTool.CreateNode) silently failed in full mode.
- KianCommons-based mods (Adaptive Networks, Skyve…): transpilers searching for 16-bit locals in game code now find the widened 32-bit ones.
- New: Limit Changer reads extra props saved by **Extended Managers Library / Prop Anarchy** and extra trees saved by **Tree Control**.
- Fixed: random "Array index is out of range" simulation errors from Chirper (MessageManager.GetRandomCitizenID). The patcher was also rewriting game sizes inside Limit Changer itself, which broke some of its own limit rules (e.g. building loops stayed at 49,152). Limit Changer's own files are now excluded, and all its game patches apply correctly again.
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
