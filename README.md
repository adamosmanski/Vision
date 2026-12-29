# Vision
[![Downloads](https://img.shields.io/github/downloads/adamosmanski/Vision/total)](https://github.com/adamosmanski/Vision/releases)
[![Release](https://img.shields.io/github/v/release/adamosmanski/Vision)](https://github.com/adamosmanski/Vision/releases)
[![Build](https://github.com/adamosmanski/Vision/actions/workflows/ci.yml/badge.svg?branch=dev)](https://github.com/adamosmanski/Vision/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/adamosmanski/Vision)](LICENSE)
[![AppImage](https://img.shields.io/badge/AppImage-catalog-1F6FEB?logo=linux&logoColor=white)](https://appimage.github.io/Vision/)
[![buycoffee.to](https://img.shields.io/badge/buycoffee.to-%E2%98%95-FFDD00)](https://buycoffee.to/laos144)


**English** | [Polski](README.pl.md)

Turn your Android phone - or any webcam - into a smarter camera for your Windows, Linux or Mac (Linux and macOS support is experimental), with custom backgrounds and 20 teleport effects.

Vision streams video from your phone's camera over Wi-Fi to your computer, where it appears as a regular webcam ("Vision Virtual Camera" on Windows, a `v4l2loopback` camera named "Vision Virtual Camera" on Linux, "OBS Virtual Camera" on macOS) in Teams, Zoom, Discord, OBS, or any browser.

## Features

- **Phone as a webcam** - use the front or rear camera, choose the resolution (480p, 720p, 1080p) and image quality.
- **Computer cameras too** - built-in laptop cameras and USB webcams work as a video source as well.
- **Pairing with your computer** - pair the phone once by scanning a QR code or entering a PIN; after that it connects to your computer automatically, even when other computers with Vision are on the same network (dorms, offices). No IP address needed.
- **USB cable** - connect the phone with a cable instead of Wi-Fi: Vision sets the connection up by itself (USB debugging has to be turned on once).
- **Encrypted video** - the picture travels between the phone and the computer encrypted.
- **H.264 and 1080p** - the phone sends hardware-encoded H.264 video (several times less data than JPEG), and the virtual camera can run at 720p or 1080p and 30 or 60 fps. The bitrate follows your Wi-Fi by itself. With an older app on the other side Vision uses JPEG by itself.
- **Stream Deck and local API** - start a teleport, switch effects, backgrounds or the privacy curtain from Stream Deck or any tool on your computer (see [Stream Deck and the local API](#stream-deck-and-the-local-api)).
- **Easy start and moving** - a short guide on first launch (language, phone, picture test), and one file to move your settings and backgrounds to another computer.
- **Phone status** - battery level and temperature of the phone are shown on the computer.
- **Virtual camera** - video is available as **Vision Virtual Camera**, Vision's own camera: on Windows to apps that use DirectShow cameras (OBS, Zoom, Discord) and on Windows 11 also to Media Foundation apps (the new Teams, the Camera app, browsers), and on Linux through `v4l2loopback`. On Windows the app shows which app is using it (for example OBS Studio), can notify you when an app starts using it and lists recent use; brightness, contrast, white balance, zoom and pan set in other apps change the same sliders in Vision. When Vision is closed the camera shows “Vision is not running” instead of a black picture; on Linux the status shows whether the virtual camera device is ready, missing or failed.
- **Custom backgrounds** - use an image or a looping video instead of your real background, or blur it like a portrait photo (bokeh: softer further away from you, round lights). Person segmentation runs on the GPU (DirectML on Windows, optional CUDA on Linux) or on the CPU.
- **Only you on stream** - the Solid color background leaves only you in the picture, ready for a Chroma Key filter in OBS. On Windows, the Spout2 output sends you with a truly transparent background (see [Vision in OBS](#vision-in-obs)).
- **Teleportation** - disappear and reappear with one of 20 effects inspired by anime, comics and films (press **T**).
- **Gesture trigger** - optionally teleport with a hand gesture instead of a key: peace sign ✌️, open palm 🖐️ or thumbs up 👍, held for about half a second. Off by default.
- **Phone remote** - with Vision 3.2 on both sides, the phone shows a slim remote while a custom background is on: pick the teleport effect, switch the random effect and vanish or appear right from the phone.
- **Automatic updates** - the Windows app downloads new versions in the background and installs them when you close it. The phone app checks for new versions too and downloads them for the Android installer.
- **Privacy curtain** - one click or a keyboard shortcut blurs or freezes the picture that others see, for example when someone walks into the room, or shows a “Be right back” screen. It can turn on by itself when you leave the frame and off when you come back, when you lock the computer (Windows), and right at start.
- **Look and color filters** - skin smoothing, brightening in low light and color filters (warm, cool, black and white, sepia, vintage, vivid, cinematic), plus a watermark: the Vision logo or your own image in a corner of the camera.
- **Profiles** - save backgrounds, effects and image settings as Work, Stream or anything else and switch everything with one click.
- **Diagnostics** - one button tells you what slows the picture down (Wi-Fi, H.264, the computer, a hot phone) and what to do.
- **Your own shortcuts** - choose the global shortcuts for teleport and the privacy curtain (Windows and Linux).
- **Phone camera controls** - exposure slider, image stabilization, the flashlight on the rear camera and a screen light that lights up your face on the front camera.
- **Live ping and logs** - the connection delay between the phone and the computer is shown live, and both apps keep a small log (at most about 1.5 MB) that you can open or share when something goes wrong.
- **Light and dark theme** - on the computer and on the phone, following the system or chosen manually.
- **Accessibility** - buttons, backgrounds and effects are named for screen readers, status messages are read out, and the app works with the keyboard (Tab, Enter, Esc closes panels).
- **20 languages** - Polish, English, French, German, Spanish, Portuguese (Brazil), Italian, Czech, Slovak, Hungarian, Romanian, Dutch, Turkish, Japanese, Korean, Simplified and Traditional Chinese, Indonesian, Vietnamese and Hindi, switchable without restarting.

### Teleport effects

| Effect | Inspired by |
|---|---|
| Instant Transmission | Dragon Ball Z |
| Karasu Bunshin | Naruto |
| Ranger Teleport (13 beam colors, including rainbow) | Power Rangers |
| Kawarimi no Jutsu | Naruto |
| Kamui | Naruto |
| Kamui 2 | Naruto |
| BAMF! (6 smoke colors) | X-Men |
| Hiraishin no Jutsu | Naruto |
| Sling Ring (5 places to see through the portal, or your own image) | Doctor Strange |
| Shunshin no Jutsu | Naruto |
| Apparition | Harry Potter |
| Mjölnir | Thor |
| Speed Force | The Flash |
| Jack Out | The Matrix |
| Snap | Avengers: Infinity War |
| Suna Shunshin | Naruto |
| Glitch | - |
| Hologram | - |
| Quantum Beam | - |
| Clones | - |

## Requirements

| | Minimum |
|---|---|
| Computer (Windows) | Windows 10 or 11, 64-bit |
| Computer (Linux, experimental) | Linux x64 (X11, or Wayland through XWayland), .NET SDK 10.0.403 or newer (see `global.json`) |
| Computer (macOS, experimental) | Apple silicon Mac, macOS 14 or later, [OBS Studio](https://obsproject.com) 30 or later (for the virtual camera) |
| Phone | Android 6.0 or later, with a camera |
| Network | Phone and computer on the same local network (Wi-Fi or Ethernet + Wi-Fi), or a USB cable |
| USB connection | USB debugging turned on in the phone's developer options; on Windows some phones need the manufacturer's USB driver; on Linux the Android udev rules (for example the `android-sdk-platform-tools-common` package) |
| Versions | Phone 3.1 or newer with computer 3.1 or newer (the phone remote needs 3.2 on both) |
| Custom backgrounds (Windows) | A graphics card supporting DirectX 12 is recommended |
| Custom backgrounds (Linux) | CPU by default; optional CUDA build or NVIDIA CUDA runtime for GPU inference |
| Custom backgrounds (macOS) | GPU through CoreML, with automatic fallback to the CPU |
| Virtual camera (Linux) | `v4l2loopback` kernel module (see [Linux virtual camera](#linux-virtual-camera)) |

## Installation

### Computer (Windows)

1. Download `Vision-Setup-<version>.exe` from the [Releases](https://github.com/adamosmanski/Vision/releases) page.
2. Run the installer. Windows may display a SmartScreen warning because the installer is not signed with a code-signing certificate - select **More info → Run anyway**.
3. The installer registers the virtual camera and adds firewall rules for **private** networks (TCP port 5000 and UDP port 5001).

#### Updates

Starting with version 2.1.1, Vision updates itself. Shortly after launch (and then at most once a day) it checks the [Releases](https://github.com/adamosmanski/Vision/releases) page. When a new version is available, a bar appears above the status bar and the installer is downloaded in the background. It is installed when you close Vision, or right away with **Install now** - Vision then restarts on its own. Windows asks for administrator permission each time, because the installer registers the virtual camera.

Before running, every downloaded installer is checked against the size and SHA-256 published on GitHub. In **Settings → Updates** you can choose *Download and install automatically*, *Notify me only* or *Don't check for updates*, and check manually with **Check now**.

Versions 2.1.0 and older cannot update themselves - install the latest version manually once.

### Computer (macOS, experimental)

> **Community-maintained:** macOS support was contributed by [laurilarjo](https://github.com/laurilarjo) and is maintained by the community. The maintainer has no Mac to test on, so there are no official macOS builds and macOS issues are handled on a best-effort basis.

There is no download yet - build the app yourself (see [macOS build and run](#macos-build-and-run)). The Android phone connects to the Mac over Wi-Fi like on the other systems (pair it in the **Phone** panel). For the USB connection install `adb` once with `brew install android-platform-tools` - unlike on Windows and Linux, it is not bundled. There is no iPhone app, but an iPhone works as a Mac camera through Continuity Camera.

### Computer (Linux, experimental)

1. Download `Vision-<version>-x86_64.AppImage` from the [Releases](https://github.com/adamosmanski/Vision/releases) page.
2. Make it executable and set up the virtual camera and the firewall (once; asks for your password):
   ```bash
   chmod +x Vision-<version>-x86_64.AppImage
   ./Vision-<version>-x86_64.AppImage --setup-camera
   ./Vision-<version>-x86_64.AppImage --setup-firewall
   ```
3. Start Vision by double-clicking the file or with `./Vision-<version>-x86_64.AppImage`.

The AppImage includes .NET and all libraries, so nothing else needs to be installed. "Start with the system" works with the AppImage too - keep the file in one place (for example `~/Applications`). Vision updates itself only on Windows. On Linux, starting with 3.1.0 the AppImage carries update information, so [AppImageUpdate](https://github.com/AppImageCommunity/AppImageUpdate) or [Gear Lever](https://flathub.org/apps/it.mijorus.gearlever) can update it and download only the changed parts; you can also download new versions from the Releases page. You can also build from source (see [Linux build and run](#linux-build-and-run)). More about the virtual camera in [Linux virtual camera](#linux-virtual-camera).

### Phone

1. Download `Vision-<version>.apk` from the [Releases](https://github.com/adamosmanski/Vision/releases) page directly to your phone.
2. Open the file and allow installation from this source when prompted by Android.

Starting with 3.2, the phone app finds new versions by itself (*Settings → Updates*) and downloads them for you.

Vision 3.1 on the phone works only with Vision 3.1 or newer on the computer (and the other way round). Versions 3.1 to 4.1 work together in any combination; the phone remote needs 3.2 on both sides, H.264 needs 4.0, and 60 fps and *Match the computer* need 4.1.

## Usage

1. Launch **Vision** on your computer. On the first launch a short guide helps you choose the language, connect the phone and check the picture; you can open it again in **Settings**.
2. Choose the video source in the top bar: **Phone (Wi-Fi)** or one of your computer's cameras.
3. For the phone: launch **Vision** on the phone and tap **Connect to computer**. Allow camera access when prompted.
   - **The first time**, pair the phone: on the computer open the **Phone** panel (phone icon on the left) and click **Pair a new phone**. On the phone, scan the QR code, or choose the computer from the list and enter the PIN. From then on the phone connects to that computer by itself.
   - **Over USB**: turn on USB debugging once (the phone app explains how in *Settings → USB cable*), connect the cable and allow debugging on the phone. Vision connects by itself.
4. In Teams, Zoom, Discord or another application, select **Vision Virtual Camera** (Windows and Linux) or **OBS Virtual Camera** (macOS) as your camera.

On the computer:

- The floating bar under the preview rotates (left/right), mirrors and resets the image sent to the virtual camera.
- **Background** opens the background library. **Add background…** copies an image or video to `%AppData%\Vision\Backgrounds` on Windows or `~/.config/Vision/Backgrounds` on Linux or `~/Library/Application Support/Vision/Backgrounds` on macOS. **Solid color** replaces the background with green, blue or magenta for OBS, **Edge smoothing** softens the edges of the person and **Fill the silhouette** stops dark clothes from turning see-through.
- **Special effects** lets you pick the teleport effect (and the beam color for Ranger Teleport the smoke color for BAMF! or the place seen through the Sling Ring portal). **T** triggers it; a custom background must be on. You can also turn on **Trigger with hand gesture** there and choose the gesture, or **Random effect each time you vanish** (you come back with the same effect). Every tile shows a short animated preview of its effect.
- **Phone** - pairing (QR code and PIN), paired phones, the USB connection and the phone's battery and temperature.
- **Settings** - default mirroring per source, start with the system, start minimized, remember the last background and source, keyboard shortcuts and the privacy curtain mode, output resolution (720p or 1080p) and frames per second (30 or 60; **Restart now** applies them), Spout2, the local API for Stream Deck, GPU/CPU for background removal, the language, updates (Windows) and **Export / Import** of settings and backgrounds for another computer. The log button next to the version opens the log folder.
- The **sun / moon** button on the left bar switches between the light and dark theme. Until you use it, Vision follows the system theme.
- The dot in the status bar is green while the source is connected; the pill in the top right corner shows whether the virtual camera is ready, missing or has an error (Windows also shows when it is in use).

On the phone, **Settings** (gear icon) hold the connection (automatic connection, choosing another computer, paired computers), the USB guide, *Match the computer* (resolution and frames per second follow the computer), resolution, frames per second, quality, image stabilization, theme, language and *Share log*. Swipe the panel down to close it. Tap the camera preview to focus, pinch it (or use the slider) to zoom, use **☀** for exposure, **🔦** for the light, and tap **☾** to turn the screen dark while streaming. When the phone is connected to Vision 3.2 or newer, a remote panel under the preview lets you pick the teleport effect and vanish or appear right from the phone. If the phone gets hot or the battery runs low, a warning offers to lower the quality. *Settings → Updates* checks for new versions; when one is out, a bar on top downloads it and opens the Android installer (the first time Android asks you to allow installing apps from Vision).

The preview window displays exactly what other people see. When the source disconnects, the virtual camera shows a black image instead of a frozen frame.

Vision remembers its settings, the window size and position and the last open panel. Only one copy runs at a time: starting Vision again brings back the window that is already open, also from the tray.

## Vision in OBS

To appear over your game or scene without your room:

1. In Vision, open **Background** and choose **Solid color**. Pick a color that is not on your clothes (green by default).
2. In OBS, add a **Video Capture Device** source with the Vision camera (**Vision Virtual Camera**).
3. Right-click the source → **Filters** → add **Chroma Key** with the same color (*Key Color Type*: Green, Blue or Magenta). Adjust *Similarity* if a thin edge remains.

**Spout2 (Windows) - transparent background without a filter:**

1. Install the [OBS Spout2 plugin](https://github.com/Off-World-Live/obs-spout2-plugin).
2. In Vision, turn on **Settings → Streaming (OBS) → Send video through Spout2** and choose the **Solid color** background.
3. In OBS, add a **Spout2 Capture** source and select the sender **Vision**.

With Spout2 the edges are smooth (no colored fringe in the hair) and teleport effects such as smoke or lightning stay visible around you.

## Vision Virtual Camera (Windows)

Since 5.0 Vision has its own virtual camera, **Vision Virtual Camera** (`VisionCamera.dll`, source in `src/Vision.Camera.Windows`, C++). It replaces Softcam and is registered by the installer.

- **Two cameras in one library**:
  - a **DirectShow filter**, seen by OBS, Zoom, Discord and other DirectShow apps on Windows 10 and 11;
  - on Windows 11 also a **Media Foundation virtual camera**, seen by the new Teams, the Camera app and browsers. It appears while Vision is running and disappears when Vision closes. Windows adds “(Windows Virtual Camera)” to its name and this cannot be turned off.
- **Formats**: 1280x720 and 1920x1080 at 30 and 60 fps (NV12 and RGB32 for Media Foundation, RGB24 for DirectShow). When an app picks a size other than the one set in Vision, the picture is scaled.
- **When Vision is closed** the camera shows “Vision is not running” in your language instead of a black picture.
- **Who uses it**: Vision shows which app uses the camera, can notify you when an app starts using it, and lists recent use (Settings → Privacy).
- **Camera settings**: brightness, contrast, white balance, zoom and pan set in OBS (*Configure Video*), Zoom or Windows camera settings change the same sliders in Vision, and the other way round.

How it works:

```
Vision ──► shared memory Local\VisionCamera  ──► DirectShow filter (inside OBS, Zoom, Discord...)
       └─► shared memory Global\VisionCamera ──► Media Foundation source (inside the Windows Camera Frame Server) ──► Teams, Camera, browsers
```

- Vision writes every frame (BGR24) to shared memory. The Media Foundation source runs inside the Windows Camera Frame Server service, so it creates the `Global\` memory itself and Vision opens it.
- The apps send camera settings back through the same memory, and the DirectShow filter writes the name of the app it runs in.
- The names of Media Foundation apps come from the Windows sensor activity monitor (`MFCreateSensorActivityMonitor`).
- The “Vision is not running” card is drawn by Vision and saved to `C:\ProgramData\Vision\VisionCamera\placeholder.bgr` (about 2.7 MB, written only when it changes), because the camera service cannot read your user folder.

Source layout:

```
src/Vision.Camera.Windows/
  Frames/            shared by both cameras: shared memory, frame scaling, pixel formats, camera settings, app names
  MediaFoundation/   the Windows 11 camera (media source, stream, camera settings over KS properties)
  DirectShow/        the DirectShow filter (pin, formats, IAMStreamConfig, IAMVideoProcAmp, IAMCameraControl)
  Module.*           COM class factory and registration (regsvr32)
  Sender.cpp         API used by Vision: vcCreateCamera, vcSendFrame, vcIsConnected, vcGetClients, vcSetControls...
```

## Stream Deck and the local API

Vision can be controlled by Stream Deck, Touch Portal, AutoHotkey, scripts or any tool that sends HTTP requests on the same computer.

1. In Vision, turn on **Settings → Local API (Stream Deck)**. Vision shows a token and an example address.
2. In the Stream Deck app, install a plugin that sends web requests, for example **API Ninja** from the Stream Deck store, and add its action to a key.
3. Paste an address from the table below with your token, for example `http://127.0.0.1:5005/api/teleport?token=YOUR_TOKEN`. GET and POST both work.

| Address | What it does |
|---|---|
| `/api/status` | Returns the state as JSON: phone, teleport, effect, privacy, background and the lists of effects and backgrounds |
| `/api/teleport` | Starts a teleport (needs a custom background) |
| `/api/effect?id=blink` | Chooses a teleport effect by its id from `/api/status`; `id=random` turns on random effects |
| `/api/background?id=next` | Changes the background: `next`, `previous`, `none`, `blur`, `color`, a number from `/api/status` or the file name |
| `/api/privacy?state=toggle` | Privacy curtain: `on`, `off` or `toggle` |
| `/api/break` | Shows the “Be right back” screen; `state=off` turns it off |
| `/api/profile?name=Work` | Switches to a saved profile |
| `/api/filter?id=warm&strength=80` | Color filter: `none`, `warm`, `cool`, `blackwhite`, `sepia`, `vintage`, `vivid`, `cinematic`; `strength` 0–100 is optional |

The API listens only on `127.0.0.1`, so other devices on the network cannot reach it, and every request needs the token (in the address as `token=` or in the `Authorization: Bearer` header). **Generate a new token** in Settings makes the old one stop working.

## Linux port (experimental)

> **Experimental:** Linux support is new in Vision 3.0 and may have rough edges. Please report issues.

The Linux desktop host is a first-class Avalonia UI application sharing the portable pipeline with the Windows WPF host. It uses the same protocol as Windows, so the Android app and `tools/Vision.TestSender` work against it unchanged.

What differs from Windows:

- **UI shell**: Avalonia 11 (`src/Vision.Desktop.Avalonia`) instead of WPF; custom title bar instead of `WindowChrome`; bundled Inter font with Noto Color Emoji fallback and vector SVG icons instead of Segoe Fluent Icons/MDL2 and Segoe UI Emoji; Avalonia `StorageProvider` file picker instead of `OpenFileDialog`. The shell runs on X11 and on Wayland desktops through XWayland.
- **Shared core**: `src/Vision.Desktop.Core` (`net10.0`) contains the wire receiver/discovery, JPEG/ORB frame pipeline, backgrounds, all 20 teleport styles, hand gestures, matting, localization, settings and the shared view model. The WPF project (`src/Vision.Desktop.Windows`) builds the Windows host with DirectShow and DirectML.
- **Virtual camera**: `v4l2loopback` `/dev/videoN` device with `card_label="Vision Virtual Camera"`, written as YUYV (1280x720 or 1920x1080, 30 or 60 fps, as set in Settings) from BGR24 frames using V4L2 `S_FMT` + `write(2)`. A missing device or a non-loopback/wrong-permission device is reported clearly in the top-right status pill. `VISION_V4L2_DEVICE=/dev/videoN` overrides auto-discovery. The Windows `vcIsConnected` in-use indicator is removed on Linux because `v4l2loopback` does not expose a reliable client count.
- **Local cameras**: OpenCV `VideoCapture(index, VideoCaptureAPIs.V4L2)` with enumeration from `/sys/class/video4linux`, excluding the virtual "Vision Virtual Camera" device (and the older "Vision" and Softcam nodes) as well as metadata nodes (`index != 0`). OpenCV returns BGR24, which the pipeline consumes through `FramePipeline.SubmitBgr`.
- **Matting GPU/CPU**: ONNX Runtime CPU is the default Linux package. The **Graphics card** setting tries the CUDA execution provider (`Microsoft.ML.OnnxRuntime.Gpu` build with `-p:UseOnnxCuda=true`) and falls back to CPU when CUDA is not present; the status line reports the active provider (`CUDA` or `CPU`, `DirectML` on Windows).
- **Start with system**: writes `~/.config/autostart/vision.desktop` (XDG autostart) with `Exec` pointing at the running app, instead of the Windows `HKCU\...\Run` registry key.
- **Settings and backgrounds**: `~/.config/Vision/settings.json` and `~/.config/Vision/Backgrounds` (via `SpecialFolder.ApplicationData`).
- **Firewall**: open TCP 5000 (frames) and UDP 5001 (discovery) through ufw or firewalld; Windows installer does this automatically.

## macOS port (experimental)

> **Experimental and community-maintained:** macOS support is new, Apple silicon only, and not tested by the maintainer.

The Mac app is the same Avalonia application as on Linux (`src/Vision.Desktop.Avalonia`); `HostPlatform` picks the macOS or Linux backends at startup.

- **Native helper**: `Mac/Native/visionmac.m` is built into `libvisionmac.dylib` with `clang` (the Xcode Command Line Tools are enough) as part of the normal build, and gives the app a small C API over AVFoundation, CoreMediaIO, ServiceManagement and Carbon.
- **Local cameras**: AVFoundation capture, so built-in webcams and an iPhone through Continuity Camera both work. macOS asks for camera access the first time.
- **Virtual camera**: frames are written to the sink stream of the **OBS Virtual Camera**, so OBS must be installed (30 or later) and its camera extension approved once (*System Settings → General → Login Items & Extensions → Camera Extensions*). OBS does not have to be running. If Vision was started before the approval, restart it.
- **Phone connection**: AirPlay Receiver uses TCP port 5000 on macOS, so Vision listens on 5002 (then 5003, then any free port) and tells the phone which one in its discovery reply.
- **Matting**: ONNX Runtime 1.32 with the CoreML execution provider on a fixed-shape copy of the model (`rvm_mobilenetv3_fp32_coreml.onnx`, made by `tools/make_coreml_model.py`). The first use compiles the model and can take several seconds; later starts were much faster in testing. Gestures stay on the CPU.
- **Shortcut and autostart**: Ctrl+Option+Shift+T through Carbon (no accessibility permission); "Start with system" uses a login item and only works from the `.app`.

## macOS build and run

Requires an Apple silicon Mac, the .NET SDK 10.0.403 or newer, the Xcode Command Line Tools (`xcode-select --install`) and OBS Studio.

```bash
dotnet test Vision.Avalonia.slnx
dotnet run --project src/Vision.Desktop.Avalonia
```

To get a double-clickable app (needed for the camera permission prompt to name Vision, and for "Start with system"):

```bash
installer/macos/build-app.sh   # creates artifacts/mac/Vision.app and a zip, ad-hoc signed
```

The app is not notarized. If you share the zip, the recipient has to allow it in *System Settings → Privacy & Security*, or you can sign with `CODESIGN_IDENTITY`.

For the USB connection to a phone, install `adb` with `brew install android-platform-tools` (Vision also finds it in `ANDROID_HOME` or `~/Library/Android/sdk`).

Without a phone, open the **Phone** panel, click **Pair a new phone** and send test video with `dotnet run --project tools/Vision.TestSender -- <mac-ip> test.jpg 5002 <PIN>` (use the port shown in the app); with `127.0.0.1` no PIN is needed.

## Linux build and run

Requires the .NET SDK 10.0.403 or newer; `global.json` requests `10.0.403` with `rollForward: latestFeature`. The Linux solution excludes `Vision.Mobile` (the MAUI Android workload is not required) and the Windows WPF project.

```bash
dotnet build Vision.Avalonia.slnx
dotnet test tests/Vision.Protocol.Tests/Vision.Protocol.Tests.csproj
dotnet test tests/Vision.Desktop.Core.Tests/Vision.Desktop.Core.Tests.csproj
dotnet run --project src/Vision.Desktop.Avalonia
```

Run the folder picker/background dialog with a desktop portal or GTK file chooser available (Avalonia `StorageProvider`); on minimal window managers install `xdg-desktop-portal` and a compatible backend.

Optional CUDA matting build (uses `Microsoft.ML.OnnxRuntime.Gpu` instead of the CPU package and tries CUDA first):

```bash
dotnet build src/Vision.Desktop.Avalonia/Vision.Desktop.Avalonia.csproj -p:UseOnnxCuda=true
```

If CUDA is unavailable at runtime, Vision logs the active provider as `CPU` in the status line and keeps working.

Headless verification does not need a GUI, a camera or a desktop session. It opens the real TCP receiver on an ephemeral loopback port, connects like a phone over USB through loopback, sends a JPEG through the same encrypted session as `tools/Vision.TestSender`, runs JPEG decode -> 1280x720 compose -> RVM matting -> background composite -> teleport effect, and writes a 1280x720 PNG:

```bash
# any test image works; --background is optional (defaults to the built-in black background)
dotnet run --project src/Vision.Desktop.Avalonia -- \
  --headless-verify /tmp/test.jpg /tmp/vision-out.png \
  --background /tmp/background.png --teleport blink
```

Add `--gpu` to exercise the GPU/CPU fallback path. A synthetic JPEG and background can be created with ffmpeg:

```bash
ffmpeg -f lavfi -i testsrc=size=640x480 -frames:v 1 /tmp/test.jpg
ffmpeg -f lavfi -i color=c=0x1E8CB4:s=1280x720 -frames:v 1 /tmp/background.png
```

## Linux virtual camera

The Linux virtual camera is a `v4l2loopback` device whose card label is `Vision`. The app discovers it by reading `/sys/class/video4linux/video*/name`; the default device after the script below is `/dev/video10`.

Run the setup script as your normal user with `sudo` (the script installs packages, writes `/etc/modprobe.d/vision-v4l2loopback.conf`, loads the module and prints `v4l2-ctl --list-devices`):

```bash
sudo scripts/linux/setup-v4l2loopback.sh
```

Or do the steps manually (Ubuntu/Debian example):

```bash
sudo apt install v4l2loopback-dkms v4l2loopback-utils v4l-utils
echo 'options v4l2loopback video_nr=10 card_label="Vision Virtual Camera" exclusive_caps=0' | \
  sudo tee /etc/modprobe.d/vision-v4l2loopback.conf
sudo modprobe v4l2loopback
v4l2-ctl --list-devices
```

To load it only for the current boot without a config file:

```bash
sudo modprobe v4l2loopback video_nr=10 card_label="Vision Virtual Camera" exclusive_caps=0
```

**Secure Boot**: the DKMS-built `v4l2loopback` module must be signed for the kernel to load it. On Ubuntu/Mint, enroll the machine MOK when prompted by `v4l2loopback-dkms` (or run `sudo update-secureboot-policy --enroll-key` / `sudo mokutil --import /var/lib/shim-signed/mok/MOK.der`, then reboot and confirm in the blue MOK manager). Verify the load with `lsmod | grep v4l2loopback` and `modinfo v4l2loopback | grep -E 'signer|vermagic'`. If `modprobe` fails with "Key was rejected by service", the module is not enrolled/signed for Secure Boot.

Check permissions and the device label:

```bash
ls -l /dev/video10
cat /sys/class/video4linux/video10/name
groups "$USER"    # add yourself to the video group if needed: sudo usermod -aG video "$USER"
```

After logging out/in (or starting a new login session), run Vision; the top-right pill should say "Virtual camera ready". While Vision is streaming, verify that another application can capture it:

```bash
v4l2-ctl --list-devices
ffplay -f v4l2 -i /dev/video10
# or: ffmpeg -f v4l2 -i /dev/video10 -frames:v 1 /tmp/capture.png
```

If the device has a different name, point Vision at it explicitly:

```bash
VISION_V4L2_DEVICE=/dev/video10 dotnet run --project src/Vision.Desktop.Avalonia
```

## Linux firewall

Allow the phone protocol ports (TCP 5000 for JPEG frames, UDP 5001 for broadcast discovery). The helper script detects an active ufw or firewalld:

```bash
sudo scripts/linux/configure-firewall.sh
```

Manual ufw commands:

```bash
sudo ufw allow 5000/tcp
sudo ufw allow 5001/udp
sudo ufw status
```

Manual firewalld commands:

```bash
sudo firewall-cmd --permanent --add-port=5000/tcp
sudo firewall-cmd --permanent --add-port=5001/udp
sudo firewall-cmd --reload
sudo firewall-cmd --list-ports
```

## Troubleshooting

### Windows

**Phone cannot find the computer**
- Both devices must be on the same network. Guest networks on routers often block communication between connected devices.
- In Windows, the network must be set to **Private** (*Settings → Network & Internet → Network properties*), because the firewall rules apply only to private networks.
- Make sure Vision is running on your computer and **Phone (Wi-Fi)** is selected as the source - the status bar should display "Waiting for phone".

**Phone over USB is not detected**
- Turn on USB debugging on the phone and allow debugging for this computer when the phone asks.
- The Phone panel shows the USB state. If it says the phone is not connected although the cable is in, install the USB driver from the phone's manufacturer (for example Samsung USB Driver, or Google USB Driver for Pixel).
- Use a data cable - some cables only charge.

**Phone says the computer refused the connection**
- "Not paired": pair the phone again in the **Phone** panel (*Pair a new phone*).
- "Wrong PIN or code": the PIN changes after 5 wrong attempts and expires after 5 minutes - use the one shown now.

**Computer camera shows "used by another app"**
- A camera can be used by only one application at a time. Turn it off in Teams/Zoom and choose **Vision Virtual Camera** there instead.
- If there is no image at all, allow desktop apps to use the camera in *Settings → Privacy & security → Camera*.

**Application cannot detect the "Vision Virtual Camera" camera**
- Close the application (for example, also exit Discord from the system tray) and launch it again - the camera list is loaded at startup.
- 32-bit applications cannot detect the 64-bit virtual camera.

**An app shows a black picture or “Vision is not running”**
- “Vision is not running” means Vision is closed - start it.
- A black picture right after updating Vision: fully quit the app (Discord also from the tray) and open it again, so it loads the new camera.

### macOS

**Virtual camera pill says "Virtual camera missing"**
- Install OBS Studio 30 or later, open it once and approve its camera extension in *System Settings → General → Login Items & Extensions → Camera Extensions*, then restart Vision.
- Check that **OBS Virtual Camera** shows up as a camera in another app (for example FaceTime).

**No image from the computer camera**
- Allow Vision in *System Settings → Privacy & Security → Camera*. When started from a terminal, the permission belongs to the terminal app instead.

### Linux

**Virtual camera pill says "Virtual camera missing"**
- Load `v4l2loopback` with `card_label="Vision Virtual Camera"`: `sudo scripts/linux/setup-v4l2loopback.sh` or the manual commands above.
- Check `v4l2-ctl --list-devices` and `cat /sys/class/video4linux/video*/name`. If another process changed the label, use `VISION_V4L2_DEVICE=/dev/videoN`.
- Check `ls -l /dev/videoN` and `groups "$USER"`; add your user to `video` with `sudo usermod -aG video "$USER"` and log in again.
- On Secure Boot systems, sign and enroll the DKMS module (see [Linux virtual camera](#linux-virtual-camera)).
- The status pill shows the specific driver/permission error when the device exists but is not a `v4l2loopback` device or cannot be opened.

**Phone cannot find or connect to the Linux host**
- Open the firewall ports listed in [Linux firewall](#linux-firewall).
- Both devices must be on the same local subnet; guest Wi-Fi and client isolation block discovery broadcast.
- Confirm Vision is running and shows **Phone (Wi-Fi)**. Test frames without a phone:
  ```bash
  dotnet run --project tools/Vision.TestSender -- 127.0.0.1 /path/to/test.jpg
  ```
  From another machine pass the port and the PIN shown after **Pair a new phone**: `-- <host-ip> test.jpg 5000 <PIN>`. The status bar should change to "Connected to ..." and the preview should update. The protocol is the same as on Windows.

**Local camera does not appear or says "couldn't open the camera"**
- The app runs `find /sys/class/video4linux/video*/name` style enumeration and excludes the "Vision Virtual Camera" virtual device (and the older "Vision" and Softcam nodes) and metadata nodes (`index != 0`). Check with `v4l2-ctl --list-devices`.
- Make sure your user can read the camera device (`video` group) and that another app is not using it.
- If the camera list is stale after plugging a webcam, click the refresh button in the top bar.

**GPU setting but status says "Model ready (CPU)"**
- The Linux default package is CPU-only. Build with `-p:UseOnnxCuda=true` to use `Microsoft.ML.OnnxRuntime.Gpu`, and ensure the NVIDIA CUDA runtime libraries are available (`nvidia-smi`). If the CUDA provider cannot be initialized, Vision falls back to CPU gracefully and reports `CPU`.

**Wayland session**
- Avalonia 11 on Linux uses the X11 backend; on Wayland desktops it runs through XWayland. Ensure `xwayland` is installed/enabled (standard on GNOME, KDE Plasma, Xfce/Wayland sessions) and `DISPLAY` is set.

**Fonts/emoji**
- The UI bundles Inter. Install `fonts-noto-color-emoji` if your distribution does not ship it; teleport icons are vector paths and do not depend on an emoji font, but the coffee support label uses the emoji fallback.

**Stuttering or freezes**
- Use a 5 GHz Wi-Fi network or connect your computer to the router via Ethernet.
- Lower the resolution or image quality on your phone.
- Disable battery optimization restrictions for Vision in your phone's battery settings.

**Update is not installed**
- Windows asks for administrator permission (UAC) before installing. If you select **No**, the update is postponed - the bar returns the next time you start Vision.
- Check that **Settings → Updates** is not set to *Don't check for updates* and that the version was not skipped. **Check now** ignores skipped versions.

**Video freezes when the phone screen turns off**
- Android stops the camera when the application moves to the background. Vision prevents the screen from turning off automatically, but manually locking your phone will interrupt streaming.

## Building from source

Want to help? Branches, pull requests and translations are described in [CONTRIBUTING.md](CONTRIBUTING.md).

Requirements (Windows): Visual Studio 2026 with the **.NET desktop development**, **Desktop development with C++** and **.NET Multi-platform App UI development (MAUI)** workloads, along with the Android SDK. The .NET SDK version is specified in `global.json`.

```bash
git clone https://github.com/adamosmanski/Vision.git
cd Vision
dotnet build Vision.slnx
dotnet test
```

On Linux use `Vision.Avalonia.slnx` as shown in [Linux build and run](#linux-build-and-run), and on macOS as shown in [macOS build and run](#macos-build-and-run).

#### Building Vision Virtual Camera (VisionCamera.dll)

The camera (see [Vision Virtual Camera](#vision-virtual-camera-windows)) is a C++ project, `src/Vision.Camera.Windows/Vision.Camera.Windows.vcxproj`, and needs the **Desktop development with C++** workload in Visual Studio (MSVC and the Windows SDK). The project uses the build tools of the Visual Studio you open it in.

1. **Build:** Visual Studio builds it together with the app and copies `VisionCamera.dll` next to `Vision.exe`. `dotnet build` cannot build C++, so from the command line build the camera first:
   ```bash
   msbuild src/Vision.Camera.Windows/Vision.Camera.Windows.vcxproj /p:Configuration=Debug /p:Platform=x64
   dotnet build src/Vision.Desktop.Windows
   ```
2. **Register** once (as administrator), and again after moving the build folder:
   ```bash
   regsvr32 src\Vision.Desktop.Windows\bin\Debug\net10.0-windows10.0.19041.0\VisionCamera.dll
   ```
   `regsvr32 /u` removes it again.
3. **After every change in the C++ code** the old library is still loaded in the apps that had the camera open and in the Windows Camera Frame Server:
   - fully quit those apps (Discord also from the tray);
   - run `net stop FrameServer` as administrator, or restart the computer.

   The build replaces `VisionCamera.dll` even while it is in use: it renames the old one to `VisionCamera.dll.<number>.old` and deletes those files later. If `vision.log` says `VisionCamera.dll is older than Vision`, the app still runs an old copy.

GitHub Actions builds the camera with `msbuild` before `dotnet build` and `dotnet publish`, and the installer registers it with `regsvr32`.

### Building a release

```powershell
dotnet publish src/Vision.Desktop.Windows -c Release -r win-x64 --self-contained true -o artifacts/pc
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /DAppVersion=<version> installer\vision.iss
```

Before the first release build, download `adb` for the USB connection (it is not stored in the repository):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\windows\get-adb.ps1
```

Then build the small H.264 decoder (FFmpeg with only the H.264 decoder, about 3 MB, not stored in the repository). It is built in WSL, so install the tools there once (`sudo apt install build-essential nasm pkg-config curl xz-utils mingw-w64`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\windows\get-ffmpeg.ps1
```

Without it Vision still works, the phone just sends JPEG. The AppImage script builds the Linux version of the decoder by itself.

The installer is saved as `artifacts/Vision-Setup-<version>.exe`. The desktop version is set in `Directory.Build.props`; the Android version in `src/Vision.Mobile/Vision.Mobile.csproj`.

For automatic updates to find a new version, the GitHub release must contain a file named exactly `Vision-Setup-<version>.exe` and must not be marked as a pre-release.

Linux AppImage (on Linux or in WSL, with the .NET 10 SDK and `curl`):

```bash
bash scripts/linux/build-appimage.sh <version>
```

The AppImage is saved as `artifacts/Vision-<version>-x86_64.AppImage`, next to `Vision-<version>-x86_64.AppImage.zsync` - upload both to the release so that AppImage updaters work. The script downloads `appimagetool` and `adb` on first use and needs `python3` and `libatomic1`.

#### Building the AppImage in WSL (Windows)

Once, in PowerShell as administrator: `wsl --install -d Ubuntu-24.04 --location E:\WSL\Ubuntu` (any drive with free space). Then in the Ubuntu terminal:

```bash
sudo apt update && sudo apt install -y curl rsync file libicu-dev libatomic1 python3
curl -sSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh && bash dotnet-install.sh --channel 10.0
echo 'export DOTNET_ROOT=$HOME/.dotnet' >> ~/.bashrc && echo 'export PATH=$HOME/.dotnet:$PATH' >> ~/.bashrc && source ~/.bashrc
```

For every release (replace the repository path and the version):

```bash
rsync -a --delete --exclude bin --exclude obj --exclude .vs --exclude artifacts /mnt/e/Projekty/Vision/ ~/vision/
cd ~/vision && bash scripts/linux/build-appimage.sh <version>
cp artifacts/Vision-<version>-x86_64.AppImage* /mnt/e/Projekty/Vision/artifacts/
```

Remove the WSL Ubuntu with `wsl --unregister Ubuntu-24.04`, not by deleting its folder.

Android APK (Windows, PowerShell; the keystore and its password stay outside the repository):

```powershell
$env:VISION_KEYSTORE = "C:\path\to\vision.keystore"
$env:VISION_KEY_PASS = [Net.NetworkCredential]::new('', (Read-Host 'Keystore password' -AsSecureString)).Password
$android = "C:\Program Files (x86)\Microsoft Visual Studio\Shared\Android"
dotnet publish src\Vision.Mobile\Vision.Mobile.csproj -c Release -f net10.0-android -o artifacts\android `
  -p:AndroidSdkDirectory="$android\android-sdk" -p:JavaSdkDirectory="$android\openjdk\<jdk-folder>"
Copy-Item artifacts\android\com.adamosmanski.vision-Signed.apk artifacts\Vision-<version>.apk
Remove-Item Env:VISION_KEY_PASS
```

The Android SDK and JDK paths are shown in Visual Studio under *Tools → Options → Xamarin → Android Settings*. Every release must be signed with the same keystore, otherwise phones refuse the update.

### Repository structure

```
src/
  Vision.Protocol/        shared protocol for phone and computer (pairing, encrypted session, discovery, ports)
  Vision.Desktop.Core/    portable pipeline for desktop hosts (networking, video, effects, backgrounds, matting, localization, settings, Linux V4L2/V4L2loopback helpers)
  Vision.Desktop.Windows/ Windows application (WPF, MVVM): WinRT cameras, Vision Virtual Camera, DirectML matting
  Vision.Camera.Windows/  Vision Virtual Camera (C++): DirectShow filter and Media Foundation virtual camera (Windows 11)
  Vision.Desktop.Avalonia/ Linux and macOS application (Avalonia, MVVM): V4L2 / AVFoundation cameras, v4l2loopback / OBS virtual camera, autostart
  Vision.Mobile/          Android application (.NET MAUI, CameraX): camera capture and video streaming
tests/                    unit tests (protocol and desktop core/headless pipeline)
tools/                    developer tools (e.g. Vision.TestSender: sends test video without a phone)
third_party/              third-party libraries bundled with the Windows application
installer/                Windows installer script and the macOS app bundle script
scripts/linux/            Linux setup helpers (v4l2loopback, firewall) and the AppImage build
scripts/windows/          Windows helpers (download of adb for the USB connection)
```

### How it works

```
Phone (CameraX) → JPEG → encrypted TCP :5000 (Wi-Fi or USB via adb) → FrameReceiver → FramePipeline → Vision Virtual Camera / v4l2loopback → Teams / Zoom / Discord
                                                         │
                                                         ├ FrameComposer: rotation, mirroring, 720p/1080p framing
                                                         └ BackgroundCompositor: person mask (RVM), background, teleportation
```

The phone discovers computers by broadcasting a UDP request on port 5001; each computer answers with its ID, name, port and whether pairing is open. Every connection starts with a handshake: both sides exchange ECDH keys and prove that they know a shared secret with HMAC (the stored pairing key, the secret from the QR code, the PIN, or - only on the computer's loopback - the USB key). The session is then encrypted with AES-GCM. After pairing with a QR code, PIN or USB, the computer sends the phone a random 256-bit pairing key that both remember.

## Support

Vision is free and open source. If it's useful to you, you can buy me a coffee:

<a href="https://buycoffee.to/laos144" target="_blank"><img src="https://buycoffee.to/static/img/share/share-button-primary--pl.png" width="234" alt="Buy me a coffee on buycoffee.to"></a>

## License

Vision is distributed under the [GNU GPL v3.0](LICENSE) license.

The project uses libraries and models created by other authors - see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for details.
