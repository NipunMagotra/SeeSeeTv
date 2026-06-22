# CP PLUS CCTV Camera Viewer - Project Context

This document provides a comprehensive technical overview of the CP Plus CCTV Camera Viewer application, detailing its architecture, file structures, custom optimizations, and compilation fixes. It is designed to allow other developers or AI coding models to instantly understand the system without parsing the entire codebase.

---

## 🛠️ Tech Stack & Dependencies

- **Framework**: C# WPF targeting **.NET 10.0-windows** (compatible with Windows 10/11).
- **Architecture**: Strict MVVM (Model-View-ViewModel).
- **Video Engine**: 
  - `LibVLCSharp` & `LibVLCSharp.WPF` (v3.9.0): Direct wrapper for the VLC media player.
  - `VideoLAN.LibVLC.Windows` (v3.0.21): Bundles native VLC library binaries (x86 & x64 codecs) needed for hardware-accelerated RTSP network decoding.

---

## 📂 File Map & Responsibility

```text
CPPlusViewer/
│
├── Models/
│   └── CameraConfig.cs        # Model for camera IP, credentials, channel, subtype, and custom URLs.
│
├── Services/
│   └── ConfigService.cs       # Serializes/deserializes configurations to %APPDATA%/CPPlusViewer/cameras.json.
│
├── Helpers/
│   └── RelayCommand.cs        # WPF ICommand binding wrapper for MVVM actions.
│
├── ViewModels/
│   ├── ViewModelBase.cs       # Implements INotifyPropertyChanged helper for data-binding updates.
│   ├── CameraViewModel.cs     # Manages a single VLC MediaPlayer instance, events, snapshots, and recording.
│   └── MainViewModel.cs       # Root ViewModel managing 16 camera slots, layout modes, edit drawer, and alerts.
│
├── Views/
│   ├── CameraView.xaml        # VideoView viewport, connection overlays, and solid control header/footer bars (non-overlapping layout for high performance).
│   ├── CameraView.xaml.cs     # Links ViewModel MediaPlayer to VideoView control; handles double-clicks.
│   ├── MainWindow.xaml        # Dashboard shell, settings panel, layout selectors, fullscreen toggles.
│   └── MainWindow.xaml.cs     # Rebuilds the physical WPF Grid and spans cells dynamically based on layout mode.
│
├── App.xaml                   # Global Styles, flat dark-themed inputs, custom scrollbars, and buttons.
├── App.xaml.cs                # Calls Core.Initialize() to load native VLC binaries before UI rendering.
├── CPPlusViewer.csproj        # SDK-style project description referencing NuGet packages.
└── README.md                  # Detailed compilation and run instructions.
```

---

## 💡 Key Architectural Details & Optimizations

### 1. View Element Reuse (Flicker-Free Layout Switching)
* **Problem**: Recreating native VLC media player controls when layout mode changes causes massive lags, flickering, and native memory leaks.
* **Solution**: `MainWindow.xaml.cs` initializes an array of exactly 16 `CameraView` controls *once* during load. When the layout mode switches (1, 4, 8, 16) or a camera is maximized, we clear the `VideoGrid.Children`, redefine row/column structures, assign `Grid.Row`/`Grid.Column` spans, update visibilities, and insert the cached controls.

### 2. Custom 8-View Spanned Coordinate Map
When in 8-view mode, the grid structure is built as a **4x4 matrix (16 cells)**:
- **Camera 1 (Primary)**: Spans 3 rows and 3 columns (takes 9 cells, top-left).
- **Cameras 2, 3, 4**: Positioned at column 3, rows 0, 1, 2 respectively.
- **Cameras 5, 6, 7, 8**: Positioned at row 3, columns 0, 1, 2, 3 respectively.

### 3. Stream Auto-Pause (Network Bandwidth Management)
When the user switches down (e.g. from 16 views to 4 views), the hidden cameras are automatically disconnected. This prevents the application from consuming unnecessary internet bandwidth or host decoding cycles for streams that are not visible.

### 4. Zero-Re-encode Stream Recording
Recording uses VLC’s `:sout` (Stream Output) duplicate option to duplicate the raw RTSP network packets straight to an MP4 file on the local disk. This avoids re-encoding the stream, resulting in **0% CPU/GPU overhead** during recording.

### 5. WPF Airspace Bypass (Lag-Free Video Streaming)
* **Problem**: WPF rendering overlays (such as semi-transparent bars, hover animations, and text grids) on top of the native Win32 window hosted by `VideoView` forces WPF to capture, redirect, and clip native video surfaces, resulting in severe CPU lag and low frame rates.
* **Solution**: Restructured `CameraView.xaml` into a partitioned three-row layout (solid Header, plain Black Video, and solid Footer). During live playback, no WPF controls are drawn on top of the `VideoView` row, allowing the video frames to render directly to the hardware-accelerated Win32 window with **0% UI composition overhead**.

---

## 🔨 Critical XAML/WPF Fixes Implemented

1. **Explicit Linear Grids**: Removed CSS-style `LinearGradient(...)` strings from the background attribute in `CameraView.xaml` (which throws a FormatException) and declared them using standard `<Border.Background><LinearGradientBrush>` tags.
2. **Double-Click Workaround on Borders**: `Border` does not expose `MouseDoubleClick` (since it's a decorator, not a control). Replaced with `MouseDown` and verified `e.ClickCount == 2` in the code-behind event handler.
3. **WPF Button Style Single Assignment**: Removed double-assignments where style was set both as an attribute and as a child element.
4. **Non-Editable ComboBox TextBox Template**: Bypassed ComboBox template references to non-existent `TextBoxTemplate` tags, keeping defaults since the fields are not editable.
5. **No LetterSpacing**: Removed CSS-like `LetterSpacing` attributes on `TextBlock` controls since WPF does not support it natively.
6. **DataContext Assignment**: Fixed blank UI issue on startup by instantiating and assigning the `MainViewModel` to the window's `DataContext` in `MainWindow.xaml.cs`.

---

## 🚀 Commands

- **Build**: `dotnet build`
- **Run**: `dotnet run`
- **Configuration Path**: `%APPDATA%\CPPlusViewer\cameras.json`
