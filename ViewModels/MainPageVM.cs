using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DcsCockpitLinkServer.ViewModels
{
    public class MainPageVM : INotifyPropertyChanged
    {
        private string _ipAddress = string.Empty;
        public string IpAddress {
            get => _ipAddress;
            set {
                if (_ipAddress == value) return;
                _ipAddress = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IpAddress)));
            }
        }

        private int _port;
        public int Port {
            get => _port;
            set { 
                if(_port == value) return;
                _port = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Port)));
            }
        }

        private bool _isRunning = false;
        public bool IsRunning {
            get => _isRunning;
            set {
                if(_isRunning == value) return;
                _isRunning = value;
                IsNotRunning = !value;
                ServerStatus = value ? "running" : "disconnected";
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning)));
            }
        }
        private bool _isNotRunning = true;
        public bool IsNotRunning
        {
            get => _isNotRunning;
            set
            {
                if (_isNotRunning == value) return;
                _isNotRunning = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsNotRunning)));
            }
        }

        private string _serverStatus = "disconnected";
        public string ServerStatus {
            get => _serverStatus;
            set {
                if(_serverStatus == value) return;
                _serverStatus = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ServerStatus)));
            }
        }

        public ObservableCollection<string> Logs { get; } = new();

        public void AddLog(string message)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (Logs.Count > 100)
                    Logs.RemoveAt(Logs.Count() - 1);

                Logs.Insert(0, $"{DateTime.Now:HH:mm:ss} - {message}");
            });
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
