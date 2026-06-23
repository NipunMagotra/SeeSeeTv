using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using LibVLCSharp.Shared;
using CPPlusViewer.Models;
using CPPlusViewer.Services;
using CPPlusViewer.Helpers;

namespace CPPlusViewer.ViewModels
{
    public class SurveillanceEvent
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string CameraName { get; set; } = "";
        public string Message { get; set; } = "";
        public string Level { get; set; } = "Info"; // Info, Success, Warning, Error
        public string TimeString => Timestamp.ToString("HH:mm:ss");
    }

    public class MainViewModel : ViewModelBase, IDisposable
    {
        private readonly ConfigService _configService;
        
        private ObservableCollection<CameraViewModel> _cameras = new();
        private CameraViewModel? _selectedCamera;
        private CameraViewModel? _maximizedCamera;
        private int _layoutMode = 4; // Default to 2x2 grid
        private bool _isEditingConfig;
        private readonly HashSet<int> _activeSlotsBeforeMaximization = new();

        // Edit Config fields
        private string _editName = "";
        private string _editIP = "";
        private int _editPort = 554;
        private string _editUsername = "admin";
        private string _editPassword = "";
        private int _editChannel = 1;
        private int _editSubtype = 0;
        private bool _editIsCustomUrl;
        private string _editCustomUrl = "";

        // UI state
        private bool _isAppFullscreen;
        private bool _isSidebarVisible = true;
        private string _globalStatus = "Ready";

        // VMS UI redesign fields
        private string _searchText = "";
        private string _filterStatus = "All";
        private bool _isEventPanelVisible = true;
        private ObservableCollection<SurveillanceEvent> _events = new();

        public MainViewModel()
        {
            _configService = new ConfigService();

            InitializeCameras();

            // Commands
            SelectCameraCommand = new RelayCommand<CameraViewModel>(SelectCamera);
            SaveConfigCommand = new RelayCommand(SaveConfig);
            CancelConfigCommand = new RelayCommand(CancelConfig);
            
            ConnectAllCommand = new RelayCommand(ConnectAll);
            DisconnectAllCommand = new RelayCommand(DisconnectAll);
            
            SetLayoutCommand = new RelayCommand<string>(SetLayout);
            ToggleAppFullscreenCommand = new RelayCommand(ToggleAppFullscreen);
            ToggleSidebarCommand = new RelayCommand(ToggleSidebar);
            ToggleEventPanelCommand = new RelayCommand(ToggleEventPanel);
            SetFilterStatusCommand = new RelayCommand<string>(status => { if (status != null) FilterStatus = status; });

            // Setup CollectionView filtering
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_cameras);
            view.Filter = FilterCameraItem;
        }

        private void InitializeCameras()
        {
            var savedConfigs = _configService.LoadConfigs();

            for (int i = 0; i < 16; i++)
            {
                // Try to find saved config by slot index or recreate a default one
                CameraConfig? config = savedConfigs.ElementAtOrDefault(i);
                if (config == null)
                {
                    config = new CameraConfig
                    {
                        Name = $"Camera {i + 1}",
                        IP = "",
                        Port = 554,
                        Username = "admin",
                        Password = "",
                        Channel = i + 1,
                        Subtype = 0 // default to main-stream for high-resolution
                    };
                }

                var camVm = new CameraViewModel(i, config);
                camVm.MaximizeRequested += OnCameraMaximizeRequested;
                camVm.PropertyChanged += OnCameraPropertyChanged;
                _cameras.Add(camVm);
            }

            // Select the first camera by default
            SelectedCamera = _cameras[0];
        }

        public ObservableCollection<CameraViewModel> Cameras
        {
            get => _cameras;
            set => SetProperty(ref _cameras, value);
        }

        public CameraViewModel? SelectedCamera
        {
            get => _selectedCamera;
            set
            {
                if (SetProperty(ref _selectedCamera, value))
                {
                    LoadCameraToEdit(value);
                }
            }
        }

        public CameraViewModel? MaximizedCamera
        {
            get => _maximizedCamera;
            set
            {
                if (SetProperty(ref _maximizedCamera, value))
                {
                    OnPropertyChanged(nameof(IsCameraMaximized));
                    UpdateCameraVisibility();
                    LayoutChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public bool IsCameraMaximized => MaximizedCamera != null;

        public int LayoutMode
        {
            get => _layoutMode;
            set
            {
                if (SetProperty(ref _layoutMode, value))
                {
                    MaximizedCamera = null; // Reset maximization when changing layout
                    UpdateCameraVisibility();
                    LayoutChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public bool IsEditingConfig
        {
            get => _isEditingConfig;
            set => SetProperty(ref _isEditingConfig, value);
        }

        #region Edit Form Bindings
        public string EditName
        {
            get => _editName;
            set => SetProperty(ref _editName, value);
        }

        public string EditIP
        {
            get => _editIP;
            set => SetProperty(ref _editIP, value);
        }

        public int EditPort
        {
            get => _editPort;
            set => SetProperty(ref _editPort, value);
        }

        public string EditUsername
        {
            get => _editUsername;
            set => SetProperty(ref _editUsername, value);
        }

        public string EditPassword
        {
            get => _editPassword;
            set => SetProperty(ref _editPassword, value);
        }

        public int EditChannel
        {
            get => _editChannel;
            set => SetProperty(ref _editChannel, value);
        }

        public int EditSubtype
        {
            get => _editSubtype;
            set => SetProperty(ref _editSubtype, value);
        }

        public bool EditIsCustomUrl
        {
            get => _editIsCustomUrl;
            set => SetProperty(ref _editIsCustomUrl, value);
        }

        public string EditCustomUrl
        {
            get => _editCustomUrl;
            set => SetProperty(ref _editCustomUrl, value);
        }
        #endregion

        public bool IsAppFullscreen
        {
            get => _isAppFullscreen;
            set => SetProperty(ref _isAppFullscreen, value);
        }

        public bool IsSidebarVisible
        {
            get => _isSidebarVisible;
            set => SetProperty(ref _isSidebarVisible, value);
        }

        public string GlobalStatus
        {
            get => _globalStatus;
            set => SetProperty(ref _globalStatus, value);
        }

        // VMS Redesign properties
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    RefreshCameraFilter();
                }
            }
        }

        public string FilterStatus
        {
            get => _filterStatus;
            set
            {
                if (SetProperty(ref _filterStatus, value))
                {
                    RefreshCameraFilter();
                }
            }
        }

        public bool IsEventPanelVisible
        {
            get => _isEventPanelVisible;
            set => SetProperty(ref _isEventPanelVisible, value);
        }

        public ObservableCollection<SurveillanceEvent> Events => _events;

        public int TotalCameraCount => _cameras.Count;
        public int ConnectedCount => _cameras.Count(c => c.IsPlaying);
        public int ConnectingCount => _cameras.Count(c => c.IsConnecting);
        public int OfflineCount => _cameras.Count(c => !c.IsPlaying && !c.IsConnecting);
        public int RecordingCount => _cameras.Count(c => c.IsRecording);
        public int AlertCount => _cameras.Count(c => c.HasError);

        public event EventHandler? LayoutChanged;

        // Commands
        public ICommand SelectCameraCommand { get; }
        public ICommand SaveConfigCommand { get; }
        public ICommand CancelConfigCommand { get; }
        public ICommand ConnectAllCommand { get; }
        public ICommand DisconnectAllCommand { get; }
        public ICommand SetLayoutCommand { get; }
        public ICommand ToggleAppFullscreenCommand { get; }
        public ICommand ToggleSidebarCommand { get; }
        public ICommand ToggleEventPanelCommand { get; }
        public ICommand SetFilterStatusCommand { get; }

        private void SelectCamera(CameraViewModel? camera)
        {
            if (camera != null)
            {
                SelectedCamera = camera;
                IsEditingConfig = true;
            }
        }

        private void LoadCameraToEdit(CameraViewModel? camera)
        {
            if (camera == null) return;

            var config = camera.Config;
            EditName = config.Name;
            EditIP = config.IP;
            EditPort = config.Port;
            EditUsername = config.Username;
            EditPassword = config.Password;
            EditChannel = config.Channel;
            EditSubtype = config.Subtype;
            EditIsCustomUrl = config.IsCustomUrl;
            EditCustomUrl = config.CustomUrl;
        }

        private void SaveConfig()
        {
            if (SelectedCamera == null) return;

            // Simple validation
            if (string.IsNullOrWhiteSpace(EditName))
            {
                MessageBox.Show("Please enter a camera name.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!EditIsCustomUrl && string.IsNullOrWhiteSpace(EditIP))
            {
                MessageBox.Show("Please enter an IP Address.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (EditIsCustomUrl && string.IsNullOrWhiteSpace(EditCustomUrl))
            {
                MessageBox.Show("Please enter a custom RTSP URL.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Update configuration object
            var config = SelectedCamera.Config;
            config.Name = EditName;
            config.IP = EditIP;
            config.Port = EditPort;
            config.Username = EditUsername;
            config.Password = EditPassword;
            config.Channel = EditChannel;
            config.Subtype = EditSubtype;
            config.IsCustomUrl = EditIsCustomUrl;
            config.CustomUrl = EditCustomUrl;

            // Refresh view properties
            SelectedCamera.Config = config;

            // Save to JSON
            var allConfigs = _cameras.Select(c => c.Config).ToList();
            _configService.SaveConfigs(allConfigs);

            IsEditingConfig = false;
            GlobalStatus = $"Saved configuration for {SelectedCamera.DisplayName}";

            // Reconnect if currently active to apply new RTSP URL
            if (SelectedCamera.IsPlaying || SelectedCamera.IsConnecting)
            {
                SelectedCamera.Connect();
            }
        }

        private void CancelConfig()
        {
            IsEditingConfig = false;
            // Reload original settings into edit form
            LoadCameraToEdit(SelectedCamera);
        }

        private void ConnectAll()
        {
            GlobalStatus = "Connecting visible cameras...";
            int visibleCount = LayoutMode;
            
            for (int i = 0; i < visibleCount; i++)
            {
                _cameras[i].Connect();
            }
        }

        private void DisconnectAll()
        {
            GlobalStatus = "Disconnecting all cameras...";
            foreach (var camera in _cameras)
            {
                camera.Disconnect();
            }
        }

        private void SetLayout(string? layoutString)
        {
            if (int.TryParse(layoutString, out int mode))
            {
                LayoutMode = mode;
                GlobalStatus = $"Switched layout to {mode} view{(mode > 1 ? "s" : "")}";
            }
        }

        private void ToggleAppFullscreen()
        {
            IsAppFullscreen = !IsAppFullscreen;
        }

        private void ToggleSidebar()
        {
            IsSidebarVisible = !IsSidebarVisible;
        }

        private void ToggleEventPanel()
        {
            IsEventPanelVisible = !IsEventPanelVisible;
        }

        private void OnCameraMaximizeRequested(object? sender, EventArgs e)
        {
            if (sender is CameraViewModel camera)
            {
                if (MaximizedCamera == camera)
                {
                    MaximizedCamera = null; // Restore layout
                }
                else
                {
                    // Record currently active camera slots before maximizing
                    _activeSlotsBeforeMaximization.Clear();
                    for (int i = 0; i < _cameras.Count; i++)
                    {
                        var c = _cameras[i];
                        if (c != camera && (c.IsPlaying || c.IsConnecting))
                        {
                            _activeSlotsBeforeMaximization.Add(i);
                        }
                    }
                    MaximizedCamera = camera; // Maximize this camera
                }
            }
        }

        private void UpdateCameraVisibility()
        {
            int visibleCount = LayoutMode;
            bool isRestoring = (MaximizedCamera == null) && (_activeSlotsBeforeMaximization.Count > 0);

            for (int i = 0; i < _cameras.Count; i++)
            {
                var cam = _cameras[i];
                bool isVisible = (MaximizedCamera != null) ? (cam == MaximizedCamera) : (i < visibleCount);
                
                if (isVisible)
                {
                    // Reconnect previously active cameras when restoring layout
                    if (isRestoring && _activeSlotsBeforeMaximization.Contains(i))
                    {
                        if (!cam.IsPlaying && !cam.IsConnecting)
                        {
                            cam.Connect();
                        }
                    }
                }
                else
                {
                    // Disconnect hidden cameras to save bandwidth
                    if (cam.IsPlaying || cam.IsConnecting)
                    {
                        cam.Disconnect();
                    }
                }
            }

            if (MaximizedCamera == null)
            {
                _activeSlotsBeforeMaximization.Clear();
            }
        }

        private void OnCameraPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (sender is CameraViewModel cam)
            {
                if (e.PropertyName == nameof(CameraViewModel.IsPlaying) || 
                    e.PropertyName == nameof(CameraViewModel.IsConnecting) ||
                    e.PropertyName == nameof(CameraViewModel.IsRecording) ||
                    e.PropertyName == nameof(CameraViewModel.HasError))
                {
                    OnPropertyChanged(nameof(ConnectedCount));
                    OnPropertyChanged(nameof(ConnectingCount));
                    OnPropertyChanged(nameof(OfflineCount));
                    OnPropertyChanged(nameof(RecordingCount));
                    OnPropertyChanged(nameof(AlertCount));

                    // Log reactive VMS events
                    if (e.PropertyName == nameof(CameraViewModel.IsPlaying))
                    {
                        if (cam.IsPlaying)
                        {
                            LogEvent(cam.Config.Name, "Feed active / streaming started", "Success");
                        }
                        else
                        {
                            LogEvent(cam.Config.Name, "Feed stopped", "Info");
                        }
                    }
                    else if (e.PropertyName == nameof(CameraViewModel.HasError) && cam.HasError)
                    {
                        LogEvent(cam.Config.Name, $"Connection error: {cam.StatusMessage}", "Error");
                    }
                    else if (e.PropertyName == nameof(CameraViewModel.IsRecording))
                    {
                        if (cam.IsRecording)
                        {
                            LogEvent(cam.Config.Name, "Manual recording initiated", "Warning");
                        }
                        else
                        {
                            LogEvent(cam.Config.Name, "Manual recording terminated", "Info");
                        }
                    }
                }
            }
        }

        private void LogEvent(string cameraName, string message, string level)
        {
            ExecuteOnUI(() =>
            {
                _events.Insert(0, new SurveillanceEvent
                {
                    CameraName = cameraName,
                    Message = message,
                    Level = level
                });

                while (_events.Count > 100)
                {
                    _events.RemoveAt(_events.Count - 1);
                }
            });
        }

        private bool FilterCameraItem(object o)
        {
            if (o is CameraViewModel cam)
            {
                bool matchesSearch = string.IsNullOrWhiteSpace(SearchText) ||
                                     cam.Config.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                                     cam.DisplayName.Contains(SearchText, StringComparison.OrdinalIgnoreCase);

                bool matchesStatus = FilterStatus switch
                {
                    "Active" => cam.IsPlaying,
                    "Offline" => !cam.IsPlaying && !cam.IsConnecting,
                    "Alerts" => cam.HasError,
                    _ => true
                };

                return matchesSearch && matchesStatus;
            }
            return false;
        }

        private void RefreshCameraFilter()
        {
            ExecuteOnUI(() =>
            {
                var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_cameras);
                view?.Refresh();
            });
        }

        private void ExecuteOnUI(Action action)
        {
            if (Application.Current != null && Application.Current.Dispatcher != null)
            {
                if (Application.Current.Dispatcher.CheckAccess())
                {
                    action();
                }
                else
                {
                    Application.Current.Dispatcher.BeginInvoke(action);
                }
            }
            else
            {
                action();
            }
        }

        public void Dispose()
        {
            foreach (var camera in _cameras)
            {
                camera.MaximizeRequested -= OnCameraMaximizeRequested;
                camera.PropertyChanged -= OnCameraPropertyChanged;
                camera.Dispose();
            }
        }
    }
}
