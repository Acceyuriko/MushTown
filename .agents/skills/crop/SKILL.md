---
name: crop
description: Crop MushTown screenshots correctly. Use when you need a close-up of a part of a --shot picture or a live screen grab (a character, a UI panel, a text label), or when you need to find which pixels changed between two pictures. Also use for batch shots (many --shot pictures at once, in parallel) and byte-for-byte compare of two shot runs, when you run them by hand.
---

# Cropping MushTown pictures

A `--shot` file is **1366x768** (jpg or png, by the extension), on every screen: the
shot is the game image itself, not the blown-up window. So **game px = file px** for a
shot. The positions in `layouts/*.json` and the HUD are in game pixels: cut a shot with
those numbers as they are.

## Spaces. Name the one you are using.

| space | size | where it comes from |
|---|---|---|
| game px | 1366x768 | the layout json, the HUD. World coordinates (where the character stands) are not game px, the camera moves |
| file px | the picture's own size | a `--shot` file: 1366x768, the same as game px. A live screen grab is the screen size instead |
| preview px | whatever the image tool shows me (it prints the size) | only for looking, never for cutting |

On a 1366x768 file `crop.ps1 -Mode crop` and `-Mode box` give the same cut (scale 1).
A picture of another size (a live screen grab, a shot made before 2026-12-03 that holds the blown-up screen
size): `-Mode crop` still maps game px to it by itself, with the math of `SceneMath.BlitRect`
(`MushTown.Shared/Core/SceneMath.cs`); give it game px and read the rect it prints.

preview px -> file px: multiply by `file_width / preview_width`. The tool prints a
rounded factor ("multiply coordinates by 1.41"); 1366/970 is 1.40825, and using the
printed factor is a few px of error at the right edge. Compute it from the printed sizes.

## Rules

1. **Never read a cut box off the preview.** The preview is scaled and I read the
   scale wrong every time. If the only source is the preview, multiply by the factor
   you computed from the printed sizes and treat the result as file px.
2. **Do not mix spaces.** Write down which space the numbers are in before cutting.
   Every number the helper prints is in file px.
