<p align="center"><img src="docs/banner.gif" alt="icona" width="100%"></p>

# icona

Small icons. A tidier space.

icona is a portable Windows app that puts your own icons on folders, turns images into `.ico` files, and edits the cover, details and lyrics inside song files. One `.exe`, no installer, no admin rights, nothing written to the registry.

![icona](docs/screenshots/main-dark.jpg)

## Features

**Folder icons**
- Drop one or many images (ICO, PNG, JPG, WEBP) or an EXE/DLL. icona makes one new folder per icon, next to the image by default.
- Five fit modes for non-square images: Center, Crop, Stretch, As is (keeps the pixels, adds transparent padding, never enlarges) and Circle (round icon, transparent corners). The confirm window previews each mode on your image, and the last choice is remembered.
- New folders can have an invisible name. Many invisible folders in the same place never clash.
- A confirm window shows the location, folder name and fit before anything is created. You can change them there.
- Existing folder: drop a folder and a window asks for the icon image. Drop an image on the square, or choose "From inside the folder" (you pick when it holds several images). Your files are never moved.
- Reset: drop one or many folders on the square to remove their icon.
- The icon is stored inside the folder (`folder.ico` plus `desktop.ini` with a relative path), so it stays when the folder is moved, renamed or copied together with its hidden files.
- Folder to ICO converts the images of a folder into `.ico` files, saved next to that folder. Refresh icons asks Windows to redraw them. Restart Windows Explorer closes and reopens Explorer after a confirmation.
- Optional "Change icon" entry in the right-click menu.
- Video folder: drop a video, then drop an image or take one from the video's folder. The video moves into a new folder beside it, without copying.
- Every result is saved next to the original by default.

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
- Settings are saved in `icona.ini` next to the exe (or in `%LOCALAPPDATA%\icona` if that folder is read-only).

## Screenshots

| Existing folder | Fit preview |
|---|---|
| ![Existing folder](docs/screenshots/existing-folder.jpg) | ![Fit preview](docs/screenshots/confirm-fit.jpg) |

| Audio tab | Song details |
|---|---|
| ![Audio tab](docs/screenshots/audio-tab.jpg) | ![Song details](docs/screenshots/audio-details.jpg) |

| Settings | Light theme |
|---|---|
| ![Settings](docs/screenshots/settings.jpg) | ![Light theme](docs/screenshots/main-light.jpg) |

## Download and run

Download `icona.exe` from the latest release and double-click it. Windows 10/11, x64. The .NET runtime is inside the file, which is why it is about 50 MB. `icona.ico` is the app icon, provided separately.

The exe is not code-signed, so Windows SmartScreen may warn about an unknown app. Check the SHA-256 shown on the release page.

## Build from source

Install the .NET 10 SDK, then run:

```powershell
dotnet publish FolderIcon.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
```

or run `build.cmd`. The output is `dist\icona.exe`.

C# / WinForms. Packages: TagLibSharp (audio tags). Image conversion is built in. WEBP decoding uses a small native DLL built from libwebp 1.6.0 (`vendor/`).

## Notes

- Windows Explorer may need F5 or the Refresh icons button to show a new icon at once.
- Lyrics are not synced. `.lrc` timestamps stay in the text.
- Not every music player shows embedded lyrics or covers.
- Third-party licences: `THIRD-PARTY-NOTICES.txt` and the files in `vendor/`.

## Contact

Ahmed Roza
WhatsApp: https://wa.me/201095064150
Instagram: https://www.instagram.com/ahmed_roza_
