# Mimesis Color Customization

By Lordfulger.

Pick your character's color, pattern and hat in MIMESIS. Mimics copy the look of the player they are impersonating.

- Press **F8** to open the panel, with tabs for Color, Pattern and Hat.
- On the Color tab, color the whole outfit or any of 19 pieces: hood, mask, beak, coat, sleeves, cuffs, pockets, tunic, skirt, belt, brooch, gloves, arm guards, trousers, boots, strap, bag, cords and buckles. The eyes always stay as they are.
- You can change your look between rounds, not during one.
- Save whole looks as named sets on the Sets tab and switch with one click.
- With **MimesisMenuLib** installed too, you can also open the panel from Mods in the Esc menu or on the Settings screen. Without it, use the key.
- The panel shows your character wearing the look. Drag it to turn it, scroll over it to zoom.
- 96 colors, sliders, a color code, or the original look.
- 24 patterns, from hazard tape and rust to watching eyes and mimic teeth, in any color, over any color or your original clothes, with adjustable opacity. Wear one on the whole outfit, or give any piece its own pattern, or none.
- 86 hats, 60 of them made from the game's own world: tram gear, station lamps, scrap, crows and mimics. Sliders adjust the fit.
- Your look is saved between sessions and shared with friends in your lobby.
- Mimics behave exactly as normal; only their look changes.
- Works with the **SplitScreen** mod: player 2 gets a look of their own, and mimics can copy player 2's look and voice too.

**Who needs it:** everyone who wants to see the looks. The **host** should have it, because only the
host's game knows who each mimic is impersonating. Without it on the host, mimics wear a random
lobby player's look instead.

## Bugs, ideas and comments
Found a bug or have an idea? Post it on GitHub: **[github.com/lordfulger/MimesisColorCustomizationMod/issues](https://github.com/lordfulger/MimesisColorCustomizationMod/issues)**

For a bug, please say what you did and what happened, which other mods you use, and attach `MelonLoader/Latest.log`.
The log shows your Windows user name in folder paths, so remove that first if you like.

## Splitscreen
Works with Lordfulger's **SplitScreen** mod, version 0.5.1 or newer.

- Player 2 has their own colors, patterns and hat, separate from player 1's. They open the panel with **D-pad Up** on their controller.
- Mimics can impersonate player 2 as well, with player 2's look and voice. The voice comes from the SplitScreen mod and needs a second microphone for player 2.
- Each player sees the other's hat, and their own never blocks their view.
- Friends on other PCs need both mods to see player 2's look.

## Install
Needs MelonLoader 0.7.3. Import the zip in your mod manager, or copy `Mods/MimesisColorCustomization.dll` into
the `Mods` folder next to `MIMESIS.exe`.

## Settings
`UserData/MelonPreferences.cfg`, section `[MimesisColors]`: `Color`, `PartColors`, `Pattern`, `PatternColor`, `PatternOpacity`, `PiecePatterns`, `Hat`, `HatColor`, `HatFit` and `PanelKey`.

## Updating
This mod was called MimesisCustomisation until 0.9.1. Uninstall that one; your saved look stays.

Everyone in the lobby should use the same version. 0.10.2 shows the looks of players with 0.3.0 to 0.10.1. Players with 0.9.2 or older do not see patterns on single pieces. Players with 0.4.1 or older do not see looks from 0.5.0 on.

Built for game version 0.4.3.

## Build
```
dotnet build -c Release -p:GamePath="C:\path\to\MIMESIS"
dotnet build menulib -c Release -p:GamePath="C:\path\to\MIMESIS"
dotnet run --project tests
```
After changing a hat or pattern, redraw the pictures and copy `hats.png` and `patterns.png` to `src/`:
```
dotnet run --project tests/dump -- pictures
python tools/label_previews.py pictures
```

## New version
Raise the version in `MimesisColors.csproj`, `src/ModMain.cs` and `thunderstore/manifest.json`, describe it in
`CHANGELOG.md`, build, test, then run `python tools/package.py`. Pushing the zip it puts in `release/` to `main`
publishes it on the Releases tab and on Thunderstore.
