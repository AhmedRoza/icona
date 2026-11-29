<p align="center"><img src="docs/banner.gif" alt="icona" width="100%"></p>

# icona

Small icons. A tidier space.

**icona is a portable Windows app for folder icons, icon files and song tags.** Give any folder its own icon from a picture, convert images to `.ico`, edit the cover, details and lyrics inside music files, and rename files in bulk. It is one `.exe`: no installer, no admin rights, nothing left behind. English and Arabic, with an AMOLED black and a white theme.

<table>
<tr>
<td align="center"><img src="docs/screenshots/home.png" width="100%" alt="Home: drop icons to make folders"><br><sub>Folder icons</sub></td>
<td align="center"><img src="docs/screenshots/style.png" width="100%" alt="Style window"><br><sub>Style: shape and look</sub></td>
<td align="center"><img src="docs/screenshots/adjust.png" width="100%" alt="Adjust the picture"><br><sub>Style: adjust the picture</sub></td>
</tr>
<tr>
<td align="center"><img src="docs/screenshots/audio.png" width="100%" alt="Song details"><br><sub>Song cover, details and lyrics</sub></td>
<td align="center"><img src="docs/screenshots/rename.png" width="100%" alt="Rename tab"><br><sub>Bulk rename with formulas</sub></td>
<td align="center"><img src="docs/screenshots/light.png" width="100%" alt="White theme"><br><sub>White theme</sub></td>
</tr>
</table>

### Highlights

- **Folder icons:** drop images (ICO, PNG, JPG, WEBP) or an EXE/DLL and get one folder per icon, or give an existing folder an icon. Six fit modes, with previews. The icon lives inside the folder, so it stays when the folder moves.
- **Style window:** drop a picture or icon to edit it (fit, brightness, contrast, colour, rotate, flip, corners, border, shadow) and save it as ICO or PNG.
- **Audio:** edit title, artist, album, year, cover and lyrics (LRC, SRT, VTT, TXT) inside MP3, M4A, FLAC, OGG, OPUS and WMA files. Changes go to a checked copy first, so the original is never half-written.
- **Rename:** formulas with tokens, 25 ready examples, a `clear` shortcut and bracket clean-up. A rename can be undone with the round arrow.
- **Also:** cover art for videos, batch folders, Undo for folder changes, an optional right-click menu entry.
- **Portable and private:** settings, undo history and the WEBP decoder live in an `icona-data` folder beside the exe. Delete the exe and that folder and nothing is left. The registry is only used for the optional right-click menu (current user only, removed when you turn it off).

## Features

**Folder icons**
- Drop one or many images (ICO, PNG, JPG, WEBP) or an EXE/DLL. icona makes one new folder per icon, next to the image by default.
- Six fit modes for non-square images: Center, Crop, Stretch, As is (keeps the pixels, adds transparent padding, never enlarges), Circle (round icon, transparent corners) and Auto. Auto looks at the picture and picks one of the others: small pictures stay as is, pictures with see-through parts or very wide or tall ones are centered, plain borders or almost square pictures are cropped, and a centered subject with plain corners becomes a circle. The confirm window previews every mode on your image, shows what Auto chose and why, and the last choice is remembered.
- New folders can have an invisible name. Many invisible folders in the same place never clash.
- A confirm window shows the location, folder name and fit before anything is created. You can change them there.
- Existing folder: drop a folder and a window asks for the icon image. Drop an image on the square, or choose "From inside the folder" (you pick when it holds several images). Your files are never moved.
- Reset: drop one or many folders on the square to remove their icon. The icon is kept as a normal picture (`folder-icon.png`, the largest size) inside the folder, and icona removes `folder.ico` and the hidden `desktop.ini` link. If `desktop.ini` also holds other settings, such as a localized name or an info tip, only the icon lines are removed and the rest stays.
- The icon is stored inside the folder (`folder.ico` plus `desktop.ini` with a relative path), so it stays when the folder is moved, renamed or copied together with its hidden files.
- Folder to ICO converts the images of a folder into `.ico` files, saved next to that folder. Refresh icons asks Windows to redraw them. Restart Windows Explorer closes and reopens Explorer after a confirmation.
- Optional "icona" entry in the right-click menu of folders and video files. It is written for the current Windows user only (HKCU, no admin) and turning it off deletes every key it wrote.
- Undo: the round arrow at the top takes back the last folder change (previous icon restored, a folder icona created is removed again, a moved video goes back). The last 10 changes are kept.
- Batch tab: drop many folders at once. Each folder takes its icon from a picture inside it (the one named `cover`, otherwise the first by name). Folders without a picture are skipped and listed; a problem in one folder never stops the others.
- Save folder icon as PNG: drop a folder with a custom `.ico` icon on the box under the Reset square.
- Style: size inside the icon, corner roundness, border colour, background colour, soft shadow, gloss, and one-click templates (circle, rounded, shadow, gloss). It works with every fit mode including Auto, with Batch, Video and New folders, and is remembered. It does not change ready-made `.ico`, EXE or DLL icons.
- Reset keeps the icon as a picture and sends `folder.ico` to the Recycle Bin. A red Settings option, "Permanently delete icon", deletes it for good instead (with a confirmation).
- Every message and confirmation uses an app-styled window, in English or Arabic.
- Video folder: drop a video, then drop an image or take one from the video's folder. The video moves into a new folder beside it, without copying. The folder has no visible name, like the other tabs, unless you turn that off in Settings.
- Every result is saved next to the original by default.

