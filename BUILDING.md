# Building, releasing and updating the mod (for the mod author)

Players don't need this file. They just download `YanSimModMenu.dll` from the
[Releases page](https://github.com/Kenny14653/YanSimModMenu/releases) and drop it into
`BepInEx\plugins`. This file covers rebuilding the DLL from source, publishing a release, and moving
the mod to a new build of the game.

## The two source files

| File | What it is | Needed for |
|---|---|---|
| `YanSimModMenu.cs` | All of the mod's code. | Building |
| `EndlessCore.cs`, `EndlessGen.cs`, `EndlessMode.cs` | Endless Mode (see ENDLESS.md). The first two don't use Unity, so they can be tested on their own. | Building |
| `StoryCore.cs`, `Timelines.cs`, `TimelineMode.cs` | Alternate Timeline Mode (see TIMELINES.md): the story engine, the timelines and their scripts, and the game side. The first two (with `EndlessCore.cs`) don't use Unity. | Building |
| `YanSimModMenu.csproj` | The project file. It tells `dotnet build` to make a .NET Framework 4.7.2 DLL called `YanSimModMenu.dll`, and where to find the game and BepInEx DLLs it compiles against. | Building |

Both files go in the same folder, and `dotnet build` won't work without the `.csproj`. Players never
need either file, only the built DLL.

## What you need
- Windows with the **.NET SDK** installed (`dotnet --version` should print a version number).
- Yandere Simulator with **BepInEx 5 x64** installed and run once, so that
  `BepInEx\core\BepInEx.dll` and `BepInEx\core\0Harmony.dll` exist.

## Build
1. Tell the project where your game is: the folder that contains `YandereSimulator.exe`.
   If you installed with the YandereSimLauncher, that is the `YandereSimulator` folder next to the
   launcher, for example `C:\Users\you\Downloads\YandereSimLauncher\YandereSimulator`.
   You can do this either way:
   - Edit the `<GameDir>` line in `YanSimModMenu.csproj` once:
     ```xml
     <GameDir Condition="'$(GameDir)' == ''">C:\Users\you\Downloads\YandereSimLauncher\YandereSimulator</GameDir>
     ```
   - Or leave the file alone and pass it on the command line each time:
     ```
     dotnet build -c Release -p:GameDir="C:\Users\you\Downloads\YandereSimLauncher\YandereSimulator"
     ```
2. Open PowerShell **in the folder that contains the .csproj** and run `dotnet build -c Release`.
   Keep this folder **outside** the game folder.
3. The output is `bin\Release\net472\YanSimModMenu.dll`. Copy it to the game's `BepInEx\plugins\`,
   replacing the old one. Your settings in `BepInEx\config\local.yansim.modmenu.cfg` are kept.

`CS0618 ... is obsolete` warnings are harmless. Only **errors** stop the build.

## Publish a release
1. Raise the version in **one place**: the `Version` constant near the top of `YanSimModMenu.cs`
   ```csharp
   public const string Version = "0.22";
   ```
   BepInEx and the "Yan Sim Mod Menu x.y loaded" log line both read it.
2. Add a changelog entry at the top of the **Changelog** in `README.md`.
3. Build in Release mode and test it in game: the log should say `Loading [Yan Sim Mod Menu x.y]`.
4. Commit and push the `.cs` and `README.md` changes.
5. On GitHub, go to **Releases → Draft a new release**:
   - **Tag:** `vX.Y` (for example `v0.22`), created from `main`
   - **Title:** `Yan Sim Mod Menu vX.Y`
   - **Notes:** the install steps plus the changelog entry
   - **Attach** `YanSimModMenu.dll` (just the DLL, no zip needed)
   - Leave **Set as the latest release** on and click **Publish release**.

**Never upload** `Assembly-CSharp.dll`, any other game files, or the BepInEx files. Those belong to
their owners. Link players to BepInEx's own release page instead.

## When the game updates

### 1. Keep the mod installed
The mod lives entirely inside the game folder, in these files:

```
YandereSimulator\
├─ BepInEx\                          (plugins\YanSimModMenu.dll and config\local.yansim.modmenu.cfg are in here)
├─ winhttp.dll
├─ doorstop_config.ini
└─ .doorstop_version
```

After the launcher updates the game, check that these are still there. If the update made a fresh
game folder (or you reinstalled), copy all four from the old folder into the new one. Copying the whole
`BepInEx` folder brings your mod settings with it.

Your **Custom Mode files and saves** (CustomMode, PortraitsCustom, Custom.json, CustomTopics.json,
Misc.json, SaveData, SaveFiles) are separate. Use **Transfer to new build...** in the
[Custom Mode Editor](https://github.com/Kenny14653/CustomModeEditor) to move them.

### 2. Check whether the DLL still works
You often **don't need to rebuild**. For example, the 0.21 DLL built against build 533 runs fine on
build 534. Start the game, open the menu once, then read `BepInEx\LogOutput.log`:

- `Loading [Yan Sim Mod Menu x.y]` and `Chainloader startup complete`: the mod loaded.
- These lines should all be there, and each one is a feature that hooks into the game:
  - `Club perk patches applied: 20/20`
  - `Patched IncineratorScript.Update`, `WoodChipperScript.Update`, `WashingMachineScript.Update`,
    `StruggleBarScript.Update`, `HomePrisonerScript.Update`
  - `Patched StalkerScript.Update (prefix)`, `PickpocketMinigameScript.Update (prefix)`,
    `EvilPhotographerScript.Update (prefix)`
- Anything with **`patch failed`**, **`not found`**, **`MissingFieldException`**,
  **`MissingMethodException`** or **`TypeLoadException`** means the update renamed or removed
  something the mod uses. The line names the class and method.
- `Void Goddess not found in this scene` is normal outside school.

### 3. Rebuild if something broke
Make sure `GameDir` points at the **new** game folder, then run `dotnet build -c Release`.

| Build error | Meaning | Fix |
|---|---|---|
| `CS1061 'XScript' does not contain a definition for 'Y'` or `CS0117` | The update renamed or removed `Y`. | Open the new `YandereSimulator_Data\Managed\Assembly-CSharp.dll` in dnSpy, find the class, and update the name in the `.cs`. Or remove the feature. |
| `CS0012` / `CS1069 ... defined in an assembly that is not referenced` | The code needs another Unity module. | Add it as a `<Reference>` in the `.csproj`, like the existing `UnityEngine.*Module` lines. |
| `CS0246 ... could not be found` on `BepInEx` or `HarmonyLib` | BepInEx isn't installed in `GameDir`, or `GameDir` is wrong. | Install BepInEx 5 there and run the game once. |

### 4. What each feature depends on
If one feature stops working, this is where to look in the new game code:

| Feature | Game members it uses |
|---|---|
| Club perks / any club booth | `ClubManagerScript.ActivateClubBenefit()`, `ClubType`, `ChangingBoothScript.Update` and the 20 methods listed in `InitHarmony()` |
| Speed up actions (animation only) | `AttackManagerScript.AnimSpeed`, `YandereScript.Dumping` / `Chipping` / `DumpTimer`, `YandereShowerScript.Timer`, Incinerator / WoodChipper / WashingMachine `Update` |
| Run speed, Speed Up Time | `YandereScript.UpdateEffects` |
| Z pour, tripwire bucket | `BucketScript.Update` / `Full` / `Fly`, animation `f02_bucketTrip_00`, `StudentScript.GetWet` |
| Clock keys (Numpad 4 / 6) | `ClockScript.PresentTime` |
| Teleports and kit keys (N, J, U, H) | `DebugMenuScript.TeleportSpot[]`, `PickUpScript` items |
| Always unlock yakuza | `GameGlobals.YakuzaPhase`, `IntroducedAbduction`, `IntroducedRansom` |
| Void Goddess | `DebugEnablerScript.VoidGoddess` |
| Instant rejection / matchmaking / expel | `ModernRivalSabotageScript`, `StudentScript` rival fields |
| Easy Befriend / Betray | `StalkerScript`, `PickpocketMinigameScript`, `EvilPhotographerScript`, `StruggleBarScript` |
| Faster loading | `Application.backgroundLoadingPriority`, `SceneLoader` (the loading screen) |
| Inventory editor | every public `bool` on `InventoryScript`, so new items show up on their own |

If BepInEx stops loading the game entirely (for example after a big Unity engine upgrade), update to
the newest BepInEx 5.4.x, then rebuild the mod against the new `BepInEx\core` files.

## Testing Endless Mode outside the game
`tests/EndlessSim.cs` plays hundreds of weeks against a copy of your Custom Mode files, with a fake game
that kills, expels and matchmakes students. It needs only the two Unity-free files:

```
csc -t:library -out:core.dll EndlessCore.cs EndlessGen.cs
csc -out:sim.exe -r:core.dll tests\EndlessSim.cs
sim.exe <empty folder for campaigns> <folder with copies of Custom.json, CustomTopics.json, Misc.json> <folder with a copy of CustomMode> 500
```
It prints any week that fails the checks; the last line says how many problems there were.

## Testing Alternate Timelines outside the game
`tests/StoryTest.cs` parses every playable timeline, checks its script, plays it 1500 times with random
choices and random game events, and then plays a few fixed routes (the true ending, the friendship ending,
the blackmail ending). It prints which endings were reached and any choice that never came up.
```
csc -t:library -out:story.dll StoryCore.cs Timelines.cs EndlessCore.cs
csc -out:storytest.exe -r:story.dll tests\StoryTest.cs
storytest.exe
```
