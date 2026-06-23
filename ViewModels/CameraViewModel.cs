using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using LibVLCSharp.Shared;
using CPPlusViewer.Models;
using CPPlusViewer.Helpers;

namespace CPPlusViewer.ViewModels
{
    public class CameraViewModel : ViewModelBase, IDisposable
    {
        private readonly LibVLC _libVLC;
        private MediaPlayer? _mediaPlayer;
        private CameraConfig _config;
        private int _slotIndex;
        private bool _isPlaying;
        private bool _isConnecting;
        private bool _isRecording;
        private bool _hasError;
        private bool _isMaximized;
        private string _statusMessage = "Offline";
        private string? _recordingPath;
        private bool _isMuted = true;
        private int _volume = 0;
        private bool _isConnectingOrPlaying = false;

        public CameraViewModel(int slotIndex, CameraConfig config)
        {
            _slotIndex = slotIndex;
            _config = config;

            // Dedicated LibVLC engine instance per player to isolate decoding resources and prevent rendering collisions
            _libVLC = new LibVLC(
                enableDebugLogs: false,
                "--rtsp-tcp",
                "--network-caching=1000",
                "--live-caching=1000",
                "--clock-jitter=0",
                "--avcodec-hw=any",
                "--avcodec-threads=2",
                "--avcodec-skip-frame=1",
                "--avcodec-hurry-up",
                "--no-video-title-show",
                "--no-snapshot-preview"
            );

            InitializePlayer();

            ConnectCommand = new RelayCommand(Connect);
            DisconnectCommand = new RelayCommand(Disconnect);
            TakeSnapshotCommand = new RelayCommand(TakeSnapshot);
            ToggleRecordCommand = new RelayCommand(ToggleRecord);
            ToggleMaximizeCommand = new RelayCommand(ToggleMaximize);
        }

        private void InitializePlayer()
        {
            _mediaPlayer = new MediaPlayer(_libVLC);
            _mediaPlayer.Mute = _isMuted;
            _mediaPlayer.Volume = _volume;

            // Wire up media player events with thread-safe UI updates
            _mediaPlayer.Playing += (s, e) => ExecuteOnUI(() =>
            {
                _isConnectingOrPlaying = true;
                IsPlaying = true;
                IsConnecting = false;
                HasError = false;
                StatusMessage = "Playing";
            });

            _mediaPlayer.Buffering += (s, e) => ExecuteOnUI(() =>
            {
                if (_isConnectingOrPlaying)
                {
                    if (e.Cache >= 100)
                    {
                        IsConnecting = false;
                        StatusMessage = "Playing";
                    }
                    else
                    {
                        IsConnecting = true;
                        StatusMessage = $"Buffering {Math.Round(e.Cache)}%";
                    }
                }
            });

            _mediaPlayer.EncounteredError += (s, e) => ExecuteOnUI(() =>
            {
                _isConnectingOrPlaying = false;
                IsPlaying = false;
                IsConnecting = false;
                HasError = true;
                IsRecording = false;
                StatusMessage = "Connection Failed";
            });

            _mediaPlayer.Stopped += (s, e) => ExecuteOnUI(() =>
            {
                if (!_isConnectingOrPlaying)
                {
                    IsPlaying = false;
                    IsConnecting = false;
                    IsRecording = false;
                    StatusMessage = "Stopped";
                }
            });
        }

        public CameraConfig Config
        {
            get => _config;
            set
            {
                if (SetProperty(ref _config, value))
                {
                    OnPropertyChanged(nameof(DisplayName));
                }
            }
        }

        public int SlotIndex
        {
            get => _slotIndex;
            set => SetProperty(ref _slotIndex, value);
        }

        public string DisplayName => $"CAM {SlotIndex + 1:D2} - {Config.Name}";

        public MediaPlayer? MediaPlayer
        {
            get => _mediaPlayer;
            private set => SetProperty(ref _mediaPlayer, value);
        }

        public bool IsPlaying
        {
            get => _isPlaying;
            set => SetProperty(ref _isPlaying, value);
        }

        public bool IsConnecting
        {
            get => _isConnecting;
            set => SetProperty(ref _isConnecting, value);
        }

        public bool IsRecording
        {
            get => _isRecording;
            set => SetProperty(ref _isRecording, value);
        }

        public bool HasError
        {
            get => _hasError;
            set => SetProperty(ref _hasError, value);
        }

