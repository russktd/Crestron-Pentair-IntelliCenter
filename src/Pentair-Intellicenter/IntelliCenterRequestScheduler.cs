using System;
using System.Collections.Generic;
using Crestron.SimplSharp;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Pentair.IntelliCenter
{
    public delegate void ResponseReceivedHandler(JObject response, bool timedOut);
    public delegate void NotifyListReceivedHandler(JObject notification);

    public class IntelliCenterRequestScheduler : IDisposable
    {
        private class PendingRequest
        {
            public string MessageId;
            public string JsonPayload;
            public ResponseReceivedHandler Callback;
        }

        private const int DefaultTimeoutMs = 4000;
        private const int MaxQueueDepth = 64;

        private readonly IntelliCenterTransport _transport;
        private readonly CCriticalSection _lock = new CCriticalSection();
        private readonly Queue<PendingRequest> _queue = new Queue<PendingRequest>();

        private PendingRequest _inFlight;
        private CTimer _timeoutTimer;
        private int _nextMessageId = 1;

        public event NotifyListReceivedHandler NotifyListReceived;

        public IntelliCenterRequestScheduler(IntelliCenterTransport transport)
        {
            if (transport == null)
                throw new ArgumentNullException("transport");

            _transport = transport;
            _transport.FrameReceived += OnFrameReceived;
            _transport.ConnectionStateChanged += OnConnectionStateChanged;
        }

        public void Enqueue(JObject payload, ResponseReceivedHandler callback)
        {
            if (payload == null)
                return;

            _lock.Enter();
            try
            {
                if (_queue.Count >= MaxQueueDepth)
                {
                    ErrorLog.Warn("IntelliCenter request queue full; dropping oldest request.");
                    _queue.Dequeue();
                }

                string msgId = (_nextMessageId++).ToString();
                if (_nextMessageId > 999999)
                    _nextMessageId = 1;

                payload["messageID"] = msgId;

                PendingRequest req = new PendingRequest();
                req.MessageId = msgId;
                req.JsonPayload = payload.ToString(Formatting.None);
                req.Callback = callback;

                _queue.Enqueue(req);
            }
            finally
            {
                _lock.Leave();
            }

            ProcessNext();
        }

        public void ClearQueue()
        {
            _lock.Enter();
            try
            {
                StopTimeoutTimer();
                _inFlight = null;
                _queue.Clear();
            }
            finally
            {
                _lock.Leave();
            }
        }

        private void ProcessNext()
        {
            PendingRequest toSend = null;

            _lock.Enter();
            try
            {
                if (_inFlight != null || _queue.Count == 0 || !_transport.IsConnected)
                    return;

                toSend = _queue.Dequeue();
                _inFlight = toSend;
                StartTimeoutTimer();
            }
            finally
            {
                _lock.Leave();
            }

            if (toSend != null)
            {
                bool sent = _transport.SendLine(toSend.JsonPayload);
                if (!sent)
                {
                    CompleteInFlight(null, true);
                }
            }
        }

        private void OnFrameReceived(string rawJson, JObject parsed)
        {
            if (parsed == null)
                return;

            string command = parsed["command"] != null ? parsed["command"].ToString() : string.Empty;

            // Unsolicited push updates bypass the request queue,
            // but NotifyList replies carrying our in-flight messageID complete the request.
            if (string.Equals(command, "NotifyList", StringComparison.OrdinalIgnoreCase))
            {
                NotifyListReceivedHandler notifyHandler = NotifyListReceived;
                if (notifyHandler != null)
                {
                    notifyHandler(parsed);
                }

                string notifyMsgId = parsed["messageID"] != null ? parsed["messageID"].ToString() : string.Empty;
                bool matchesNotify = false;

                _lock.Enter();
                try
                {
                    if (_inFlight != null && !string.IsNullOrEmpty(notifyMsgId) &&
                        string.Equals(_inFlight.MessageId, notifyMsgId, StringComparison.OrdinalIgnoreCase))
                    {
                        matchesNotify = true;
                    }
                }
                finally
                {
                    _lock.Leave();
                }

                if (matchesNotify)
                {
                    CompleteInFlight(parsed, false);
                }
                return;
            }

            string incomingId = parsed["messageID"] != null ? parsed["messageID"].ToString() : string.Empty;
            bool matchesInFlight = false;

            _lock.Enter();
            try
            {
                if (_inFlight != null &&
                    (string.IsNullOrEmpty(incomingId) ||
                     string.Equals(_inFlight.MessageId, incomingId, StringComparison.OrdinalIgnoreCase)))
                {
                    matchesInFlight = true;
                }
            }
            finally
            {
                _lock.Leave();
            }

            if (matchesInFlight)
            {
                CompleteInFlight(parsed, false);
            }
        }

        private void OnConnectionStateChanged(bool isConnected)
        {
            if (!isConnected)
            {
                CompleteInFlight(null, true);
            }
            else
            {
                ProcessNext();
            }
        }

        private void OnTimeoutExpired(object userSpecific)
        {
            ErrorLog.Warn("IntelliCenter request timed out waiting for response.");
            CompleteInFlight(null, true);
        }

        private void CompleteInFlight(JObject response, bool timedOut)
        {
            ResponseReceivedHandler callback = null;

            _lock.Enter();
            try
            {
                StopTimeoutTimer();
                if (_inFlight != null)
                {
                    callback = _inFlight.Callback;
                    _inFlight = null;
                }
            }
            finally
            {
                _lock.Leave();
            }

            if (callback != null)
            {
                try
                {
                    callback(response, timedOut);
                }
                catch (Exception ex)
                {
                    ErrorLog.Error("IntelliCenter response callback error: {0}", ex.Message);
                }
            }

            ProcessNext();
        }

        private void StartTimeoutTimer()
        {
            StopTimeoutTimer();
            _timeoutTimer = new CTimer(OnTimeoutExpired, DefaultTimeoutMs);
        }

        private void StopTimeoutTimer()
        {
            if (_timeoutTimer != null)
            {
                _timeoutTimer.Stop();
                _timeoutTimer.Dispose();
                _timeoutTimer = null;
            }
        }

        public void Dispose()
        {
            _transport.FrameReceived -= OnFrameReceived;
            _transport.ConnectionStateChanged -= OnConnectionStateChanged;
            ClearQueue();
        }
    }
}