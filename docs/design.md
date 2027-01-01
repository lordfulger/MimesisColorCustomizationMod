# Mimesis Color Customization design

**Goal:** players pick a character color, friends with the mod see it, and mimics wear the color
of the player they impersonate. Mimic behaviour is never changed.

**Rules**
- Tint only; no Harmony patches, no new game packets, no writes to game state.
- Host decides what each mimic wears, strongest evidence first: persona bound by the game,
  then the player whose inventory it copied, then the first voice it used. If the game gives nothing
  yet, a random-looking but stable lobby player. Weaker evidence never replaces stronger.
- A dead player speaking through a mimic does not change its color.
- A mimic impersonating someone without a color looks normal.

**Approaches considered**
- Steam lobby data (chosen): built in, ignored by unmodded players, late joiners get it for free.
- Custom game packets: faster, but breaks when the game updates and risks unmodded peers.
- Each client guesses: no sync, but only the host knows who a mimic is impersonating.
  Used only as the fallback when the host lacks the mod.

**Sync:** player color = lobby member data `mimesiscolors`. Mimic colors = lobby data
`mimesiscolors.mimics`, written by the host as `v3|actorId:look,...`. A look is
`v3.body.pattern.patternColor.hat.hatColor.up.forward.size`.

**Tint:** per-renderer property blocks (base texture swapped for a grayscale copy, base color set to
the tint times the game's current base color), so the game's paint, invisibility and contamination
effects still work on the material underneath.

**Patterns:** a pattern is a function of a 3D point on the body, painted into a copy of the texture through the
model's own triangles, so it does not break at texture seams. Painting runs on another thread. If the game does not
let us read the mesh, even from the graphics card, the pattern is laid flat over the texture instead.

**Art style:** taken from in-game screenshots. Crew are hooded plague-doctor crows with amber goggles, in plum and
orange; the world is a rusty retro tram line. So hats use faded colors, brass, iron, leather and scrap, blotchy
hand-painted wear, and amber, red, green or blue lights. They must leave the goggles and beak visible.

**Hats:** original shapes generated in code, parented to the head bone. Position and size are measured from the
hood in the model's rest pose; per-player fit sliders cover the rest. Hats hide whenever the game hides the body,
and only cast a shadow when the camera is inside the head.

## Instant patterns (0.4.1)

- A new pattern or color is painted at 256 pixels in the same frame, then at full size on other threads once it has stood for 0.12 s.
- Masks (where the pattern goes) are cached apart from colors, so a color change only recolors.

## Panel (0.4.0)

- 0.3.0 used `GUILayout.Window`. Unity runs a window's contents after that call returns, so every choice was lost.
- `PanelUi` and `ColorPanel` read the mouse from the input system themselves and only draw through `ICanvas`. They need no OnGUI mouse events, and the tests click through them.
- `CharacterPreview` copies shape, bones and animator of the third-person crew model (no game scripts) into a set of the game's `CustomRenderTargetManager`. It exists only while the panel is open. If it fails, only the preview is missing.

## Clothing pieces, Esc menu, rounds (0.5.0)

- `BodyParts` sorts the model's triangles into pieces by nearest bone, original color, and connected shells. Tested on a stand-in, not on the real mesh; the log prints how many triangles each piece got.
- The outfit color and patterns no longer touch beak, goggles and buckles. The goggles' glow is recolored through the emission map or color.
- The look format is v4 (v3 plus piece colors). v3 is still read.
- `EscMenu` copies the game's Settings button and lists `MelonBase.RegisteredMelons`. A CanvasGroup keeps clicks from reaching the menu behind an open panel.
- `GamePlayScene` and `DeathMatchScene` count as a round: F8 shows a notice, and an open panel closes.

## Pieces on every body, mod settings (0.6.0)

- 0.5.0 gave up on a body without all 14 joints, which a first-person body can be. `CrewModel` now learns the pieces from the third-person prefab and shares them through the texture. Missing joints are estimated; an unreadable mesh is sorted by color alone.
- `ModSettings` finds a category's owner through the static fields of each mod's assembly, then by name. Values are set through `BoxedValue`, so the other mod gets its usual change event. Saved when the page closes.
- Another mod's menu is opened by pressing its key (`keybd_event`), if a preference or field names one. There is no common way to open mod menus.
- Mimics always wear the exact look of a player. The 3 s wait in original clothes is gone, a client without the host's word yet uses the shared fallback, and a look from an older host is matched to the player it came from.
- Sets: whole looks by name in the hidden preference `Sets`.

## Pieces from the real model (0.7.0)

- 0.6.1 exported the real models once. The model only gives up its head joint, so finding pieces by skeleton (0.5.0, 0.6.0) could not work. That code is gone.
- Player, first-person body and mimic share one texture and its layout. `src/pieces.bin.gz` says which of 20 pieces each of its 1024 x 1024 spots is, sorted by hand from the mesh's shells and texture islands (`tools/make_pieces.py`). It holds no game art except 16 x 16 average colors, used to notice a changed texture. Then only the whole outfit can be colored.
- Small pieces share the color of a bigger one until they get their own (sleeves: coat). New pieces are added at the end of the list, so looks stay readable for 0.5.0 to 0.6.1.
- Eyes are on the map but can never be colored.

## Two mods (MimesisCustomisation 0.8.0, MimesisMenuLib 1.0.0)

- The Mods button, list and settings pages moved to `menulib/`. `ModMenu` is its only interface for other mods; everything else is internal. Its assembly version stays 1.0.0.0 for all 1.x versions.
- `shared/` holds the panel drawing and input. Both mods compile it in, so neither needs the other.
- MimesisCustomisation calls `ModMenu.SetMenu` by reflection, so it works without the library.
- Opening the look panel closes the Esc menu, and opening the Esc menu closes the look panel.

## Pattern opacity (0.9.0)

- Shared as `-o50` after the clothing colors. Older versions ignore it and show the pattern in full. A mimic look from an older host is matched to the player whose look agrees with everything it does contain.

## Settings screen (MimesisMenuLib 1.1.0, MimesisCustomisation 0.9.1)

- `UIPrefab_Setting` serves both the main menu and the Esc menu. The Mods tab is a copy of Controls, one step lower; the two buttons below move by the same step.
- `shared/GameMenus.cs`: an invisible sheet on top stops clicks from reaching the game's menus while a panel is open. It replaces the CanvasGroup on the Esc menu.

## New name (0.9.2)

- MimesisCustomisation became Mimesis Color Customization (package `Mimesis_Color_Customization`, `MimesisColorCustomization.dll`). It switches off MimesisColors and MimesisCustomisation if they are still installed. The settings section stays `[MimesisColors]`, so saved looks survive.

## Patterns per piece (0.10.0)

- `Look.Patterns` holds the pieces that have a pattern of their own, or `none` to stay plain. The rest follow the bigger piece, then the outfit, as colors do. Beak, buckles and brooch only get a pattern of their own.
- Shared after the clothing colors as `-p1_hazard_FF0000_50`. Older versions ignore it and show the outfit's pattern.
- Masks stay per pattern, not per piece. Only patterns with a fixed place on the body (dipped, acid drip, two-faced, bones) get a mask fitted to the piece, or they could miss it.

## Hats per camera (0.10.1)

- Whether a hat is hidden from its wearer is decided in `beginCameraRendering`, for each camera. Before, one check against `Camera.main` hid player 1's hat from player 2 in splitscreen too.
- The SplitScreen mod reaches the private fields `_hat` and `_actors`. Keep those names.

## Your own head (0.10.2)
The first-person model has the head as a part of its own, with a material that only casts a shadow and has no texture.
SplitScreen swaps in the body's material while player 2's camera draws. The property block stays on the part through
that swap, so the head is dressed for the body's material all the time. Before, it had no block and showed the original gray hood.
