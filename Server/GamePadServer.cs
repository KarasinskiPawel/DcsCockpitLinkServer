using DcsCockpitLinkServer.ViewModels;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace DcsCockpitLinkServer.Server
{
    public class GamePadServer : IAsyncDisposable, IGamePadServer
    {
        static IDualShock4Controller _ds4;
        private MainPageVM _vm;

        private HttpListener _listener;
        private readonly CancellationTokenSource _cts = new();

        private readonly TaskCompletionSource<bool> _shutdownSignal = new();
        private Task? _acceptLoopTask;

        public GamePadServer(MainPageVM vM)
        {
            _listener = new HttpListener();
            _vm = vM ?? throw new ArgumentNullException(nameof(vM));
        }

        public async Task StartAsync(int port = 5000)
        {
            _vm.IpAddress = GetLocalIPAddress() ?? "127.0.0.1";
            _vm.Port = port;

            string url = $"http://{_vm.IpAddress}:{_vm.Port}/ws/";

            _ds4 = new ViGEmClient().CreateDualShock4Controller(0001, 0001);
            _ds4.Connect();

            if(_listener is null || !_listener.IsListening)
                _listener = new HttpListener();

            _listener.Prefixes.Add(url);
            _listener.Start();

            _vm.AddLog($"DS4 podłączony. Serwer WebSocket działa na {url}");

            _acceptLoopTask = AcceptLoop(_cts.Token);
            await _acceptLoopTask;
        }

        public async Task StopAsync()
        {
            if (_vm.IsRunning)
            {
                _shutdownSignal.TrySetResult(true);
                _cts.Cancel();

                try
                {
                    _listener.Stop();
                    _listener.Close();
                }
                catch (Exception ex)
                {
                    _vm.AddLog($"Błąd przy zatrzymywaniu listenera: {ex.Message}");
                }

                _ds4?.Disconnect();
                _vm.IsRunning = false;
                _vm.AddLog("Serwer zatrzymany.");

                if (_acceptLoopTask != null)
                {
                    try
                    {
                        await _acceptLoopTask;
                    }
                    catch (Exception ex)
                    {
                        _vm.AddLog($"Błąd przy zatrzymywaniu pętli: {ex.Message}");
                    }
                }
            }

            await Task.CompletedTask;
        }

        private async Task AcceptLoop(CancellationToken token)
        {
            _vm.IsRunning = true;

            while (!_shutdownSignal.Task.IsCompleted)
            {
                HttpListenerContext? context = null;

                try
                {
                    var getContextTask = _listener.GetContextAsync();
                    var completedTask = await Task.WhenAny(getContextTask, _shutdownSignal.Task);

                    if (completedTask == _shutdownSignal.Task)
                        break;

                    context = await getContextTask;
                }
                catch (HttpListenerException ex) when (ex.ErrorCode == 995 || ex.ErrorCode == 500)
                {
                    _vm?.AddLog("Serwer został zatrzymany.");
                    break;
                }
                catch (ObjectDisposedException)
                {
                    _vm?.AddLog("Nasłuchiwanie zatrzymane.");
                    break;
                }
                catch (Exception ex)
                {
                    _vm?.AddLog($"Nieoczekiwany błąd: {ex.Message}");
                    break;
                }

                if (context != null)
                {
                    if (context.Request.IsWebSocketRequest)
                    {
                        var wsContext = await context.AcceptWebSocketAsync(null);
                        _vm.AddLog("Telefon połączony!");
                        _ = HandleConnection(wsContext.WebSocket, token);
                    }
                    else
                    {
                        context.Response.StatusCode = 400;
                        context.Response.Close();
                    }
                }
            }

            _vm.IsRunning = false;
        }


        private async Task HandleConnection(WebSocket socket, CancellationToken token)
        {
            byte[] buffer = new byte[1024];

            try
            {
                while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string msg = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        _vm.AddLog($"RX: {msg}");
                        ProcessMessage(msg);
                    }
                    else if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", token);
                        _vm.AddLog("Telefon rozłączony.");
                    }
                }
            }
            catch(WebSocketException ex)
            {
                _vm.AddLog(ex.Message);
            }
            catch (OperationCanceledException ex)
            {
                _vm.AddLog(ex.Message);
            }
            catch (Exception ex)
            {
                await StopAsync();
                _vm.AddLog($"Błąd połączenia: {ex.Message}");
            }
            finally
            {
                if (socket.State != WebSocketState.Closed && socket.State != WebSocketState.Aborted)
                {
                    try
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Server closing", CancellationToken.None);
                    }
                    catch { /* ignoruj jeśli już zamknięty */ }
                }

                socket.Dispose();
                _vm.IsRunning = false;
                _vm.AddLog("🔴 Client disconnected and cleaned up.");
            }
        }

        private void ProcessMessage(string json)
        {
            bool buttonState = false;

            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("button", out var buttonProp))
                {
                    string button = buttonProp.GetString() ?? "";
                    string state = root.GetProperty("state").GetString() ?? "UP";

                    if (state.Equals("DOWN", StringComparison.OrdinalIgnoreCase))
                        buttonState = true;

                    if (state.Equals("UP", StringComparison.OrdinalIgnoreCase))
                        buttonState = false;

                    if (ButtonMap.TryGetValue(button, out var btn))
                    {
                        _ds4.SetButtonState(btn, buttonState);
                        _vm.AddLog($"Button {button} = {(buttonState ? "DOWN" : "UP")}");
                    }
                    else
                    {
                        _vm.AddLog($"Nieznany przycisk: {button}");
                    }
                }
                else if (root.TryGetProperty("axis", out var axisProp))
                {
                    string axis = axisProp.GetString() ?? "";
                    float value = root.GetProperty("value").GetSingle();

                    byte convertedValue = (byte)((value + 1f) * 127.5f);

                    if (AxisMap.TryGetValue(axis, out var ax))
                    {
                        _ds4.SetAxisValue(ax, convertedValue);
                        _vm.AddLog($"Axis {axis} = {value}");
                    }
                    else
                    {
                        _vm.AddLog($"Nieznana oś: {convertedValue}");
                    }
                }
            }
            catch (Exception ex)
            {
                _vm.AddLog($"Błąd JSON: {ex.Message}");
            }
        }

        private static string? GetLocalIPAddress()
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    return ip.ToString();
            }
            return null;
        }

        public async ValueTask DisposeAsync()
        {
            _shutdownSignal.TrySetResult(true);
            _cts.Cancel();
            _listener.Stop();
            _listener.Close();
            _ds4?.Disconnect();
            await Task.CompletedTask;
        }

        static readonly Dictionary<string, DualShock4Button> ButtonMap = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Cross", DualShock4Button.Cross },
            { "Circle", DualShock4Button.Circle },
            { "Square", DualShock4Button.Square },
            { "Triangle", DualShock4Button.Triangle },
            { "L1", DualShock4Button.ShoulderLeft },
            { "R1", DualShock4Button.ShoulderRight },
            { "L2", DualShock4Button.TriggerLeft },
            { "R2", DualShock4Button.TriggerRight },
            { "L3", DualShock4Button.ThumbLeft },
            { "R3", DualShock4Button.ThumbRight },
            { "Share", DualShock4Button.Share },
            { "Options", DualShock4Button.Options },
        };

        static readonly Dictionary<string, DualShock4Axis> AxisMap = new(StringComparer.OrdinalIgnoreCase)
        {
            { "LeftX", DualShock4Axis.LeftThumbX },
            { "LeftY", DualShock4Axis.LeftThumbY },
            { "RightX", DualShock4Axis.RightThumbX },
            { "RightY", DualShock4Axis.RightThumbY }
        };
    }
}
