# Changelog – Limit Changer

## 1.0.19
- New: choose which limits to raise (Options → Limit Changer → Which limits to raise). Each switch explains why some limits share one switch (roads = segments + nodes + lanes, citizens = citizens + units); moving vehicles, parked vehicles, moving citizens (Citizen Instances), path units, trees, props and lines have their own switches. Applies after a game restart. In full mode buildings, roads, moving and parked vehicles always stay raised (shown as locked switches), because the patch changes their IDs in the game and in other mods.
- New: before loading a city Limit Changer checks which raised limits it was saved with. If one is turned off now, loading stops with a list of limits to turn on. Why: without it the game would load objects above its limit and break the city. The save file is not changed. Checked in game (full mode, TM:PE on): a city with citizens, moving citizens or props limits turned off was stopped with the right list; basic mode: moving and parked vehicles turned off one at a time – saves were stopped only for the table they need, a new city saved with parked vehicles off loaded correctly; with all limits on the same city loaded normally.
- Limit Changer messages now use the green NerdTV window instead of the game's grey error window.
- Intersection Marking Tool no longer shows "errors while loading the mod" in basic mode. Cause: IMT 1.15 has variable numbers from game 1.21.1 hard-coded; in 1.21.2 they moved, so its patch was invalid. Fix: Limit Changer corrects them in memory (IMT files are not changed); full mode already did this. Checked in game: IMT "Patching result: Success" in both modes.
- Full mode + Light and Shade: cars no longer flicker (reported on Discord). Cause: Light and Shade keeps car light data in tables sized for 65 536 vehicles; in full mode vehicle numbers go up to 262 144, so it threw IndexOutOfRangeException and the game stopped drawing cars in that frame. Fix: Limit Changer sizes those tables to the game's vehicle limit in memory (Light and Shade files are not changed). Checked in game: city with 1.4 million citizens, Light and Shade on – no errors in the log, cars drawn normally.