**Cover art (video and audio files)**
- Drop a video or song on the left square and a picture on the right square (ICO, PNG, JPG, WEBP, EXE, DLL), then press Embed cover. The file is edited in place, safely: a copy is made beside it, checked, and only then replaces the original. If anything fails the original is left untouched.
- Tested formats: MP4, M4V, MOV, 3GP, 3G2, MKV, WebM, WMV (video) and MP3, M4A, AAC, FLAC, OGG, OPUS, WMA, WAV, MKA (audio). Streams are never re-encoded.
- Not supported: AVI and FLV (no cover standard), fragmented MP4 and live-recorded MKV (refused, file untouched).
- Whether Windows Explorer shows the picture as the thumbnail depends on Windows and the format.

**Audio**
- Drop a song (MP3, M4A, FLAC, OGG, OPUS, WMA) and edit title, artist, album and year.
- Existing tags fill in by themselves; missing ones stay empty.
- Drag a cover image onto the cover square (JPG and PNG are stored byte for byte, other formats become JPEG).
- Drop a lyrics file (`.srt`, `.lrc`, `.vtt` or `.txt`) on the lyrics square. SRT and VTT keep every timing: they are stored as LRC lines, and MP3 files also get a synchronised-lyrics frame (SYLT).
- The song is written to a temporary copy, checked, then replaces the original. If anything fails the original stays untouched.

**Settings** (gear button)
- Theme: AMOLED black or white. Language: English or Arabic.
- Your own UI font: pick a `.ttf` or `.otf` file. It is only read, not installed. If the file is missing or broken icona goes back to the default font.
- Right-click menu entry, invisible-name default, check for updates, and a window that explains every setting.
- Portable: everything icona saves (settings `icona.ini`, undo history `undo.json`, and the WEBP decoder the first time you open a WEBP) goes into one folder, `icona-data`, next to the exe. Nothing is written to AppData, Temp or the registry. Delete the exe and that folder and nothing is left. If the exe is in a read-only folder, icona tells you instead of saving somewhere else.
- Style window: drop an icon or a picture into it to edit it (fit, brightness, contrast, colour, rotate, flip, corners, border, shadow) and save it as ICO or PNG.
- Folder to ICO: an "Open icons folder" button opens the result folder in Explorer.
- Rename tab: an Examples window with about 25 ready formulas and the result of each, a `clear` shortcut (empties every name, keeps the extension), and an option to remove only the bracket signs while keeping the words inside.
- The only registry entry icona can write is the optional right-click menu (Settings, tick box). It is written under HKCU only and unticking removes every key it wrote.

## Download and run

Download `icona.exe` from the latest release and double-click it. Windows 10/11, x64. The .NET runtime is inside the file, which is why it is about 50 MB. `icona.ico` is the app icon, provided separately.

The exe is not code-signed, so Windows SmartScreen may warn about an unknown app. Check the SHA-256 shown on the release page.

## Build from source

Install the .NET 10 SDK, then run:

```powershell
dotnet publish FolderIcon.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o dist
```

or run `build.cmd`. The output is `dist\icona.exe`.

C# / WinForms. Packages: TagLibSharp (audio tags). Image conversion is built in. WEBP decoding uses a small native DLL built from libwebp 1.6.0 (`vendor/`).

## Rename tab
Drop files or a folder (its files are renamed, not deeper folders unless chosen). Write a formula with tokens ({title}, {ep}, {num}, {resolution}, {date}, {n}, {created}, {size}, ...), plain-text or regex find and replace, case change, separator cleanup, bracket removal, and a remove-words list. Live cards show old and new names; clashes are numbered or skipped; every change goes into Undo.

## Repository layout

- `src/` C# source files
- `assets/` app icon (`AppIcon.ico`) and logos
- `docs/` banner, screenshots and `BUILD-INFO.txt`
- `vendor/` the WEBP decoder (libwebp 1.6.0) and its licences
- `FolderIcon.csproj`, `build.cmd` build the app, `app.manifest` is the Windows manifest
- `LICENSE` MIT licence
- `SHA256SUMS.txt` SHA-256 of the released `icona.exe`, `THIRD-PARTY-NOTICES.txt` third-party licences

## Notes

- Windows Explorer may need F5 or the Refresh icons button to show a new icon at once.
- Not every music player shows embedded covers, lyrics or timed lyric lines.
- Third-party licences: `THIRD-PARTY-NOTICES.txt` and the files in `vendor/`.

## License

icona is released under the MIT licence, see `LICENSE`. Third-party components keep their own licences (`THIRD-PARTY-NOTICES.txt`, `vendor/`).

## Contact

Ahmed Roza
WhatsApp: https://wa.me/201095064150
Instagram: https://www.instagram.com/ahmed_roza_
