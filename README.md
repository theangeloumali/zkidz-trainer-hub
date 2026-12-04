# ZKidz Trainer Hub

One Windows app for the ZKidz trainers and mod installers. Pick a game on the left: trainers show their cheats as switches, sliders and buttons, and mod pages install, update or remove a mod with one click. Your settings are remembered between starts.

Free and open source (MIT). **Single-player only.** Don't use it online or in multiplayer.

## Install

1. Download `ZKidz-Trainer-Hub-v1.2.0.zip` from the [latest release](https://github.com/theangeloumali/zkidz-trainer-hub/releases/latest).
2. Unzip the whole folder to `C:\Program Files\ZKidz Trainer Hub`.
3. Start `ZKidzTrainerHub.exe`.

The hub runs as a normal user. Only C&C Zero Hour: Rise of the Reds needs administrator, and its page has a **Restart as administrator** button. An elevated hub refuses to start from a folder that ordinary programs can change, which is why it belongs in Program Files.

The hub checks GitHub for a newer release when it starts and shows **Update available** in the corner. It never replaces itself.

## Trainers

### Dawn of War IV

Writes straight into the game's memory, for your army only; AI armies are left alone. While the standalone DoW4 Cheats app is open, the hub leaves this game to it.

| Group   | Cheat                        | What it does                                                           | Default                    |
| ------- | ---------------------------- | ---------------------------------------------------------------------- | -------------------------- |
| Economy | Infinite Requisition & Power | Refills when either drops under half the amount.                       | On                         |
| Economy | Amount                       | Requisition and Power to refill to.                                    | 50,000 (10,000 to 500,000) |
| Economy | No unit upkeep               | Your army stops draining income.                                       | On                         |
| Economy | No resource taxes            | Income arrives untaxed.                                                | On                         |
| Economy | Infinite command points      | Stays at 100, so stratagems are always affordable.                     | On                         |
| Economy | Income                       | Multiplies what your generators produce. 1× is off.                    | 1× (1× to 10×)             |
| Speed   | Instant unit training        | Queued squads and vehicles finish at once.                             | On                         |
| Speed   | Instant construction         | Buildings complete as soon as they're placed.                          | On                         |
| Speed   | Instant research             | Research completes immediately.                                        | On                         |
| Speed   | Instant upgrades & wargear   | Upgrades and wargear complete immediately.                             | On                         |
| Speed   | Instant ability cooldowns    | Abilities and stratagems are ready again right after use.              | On                         |
| Speed   | Instant reinforcement        | Squads refill to full strength in about a second.                      | On                         |
| Speed   | Instant reserves             | Reserve units are ready to deploy at once instead of after up to 45 s. | On                         |
| Army    | Raise population cap         | Field more units than the normal 200.                                  | On                         |
| Army    | Cap                          | Population cap while raised.                                           | 500 (200 to 2,000)         |
| Army    | Reset population             | Sets your used population to 0, so the cap stops blocking new units.   | Button                     |
| Army    | God mode                     | Your units and buildings take no damage and stay at full health.       | Off                        |
| Army    | Instant veterancy            | Your units rank up to max, with the veterancy bonuses.                 | On                         |
| Army    | XP gained                    | Multiplies the experience your units earn. 1× is off.                  | 1× (1× to 10×)             |
| Army    | Damage dealt                 | Multiplies your weapons' damage. 1× is off.                            | 1× (1× to 10×)             |
| Army    | Defense                      | Your units take 1/N damage. 1× is off.                                 | 1× (1× to 10×)             |
| Army    | Accuracy                     | Your units hit more often. 1× is off.                                  | 1× (1× to 5×)              |
| Army    | Armor                        | Multiplies your units' armor. 1× is off.                               | 1× (1× to 10×)             |
| Army    | Fire rate                    | Your weapons fire faster. 1× is off.                                   | 1× (1× to 5×)              |
| Army    | Attack range                 | Your units shoot from farther away. 1× is off.                         | 1× (1× to 3×)              |
| Army    | Healing                      | Your units heal faster and for more. 1× is off.                        | 1× (1× to 10×)             |
| Army    | Capture speed                | Your units take points faster. 1× is off.                              | 1× (1× to 10×)             |
| Army    | Vision range                 | Your units see farther through the fog. 1× is off.                     | 1× (1× to 4×)              |
| Rules   | Unlock everything            | Experimental: skips tech requirements. Not verified yet.               | Off                        |
| Rules   | Rescan now                   | Finds the current match again, e.g. right after loading a save.        | Button                     |

### Company of Heroes 3

Press **Launch** to start the game with `-dev`, which turns its console on. When a battle or the campaign map loads, the hub types the cheats into that console. It brings the game window forward to do that, so leave the game focused.

| Group    | Cheat                               | What it does                                                                              | Default                      |
| -------- | ----------------------------------- | ----------------------------------------------------------------------------------------- | ---------------------------- |
| Game     | Launch in dev mode                  | Starts CoH3 with -dev, which turns its console on. Cheats need it.                        | Button                       |
| Game     | Apply when a map loads              | Types the cheats into the console a few seconds after a battle or the campaign map loads. | On                           |
| Game     | Apply now                           | Types the cheats into the console right away.                                             | Button                       |
| Economy  | Infinite manpower, munitions & fuel | Raises the cap and fills all three.                                                       | On                           |
| Economy  | Amount                              | Manpower, munitions and fuel to fill to.                                                  | 999,999 (1,000 to 9,999,999) |
| Economy  | No unit upkeep                      | Your army stops draining manpower income.                                                 | On                           |
| Speed    | Instant unit training               | Production finishes almost at once.                                                       | On                           |
| Speed    | Instant building construction       | Buildings go up almost at once.                                                           | On                           |
| Speed    | Instant research & upgrades         | Upgrades finish almost at once.                                                           | On                           |
| Speed    | Finish all construction             | Completes every building you've already placed.                                           | Button                       |
| Army     | Raise population cap                | Overrides the normal cap.                                                                 | Off                          |
| Army     | Cap                                 | Population cap while raised.                                                              | 500 (50 to 1,000)            |
| Campaign | Refill movement, actions & supply   | Campaign map only: every company can move and act again.                                  | Button                       |
| Campaign | +5 skill points per company         | Campaign map only.                                                                        | Button                       |

### C&C Zero Hour: Rise of the Reds

Needs administrator. Start the game, then press **Arm** in each match. Every new match, load or rewind starts disarmed again. The hub only attaches to a game build whose hash it knows.

| Cheat            | What it does                                            |
| ---------------- | ------------------------------------------------------- |
| Money            | Never below 1,000,000                                   |
| General's points | Points to spend, promotion on next kill                 |
| Fast build       | Units and structures, not upgrades                      |
| Free build       | Units and structures cost nothing                       |
| Unlimited power  | Base never runs short                                   |
| No cooldown      | General powers and superweapons are ready again at once |

### Gladius – Relics of War

Single-player only: the trainer stays off while Gladius has any multiplayer connection open, and after visiting Multiplayer until the game restarts. It reads version 1.18.3 and refuses any other build. Only your faction is changed.

| Cheat              | What it does                                                                                |
| ------------------ | ------------------------------------------------------------------------------------------- |
| Debug Panel        | Opens or closes the game's own editor (Ctrl+D)                                              |
| Infinite resources | Each resource your faction uses, research included, refills to the amount                   |
| Give resources now | Adds the amount once                                                                        |
| God mode           | Units heal to full after every attack; one attack that wipes out a full unit still kills it |
| Unlimited movement | Units can always move again                                                                 |
| Unlimited actions  | Units can attack again right after attacking                                                |
| Max morale         | Morale never drops below its best so far                                                    |

## Mods

| Game                         | Mod                                                                                                                                                                                                                    | Where it goes                                                                                                                                              |
| ---------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Sid Meier's Civilization VII | Unit Visuals                                                                                                                                                                                                           | Runs the [civ7-unit-visuals](https://github.com/theangeloumali/civ7-unit-visuals) installer; uninstall runs it again                                       |
| Humankind                    | Late-game fixes                                                                                                                                                                                                        | BepInEx 5 (only if it's missing) plus the ZKidz plugins in `BepInEx/plugins/ZKidz`                                                                         |
| Anno 1800                    | Tiered buildings, chains, divine menu, skyscrapers                                                                                                                                                                     | `Documents/Anno 1800/mods`                                                                                                                                 |
| Anno 117: Pax Romana         | Tiered buildings, divine menu                                                                                                                                                                                          | `Documents/Anno 117 - Pax Romana/mods`                                                                                                                     |
| Endless Legend 2             | [GeloDGreat Dev Console](https://github.com/theangeloumali/endless-legend-2-dev-console) 2.0                                                                                                                           | BepInEx 5 (only if it's missing) plus `DevConsole.dll` (with its `INSTALL.txt` and `LICENSE`) in `BepInEx/plugins`; an older copy is put back on uninstall |
| Gladius – Relics of War      | [Nine ZKidz mods](https://github.com/theangeloumali/wh40k-gladius-mods): Command Console, Cheat Pack, Full Squads, Armoured Squadrons, Reinforce Squad, Siege Warfare, Hive Cities, Apocalypse, Orbital Reinforcements | `Documents/Proxy Studios/Gladius/Mods`; saves made with a gameplay mod need it installed to load                                                           |

Every download comes from a GitHub release and is checked against its sha256 digest before anything is written to disk. The hub records each file it writes and backs up any file it replaces, so **Uninstall** puts the folder back the way it was. Close the game before installing.

## Security notes

- Restart as administrator exists only for Zero Hour. While elevated, the hub leaves mods alone, won't launch CoH3, and copies links instead of opening a browser.
- Windows doesn't treat elevating your own account as a security boundary: a program already running as you can influence any app you elevate, for example through per-user .NET environment variables. Only elevate the hub when you need the Zero Hour trainer.

## Build from source

Needs the .NET 8 SDK on Windows.

```
build.cmd
```

This builds the solution and runs the test suite. To make the release exe:

```
dotnet publish src\Hub.App\Hub.App.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish\win-x64
```

## Third-party

- [BepInEx](https://github.com/BepInEx/BepInEx) (LGPL-2.1) is downloaded from its official release, pinned to a known digest. It isn't bundled.
- The [Archivo](https://github.com/Omnibus-Type/Archivo) font is under the SIL Open Font License; see `Assets/Fonts/Archivo-OFL.txt`.
- Game art in the header comes from your own Steam library cache. Nothing is bundled.

Not affiliated with Relic, Games Workshop, SEGA, EA, Firaxis, Amplitude or Ubisoft.
