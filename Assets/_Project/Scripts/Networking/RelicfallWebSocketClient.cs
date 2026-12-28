using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Relicfall.Networking
{
    /// <summary>
    /// Native cross-platform WebSocket client using System.Net.WebSockets (iOS, Android, macOS, Windows).
    /// Handles automatic NTP clock sync pings, main-thread packet dispatching, Player & Spectator joins.
    /// </summary>
    public sealed class RelicfallWebSocketClient : MonoBehaviour
    {
        [Header("Authoritative Server Endpoint")]
        [SerializeField] private string serverUrl = "ws://127.0.0.1:8765";
        [SerializeField] private float clockPingIntervalSec = 1.5f;

        public ClockSyncEstimator ClockSync { get; } = new(10);
        public string LocalClientId { get; private set; }
        public string ActiveRole { get; private set; }
        public bool IsConnected => _ws != null && _ws.State == WebSocketState.Open;

        public event Action<NetWelcomePacket> OnWelcome;
        public event Action<NetSnapshotPacket> OnSnapshot;
        public event Action<string> OnDisconnected;

        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<string> _incomingQueue = new();
        private float _pingTimer;

        public async void Connect(string playerName, string heroClass, bool asSpectator, string roomId = "frontier_sector_01")
        {
            await DisconnectAsync();

            _ws = new ClientWebSocket();
            _cts = new CancellationTokenSource();

            try
            {
                await _ws.ConnectAsync(new Uri(serverUrl), _cts.Token);
                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));

                SendJson(new NetJoinPacket
                {
                    name = playerName,
                    heroClass = heroClass,
                    role = asSpectator ? "spectator" : "player",
                    roomId = roomId
                });
                SendClockPing();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RelicfallNet] Could not connect to {serverUrl} (continuing offline): {ex.Message}");
                OnDisconnected?.Invoke(ex.Message);
            }
        }

        public void SendInput(NetInputPacket input)
        {
            if (!IsConnected || ActiveRole != "player") return;
            SendJson(input);
        }

        public void SendClockPing()
        {
            if (!IsConnected) return;
            SendJson(new NetPingPacket { clientSendMs = ClockSyncEstimator.GetLocalMonotonicMs() });
        }

        private void SendJson<T>(T payload)
        {
            if (!IsConnected) return;
            string json = JsonUtility.ToJson(payload);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            _ = _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
        }

        private async Task ReceiveLoopAsync(CancellationToken token)
        {
            var buffer = new byte[16384];
            var sb = new StringBuilder();
            try
            {
                while (_ws.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    sb.Clear();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Server closed", CancellationToken.None);
                            return;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    } while (!result.EndOfMessage);

                    _incomingQueue.Enqueue(sb.ToString());
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    Debug.LogWarning($"[RelicfallNet] Receive loop ended: {ex.Message}");
                }
            }
        }

        private void Update()
        {
            while (_incomingQueue.TryDequeue(out string raw))
            {
                DispatchPacket(raw);
            }

            if (IsConnected)
            {
                _pingTimer += Time.unscaledDeltaTime;
                if (_pingTimer >= clockPingIntervalSec)
                {
                    _pingTimer = 0f;
                    SendClockPing();
                }
            }
        }

        private void DispatchPacket(string raw)
        {
            var env = JsonUtility.FromJson<NetEnvelope>(raw);
            if (env == null) return;

            if (env.type == "WELCOME")
            {
                var welcome = JsonUtility.FromJson<NetWelcomePacket>(raw);
                LocalClientId = welcome.clientId;
                ActiveRole = welcome.role;
                OnWelcome?.Invoke(welcome);
            }
            else if (env.type == "PONG")
            {
                var pong = JsonUtility.FromJson<NetPongPacket>(raw);
                ClockSync.RecordPong(pong.clientSendMs, pong.serverRecvMs, pong.serverSendMs, ClockSyncEstimator.GetLocalMonotonicMs());
            }
            else if (env.type == "SNAPSHOT")
            {
                var snap = JsonUtility.FromJson<NetSnapshotPacket>(raw);
                OnSnapshot?.Invoke(snap);
            }
        }

        public async Task DisconnectAsync()
        {
            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }
            if (_ws != null)
            {
                if (_ws.State == WebSocketState.Open)
                {
                    try { await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Client disconnect", CancellationToken.None); }
                    catch { /* ignore */ }
                }
                _ws.Dispose();
                _ws = null;
            }
        }

        private void OnDestroy()
        {
            _ = DisconnectAsync();
        }
    }
}
