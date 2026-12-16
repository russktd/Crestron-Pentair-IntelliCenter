using System;
using System.Text;
using Crestron.SimplSharp;
using Crestron.SimplSharp.CrestronSockets;
using Newtonsoft.Json.Linq;

namespace Pentair.IntelliCenter
{
    public delegate void JsonFrameReceivedHandler(string rawJson, JObject parsed);
    public delegate void ConnectionStateChangedHandler(bool isConnected);

    public class IntelliCenterTransport : IDisposable
    {
        private const int MaxBufferBytes = 65536;
        private const int SocketBufferSize = 4096;

        private readonly CCriticalSection _lock = new CCriticalSection();
        private readonly StringBuilder _rxBuffer = new StringBuilder();

        private TCPClient _client;
        private CTimer _reconnectTimer;
        private string _host;
        private int _port;
        private int _reconnectDelayMs;
        private bool _shouldRun;
        private bool _isConnected;

        public event JsonFrameReceivedHandler FrameReceived;
        public event ConnectionStateChangedHandler ConnectionStateChanged;

        public bool IsConnected
        {
            get { return _isConnected; }
        }

        public void Connect(string host, int port, int reconnectDelayMs)
        {
            _lock.Enter();
            try
            {
                _host = host;
                _port = port > 0 ? port : 6681;
                _reconnectDelayMs = reconnectDelayMs >= 1000 ? reconnectDelayMs : 5000;
                _shouldRun = true;

                CleanupSocket();
                _rxBuffer.Length = 0;

                _client = new TCPClient(_host, _port, SocketBufferSize);
                _client.SocketStatusChange += OnSocketStatusChange;
                _client.ConnectToServerAsync(OnConnectCallback);
            }
            finally
            {
                _lock.Leave();
            }
        }

        public void Disconnect()
        {
            _lock.Enter();
            try
            {
                _shouldRun = false;
                StopReconnectTimer();
                CleanupSocket();
                SetConnectedState(false);
            }
            finally
            {
                _lock.Leave();
            }
        }

        public bool SendLine(string jsonPayload)
        {
            if (string.IsNullOrEmpty(jsonPayload))
                return false;

            _lock.Enter();
            try
            {
                if (_client == null || !_isConnected)
                    return false;

                string framed = jsonPayload.EndsWith("\n") ? jsonPayload : jsonPayload + "\n";
                byte[] bytes = Encoding.UTF8.GetBytes(framed);
                SocketErrorCodes err = _client.SendData(bytes, bytes.Length);
                return err == SocketErrorCodes.SOCKET_OK;
            }
            catch (Exception ex)
            {
                ErrorLog.Error("IntelliCenter SendLine error: {0}", ex.Message);
                return false;
            }
            finally
            {
                _lock.Leave();
            }
        }

        private void OnConnectCallback(TCPClient client)
        {
            if (client == null)
                return;

            if (client.ClientStatus == SocketStatus.SOCKET_STATUS_CONNECTED)
            {
                SetConnectedState(true);
                client.ReceiveDataAsync(OnReceiveCallback);
            }
            else
            {
                SetConnectedState(false);
                ScheduleReconnect();
            }
        }

        private void OnSocketStatusChange(TCPClient client, SocketStatus status)
        {
            if (status == SocketStatus.SOCKET_STATUS_CONNECTED)
            {
                SetConnectedState(true);
            }
            else if (status == SocketStatus.SOCKET_STATUS_NO_CONNECT ||
                     status == SocketStatus.SOCKET_STATUS_LINK_LOST ||
                     status == SocketStatus.SOCKET_STATUS_SOCKET_NOT_EXIST)
            {
                SetConnectedState(false);
                ScheduleReconnect();
            }
        }

        private void OnReceiveCallback(TCPClient client, int bytesReceived)
        {
            if (bytesReceived <= 0)
            {
                SetConnectedState(false);
                ScheduleReconnect();
                return;
            }

            try
            {
                string chunk = Encoding.UTF8.GetString(client.IncomingDataBuffer, 0, bytesReceived);
                ProcessIncomingChunk(chunk);
            }
            catch (Exception ex)
            {
                ErrorLog.Error("IntelliCenter RX decode error: {0}", ex.Message);
            }

            if (_shouldRun && client.ClientStatus == SocketStatus.SOCKET_STATUS_CONNECTED)
            {
                client.ReceiveDataAsync(OnReceiveCallback);
            }
        }

        private void ProcessIncomingChunk(string chunk)
        {
            _lock.Enter();
            try
            {
                if (_rxBuffer.Length + chunk.Length > MaxBufferBytes)
                {
                    ErrorLog.Warn("IntelliCenter RX buffer overflow; resetting buffer.");
                    _rxBuffer.Length = 0;
                    return;
                }

                _rxBuffer.Append(chunk);
                string buffered = _rxBuffer.ToString();
                int searchStart = 0;
                int newlineIndex;

                while ((newlineIndex = buffered.IndexOf('\n', searchStart)) >= 0)
                {
                    string line = buffered.Substring(searchStart, newlineIndex - searchStart).Trim();
                    searchStart = newlineIndex + 1;

                    if (line.Length > 0)
                    {
                        DispatchJsonLine(line);
                    }
                }

                if (searchStart > 0)
                {
                    _rxBuffer.Remove(0, searchStart);
                }
            }
            finally
            {
                _lock.Leave();
            }
        }

        private void DispatchJsonLine(string line)
        {
            try
            {
                JObject obj = JObject.Parse(line);
                JsonFrameReceivedHandler handler = FrameReceived;
                if (handler != null)
                {
                    handler(line, obj);
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Warn("IntelliCenter malformed JSON frame: {0} | Error: {1}", line, ex.Message);
            }
        }

        private void ScheduleReconnect()
        {
            _lock.Enter();
            try
            {
                if (!_shouldRun)
                    return;

                StopReconnectTimer();
                _reconnectTimer = new CTimer(OnReconnectTimerExpired, _reconnectDelayMs);
            }
            finally
            {
                _lock.Leave();
            }
        }

        private void OnReconnectTimerExpired(object userSpecific)
        {
            if (_shouldRun && !_isConnected)
            {
                Connect(_host, _port, _reconnectDelayMs);
            }
        }

        private void StopReconnectTimer()
        {
            if (_reconnectTimer != null)
            {
                _reconnectTimer.Stop();
                _reconnectTimer.Dispose();
                _reconnectTimer = null;
            }
        }

        private void CleanupSocket()
        {
            if (_client != null)
            {
                try
                {
                    _client.SocketStatusChange -= OnSocketStatusChange;
                    _client.DisconnectFromServer();
                    _client.Dispose();
                }
                catch { }
                _client = null;
            }
        }

        private void SetConnectedState(bool connected)
        {
            if (_isConnected == connected)
                return;

            _isConnected = connected;
            ConnectionStateChangedHandler handler = ConnectionStateChanged;
            if (handler != null)
            {
                handler(connected);
            }
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}