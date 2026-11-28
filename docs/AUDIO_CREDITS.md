# Audio Credits, Generation & WebGL Import Guide (`Wonka Edition`)

## 1. Copyright Notice (Why the 2005 Film OST Is Excluded)

The soundtrack of *Charlie and the Chocolate Factory* (2005, composed by Danny Elfman / Warner Bros.) is protected by active commercial copyright and **must not** be bundled in this repository or its WebGL builds.

Instead, *Incremental Explosions (Wonka Edition)* uses a 100% copyright-safe audio setup:
- **SFX (51 clips):** Synthesized offline into real `.wav` files by [`tools/generate_sfx.py`](../tools/generate_sfx.py) (zero runtime `AudioClip.Create`, fully WebGL-safe, original CC0/project-owned).
- **BGM (5 tracks):** Curated **CC-BY 4.0** Kevin MacLeod (Incompetech) playlist bundled in `ProyectoIntegrador/Assets/Resources/Audio/Music/`.

---

## 2. Regenerating Offline SFX (`tools/generate_sfx.py`)

Requires only **Python 3** (standard library only — `wave`, `math`, `struct`, `random`, `os`; zero `pip` packages):

```bash
python3 tools/generate_sfx.py
```

This generates and self-validates all **51 mono 22050 Hz 16-bit PCM `.wav`** files under:
```text
ProyectoIntegrador/Assets/Resources/Audio/SFX/
```

---

## 3. CC-BY 4.0 Background Music (Kevin MacLeod / Incompetech)

These 5 tracks from [incompetech.com](https://incompetech.com/music/royalty-free/music.html) live in:

```text
ProyectoIntegrador/Assets/Resources/Audio/Music/
```

Rename them with the `bgm_menu_*` / `bgm_gameplay_*` prefixes so `UnityAudioService` auto-assigns them with zero Inspector configuration:

| Slot | Original Track (Kevin MacLeod) | Recommended Drop-In Filename | Role |
|---|---|---|---|
| Menu | *Magic Escape Room* | `bgm_menu_magic_escape_room.mp3` (or `.ogg`) | Main Menu loop |
| Gameplay 1 | *Grand Dark Waltz Allegro* | `bgm_gameplay_01_grand_dark_waltz_allegro.mp3` | Gameplay ShuffleBag |
| Gameplay 2 | *The Cannery* | `bgm_gameplay_02_the_cannery.mp3` | Gameplay ShuffleBag |
| Gameplay 3 | *Scheming Weasel (Faster)* | `bgm_gameplay_03_scheming_weasel_faster.mp3` | Gameplay ShuffleBag |
| Gameplay 4 | *Darkest Child* | `bgm_gameplay_04_darkest_child.mp3` | Gameplay ShuffleBag |

### Required Attribution Text (CC-BY 4.0)

Include the following credit block in the project README, credits screen, or build release notes when shipping with any of the fallback tracks above:

> *"Magic Escape Room", "Grand Dark Waltz Allegro", "The Cannery", "Scheming Weasel (Faster)", "Darkest Child"*
> Kevin MacLeod (incompetech.com)
> Licensed under Creative Commons: By Attribution 4.0 License
> http://creativecommons.org/licenses/by/4.0/

---

## 4. Custom Override via `WonkaAudioLibrary` (Drag-and-Drop in Unity Inspector)

Any music track or SFX category can be replaced without editing code:
1. In Unity Editor, create (or select) a `WonkaAudioLibrary` asset (`Assets -> Create -> Incremental Explosions -> Wonka Audio Library`).
2. Assign it to the `WonkaAudioLibrary` field on `UnityAudioService` (attached via `GameBootstrapper` or placed in the scene).
3. Drag and drop your custom `AudioClip` assets into `menuMusic`, `gameplayMusicTracks`, or any SFX array (`explosionClips`, `critImpactClips`, `enemyDeathSets`, `coin*Clips`, etc.).
4. Any field left empty automatically falls back to `Resources/Audio/SFX` and `Resources/Audio/Music`.

---

## 5. Recommended Unity Inspector Import Settings (WebGL Budget)

Apply these settings to imported `AudioClip` assets in Unity Inspector (especially before building for **WebGL**):

| Category | Path | Force To Mono | Load In Background | Load Type | Compression Format | Quality / Sample Rate |
|---|---|---|---|---|---|---|
| **BGM (Music)** | `Assets/Resources/Audio/Music/*` | Off (Stereo) *(or On if targeting < 5 MB total)* | On | `CompressedInMemory` | `Vorbis` | Quality `60%` / Override Sample Rate `22050`–`32000 Hz` |
| **SFX (51 clips)** | `Assets/Resources/Audio/SFX/*.wav` | **On** | Off | `DecompressOnLoad` | `ADPCM` or `Vorbis` (Quality `70%`) | `Preserve Sample Rate` (`22050 Hz` native) |

### WebGL Memory Budget Notes
- **SFX:** All 51 `.wav` clips stay well under `2.5 MB` uncompressed total (typically ~0.7–1.2 MB), so `DecompressOnLoad` guarantees zero playback latency on rapid multi-hit crits and coin combos.
- **BGM:** 5 tracks of ~90–120 s at `22–32 kHz` Vorbis (`CompressedInMemory`) occupy ~6–10 MB total in WebGL heap while supporting seamless 2.5 s dual-`AudioSource` crossfading.
