# Vision
[![Downloads](https://img.shields.io/github/downloads/adamosmanski/Vision/total)](https://github.com/adamosmanski/Vision/releases)
[![Release](https://img.shields.io/github/v/release/adamosmanski/Vision?include_prereleases)](https://github.com/adamosmanski/Vision/releases)
[![License](https://img.shields.io/github/license/adamosmanski/Vision)](LICENSE)


**English** | [Polski](README.pl.md)

Turn your Android phone into a webcam for your Windows PC - with custom backgrounds and a teleportation effect.

Vision streams video from your phone's camera over Wi-Fi to your computer, where it appears as a regular webcam ("DirectShow Softcam") in Teams, Zoom, Discord, OBS, or any browser.

## Features

- **Phone as a webcam** - use the front or rear camera, choose the resolution (up to 1080p) and image quality.
- **Automatic connection** - your phone automatically discovers your computer on the local network without requiring you to enter an IP address.
- **Virtual camera** - video is available to any application that supports DirectShow cameras.
- **Custom backgrounds** - use an image or a looping video instead of your real background. Person segmentation runs on the GPU (DirectML), or on the CPU if no supported GPU is available.
- **Teleportation** - disappear and reappear in a trail of light (press **T**).

## Requirements

| | Minimum |
|---|---|
| Computer | Windows 10 or 11, 64-bit |
| Phone | Android 6.0 or later, with a camera |
| Network | Phone and computer on the same local network (Wi-Fi or Ethernet + Wi-Fi) |
| Custom backgrounds | A graphics card supporting DirectX 12 is recommended |

## Installation

### Computer

1. Download `Vision-Setup-<version>.exe` from the [Releases](https://github.com/adamosmanski/Vision/releases) page.
2. Run the installer. Windows may display a SmartScreen warning because the installer is not signed with a code-signing certificate — select **More info → Run anyway**.
3. The installer registers the virtual camera and adds firewall rules for **private** networks (TCP port 5000 and UDP port 5001).

### Phone

1. Download `Vision-<version>.apk` from the [Releases](https://github.com/adamosmanski/Vision/releases) page directly to your phone.
2. Open the file and allow installation from this source when prompted by Android.

## Usage

> The application interface is currently in Polish; English names are given in brackets.

1. Launch **Vision** on your computer.
2. Launch **Vision** on your phone and tap **Połącz z komputerem** (*Connect to computer*). Allow camera access when prompted during the first connection.
3. In Teams, Zoom, Discord, or another application, select **DirectShow Softcam** as your camera.

On the computer:

- **Obróć o 90°** (*Rotate 90°*) and **Odbij lustrzanie** (*Mirror*) modify the video sent to the virtual camera.
- **Tła** (*Backgrounds*) opens the background selection panel. **Dodaj tło…** (*Add background…*) copies the selected image or video to the library (`%AppData%\Vision\Backgrounds`). The most recently selected background is remembered.
- **Teleportacja (T)** (*Teleportation*) works when a background is enabled.

The preview window displays exactly what other people see.

## Troubleshooting

**Phone cannot find the computer**
- Both devices must be on the same network. Guest networks on routers often block communication between connected devices.
- In Windows, the network must be set to **Private** (*Settings → Network & Internet → Network properties*), because the firewall rules apply only to private networks.
- Make sure Vision is running on your computer — the status bar should display "Czekam na telefon" (*Waiting for phone*).

**Application cannot detect the "DirectShow Softcam" camera**
- Close the application (for example, also exit Discord from the system tray) and launch it again — the camera list is loaded at startup.
- 32-bit applications cannot detect the 64-bit virtual camera.

**Video is stuttering**
- Use a 5 GHz Wi-Fi network or connect your computer to the router via Ethernet.
- Lower the resolution or image quality on your phone.
- Disable battery optimization restrictions for Vision in your phone's battery settings.

**Video freezes when the phone screen turns off**
- Android stops the camera when the application moves to the background. Vision prevents the screen from turning off automatically, but manually locking your phone will interrupt streaming.

## Building from source

Requirements: Visual Studio 2026 with the **.NET desktop development** and **.NET Multi-platform App UI development (MAUI)** workloads, along with the Android SDK. The .NET SDK version is specified in `global.json`.

```bash
git clone https://github.com/adamosmanski/Vision.git
cd Vision
dotnet build Vision.slnx
dotnet test
```

The virtual camera requires one-time Softcam registration (run as administrator):

```bash
regsvr32 third_party\softcam\softcam.dll
```

### Repository structure

```
src/
  Vision.Protocol/   shared protocol for phone and computer (frames, discovery, ports)
  Vision.Desktop/    Windows application (WPF, MVVM): video reception, virtual camera, backgrounds, effects
  Vision.Mobile/     Android application (.NET MAUI, CameraX): camera capture and video streaming
tests/               unit tests
tools/               developer tools (e.g. Vision.TestSender: sends test video without a phone)
third_party/         third-party libraries bundled with the application
installer/           Windows installer script
docs/                documentation
```

### How it works

```
Phone (CameraX) → JPEG → TCP :5000 → FrameReceiver → FramePipeline → Softcam → Teams / Zoom / Discord
                                                         │
                                                         ├ FrameComposer: rotation, mirroring, 1280×720 framing
                                                         └ BackgroundCompositor: person mask (RVM), background, teleportation
```

The phone discovers the computer by broadcasting a UDP request on port 5001. The computer responds with its port number and name.

## License

Vision is distributed under the [GNU GPL v3.0](LICENSE) license.

The project uses libraries and models created by other authors — see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for details.
