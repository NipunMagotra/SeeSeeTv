# CP PLUS CCTV Camera Viewer

A premium, high-performance C# WPF desktop application built on **.NET 8** for viewing live RTSP streams from CP Plus DVRs, NVRs, and IP cameras. The application features hardware-accelerated video rendering powered by **LibVLCSharp**, a dynamic multi-view grid layout, recording/snapshot features, and local configuration persistence.

---

## Features

- **CP Plus RTSP Support**: Connects to CP Plus cameras using their native RTSP stream formats. Automatically URL-encodes credentials for secure and robust URI transmission.
- **Dynamic Layout Grids**: Seamless switching between **1, 4, 8, or 16 view layouts** on the fly.
  - *8-View Premium Grid*: Arranges feeds as 1 large primary screen (spanning a 3x3 layout) surrounded by 7 smaller screens.
- **Stream Auto-Pause (Resource Optimization)**: Cameras that are hidden during layout switching (e.g., when switching from 16 to 4 views) are automatically disconnected to minimize network traffic and CPU/GPU decode loads.
- **VLC Video Rendering**: Utilizes standard VLC codecs with low-latency network buffering (500ms) and forced RTSP-over-TCP to prevent packet drops and video smearing.
- **Snapshot & Recording**:
  - Save instant stream frames (`.png`) to your `Pictures/CPPlusViewer` directory.
  - Direct network-stream recording (`.mp4`) to your `Videos/CPPlusViewer` directory without re-encoding, preserving quality with zero CPU overhead.
- **Local Persistence**: Saves camera details locally to `%APPDATA%/CPPlusViewer/cameras.json` in an encrypted or formatted JSON structure.
- **Interactive Configurations**: A collapsible left sidebar allows selecting any camera slot (1 to 16) and configuring it in real-time.
- **Double-Click Maximization**: Double-clicking on any camera view maximizes it to fill the entire grid layout. Double-clicking again restores the previous grid.
- **Borderless Fullscreen**: Quick toggle button to maximize the application to fullscreen, instantly hiding sidebars for immersive CCTV wall monitoring.

---

## Project Structure

```text
CPPlusViewer/
│
├── Models/
│   └── CameraConfig.cs        # Camera connection details model
│
├── Services/
│   └── ConfigService.cs       # Local AppData JSON storage service
│
├── Helpers/
│   └── RelayCommand.cs        # MVVM Command binding implementation
│
├── ViewModels/
│   ├── ViewModelBase.cs       # Property change notifier base
│   ├── CameraViewModel.cs     # Single camera player slot controller
│   └── MainViewModel.cs       # Main shell controller (layouts, global actions)
│
├── Views/
│   ├── CameraView.xaml        # VideoView container & control overlay UserControl
│   ├── CameraView.xaml.cs     # VideoView MediaPlayer data binding
│   ├── MainWindow.xaml        # Core Shell dashboard interface
│   └── MainWindow.xaml.cs     # Grid builder & layout positioning coordinator
│
├── App.xaml                   # Global Styles, Brushes & Window Templates
├── App.xaml.cs                # LibVLC Core native initialization
├── CPPlusViewer.csproj        # .NET 8 Project file with NuGet dependencies
└── README.md                  # Setup & operational guide (This file)
```

---

## Setup & Compilation Instructions

### Prerequisites
- **Operating System**: Windows 10 or Windows 11.
- **SDK**: [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or newer) installed on your machine.
- **Codecs**: Native VLC libraries are automatically fetched by NuGet via `VideoLAN.LibVLC.Windows`. No external VLC installation is required!

### 1. Build the Project
Open a command prompt (or PowerShell) in the directory containing the project, and run:
```bash
dotnet build
```
This command restores NuGet packages (including `LibVLCSharp.WPF` and native VLC binaries) and compiles the project.

### 2. Run the Application
Start the compiled executable directly from the dotnet CLI:
```bash
dotnet run
```

---

## Understanding CP Plus RTSP Stream URLs

CP Plus cameras and recorders use the **Real-Time Streaming Protocol (RTSP)** to transmit live feeds. The application automatically constructs these URLs based on the form values you input:

$$\text{rtsp://[username]:[password]@[IP]:[Port]/cam/realmonitor?channel=[Channel]&subtype=[Subtype]}$$

### Parameters:
1. **Username & Password**: Account details on the DVR/NVR (default CP Plus credentials are often `admin` / `admin` or empty depending on initial setup).
2. **IP**: The local IP address of your recorder on the network (e.g., `192.168.1.250`).
3. **RTSP Port**: The port configured for RTSP streaming (default is `554`).
4. **Channel**: The camera port number on the DVR/NVR (e.g. Channel `1` to `16`).
5. **Subtype**:
   - `0` (Main Stream): High resolution, high bitrate. Best for single-camera views or 1x1 / 2x2 grids.
   - `1` (Sub/Extra Stream): Low resolution, low bitrate. Highly recommended for 8 or 16 multi-view grids to prevent network bottlenecks and PC lag.

*Note: For non-standard cameras, tick the "Use Custom RTSP URL" checkbox in the configuration panel and paste your raw stream address directly.*