3. **Find the region with numbers, not with eyes.**
   - `crop.ps1 -Mode diff -A a.png -B b.png` prints the box of the pixels that
     changed, in file px (= game px for a 1366x768 shot).
   - the layout json gives the numbers, but read the file's own `_help` line first:
     - `setup-layout.json`: `panel` (960,220, the board top-left) and `avatar`
       (515,420, the doll's feet) are screen spots; every other position is an offset
       inside the board, so the screen spot is `panel` + offset.
     - `menu-layout.json`: the board is drawn at `scale` (0.7); in X around the screen
       centre, in Y around the panel top (`MSX`/`MSY` in `Menu.cs`).
       `textMargin`/`textGap`/`textDown`/`cancelDown` are multiplied by that scale too.
   - a known game position.
4. **Cut with the helper** and read the rect it prints.
5. **Look at the cut** (`read_image` on the new file) and check it shows the thing you
   wanted. If it shows something else, the box is wrong - fix the box, do not re-guess
   from the preview.
6. **Live screen grabs are physical pixels** (the screen size, the blown-up client, not 1366x768). A DPI-unaware process sees the screen as
   1920x1080 and grabs only the top-left quarter. Make the process DPI-aware
   (`SetProcessDPIAware`) or grab the full physical size, then check the png really is that size.
   After the fullscreen client has the focus, `CopyFromScreen` can fail with
   "invalid handle": take stills with `--shot`, or grab before clicking the client.

## Helper

`.agents/skills/crop/crop.ps1` (PowerShell, no packages). `crop` and `box` take the
top-left corner and the bottom-right corner; the bottom-right corner is not part of
the cut.

```sh
# cut by game pixels (a 1366x768 shot: the same as by file pixels)
& .\.agents\skills\crop\crop.ps1 -Mode crop -A logs/shot.png -Out logs/cut.png -N 440,300,600,560

# cut by file pixels
& .\.agents\skills\crop\crop.ps1 -Mode box  -A logs/shot.png -Out logs/cut.png -N 440,300,600,560

# what changed between two pictures; -Out saves that region of picture A
& .\.agents\skills\crop\crop.ps1 -Mode diff -A logs/a.png -B logs/b.png -Out logs/changed_area.png
```

`diff` samples every 2nd pixel (`GetPixel` is slow): about 3 s for a 1366x768 pair, about
10 s with `-Step 1` (a pair of screen size takes several times longer). A change on an odd row or column is invisible at
the default step, so use `-Step 1` when the answer matters.

## How to shoot for acceptance (rule of the user, 2026-12-01)

`logs/` took 69 GB, so acceptance shots are few:

- Shoot only the pictures a ticket **adds or changes**: single `--shot` commands (`--flyms` and the like pick the time points), saved in `logs/<ticket id>/`. The extension picks the format: `.jpg` (a whole screen with much detail is about 500 to 600 KB, a bit more than 2 times smaller than the png; a plain screen is far smaller; use it for acceptance) or `.png` (lossless, about 1.4 MB for such a screen; for pixel evidence); any other extension is refused. The file is 1366x768 whatever the screen is.
- A button in its hover or pressed state: `--hover <x,y>` (game px) parks the mouse there, `--press` (with `--hover`) holds the mouse button down: for example `--screen inv --hover 1150,542 --press` shows the coin button of the inventory pressed (the hand is drawn at the point, put the point at the lower right of the button so the hand does not cover it).
- Do **not** shoot the whole suite, do **not** compare with an old exe, do **not** build an old exe for a ticket. That nothing else changed is shown by unit tests, not by pictures.
- A new feature does not add lines to `scripts/shot-suite.txt` unless the leader says so.
- The batch and compare scripts below stay in the repo for manual use (for example a big refactor, when the leader asks for a byte compare).

## Batch shots and byte compare (manual tools)

Not part of the acceptance routine above. Run these with Python 3 (compare needs Pillow: `pip install pillow`), from the repo root.

- `scripts/shot-batch.py` runs many `--shot` commands, several at a time.
- `scripts/shot-compare.py` compares two out dirs of that script byte for byte.
- `scripts/shot-suite.txt` is the full list (kept as it is, new features do not add to it; 244 shots: every `--screen`, the skill poses, the `bad_*` lines the client must refuse).
- `--shot` loads a texture only when it is first drawn, so one shot takes about 0.4 s of start-up plus the draw.

```sh
python scripts/shot-batch.py [-j N] <list file> <client exe> <out dir>
python scripts/shot-compare.py <dir A> <dir B> [<nameA>=<nameB> ...]
```

`shot-batch.py`:

- `<list file>`: one shot per line, `<name> <--shot arguments>`. The png path is added by the script. Lines that start with `#` and empty lines are skipped.
- `<client exe>`: the exe to run. Give an old build to shoot with the old code.
- `<out dir>`: gets `<name>.png` (always png: the compare is byte for byte, so the pictures stay lossless; a list line cannot pick jpg), `<name>.log`, `times.txt` (`name ms exit-code`, sorted by name) and `summary.txt`. An old png of the same name is deleted first.
- `-j N`: how many exes run at once. Default: a quarter of the CPU threads, at most 8. The pngs do not depend on it.
- `FILTER=<regex>` in the environment: run only the names that match.
- `SDL_DIRECTINPUT_ENABLED=0` is set for the exes (skips the game controller search, saves about 0.4 s per shot, the png does not change). To turn it off, set `SDL_DIRECTINPUT_ENABLED=1` in the environment.

`shot-compare.py`:

- Without pairs, it compares every name in either `times.txt`. A name in only one dir is MISSING.
- `<nameA>=<nameB>` compares shot nameA of dir A with shot nameB of dir B (for example an old-style shot and its `--step` twin).
- SAME: the exit codes are equal and the png pixels and file bytes are equal. A shot refused by the client (no png, exit code 1 in both) is SAME too.
- DIFFERENT: the exit codes differ, or a png differs, or exit code 0 gave no png.
- The last line is `N shots, X same, Y different`. The exit code is 1 when anything is DIFFERENT or MISSING.
- A shot is 1366x768 on every screen, so two runs of the same exe version can be compared whatever the display setting was. A png of an exe made before 2026-12-03 has the screen size and a png of the new exe is 1366x768: they never compare as SAME. Shoot both sides again with one version of the exe.

Example, old exe against new exe (only when the leader asks for it):

```sh
# 1. Build the old commit in its own folder (git archive + dotnet build), then the new code in the repo.
# 2. Shoot the whole suite with each exe.
python scripts/shot-batch.py scripts/shot-suite.txt <old dir>/MushTown.Client/bin/Debug/net10.0-windows/MushTown.Client.exe logs/<ticket>/old
python scripts/shot-batch.py scripts/shot-suite.txt MushTown.Client/bin/Debug/net10.0-windows/MushTown.Client.exe logs/<ticket>/new
# 3. Compare. Every line must say SAME.
python scripts/shot-compare.py logs/<ticket>/old logs/<ticket>/new
# Only some shots: FILTER='^screen_hud' python scripts/shot-batch.py ...
```
