Sunset Dashboard — 0.3.3 media support

- Bluetooth audio: enabled by default for video conversions. When the source has audio, the converter creates a fourth file, <name>.audio.pcm, padded/trimmed to the indexed video duration. Copy all four files together to /videos. Uncheck for silent video.
- Music only: select an audio file (MP3, WAV, AAC, FLAC, etc.) and enable Music only to create 44.1 kHz stereo 16-bit PCM WAV. Copy WAV files to /music on the SD card.
- Original silent video workflow and presets remain available.
- Command line: --convert FFmpeg input output.mjpeg 24 9 smooth audio; --music FFmpeg input output.wav.
- Requires Sunset 0.3.3 for synchronized audio and the dedicated Music screen.

# Sunset Dashboard

Control and tools for [Sunset OS](https://github.com/MRHWCKRR/Sunset).

## CYD Media Converter 0.4

A portable native Windows 10/11 application that turns MP4, MOV, MKV and other formats into silent MJPEG videos compatible with Sunset's CYD Media OS firmware v0.1.16 and newer, including automatic portrait playback and variable aspect ratios.

- Video selection and drag-and-drop.
- Save directly to a microSD card's videos folder.
- Balanced, smaller files, higher quality 24 fps and Fast 24 fps presets (quality 13 for smaller JPEG frames).
- Aspect-preserving conversion without black padding; 480x320 or 320x480 maximum, with a smaller smooth profile. Sunset OS 0.1.17 Boost can upscale that profile using DMA.
- Conversion progress, cancellation and 64 KiB JPEG frame validation.
- Generates .mjpeg, .fps and .idx files without overwriting existing files.

## Getting started

Download [CYD-Media-Converter.exe](dist/CYD-Media-Converter.exe) and launch it. This is an unsigned portable build. FFmpeg is a separate dependency; use **Get FFmpeg / Refresh** or **Locate FFmpeg** in the application if needed.

Select a video and output folder (or SD card), choose a frame rate and maximum screen size or the smaller performance profile, and click Convert. Copy all three output files to /videos on the FAT32 card. Open Videos in Sunset OS and select the .mjpeg file.

See [README.txt](README.txt) for full setup, limitations and instructions.

## Build

Run build.ps1 in Windows PowerShell. The build uses the Windows .NET Framework C# compiler and produces CYD-Media-Converter.exe in the repository root.

Converter.cs implements conversion and frame validation. Program.cs implements the WinForms interface. FFmpeg is not bundled.

## Status

The Windows executable compiled and all four presets converted synthetic videos successfully, including paths with spaces and Unicode. Generated files and their exact per-frame seek offsets passed the firmware project's MJPEG validator; existing index files are protected against overwrite. Physical playback on the CYD and the one-time FFmpeg installation flow still need device/user verification. Audio is not supported yet.

