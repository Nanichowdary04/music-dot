# Music Dot

A lightweight, Dynamic Island-style music pill for Windows 10/11 built with PowerShell, WPF, and procedural 3D characters (`Viewport3D`). It sits as a tiny `18×18` floating dot at the top center of your screen, expands smoothly on the desktop or when clicked, and auto-hides behind full-screen apps and games.

No installs, no Node/Python runtime, no third-party dependencies — Windows PowerShell 5.1 and .NET Framework 4.x are already built into Windows.

---

## Features

- **Dynamic Island pill:** Collapses to an `18×18` pulsing dot; expands into a compact `248×106` player (`+34px` when synced lyrics are active).
- **10 Animated 3D Characters** (built procedurally in [`Heroes3D.cs`](Heroes3D.cs), zero external assets needed, ordered so the featured mystic/Asgardian heroes appear first):
  - **Thor** — solo heroic flight through a roaring atmospheric thunder storm (drifting indigo-cyan clouds, forked plasma lightning, wind-driven rain & sparks), dual-wielding forged Mjölnir (Nordic Triquetra runes, leather grip & strap) and Stormbreaker (Groot-bark handle, glowing curved blade)
  - **Scarlet Witch (Wanda)** — levitating Chaos Magic spellcaster with armored crimson corset, iconic horned crown/tiara, flowing auburn hair & cape, glowing red eyes, and counter-spinning **Chaos Magic hex orbs** inside a pulsing ruby halo
  - **Doctor Strange** — levitating Sorcerer Supreme with layered navy tunic, high-collared billowing **Cloak of Levitation**, glowing emerald **Eye of Agamotto**, silver temple streaks, and counter-spinning golden **Eldritch Mandalas** backed by a glowing sling-ring portal
  - **Loki** — God of Mischief in emerald-and-gold Asgardian armor with flowing green cape, curved sweeping **golden horned crown**, upright glowing **Chitauri Scepter**, and counter-spinning emerald-gold illusion rune magic
  - **Captain America** — tactical Avengers sprint with winged **`A`** helmet, chest star, red boots/gloves, and his gleaming concentric red/white/blue **Vibranium Shield**
  - **Black Panther** — fast feline sprint in matte-obsidian vibranium armor with silver claw necklace, glowing violet kinetic veins, extended silver claws, and pulsing purple kinetic shockwave ripples
  - **Iron Man** — horizontal supersonic flight with cyan/white boot and palm jets
  - **Spider-Man** — pendulum web-swinging with a taut 3D web line
  - **Moon Knight** — gliding/flying with wrapped mask, gold crescent chest disc, and silver-slate cape
  - **Batman** — forward-leaning Arkham sprint with scalloped cape
