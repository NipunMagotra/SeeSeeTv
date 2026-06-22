using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CPPlusViewer.ViewModels;

namespace CPPlusViewer.Views
{
    public partial class CameraView : UserControl
    {
        private double _zoomFactor = 1.0;
        private double _centerX = 0.5;
        private double _centerY = 0.5;
        private bool _isPanning = false;
        private Point _lastMousePosition;

        public CameraView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            this.Unloaded += OnCameraViewUnloaded;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            // Detach previous media player and event handler
            if (e.OldValue is CameraViewModel oldVm)
            {
                oldVm.PropertyChanged -= OnViewModelPropertyChanged;
                VideoView.MediaPlayer = null;
            }

            // Attach new media player and event handler
            if (e.NewValue is CameraViewModel newVm)
            {
                VideoView.MediaPlayer = newVm.MediaPlayer;
                newVm.PropertyChanged += OnViewModelPropertyChanged;
            }

            ResetZoom();
        }

        private void OnCameraViewUnloaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is CameraViewModel vm)
            {
                vm.PropertyChanged -= OnViewModelPropertyChanged;
            }
        }

        private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // Reset zoom when camera stops playing, or update aspect ratio to fill cell when it starts
            if (e.PropertyName == nameof(CameraViewModel.IsPlaying))
            {
                if (DataContext is CameraViewModel vm)
                {
                    if (!vm.IsPlaying)
                    {
                        Dispatcher.BeginInvoke(new Action(ResetZoom));
                    }
                    else
                    {
                        Dispatcher.BeginInvoke(new Action(UpdateAspectRatio));
                    }
                }
            }
        }

        private void ResetZoom()
        {
            _zoomFactor = 1.0;
            _centerX = 0.5;
            _centerY = 0.5;
            _isPanning = false;

            if (DataContext is CameraViewModel vm && vm.MediaPlayer != null)
            {
                try
                {
                    vm.MediaPlayer.CropGeometry = null;
                }
                catch
                {
                    // Ignore native VLC exceptions
                }
            }
        }

        private void OnVideoMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is not CameraViewModel vm)
                return;

            // Double click to maximize/restore
            if (e.ClickCount == 2 && e.ChangedButton == MouseButton.Left)
            {
                vm.ToggleMaximizeCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Drag to pan when zoomed in
            if (e.ChangedButton == MouseButton.Left && _zoomFactor > 1.0 && vm.IsPlaying)
            {
                var grid = sender as Grid;
                if (grid != null)
                {
                    _isPanning = true;
                    _lastMousePosition = e.GetPosition(grid);
                    grid.CaptureMouse();
                    grid.Cursor = Cursors.SizeAll;
                    e.Handled = true;
                }
            }
        }

        private void OnVideoMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning || DataContext is not CameraViewModel vm || vm.MediaPlayer == null)
                return;

            var grid = sender as Grid;
            if (grid == null)
                return;

            Point currentPos = e.GetPosition(grid);
            double deltaX = currentPos.X - _lastMousePosition.X;
            double deltaY = currentPos.Y - _lastMousePosition.Y;

            if (Math.Abs(deltaX) < 0.1 && Math.Abs(deltaY) < 0.1)
                return;

            double width = grid.ActualWidth;
            double height = grid.ActualHeight;
            if (width <= 0 || height <= 0)
                return;

            // Convert UI pixel delta to normalized video delta
            double deltaU = deltaX / width;
            double deltaV = deltaY / height;

            // Adjust delta based on zoom factor
            double zoomU = deltaU / _zoomFactor;
            double zoomV = deltaV / _zoomFactor;

            _centerX -= zoomU;
            _centerY -= zoomV;

            // Clamp crop box so it stays within video boundaries [0, 1]
            double normW = 1.0 / _zoomFactor;
            double normH = 1.0 / _zoomFactor;

            double left = Math.Max(0.0, Math.Min(1.0 - normW, _centerX - normW / 2));
            double top = Math.Max(0.0, Math.Min(1.0 - normH, _centerY - normH / 2));

            _centerX = left + normW / 2;
            _centerY = top + normH / 2;

            ApplyCrop(vm.MediaPlayer);

            _lastMousePosition = currentPos;
            e.Handled = true;
        }

        private void OnVideoMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isPanning)
            {
                _isPanning = false;
                var grid = sender as Grid;
                if (grid != null)
                {
                    grid.ReleaseMouseCapture();
                    grid.Cursor = _zoomFactor > 1.0 ? Cursors.SizeAll : Cursors.Arrow;
                }
                e.Handled = true;
            }
        }

        private void OnVideoMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DataContext is not CameraViewModel vm || !vm.IsPlaying || vm.MediaPlayer == null)
                return;

            var grid = sender as Grid;
            if (grid == null)
                return;

            double width = grid.ActualWidth;
            double height = grid.ActualHeight;
            if (width <= 0 || height <= 0)
                return;

            // Zoom-to-cursor: Get normalized position of the mouse pointer
            Point mousePos = e.GetPosition(grid);
            double u = mousePos.X / width;
            double v = mousePos.Y / height;

            // Current visible area in normalized space
            double normW = 1.0 / _zoomFactor;
            double normH = 1.0 / _zoomFactor;
            double left = _centerX - normW / 2;
            double top = _centerY - normH / 2;

            // Mouse coordinates relative to actual video coordinates
            double uVid = left + u * normW;
            double vVid = top + v * normH;

            // Calculate new zoom factor
            double oldZoom = _zoomFactor;
            if (e.Delta > 0)
            {
                _zoomFactor = Math.Min(8.0, _zoomFactor * 1.25); // Max 8x zoom
            }
            else
            {
                _zoomFactor = Math.Max(1.0, _zoomFactor / 1.25);
            }

            if (Math.Abs(_zoomFactor - oldZoom) < 0.001)
                return;

            // New normalized area dimensions
            double newNormW = 1.0 / _zoomFactor;
            double newNormH = 1.0 / _zoomFactor;

            // Anchor center so mouse location doesn't shift
            _centerX = uVid + (0.5 - u) * newNormW;
            _centerY = vVid + (0.5 - v) * newNormH;

            // Clamp new crop boundaries
            double newLeft = Math.Max(0.0, Math.Min(1.0 - newNormW, _centerX - newNormW / 2));
            double newTop = Math.Max(0.0, Math.Min(1.0 - newNormH, _centerY - newNormH / 2));

            _centerX = newLeft + newNormW / 2;
            _centerY = newTop + newNormH / 2;

            ApplyCrop(vm.MediaPlayer);

            // Change cursor type to indicate panning availability
            grid.Cursor = _zoomFactor > 1.0 ? Cursors.SizeAll : Cursors.Arrow;
            e.Handled = true;
        }

        private void ApplyCrop(LibVLCSharp.Shared.MediaPlayer mediaPlayer)
        {
            if (_zoomFactor <= 1.001)
            {
                try
                {
                    mediaPlayer.CropGeometry = null;
                }
                catch
                {
                    // Ignore native VLC exceptions
                }
                return;
            }

            uint videoWidth = 0;
            uint videoHeight = 0;
            try
            {
                mediaPlayer.Size(0, ref videoWidth, ref videoHeight);
            }
            catch
            {
                // Ignore native VLC exceptions
            }

            // If size is not resolved yet, do not set CropGeometry to avoid out-of-bounds crash
            if (videoWidth == 0 || videoHeight == 0)
            {
                return;
            }

            double normW = 1.0 / _zoomFactor;
            double normH = 1.0 / _zoomFactor;

            double left = _centerX - normW / 2;
            double top = _centerY - normH / 2;

            left = Math.Max(0.0, Math.Min(1.0 - normW, left));
            top = Math.Max(0.0, Math.Min(1.0 - normH, top));

            int cropX = (int)Math.Floor(left * videoWidth);
            int cropY = (int)Math.Floor(top * videoHeight);
            int cropW = (int)Math.Ceiling(normW * videoWidth);
            int cropH = (int)Math.Ceiling(normH * videoHeight);

            // Strictly clamp boundaries to prevent off-by-one pixel errors exceeding track dimensions
            cropX = Math.Max(0, Math.Min((int)videoWidth - 1, cropX));
            cropY = Math.Max(0, Math.Min((int)videoHeight - 1, cropY));
            cropW = Math.Max(1, Math.Min((int)videoWidth - cropX, cropW));
            cropH = Math.Max(1, Math.Min((int)videoHeight - cropY, cropH));

            try
            {
                mediaPlayer.CropGeometry = $"{cropW}x{cropH}+{cropX}+{cropY}";
            }
            catch
            {
                // Ignore native VLC exceptions
            }
        }

        private void OnGridMouseDown(object sender, MouseButtonEventArgs e)
        {
            // Retained for clicks on borders outside VideoView
            if (e.ClickCount == 2 && e.ChangedButton == MouseButton.Left)
            {
                if (DataContext is CameraViewModel vm)
                {
                    vm.ToggleMaximizeCommand.Execute(null);
                    e.Handled = true;
                }
            }
        }

        private void OnCameraViewSizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateAspectRatio();
        }

        private void UpdateAspectRatio()
        {
            if (DataContext is CameraViewModel vm && vm.MediaPlayer != null)
            {
                double w = VideoView.ActualWidth;
                double h = VideoView.ActualHeight;
                if (w > 0 && h > 0)
                {
                    try
                    {
                        // Setting AspectRatio dynamically to match dimensions forces the video to stretch and fill the viewport
                        vm.MediaPlayer.AspectRatio = $"{(int)Math.Round(w)}:{(int)Math.Round(h)}";
                    }
                    catch
                    {
                        // Ignore native VLC exceptions
                    }
                }
            }
        }
    }
}