        public bool IsMaximized
        {
            get => _isMaximized;
            set => SetProperty(ref _isMaximized, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public bool IsMuted
        {
            get => _isMuted;
            set
            {
                if (SetProperty(ref _isMuted, value) && _mediaPlayer != null)
                {
                    _mediaPlayer.Mute = value;
                }
            }
        }

        public int Volume
        {
            get => _volume;
            set
            {
                if (SetProperty(ref _volume, value) && _mediaPlayer != null)
                {
                    _mediaPlayer.Volume = value;
                }
            }
        }

        public ICommand ConnectCommand { get; }
        public ICommand DisconnectCommand { get; }
        public ICommand TakeSnapshotCommand { get; }
        public ICommand ToggleRecordCommand { get; }
        public ICommand ToggleMaximizeCommand { get; }

        public void Connect()
        {
            if (_mediaPlayer == null)
            {
                InitializePlayer();
            }

            Disconnect();

            string rtspUrl = GetRtspUrl();
            if (string.IsNullOrWhiteSpace(rtspUrl))
            {
                StatusMessage = "Invalid Configuration";
                HasError = true;
                return;
            }

            _isConnectingOrPlaying = true;
            IsConnecting = true;
            HasError = false;
            StatusMessage = "Connecting...";

            using var media = new Media(_libVLC, rtspUrl, FromType.FromLocation);
            
            // Add options for stable streaming with low latency
            media.AddOption(":network-caching=1000");
            media.AddOption(":live-caching=1000");
            media.AddOption(":rtsp-tcp");
            media.AddOption(":clock-jitter=0");
            media.AddOption(":clock-synchro=0");

            if (IsRecording && !string.IsNullOrEmpty(_recordingPath))
            {
                string safePath = _recordingPath.Replace("\\", "/");
                media.AddOption($":sout=#duplicate{{dst=display,dst=std{{access=file,mux=mp4,dst='{safePath}'}}}}");
            }

            _mediaPlayer?.Play(media);
        }

        public void Disconnect()
        {
            _isConnectingOrPlaying = false;
            if (_mediaPlayer != null && _mediaPlayer.IsPlaying)
            {
                _mediaPlayer.Stop();
            }
            IsPlaying = false;
            IsConnecting = false;
            HasError = false;
            StatusMessage = "Stopped";
        }

        public string GetRtspUrl()
        {
            if (Config.IsCustomUrl)
            {
                return Config.CustomUrl;
            }

            if (string.IsNullOrWhiteSpace(Config.IP))
            {
                return string.Empty;
            }

            string userPass = "";
            if (!string.IsNullOrWhiteSpace(Config.Username))
            {
                string encUser = Uri.EscapeDataString(Config.Username);
                string encPass = Uri.EscapeDataString(Config.Password ?? "");
                userPass = $"{encUser}:{encPass}@";
            }

            // CP Plus Rtsp format: rtsp://username:password@ip:port/cam/realmonitor?channel=X&subtype=Y
            return $"rtsp://{userPass}{Config.IP}:{Config.Port}/cam/realmonitor?channel={Config.Channel}&subtype={Config.Subtype}";
        }

        public void TakeSnapshot()
        {
            if (_mediaPlayer == null || !_mediaPlayer.IsPlaying)
            {
                MessageBox.Show("Cannot take snapshot: Camera is not playing.", "Snapshot Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SeeSeeTv");
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                string fileName = $"Snapshot_CAM_{SlotIndex + 1:D2}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                string fullPath = Path.Combine(folder, fileName);

                // VLC TakeSnapshot: num = 0 (first video track), width = 0 (orig), height = 0 (orig)
                bool result = _mediaPlayer.TakeSnapshot(0, fullPath, 0, 0);
                if (result)
                {
                    MessageBox.Show($"Snapshot saved successfully:\n{fullPath}", "Snapshot Saved", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("VLC failed to capture the snapshot. Please try again.", "Snapshot Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving snapshot: {ex.Message}", "Snapshot Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void ToggleRecord()
        {
            if (IsRecording)
            {
                StopRecording();
            }
            else
            {
                StartRecording();
            }
        }

        private void StartRecording()
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "SeeSeeTv");
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                string fileName = $"Record_CAM_{SlotIndex + 1:D2}_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";
                _recordingPath = Path.Combine(folder, fileName);

                IsRecording = true;
                
                // If already playing, we must reconnect to apply the :sout output stream option
                if (IsPlaying)
                {
                    Connect();
                }
                else
                {
                    StatusMessage = "Recording (Waiting for connection...)";
                }
            }
            catch (Exception ex)
            {
                IsRecording = false;
                _recordingPath = null;
                MessageBox.Show($"Error starting recording: {ex.Message}", "Record Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StopRecording()
        {
            if (!IsRecording) return;

            IsRecording = false;
            string? path = _recordingPath;
            _recordingPath = null;

            // Reconnect to remove the :sout option and restore normal playback
            if (IsPlaying || IsConnecting)
            {
                Connect();
            }

            if (!string.IsNullOrEmpty(path))
            {
                MessageBox.Show($"Recording saved successfully:\n{path}", "Recording Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        public void ToggleMaximize()
        {
            // Event raised up to MainViewModel
            MaximizeRequested?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler? MaximizeRequested;

        private void ExecuteOnUI(Action action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(action);
            }
            else
            {
                action();
            }
        }

        public void Dispose()
        {
            if (_mediaPlayer != null)
            {
                _mediaPlayer.Stop();
                _mediaPlayer.Dispose();
                _mediaPlayer = null;
            }
            _libVLC.Dispose();
        }
    }
}
