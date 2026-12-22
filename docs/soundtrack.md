# Soundtrack System

The soundtrack system plays seasonal, context-aware background music in the style of life-sim sandboxes (Stardew Valley / Minecraft): one piece plays to completion, followed by a randomised silence where the ambient soundscape breathes, then another piece is drawn without immediate repeats.

## How it works

All rules live in [`content/data/soundtrack.json`](../content/data/soundtrack.json). Pure C# selection lives in `src/OpenSandbox2D/Audio/` (`SoundtrackCatalog`, `SoundtrackPlanner`, `SoundtrackSituation`, `SoundtrackSeason`, `ShuffleBag`, `WavStreamReader`); the MonoGame layer (`SoundtrackPlayer`) stays thin and streams PCM chunks through `DynamicSoundEffectInstance`.

- **Shuffle bag**: every eligible track for the current season, daypart, and situation plays once before any repeats, and no track plays twice in a row (unless it is the only eligible track).
- **Deliberate silences**: after a short opening gap (`firstGapSeconds`, 5–12 s), each completed track is followed by a randomised quiet spell (`gapSeconds`, 60–150 s).
- **Season & time of day**: checked when a track *starts*; an already-playing piece finishes naturally rather than cutting off mid-phrase. Daytime seasonal tracks stop queueing at **evening/dusk (`18:00` seasonal lighting hour)**, letting the evening and night nature soundscape (sourced crickets, pond/river frogs, night breeze, and sparse distant Tawny Owl calls) carry dusk through dawn, Stardew Valley style. In Winter, crickets and frogs fall silent and winter night air leads.
- **Context-aware situations**:
  - `outdoors` (1.0), `ride` (0.85, train cutscenes), `interior` (0.6 — softens without stopping when stepping indoors).
  - `venue` (`interior_bar`, `interior_como_tap`), `casino` (`interior_moscow_casino` or any open casino table), `arena` (`interior_arena_lobby`, `arena_*`, `royale_*`, active matches), `danger` (wanted stars ≥ 1 or within 25 s of gunfire/melee/explosions), and `title` all fade the score out to `0` and impose a `resumeGapSeconds` cool-down after leaving.
- **Ducking**: dialogue (`0.5`), non-mapped story cutscenes (`0.3`), pause menu (`0.35`), and scripted `CutsceneMusicEvent` cues smoothly duck active music. New tracks never start while paused or during a non-mapped cutscene.
- **Volume**: Music is balanced at a `70%` baseline (`Game1.MusicBaselineGain`) so ambience and SFX breathe cleanly. Settings includes an interactive clickable/draggable **Music volume** slider (`0..10`, default `7` / `70%`) stored in `saves/settings.json` (`GameSettings.MusicVolume`), applied to both seasonal soundtrack and venue music on top of master **Sound volume**.

## MP3 handling (zero new NuGet packages)

MonoGame DesktopGL 3.8.6.1 cannot decode `.mp3` at runtime, and `MediaPlayer`/`Song` is single-voice (cannot crossfade two overlapping pieces). Instead:

1. Source `.mp3` files live in `content/audio/soundtrack/`.
2. On macOS, an MSBuild `ConvertSoundtrack` target in `src/OpenSandbox2D/OpenSandbox2D.csproj` runs `/usr/bin/afconvert -f WAVE -d LEI16` incrementally before build whenever an `.mp3` is newer than its cached `.wav` in `content/audio/soundtrack/.cache/` (git-ignored).
3. On Linux or other platforms (or to force a rebuild), run:
   ```bash
   ./scripts/convert-music.sh          # incremental, uses afconvert or ffmpeg
   ./scripts/convert-music.sh --force  # reconvert all
   ```
4. At runtime, `SoundtrackPlayer` streams each cached 16-bit WAV from disk in short buffers (~0.37 s each, 4 ahead) through `DynamicSoundEffectInstance`, keeping RAM usage tiny while allowing multi-voice crossfades. Direct `.wav` entries in `soundtrack.json` also work as-is without conversion.

## Adding a new track

1. Drop the `.mp3` (or 16-bit PCM `.wav`) into `content/audio/soundtrack/` (for example `Autumn4.mp3` or `Night1.mp3`).
2. Add an entry to `"tracks"` in `content/data/soundtrack.json`:
   ```json
   {
     "id": "night_1",
     "file": "audio/soundtrack/Night1.mp3",
     "seasons": [],
     "times": ["night"],
     "situations": ["outdoors", "interior"],
     "volume": 0.55
   }
   ```
   - `seasons`: any combination of `spring`, `summer`, `autumn` (or `fall`), `winter`. Omit or leave `[]` for all seasons.
   - `times`: any daypart ids from `"dayparts"` (`morning`, `afternoon`, `evening`, `night`). Omit or leave `[]` for any time.
   - `situations`: any situation ids from `"situations"`. Omit or leave `[]` for any audible situation.
   - `volume`: `0.0`–`1.0` per-track balance before situation/duck/settings scaling.
3. Build with `~/.dotnet/dotnet build` on macOS (or run `./scripts/convert-music.sh` on Linux). Missing cached WAVs are logged and skipped cleanly without crashing.

## Seasons integration

`Game1.Soundtrack.cs` reads the active world season directly from `GameCalendar` (`Game1.Seasons` / `ISeasonSource`) via `SeasonNames.Id(_calendar.CurrentSeason)`. Changing the season with the `season <spring|summer|fall|winter>` console command, sleeping across a season boundary, or loading a save updates the eligible soundtrack pool immediately. `SoundtrackSeason.Normalize` maps both `"fall"` and `"autumn"` to the same seasonal pool.

## Playtesting & debug console

Open the debug console with `` ` `` (tilde):

- `music` or `music status` — prints current track or silence, remaining gap, season, daypart, situation, duck factor, and eligible track count.
- `music now` — ends the current silence gap immediately so a piece starts right away.
- `music skip` — fades out the current piece and crossfades into the next eligible piece.
- `music season <spring|summer|autumn|fall|winter|auto>` — overrides the season for testing, or returns to automatic world season.
