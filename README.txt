Sunset Dashboard — 0.3.3 media support

- Bluetooth audio: enabled by default for video conversions. When the source has audio, the converter creates a fourth file, <name>.audio.pcm, padded/trimmed to the indexed video duration. Copy all four files together to /videos. Uncheck for silent video.
- Music only: select an audio file (MP3, WAV, AAC, FLAC, etc.) and enable Music only to create 44.1 kHz stereo 16-bit PCM WAV. Copy WAV files to /music on the SD card.
- Original silent video workflow and presets remain available.
- Command line: --convert FFmpeg input output.mjpeg 24 9 smooth audio; --music FFmpeg input output.wav.
- Requires Sunset 0.3.3 for synchronized audio and the dedicated Music screen.

SUNSET DASHBOARD - CYD MEDIA CONVERTER 0.4
Windows 10/11 â€¢ Sunset OS 0.1.16 or newer for variable-size and portrait media.

GET STARTED
1. Extract this ZIP, then double-click CYD-Media-Converter.exe.
2. If FFmpeg is missing, click Get FFmpeg / Refresh. Choose Yes to install
   FFmpeg Essentials using Windows Package Manager, or No to open the
   download website https://www.gyan.dev/ffmpeg/builds/.
   If installing manually, extract the FFmpeg ZIP and click Locate FFmpeg
   to choose its bin\ffmpeg.exe. FFmpeg is a separate free dependency.
3. Browse for a video or drag one into the application.
4. Choose a destination folder, or SD card... and select the card root.
   The latter creates the videos folder on the selected card.
5. Choose 24 fps or a 15 fps preset. Maximum screen size is checked by default; uncheck it for potentially smoother video. Click Convert.
6. When conversion is complete, all three .mjpeg, .fps and .idx files are in the
   selected folder. If saving to PC, copy all three to /videos on your card.
7. Safely eject the FAT32 card, insert it into the powered-off CYD,
   reconnect power, launch Videos, and select the .mjpeg file.

PRESETS
Balanced:          15 fps, quality 9
Smaller files:     15 fps, quality 13
Higher quality:    15 fps, quality 6
24 fps:            24 fps, quality 9
Fast 24 fps:       24 fps, quality 13 (smaller JPEGs, reduced detail)

All preserve aspect ratio without adding black padding. Maximum screen size uses up to 480x320 (landscape) or 320x480 (portrait). Uncheck it for the smaller performance profile, up to 320x240 or 240x320. Reconvert older videos to remove their baked-in converter padding. Full-size video may play below 24 FPS. Sunset OS 0.1.17 Boost mode can upscale smaller source frames to fill the screen with a faster DMA strip path; try Fast 24 fps with maximum size unchecked if full-size clips are too slow. Video is silent, because
the current firmware does not support audio yet. 24 fps is not guaranteed
to run smoothly on an ESP32. Converted files can be larger than MP4.
FAT32 has a per-file maximum of just under 4 GiB. Split longer videos if
needed. Existing files are never overwritten by conversion. The converter
validates every JPEG frame against the firmware's 64 KiB frame buffer.
The .idx sidecar records exact frame offsets for the Sunset player timeline.
Keep it with the matching video and .fps files; older firmware ignores it.

FFmpeg installation is optional until you attempt conversion, and requires
internet access if it is not installed. The app itself runs offline.
If Windows Package Manager is unavailable, use the manual download method.
If Windows displays a warning for the unsigned executable, you can inspect
the included source and build it yourself before deciding whether to run it.

BUILD FROM SOURCE
The portable WinForms application is written in C# and uses the Windows
.NET Framework 4.x. Run build.ps1 with Windows PowerShell if you want to
rebuild. Converter.cs contains the conversion and validation logic;
Program.cs contains the UI. FFmpeg is not distributed in this archive.
