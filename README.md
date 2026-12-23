# Lyricod

English | [简体中文](README.zh-CN.md)

Lyricod brings synced lyrics to Windows with a floating Liquid Glass lyric island, featuring real-time background refraction, word-by-word highlighting, and fluid animations. Lyrics can also be displayed directly on the desktop or in a dedicated lyrics window.

Works with Spotify, QQ Music, NetEase Cloud Music, Apple Music, and other players supported by Windows media controls. Make it your own with translations, pronunciation, album-inspired colours, and customisable appearance.

[Download Lyricod](https://github.com/Indarkdust/Lyricod-App/releases)

![Lyricod Glass island with the Lifelike effect, floating over a detailed wallpaper that shows through its edges](assets/island-glass.en.gif)

## Ways to view lyrics

### Lyricod Island

The island floats at the top of the screen by default and highlights lyrics word by word as the song plays. It adjusts its width to the current line and can show translations, pronunciation, or the next line under it. Its accent colour can follow the album artwork or be one you choose, and can be applied to the entire island (off by default).

![Lyricod Island highlighting lyrics as music plays](assets/island.gif)

<details>
<summary>The accent colour applied to the entire island</summary>

![The island's mini player twice: above with white text, below with the song title, artist, times and translation in the album's colour](assets/island-accent.png)

</details>

By default, the island hides when the pointer moves onto it, so you can use what's behind it. To open the mini player, move sideways across the island, then down (up when the island is at the bottom of the screen). To have it always expand, always hide or stay as it is, change **When the pointer enters** in Settings › Lyricod Island.

In the mini player, rest the pointer on the progress bar to see the time at that point, if the player can seek. The island fades out shortly after playback pauses and comes back when it resumes.

![Expanding the lyric island into a mini player](assets/island-gesture.gif)

<details>
<summary>How to expand the mini player with the mouse</summary>

![Move sideways across the island, then move down](assets/island-gesture-guide.png)

</details>

A floating island can be moved anywhere on the screen. How you move it depends on **When the pointer enters**:

- **If it can expand** (the default): hold the open mini player for a moment, then drag.
- **If it's kept as is**: rest the pointer on the island, then drag the handle that appears.
- **If it only hides**: click **Move** in Settings › Lyricod Island › Floating options, then drag the island.

The island snaps to the centre as you drag it past the middle of the screen. Near an edge, it opens towards the inside of the screen. To attach it to the top edge instead, set **Island mode** to **Top of screen** in Settings › Lyricod Island.

![Holding the island's open mini player, dragging it across the screen and letting it snap to the centre](assets/island-move.gif)

![The floating island in the middle of the screen, near the top-left corner and near the bottom-right corner, each with a different song: the island hides as the pointer sweeps sideways across it, and moving down (or up near the bottom of the screen) opens the mini player towards the inside of the screen](assets/island-floating.en.gif)

**Lyricod Glass** gives the island a transparent background. New installs on Windows 11 start with it; you can switch to **Classic** in Settings › Lyricod Island › Theme. Under **Lyricod Glass options** you can choose:

- **Glass effect**: **Liquid**, the default, adds a slight blur, edge refraction and highlights. **Clear** shows what's behind the island as it is, and **Frosted** blurs it.
- **3D effect** (Liquid only): **Off**, **Bright**, **Soft** or **Lifelike**, the default. With Lifelike, light along the top and bottom brightens what shows through, and a dark line runs down the sides.
- **Album light** (Liquid only): the cover's colour tints the edge light and glows across the glass from the cover.
- **Glass tint** and **Transparency**, and with Liquid also **Blur** and **Edge refraction**.

<details>
<summary>The four 3D effects side by side</summary>

![The same glass island four times: top row Off and Bright, bottom row Soft and Lifelike](assets/glass-effects.png)

</details>

On newer Windows 11 versions (build 26100 or later, where Windows supports it), the island appears in screenshots and recordings with the Liquid effect on, including NVIDIA Instant Replay. On older versions, click **Show in screenshots** under Lyricod Glass options to show it for 10 seconds.

### Desktop lyrics

Display lyrics above other windows: the current line, and under it the translation, pronunciation, both, or the next line. Clicks pass through the lyrics. To move them, rest the pointer on them, then drag the handle that appears at the end of the line.

![Desktop lyrics with word-by-word highlighting, pronunciation and translation](assets/desktop-lyrics.gif)

![Resting the pointer on desktop lyrics, then dragging them by the handle that appears at the end of the line](assets/desktop-lyrics-move.gif)

### Lyrics window

View the whole song in a separate window, with optional album artwork in the background. The lyrics scroll with the music. If you scroll them yourself, the window returns to the current line a few seconds after you stop.

- Click a line to jump to it, if the lyrics are synced and the player can seek.
- Press Space to play or pause, Left or Right to go back or forward 5 seconds, and F11 for full screen.
- Click the pin to keep the window above other windows.
- While music plays and the pointer is still, the controls fade out. In a narrow window, only the buttons at the top do.
- If the window is open when you quit Lyricod, it opens again the next time Lyricod starts.

![Separate lyrics window with album art and the current line half sung](assets/lyrics-window.en.png)

In Settings › Lyrics window › Sung lyrics you can change how sung words are highlighted in this window. The default is **Sweep with a lift**, where each word rises a little as it's sung; the others are a colour sweep, a glowing sweep, and the whole line at once.

![Lyrics window with Sweep with a lift: sung words rise and glow](assets/lyrics-window-lift.gif)

### Tray panel

Click Lyricod's icon in the system tray to open its panel, where you can control playback, show or hide the lyric views, choose lyrics, or adjust the current song's timing. When nothing is playing, the panel has a button to open the player you last listened with. You can set global shortcuts for common actions in Settings › Shortcuts.

<img src="assets/tray-panel.en.png" alt="Lyricod tray panel with playback controls, the three lyric views, and lyric settings" width="360">

## Supported players

Lyricod reads playback information through Windows media controls. If a player appears there, Lyricod can usually follow it. This includes Spotify, QQ Music, NetEase Cloud Music, Apple Music, and some browser music players.

When several players are open, Lyricod follows the one that's playing. To follow just one, choose it in Settings › General › Follow. While it's open, Lyricod follows only that player and treats it as a music player: the island and desktop lyrics also show for songs without lyrics (not for browsers or videos).

To open your music player together with Lyricod, turn on **Open the music player when Lyricod starts** in Settings › General. When you start Lyricod yourself, it opens the player you last listened with (never a browser).

Some players do not report an accurate playback position. In that case, Lyricod keeps time itself, which may cause lyrics to drift after pausing or seeking. See the NetEase Cloud Music section below for details.

For videos, browsers and other apps, the island and desktop lyrics only show when matching lyrics are found. You can turn off **Look up lyrics for browsers and other apps** in Settings › Lyrics.

## Lyrics sources

Lyricod searches these sources. When you listen in NetEase Cloud Music or QQ Music, it starts with that one:

- **NetEase Cloud Music** and **QQ Music**
- **[LRCLIB](https://lrclib.net)**
- **[AMLL TTML DB](https://github.com/amll-dev/amll-ttml-db)**, a community collection of word-by-word lyrics with translations and pronunciation. It's used when the others have no synced lyrics, or only line-by-line ones, and it clearly has the same song.

When none of them has a song under the name your player shows, or only LRCLIB does, Lyricod asks Apple's iTunes Search for the name it has in another region, and searches again with that.

Depending on the song, you get word-by-word or line-by-line lyrics, translations and pronunciation. If NetEase Cloud Music has a song word by word and QQ Music only line by line, or the other way round, Lyricod can combine the word-by-word lyrics with the other one's translation.

With word-by-word lyrics, the pronunciation is highlighted as it's sung too. It's on for Japanese and Korean; you can add pinyin in Settings › Lyrics › Pronunciation for. Lyrics are saved on your PC and loaded from there next time.

If Lyricod finds the wrong song, open **Choose lyrics** to compare search results and preview the lyrics before selecting one. Your choice and any timing adjustment are saved for that song, even if you clear your saved lyrics.

![Choose lyrics dialog comparing search results and previewing lyrics](assets/choose-lyrics.en.png)

You can adjust timing for the current song from the tray panel or Settings › Lyrics. Settings › Lyrics also has an offset that applies to all songs.

## Download and install

Download the version for your PC from [Releases](https://github.com/Indarkdust/Lyricod-App/releases):

- **x64**: for most Windows PCs with Intel or AMD processors.
- **ARM64**: for Windows PCs with Arm processors.
- **Installer (setup.exe)**: installs for the current user without administrator access.
- **Portable (zip)**: extract the archive and run `Lyricod.exe`. Keep the `app` folder next to it.
- **Patch (patch-….zip)**: used by in-app updates; Lyricod downloads it by itself.

Once Lyricod is running, click its icon at the right end of the taskbar to open the tray panel. The icon may be behind the **^** arrow.

The app is currently unsigned, so Windows may display a warning the first time it runs. Check where you downloaded the file before deciding whether to proceed.

Lyricod checks for updates once a day. You can disable this in Settings › About. Both installed and portable versions support in-app updates. An update downloads only the changed files when it can, and the full version otherwise. You can also download a new version manually.

Settings, saved lyrics, downloaded fonts and an error log are stored in `%LOCALAPPDATA%\Lyricod` and are kept when you update or uninstall Lyricod. To remove the data as well, delete this folder.

When you report a problem, please include `lyricod.log` from that folder and the details shown in Settings › About › Diagnostics. The log can contain file paths with your Windows user name, so check it before sharing.

## NetEase Cloud Music lyrics out of sync?

NetEase Cloud Music generally reports which song is playing but does not provide Windows with its playback position. Lyricod therefore tracks time itself, so lyrics may drift after you pause or seek.

For more accurate sync, you can use **InfLink-rs**, a plugin that runs through **BetterNCM**. Both are made by other developers and change how NetEase Cloud Music runs. BetterNCM is no longer maintained, so a NetEase Cloud Music update may stop it working, and some antivirus software may warn about these add-ons. Install them only if you are comfortable with that.

The easiest way is through Lyricod: open Settings › General › NetEase Cloud Music lyrics sync. Lyricod downloads [a small helper](https://github.com/darkdust-c/Lyricod-CM-Helper) to install BetterNCM and InfLink-rs, and verifies the downloaded files before installation. NetEase Cloud Music restarts during setup, and Windows asks for administrator permission.

This setting appears when NetEase Cloud Music is installed, and supports 64-bit NetEase Cloud Music 3.x. If you'd rather install them manually:

1. Quit NetEase Cloud Music. Download and run `betterncm_installer.exe` from [BetterNCM Installer releases](https://github.com/std-microblock/BetterNCM-Installer/releases/latest).
2. Open NetEase Cloud Music and install **InfLink-rs** from the BetterNCM plugin store. Alternatively, download `InfLink-rs.plugin` from [InfLink-rs releases](https://github.com/apoint123/inflink-rs/releases/latest) and copy it to `C:\betterncm\plugins`.
3. Restart NetEase Cloud Music. InfLink-rs enables **SMTC** by default. If Lyricod still can't detect playback progress, check the InfLink-rs settings.

Lyricod will detect the additional playback information automatically. You can check this in Settings › About › Diagnostics.

InfLink-rs has been tested with NetEase Cloud Music 3.1.20 through 3.1.45 and 2.10.13. If a player update causes problems, check for an updated plugin. To remove the add-ons, use **Remove** in Settings › General › NetEase Cloud Music lyrics sync, or delete `msimg32.dll` from the NetEase Cloud Music installation folder. Do not install the older InfLink alongside InfLink-rs.

## Customisation

You can customise lyric fonts, sizes, colours, backgrounds, translations, pronunciation, island mode, theme and size, animations, hover behaviour, and global shortcuts. The island, desktop lyrics and lyrics window have separate display settings.

Lyrics use Microsoft YaHei by default. In Settings › General › Font you can choose another installed font, or download **MiSans** by Xiaomi or **LXGW WenKai Lite** (霞鹜文楷). MiSans is subject to Xiaomi's licence, and LXGW WenKai Lite is an open font under the SIL Open Font License. Lyrics use a newly chosen font immediately; the rest of Lyricod's text uses it after a restart.

## Privacy

To find lyrics, Lyricod sends the song title and artist to NetEase Cloud Music and QQ Music, and the title, artist, album and duration to LRCLIB. For the AMLL TTML DB, Lyricod downloads its song list from GitHub, jsDelivr or a mirror (gbclstudio.cn), at most every 6 hours, and looks songs up on your PC. It then downloads only the lyrics it needs, so the site they come from can tell which song that is. If a song can't be found by its name, or only LRCLIB has it, Lyricod also sends the title and artist to Apple's iTunes Search to look up its name in another region.

If **Look up lyrics for browsers and other apps** is on, the title and the artist or channel of what plays there are used for searches too. With it off, Lyricod only searches for music players and the player you chose under Follow (never a browser). It sends nothing else about what you browse or watch.

The island's audio bars use Windows audio APIs to read audio information from the current player. Lyricod does not record, save, or upload audio. You can turn off **Audio bars follow the music** in Settings › Lyricod Island.

Lyricod Glass's Liquid effect reads the part of the screen behind the island to draw the glass. The image stays on your PC and is not saved or uploaded. To turn this off, choose the Clear or Frosted effect, or the Classic island, in Settings › Lyricod Island.

Lyricod downloads Lyricod CM Helper from GitHub only when you choose to install, update or remove NetEase Cloud Music sync. To install or update, the helper downloads BetterNCM and InfLink-rs from their own releases, and Microsoft's Visual C++ runtime if it's missing.

Fonts are downloaded only when you choose to download one: MiSans from Xiaomi's servers, and LXGW WenKai Lite from GitHub.

Automatic update checks contact GitHub once a day and can be disabled in Settings › About. An update is downloaded from GitHub only when you choose to install it.

Lyricod's error log stays on your PC and is not uploaded.

## Requirements

- Windows 10 version 1809 or newer, x64 or ARM64.
- Music-reactive audio bars require Windows 11. On Windows 10, they use a preset animation.
- Lyricod Glass's Liquid effect requires Windows 11. On Windows 10, the island starts with the Classic theme; if you choose Lyricod Glass there, Clear is used in place of Liquid.

## Credits

Inspired by [Lyricify](https://github.com/WXRIW/Lyricify-App). Lyricod Island takes inspiration from WXRIW's Dynamic Lyrics Island design (CC BY-SA 4.0). QQ Music word-by-word lyric decryption code was ported from [Lyricify Lyrics Helper](https://github.com/WXRIW/Lyricify-Lyrics-Helper) (Apache License 2.0). Pinyin support uses [ToolGood.Words](https://github.com/toolgood/ToolGood.Words) (Apache License 2.0), and tray and window helpers use [WinUIEx](https://github.com/dotMorten/WinUIEx) (MIT). Lyricod Glass's liquid effect is drawn with [Win2D](https://github.com/microsoft/Win2D) by Microsoft.

Screenshots and demo GIFs may contain song lyrics, album artwork, and other third-party content for demonstration purposes. All such content belongs to its respective rights holders and is not covered by Lyricod's Apache License 2.0.

Lyrics belong to their respective copyright holders. Lyricod is not affiliated with Microsoft, NetEase, or Tencent.

## Licence

Lyricod is licensed under the [Apache License 2.0](LICENSE). Third-party code, assets, and licences are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
