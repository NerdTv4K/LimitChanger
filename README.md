# Limit Changer – Raise All Game Limits (Cities: Skylines)

Source code of **[Limit Changer](https://steamcommunity.com/sharedfiles/filedetails/?id=3848143085)**, a Cities: Skylines mod that raises the hard limits of the game: buildings, road segments, nodes, zone blocks, vehicles, parked vehicles, props, moving citizens, citizens, citizen units, lanes, path units and trees.

> The code is published so you can see exactly what the mod does. See [LICENSE](LICENSE) – reading, building for yourself and reporting bugs is welcome; re-uploading the mod or reusing the code requires permission.

## How it works

The mod has two modes.

**Basic mode** – a normal mod (`mod/`, Harmony). Object IDs in the game are 16-bit (`ushort`), so most limits stop at 65 535. The mod enlarges the game's arrays (`Array16<T>`), replaces hard-coded limit constants with Harmony transpilers and keeps the save format compatible (array sizes are stored as flags in the save's `m_modOverride`).

**Full mode** – a [PatchLoader](https://steamcommunity.com/sharedfiles/filedetails/?id=2041457644) patch (`patcher/`, Mono.Cecil). Only with the player's consent (dialog + option, stored in `LimityBezGranic_zgoda.txt`). On every game start it:

1. analyses the game code (`narzedzia_analizy/Typy/AnalizaId.cs`) – a union–find over every `ushort` field, parameter, local, array and generic collection to find everything that holds an object ID;
2. widens those IDs to 32 bits (`Przerabiacz.cs`) – `Array16<T>` → `Array32<T>`, `ushort` → `uint`, casts, array accesses, boxing, generic collections, delegates;
3. stores IDs in saves as 24-bit numbers (`SerializerId.cs`, `WbudowaneId.cs`);
4. applies the same rewrite to the DLL files of the other installed mods (`PrzerobkaModu.cs`), including known hard-coded sizes in Traffic Manager: President Edition. Original files are kept as `*.dll.lbg_oryginal` and restored when the game closes, when full mode is turned off or when the mod is disabled. Rewritten files are cached, so later starts are fast.

Game files on disk are never modified. Cities saved in full mode can only be opened in full mode – without it the mod stops loading with a message instead of reading the save wrongly.

## Repository layout

| Folder | Contents |
|---|---|
| `mod/` | The mod itself (limits, save flags, limits window `Alt+L`, consent dialog, 8 languages) |
| `patcher/` | PatchLoader patch (`.ipatch`) – full mode |
| `narzedzia_analizy/Typy/` | IL analysis and rewriting engine shared by the patch, plus a command-line tool for inspecting it |
| `testy/` | Offline tests run against the real game DLL (no game start needed) |
| `tools/` | Scripts that draw the Workshop thumbnail and buttons |

Comments and identifiers are mostly in Polish.

## Building

Requirements: .NET SDK (6 or newer), Cities: Skylines, PatchLoader subscribed.

```
dotnet build mod -c Release -p:SteamLibrary="D:\SteamLibrary\steamapps"
dotnet build patcher -c Release -p:SteamLibrary="D:\SteamLibrary\steamapps"
```

`SteamLibrary` defaults to `C:\Program Files (x86)\Steam\steamapps` (see `Directory.Build.props`). Built files go to `wydanie/`: copy `LimityBezGranic.dll`, `LimityBezGranic.Patch.ipatch` and `CitiesHarmony.API.dll` into a folder in `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\` to test locally (disable the Workshop version first).

## Reporting bugs

Please open an issue here or comment on the Workshop page and include:
- what happened and what you were doing,
- whether full mode was on or off,
- your list of enabled mods,
- `output_log.txt` from `Cities_Data` and, in full mode, `Cities_Data/Logs/LimityBezGranic.Patch.log`.

## Support

Limit Changer is and will stay completely free. If you like it and want to support further development:

[![Buy Me a Coffee](assets/bmc_srodek.png)](https://buymeacoffee.com/NerdTV) (card, Apple/Google Pay)

[![Donate via Tipply](https://i.imgur.com/8OtY6Ub.png)](https://tipply.pl/@NerdowniaTV) (BLIK, Polish bank transfer)