## 1.0.18
- Full mode + Improved Public Transport 2 (reported on Steam and GitHub issue #3): newly created transport lines never sent out vehicles, while older lines worked. Cause: TransportManager.SimulationStepImpl simulates one line per frame, choosing it as frame & 255, so with the line array raised to 512 the lines 256–511 never got TransportLine.SimulationStep (no vehicle spawning, no budget). After loading, the game also puts free line IDs back in ascending order, so the next new line got the highest free ID (511) – exactly the range that was never simulated. Fix: a postfix on TransportManager.SimulationStepImpl simulates line (frame & 255) + 256 in the same frame, so lines 256–511 run at the same rate as 0–255; after loading, free line IDs are re-queued so new lines get the lowest free ID again. Checked in game (full mode, IPT2, 1.4M city with 136 lines above ID 256): vehicles on those lines went 12 → 44 → 76 within about 2 minutes at x3 and kept growing.
- Cities saved with More Network Capacity / More Nodes/Segments (Workshop 3818403598) could not be opened with Limit Changer instead of that mod (reported on Discord). Cause: that mod marks the save with "User/MoreNetworkCapacity/64K-v1" and writes the node and segment arrays with 65,024 entries, the electricity node groups and water node data with 65,024 instead of 32,768 entries, and Adaptive Networks data with 65,024 / 130,048 / 65,024 entries. The game reads these arrays by their current length, so without that mod the stream got out of step. Fix: Limit Changer recognises the marker, sets the node/segment arrays to 65,024 before reading, replaces 32,768 in ElectricityManager.Data.Deserialize and WaterManager.Data.Deserialize with the size from the save, reads Adaptive Networks data in the saved size and then enlarges everything to its own limits; the marker is removed on the next save. Checked in game: normal saves still load with no errors (1.4M city, 0 line gaps, 0 "Invalid list"); the read patches are applied (3 and 2 replaced constants). Not yet checked on a real More Network Capacity save.

## 1.0.17
- Full mode: public transport lines 256 → 512. Cause of the old limit: the game has 256 lines hard-coded – TransportManager creates the line array and its render arrays (meshes, mesh data, segments, curves) with 256 entries and a 256-bit "updated lines" mask, loops in rendering, line release, mouse picking, milestones, UpdateData, the public transport panel, the line tool and the tourist chart stop at 256, and CheckLimits refuses new lines at 251. Change: in full mode the arrays are enlarged to 512, these loop limits are raised to 512 and CheckLimits to 507. The array size is stored in the save ("Limity Bez Granic/Linie 512") and the array is set to that size before loading, like the other limits. Shown in the limits window (Alt+L).
- Transport Lines Manager 14.4/14.7 and Improved Public Transport 2/3 have 256 lines written into their own code (TLM: "INVALID LINE TO UPDATE" in the line info panel, line list, station names, line statistics; IPT: LineData[256] in load/save). Limit Changer now raises these to 512 with Harmony in memory (mod files are not touched). TLM's stop statistics array also had 32,768 (the vanilla node limit) – raised to the node limit in full mode. With More Transport Lines enabled, Limit Changer leaves the line limit to it (noted in Alt+L).
- Checked in game (full mode, TLM 14.7 + IPT2): 300 lines with IDs up to 511, saved and loaded back with all 300 lines, no TLM errors (before the TLM panel fix: 425 × "INVALID LINE TO UPDATE"). Offline test: all patched methods in IPT2, IPT3, TLM 14.4 and TLM 14.7 get the 512 replacement.

## 1.0.16
- Full mode: walking pedestrians jumped back for a moment and then continued (often 20–50% of them; not visible while paused). Cause: the game simulates moving citizens in 16 groups, one group per frame, and draws each one by smoothing between its last two positions. The drawing code works out the group from the citizen's ID as ID × 16 / 65,536 (CitizenInstance.RenderInstance, GetSmoothPosition, RenderOverlay, RayCast and, for cyclists, Vehicle.GetTargetFrame). Limit Changer raised the limit to 262,144 and changed the simulation groups to 16,384 citizens each, but did not change this 65,536. Drawing and simulation then disagreed about the frame in which a citizen moves, so the drawn position jumped once per simulation step. Citizens with an ID of 4,096 or more were affected (with a few exceptions), not only IDs above 65,535. Fix: the patcher now changes 65,536 to 262,144 in these 6 places, so drawing uses the same group as the simulation (ID / 16,384). Checked: patched Assembly-CSharp has the new value in all 6 places, with no patcher errors.
- Full mode + Transfer Manager CE: goods stopped moving ("Not enough goods to sell", "Products are not being sold", almost no cargo trucks). Cause: TM CE's PathDistance keeps a bit array of visited nodes, created as new BitArray(NetManager.MAX_NODE_COUNT) = 32,768. The patcher resized game sizes in new arrays and loop limits, but not in a BitArray constructor. With more than 32,768 nodes, PathDistance.UpdateNode threw ArgumentOutOfRangeException, which stopped TM CE's matching thread. Fix: game sizes passed to new BitArray(...) are now raised like array sizes (32,768 only where the code is about nodes). Loop guards written as "counter++ > size" (TM CE: if (iLoopCount++ > MAX_NODE_COUNT) break) are now raised too, so the path search does not stop early on big road networks. Checked: a test DLL using the same code as TM CE 3.1.39 now gets BitArray length 262,144 and loop limit 262,144, and UpdateNode takes uint node IDs.
- Full mode: after turning full mode off, some mods stayed in their converted form (errors like "Field not found: NetSegment.m_endNode", "Method not found: NetNode.GetSegment", "CitizenUnit.m_building" in More CitizenUnits), and the original DLL backups (*.dll.lbg_oryginal) were deleted, so the originals were lost (reported by a player). Cause: when restoring, Limit Changer put a backup back only if the mod file still matched the checksum saved in its list, but it deleted the backup and the list entry every time. When the checksum did not match, the converted DLL stayed and the original was deleted. Also, a converted DLL missing from the list was taken as the original on the next start, which could overwrite the backup. Fix: a backup is deleted only after the file is restored, or when the file is clearly a newer version from Steam (its write time is not right after the backup's). When the checksum does not match but the file was written right after the backup (our conversion), it is restored anyway. A failed restore keeps the backup and the list entry and is retried on the next start. The same checks now run when reading originals before converting. Checked: both projects build without errors.

## 1.0.15
- Zoning: buildings did not grow on zones along roads built after the city got big (old roads were fine). Cause: ZoneManager.SimulationStepImpl simulates zone blocks in 1024 slices of 48 (= 49,152, the vanilla limit); Limit Changer enlarged the block array but did not replace this constant, so blocks with ID 49,152 and above never got SimulationStep and nothing spawned on them. Fix: the slice size is now raised to limit / 1024; the constant-replacement transpiler also recognises the short ldc.i4.s form (48 is stored that way). Checked in game: the rule is applied without errors on a 1.3M city.
- Full mode + TM:PE: the speed limits window was an empty black box. Cause: the patcher treated TM:PE's KmphValue(ushort) as an object ID, widened it to uint and replaced the conv.u2 before it with nop, so a float was passed to a uint parameter (InvalidProgramException in SpeedValue.ToKmphRounded). Fix: removed 16-bit casts are now replaced with conv.u4 / conv.i4 instead of nop (same value for integers, correct conversion for floats). Checked in game: the window shows the 10–140 km/h buttons again.
- Welcome window: button text sat too close to the top edge of each button. Cause: the game font has empty space below the letters, so vertical "Middle" alignment alone places the text too high. Fix: 4 px top text padding on the welcome-window buttons.

## 1.0.14
- Welcome window: added Buy Me a Coffee and Tipply buttons (both in every language), so players can support the mod directly from the game. Previously the window only had a Discord button. Button text shrinks automatically when a translation is longer (e.g. French), so nothing is cut off. Limits, patching and compatibility are unchanged.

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
