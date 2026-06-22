using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CPPlusViewer.ViewModels;

namespace CPPlusViewer.Views
{
    public partial class MainWindow : Window
    {
        private readonly CameraView[] _cameraViews = new CameraView[16];
        private readonly DispatcherTimer _clockTimer;

        public MainWindow()
        {
            InitializeComponent();

            // Set DataContext
            this.DataContext = new MainViewModel();

            // Set up local digital clock
            _clockTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _clockTimer.Tick += (s, e) => ClockText.Text = DateTime.Now.ToString("HH:mm:ss");
            _clockTimer.Start();

            // Handle loading events
            this.Loaded += OnWindowLoaded;
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            // Set DataContext and wires up events
            if (DataContext is MainViewModel vm)
            {
                // Cache the 16 CameraView controls once to optimize performance
                for (int i = 0; i < 16; i++)
                {
                    _cameraViews[i] = new CameraView
                    {
                        DataContext = vm.Cameras[i]
                    };
                }

                vm.LayoutChanged += OnLayoutChanged;
                vm.PropertyChanged += OnViewModelPropertyChanged;

                RebuildVideoGrid();
            }
        }

        private void OnLayoutChanged(object? sender, EventArgs e)
        {
            RebuildVideoGrid();
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.IsAppFullscreen))
            {
                UpdateAppFullscreen();
            }
        }

        private void UpdateAppFullscreen()
        {
            if (DataContext is not MainViewModel vm) return;

            if (vm.IsAppFullscreen)
            {
                this.WindowStyle = WindowStyle.None;
                this.ResizeMode = ResizeMode.NoResize;
                this.WindowState = WindowState.Maximized;
            }
            else
            {
                this.WindowStyle = WindowStyle.SingleBorderWindow;
                this.ResizeMode = ResizeMode.CanResize;
                this.WindowState = WindowState.Normal;
            }
        }

        private void RebuildVideoGrid()
        {
            if (DataContext is not MainViewModel vm) return;

            VideoGrid.Children.Clear();
            VideoGrid.RowDefinitions.Clear();
            VideoGrid.ColumnDefinitions.Clear();

            // 1. Maximized Single Camera Mode
            if (vm.MaximizedCamera != null)
            {
                VideoGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                VideoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                int maxIdx = vm.MaximizedCamera.SlotIndex;
                var view = _cameraViews[maxIdx];

                Grid.SetRow(view, 0);
                Grid.SetColumn(view, 0);
                Grid.SetRowSpan(view, 1);
                Grid.SetColumnSpan(view, 1);

                view.Visibility = Visibility.Visible;
                VideoGrid.Children.Add(view);

                // Hide other views
                for (int i = 0; i < 16; i++)
                {
                    if (i != maxIdx)
                    {
                        _cameraViews[i].Visibility = Visibility.Collapsed;
                    }
                }
                return;
            }

            // 2. Standard Grid Layouts (1, 4, 8, 16)
            int mode = vm.LayoutMode;
            int rows = 1;
            int cols = 1;

            switch (mode)
            {
                case 1:
                    rows = 1; cols = 1;
                    break;
                case 4:
                    rows = 2; cols = 2;
                    break;
                case 6:
                    rows = 2; cols = 3;
                    break;
                case 16:
                    rows = 4; cols = 4;
                    break;
            }

            // Add rows & columns
            for (int i = 0; i < rows; i++)
            {
                VideoGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            }
            for (int i = 0; i < cols; i++)
            {
                VideoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            // Reposition visible camera views
            for (int i = 0; i < 16; i++)
            {
                var view = _cameraViews[i];
                if (i < mode)
                {
                    view.Visibility = Visibility.Visible;

                    // Regular uniform grid coordinates
                    int r = i / cols;
                    int c = i % cols;
                    Grid.SetRow(view, r);
                    Grid.SetColumn(view, c);
                    Grid.SetRowSpan(view, 1);
                    Grid.SetColumnSpan(view, 1);

                    VideoGrid.Children.Add(view);
                }
                else
                {
                    view.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void OnCameraListMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is MainViewModel vm && vm.SelectedCamera != null)
            {
                vm.SelectCameraCommand.Execute(vm.SelectedCamera);
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _clockTimer.Stop();

            if (DataContext is MainViewModel vm)
            {
                vm.LayoutChanged -= OnLayoutChanged;
                vm.PropertyChanged -= OnViewModelPropertyChanged;
                vm.Dispose(); // Cleans up native LibVLC players
            }

            base.OnClosed(e);
        }
    }
}