- **Smart mood, energy & color matching:** Automatically picks the hero that matches the **song's exact title**, **mood/genre** (e.g. aggressive/heavy/phonk/mass → **Thor**, Black Panther, or Batman; dark/chaos/swagger → **Scarlet Witch** or **Loki**; cosmic/ambient → **Doctor Strange**; calm/romantic/lo-fi → **Moon Knight**; party/pop → **Spider-Man**; heroic/EDM → **Captain America** or **Iron Man**), **live audio energy**, **and the album cover's dominant color** (crimson → Scarlet Witch, emerald → Loki, gold → Doctor Strange, cyan → Thor, purple → Black Panther, royal blue → Captain America, orange → Iron Man, silver → Moon Knight, dark → Batman). Toggleable from the right-click **Character** menu (along with an optional `20s` showcase cycle).
- **Live audio-reactive equalizer & edge glow:** Reads real Windows Core Audio peaks via COM (`IAudioMeterInformation`) in compiled C# to drive the equalizer bars, subtle border opacity pulse, and hero energy bounce.
- **Synced karaoke lyrics:** Fetches timed lyrics from [lrclib.net](https://lrclib.net) with a smooth gradient sweep across the current line, plus automatic transliteration to English letters for Hindi, Bengali, Punjabi, and Gujarati lyrics.
- **Vector trails & seek bursts:** Each hero shows a subtle motion trail and fires a brief burst animation when you scrub the progress bar.
- **Dual-purpose clock:** Hover for date, battery %, and CPU %; click to cycle **Time → Date → Battery → CPU/RAM → Sleep timer**.
- **Smart system peeks:** Briefly expands the dot for song changes, charging/low battery, Bluetooth/wired headphone connections (with battery %), volume/mute changes, Caps Lock toggle, and clipboard copies.
- **Sleep timer:** Right-click → **Sleep timer** → `15`, `30`, or `60` minutes.
- **Album-art dynamic theming:** Extracts vivid colors from the active cover art for the border, background glow, bars, progress bar, and karaoke highlight.
- **Works with any Windows media player:** Spotify, YouTube Music (desktop app or browser), Apple Music, VLC, Chrome, Edge — anything using Windows SMTC.
- **Optional in-app YouTube Music search:** Connects to a local YouTube Music desktop app API Server plugin (`127.0.0.1:26538`), or opens the search in your browser if no key is configured.

---

## Requirements

- **Windows 10 or Windows 11** (64-bit)
- **Built-in components only:** Windows PowerShell 5.1, Windows Script Host (`wscript.exe`), and .NET Framework 4.x (preinstalled on Windows 10/11)
- Internet access is only needed if you want synced lyrics from `lrclib.net`

---

## Setup on Another PC

### 1. Download or clone the repo

```powershell
git clone https://github.com/Nanichowdary04/music-dot.git
cd music-dot
```

Or click **Code → Download ZIP** on GitHub and extract it anywhere (folders with spaces in the path are fully supported).

### 2. Run Music Dot

Double-click **`Start Music Dot.cmd`**.

- On the **first launch**, it takes a few extra seconds to compile `MusicDot.dll` and `Heroes3D.dll` into the same folder for fast future startups.
- The `18×18` dot will appear at the top center of your primary display.
- It uses `start.js` so there is no flashing console window and it automatically restarts if killed unexpectedly. Choosing **Quit Music Dot** from the right-click menu exits cleanly.

> **Note:** If you move the folder or update `MusicDot.ps1` / `Heroes3D.cs`, the `.dll` caches automatically rebuild on the next launch.

### 3. (Optional) Start automatically with Windows

1. Press `Win + R`, type `shell:startup`, and press **Enter**.
2. Right-click **`Start Music Dot.cmd`** → **Create shortcut** (or **Show more options → Create shortcut** on Windows 11).
3. Move that shortcut into the Startup folder you opened.

*(Do not copy the `.cmd` file directly—keep a shortcut pointing to the folder containing `MusicDot.ps1`, `Heroes3D.cs`, and `start.js`.)*

### 4. (Optional) Connect in-app YouTube Music search

Music Dot works with Spotify, browsers, and YouTube Music **without** this step (the search button falls back to opening your browser).

If you use the YouTube Music desktop app (`th-ch/youtube-music` / Pear Desktop) with its **API Server** plugin enabled on `http://127.0.0.1:26538`:

1. Enable **API Server** inside the YouTube Music desktop app plugins and obtain your Bearer token.
2. Save it encrypted for **your Windows user** in the `music-dot` folder by running this in PowerShell inside the folder:

```powershell
$token = Read-Host "Paste your YouTube Music API token" -AsSecureString
$token | ConvertFrom-SecureString | Set-Content -LiteralPath ".\youtube-music.key" -Encoding UTF8
```

3. Restart Music Dot.

> `youtube-music.key` is encrypted with Windows DPAPI for the specific user/PC that created it and is listed in `.gitignore`. **Never copy someone else's `.key` file**—generate a fresh one on each PC (if a foreign or corrupt key file exists, Music Dot safely ignores it).

### 5. (Optional) Add custom PNG characters

Drop transparent `.png` files into the `pictures\` folder:
- Files starting with `fly-` (for example `fly-superman.png`) glide horizontally with glowing cyan boot jets.
- All other `.png` files bounce along the progress line alongside the 3D heroes.

---

## Controls & Usage

| Action | Result |
|---|---|
| Click the dot | Expand the player |
| Click the player background | Collapse back to the dot |
| Hover over the clock | Peek `Date · Battery % · CPU %` |
| Click the clock | Cycle `Time → Date → Battery → CPU/RAM → Sleep timer` |
| Click the progress bar | Seek to that position (triggers a seek burst!) |
| Click the search icon (`🔍`) | Open song search (`Esc` closes) |
| Right-click anywhere on Music Dot | Choose **Character**, toggle **Auto-match hero to mood**, set **Sleep timer**, or **Quit Music Dot** |

---

## Customization

Open `MusicDot.ps1` and edit the settings block at the top:

```powershell
$DotSize = 18          # collapsed dot diameter (px)
$PlayerWidth = 248     # expanded player width (px)
$PlayerHeight = 106    # expanded player height without lyrics (px)
$LyricsHeight = 34     # extra height when lyrics are shown (px)
$ClockSize = 12        # clock font size
$ClockFont = 'Bahnschrift'
$TopGap = 6            # distance from top of screen (px)
$InsideColor = 0.28    # album-art tint strength inside the box (0 = black)
$CloseAfter = 1.5      # seconds before shrinking after mouse leaves
$PeekSeconds = 3       # duration of toast peeks
$LowBattery = 20       # low-battery alert threshold (%)
```

---

## Troubleshooting

- **Nothing appears after double-clicking `Start Music Dot.cmd`:**
  - Check `MusicDot.log` in the same folder for launch status.
  - Make sure you're not in a full-screen game/video/presentation (Music Dot auto-hides for full-screen notification states `2–4`).
  - If Windows SmartScreen blocks the `.cmd`, click **More info → Run anyway** (or right-click `MusicDot.ps1`, `Heroes3D.cs`, `start.js`, `Start Music Dot.cmd` → **Properties → Unblock**).
- **PowerShell script policy error:**
  - `Start Music Dot.cmd` and `start.js` already pass `-ExecutionPolicy Bypass`. If you run `MusicDot.ps1` directly from a terminal, use:
    ```powershell
    powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\MusicDot.ps1
    ```
- **Force a clean rebuild after editing:**
  - Quit Music Dot, delete `MusicDot.dll` and `Heroes3D.dll`, and launch `Start Music Dot.cmd` again.
- **No lyrics showing:**
  - Lyrics are matched by title, first artist, and song length (`±4s`) from `lrclib.net`. Web videos without an artist name skip lyrics lookup automatically.
- **High CPU or want to disable animations:**
  - Music Dot automatically pauses 3D hero and progress-bar animations whenever it is collapsed to the dot, and respects Windows' system animation setting (`Settings → Accessibility → Visual effects → Animation effects`).

---

## Repository Contents

- `MusicDot.ps1` — Main WPF Dynamic Island UI, WinRT media controls, Core Audio meter, lyrics, peeks, and search
- `Heroes3D.cs` — Procedural C# WPF `Viewport3D` character engine (Thor, Scarlet Witch, Doctor Strange, Loki, Captain America, Black Panther, Iron Man, Spider-Man, Moon Knight, Batman)
- `start.js` — Hidden launcher with auto-restart (handles paths with spaces on Windows 10 & 11)
- `Start Music Dot.cmd` — One-click launcher
- `pictures/.gitkeep` — Optional drop-in folder for custom PNG characters
