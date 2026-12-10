using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Tiangong.Network
{
    /// <summary>
    /// Unified WSS/HTTPS client for PC, Mobile/HarmonyOS, Console, and WebGL/Minigames.
    /// Zero raw TCP sockets: uses UnityWebRequest (HTTPS) + ClientWebSocket / JS WebSocket bridge (WSS/WS).
    /// All lifecycle callbacks are marshaled onto the Unity main thread and native sends are strictly serialized.
    /// </summary>
    public sealed class TiangongNetworkClient : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int TG_WsConnect(string url, string goName);
        [DllImport("__Internal")] private static extern int TG_WsSend(string msg);
        [DllImport("__Internal")] private static extern void TG_WsClose();
        [DllImport("__Internal")] private static extern void TG_ShowVoluntaryRewardedAd(string placementId, string goName);
#endif

        [Header("Endpoints (Override at runtime or via config)")]
        public string platformBaseUrl = "http://127.0.0.1:19180";
        public string battleWsBaseUrl = "ws://127.0.0.1:19200";

        public event Action OnBattleConnected;
        public event Action<string> OnBattleDisconnected;
        public event Action<BattleSnapshotDto> OnBattleSnapshot;

        private readonly ConcurrentQueue<string> _incomingQueue = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<Action> _mainThreadActions = new ConcurrentQueue<Action>();
#if !UNITY_WEBGL || UNITY_EDITOR
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private ClientWebSocket _nativeWs;
        private CancellationTokenSource _wsCts;
#endif
        private volatile bool _connected;
        private int _seq;
        private float _pingTimer;
        private Action<bool, string> _pendingRewardedAdCb;

        public bool IsBattleConnected => _connected;
        public long LastRttMs { get; private set; }

        private void Update()
        {
            while (_mainThreadActions.TryDequeue(out Action act))
            {
                try { act?.Invoke(); }
                catch (Exception ex) { Debug.LogWarning($"[TiangongNet] Main-thread callback error: {ex.Message}"); }
            }

            // Coalesce queued periodic world snapshots to latest per frame, while delivering pong/error immediately.
            BattleSnapshotDto latestSnap = null;
            while (_incomingQueue.TryDequeue(out string raw))
            {
                if (string.IsNullOrEmpty(raw)) continue;
                try
                {
                    var snap = JsonUtility.FromJson<BattleSnapshotDto>(raw);
                    if (snap == null) continue;
                    if (snap.combat_bonus != 0)
                    {
                        Debug.LogError("[FairPlay] Rejected snapshot with non-zero combat_bonus!");
                        continue;
                    }
                    if (snap.type == "pong")
                    {
                        if (snap.echo_client_ms > 0)
                        {
                            LastRttMs = Math.Max(0L, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - snap.echo_client_ms);
                        }
                        OnBattleSnapshot?.Invoke(snap);
                    }
                    else if (snap.type == "error")
                    {
                        OnBattleSnapshot?.Invoke(snap);
                    }
                    else
                    {
                        latestSnap = snap;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[TiangongNet] Failed to parse battle snapshot: {ex.Message}");
                }
            }
            if (latestSnap != null)
            {
                OnBattleSnapshot?.Invoke(latestSnap);
            }

            if (_connected)
            {
                _pingTimer += Time.unscaledDeltaTime;
                if (_pingTimer >= 5f)
                {
                    _pingTimer = 0f;
                    SendBattleMessage(new BattleClientMessage
                    {
                        type = "ping",
                        client_ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                    });
                }
            }
        }

        private void OnDestroy()
        {
            DisconnectBattle();
#if !UNITY_WEBGL || UNITY_EDITOR
            _sendLock.Dispose();
#endif
        }

        public void GetJson<TResp>(string path, Action<bool, TResp, string> callback)
        {
            StartCoroutine(RequestRoutine<object, TResp>("GET", path, null, callback));
        }

        public void PostJson<TReq, TResp>(string path, TReq body, Action<bool, TResp, string> callback)
        {
            StartCoroutine(RequestRoutine("POST", path, body, callback));
        }

        private IEnumerator RequestRoutine<TReq, TResp>(string method, string path, TReq body, Action<bool, TResp, string> callback)
        {
            string url = platformBaseUrl.TrimEnd('/') + path;
            using var req = new UnityWebRequest(url, method);
            req.downloadHandler = new DownloadHandlerBuffer();
            if (body != null)
            {
                string json = JsonUtility.ToJson(body);
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                req.uploadHandler = new UploadHandlerRaw(bytes);
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.timeout = 8;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                callback?.Invoke(false, default, req.error);
                yield break;
            }
            try
            {
                var parsed = JsonUtility.FromJson<TResp>(req.downloadHandler.text);
                callback?.Invoke(true, parsed, null);
            }
            catch (Exception ex)
            {
                callback?.Invoke(false, default, ex.Message);
            }
        }

        public void ConnectBattle(string wsUrlOrPath, string joinTicket)
        {
            DisconnectBattle();
            string fullUrl = wsUrlOrPath.StartsWith("ws://") || wsUrlOrPath.StartsWith("wss://")
                ? wsUrlOrPath
                : battleWsBaseUrl.TrimEnd('/') + wsUrlOrPath;
            string sep = fullUrl.Contains("?") ? "&" : "?";
            string target = $"{fullUrl}{sep}ticket={Uri.EscapeDataString(joinTicket)}";

#if UNITY_WEBGL && !UNITY_EDITOR
            TG_WsConnect(target, gameObject.name);
#else
            _wsCts = new CancellationTokenSource();
            var ws = new ClientWebSocket();
            _nativeWs = ws;
            _ = ConnectNativeAsync(ws, target, _wsCts.Token);
#endif
        }

        public void SendBattleMessage(BattleClientMessage msg)
        {
            if (!_connected || msg == null) return;
            msg.seq = ++_seq;
            string json = JsonUtility.ToJson(msg);
#if UNITY_WEBGL && !UNITY_EDITOR
            TG_WsSend(json);
#else
            var ws = _nativeWs;
            var cts = _wsCts;
            if (ws != null && cts != null && !cts.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                _ = SendNativeSerializedAsync(ws, json, cts.Token);
            }
#endif
        }

        public void DisconnectBattle()
        {
            _connected = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            TG_WsClose();
#else
            var cts = _wsCts;
            var ws = _nativeWs;
            _wsCts = null;
            _nativeWs = null;
            try { cts?.Cancel(); } catch { }
            try { ws?.Dispose(); } catch { }
            try { cts?.Dispose(); } catch { }
#endif
        }

        // JS bridge callbacks for WebGL / WeChat / Douyin / Kuaishou / Poki / Discord
        public void OnWebSocketOpen(string _)
        {
            _connected = true;
            _mainThreadActions.Enqueue(() => OnBattleConnected?.Invoke());
        }

        public void OnWebSocketMessage(string payload) => _incomingQueue.Enqueue(payload);

        public void OnWebSocketClose(string reason)
        {
            _connected = false;
            _mainThreadActions.Enqueue(() => OnBattleDisconnected?.Invoke(reason));
        }

        public void OnWebSocketError(string err)
        {
            _connected = false;
            _mainThreadActions.Enqueue(() => OnBattleDisconnected?.Invoke(err));
        }

        public void DispatchWebRewardedAd(string placementId, Action<bool, string> callback)
        {
            _pendingRewardedAdCb = callback;
#if UNITY_WEBGL && !UNITY_EDITOR
            TG_ShowVoluntaryRewardedAd(placementId, gameObject.name);
#else
            OnRewardedAdResult("ok:" + placementId);
#endif
        }

        public void OnRewardedAdResult(string payload)
        {
            var cb = _pendingRewardedAdCb;
            _pendingRewardedAdCb = null;
            bool ok = !string.IsNullOrEmpty(payload) && payload.StartsWith("ok:", StringComparison.Ordinal);
            _mainThreadActions.Enqueue(() => cb?.Invoke(ok, payload ?? ""));
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private async Task SendNativeSerializedAsync(ClientWebSocket ws, string json, CancellationToken ct)
        {
            bool acquired = false;
            try
            {
                await _sendLock.WaitAsync(ct);
                acquired = true;
                if (ws != _nativeWs || ws.State != WebSocketState.Open) return;
                var buf = new ArraySegment<byte>(Encoding.UTF8.GetBytes(json));
                await ws.SendAsync(buf, WebSocketMessageType.Text, true, ct);
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                if (ws == _nativeWs)
                {
                    _connected = false;
                    _mainThreadActions.Enqueue(() => OnBattleDisconnected?.Invoke(ex.Message));
                }
            }
            finally
            {
                if (acquired)
                {
                    try { _sendLock.Release(); } catch (ObjectDisposedException) { }
                }
            }
        }

        private async Task ConnectNativeAsync(ClientWebSocket ws, string url, CancellationToken ct)
        {
            try
            {
                await ws.ConnectAsync(new Uri(url), ct);
                if (ws != _nativeWs) return;
                _connected = true;
                _mainThreadActions.Enqueue(() => OnBattleConnected?.Invoke());

                var buffer = new byte[65536];
                var sb = new StringBuilder();
                while (!ct.IsCancellationRequested && ws == _nativeWs && ws.State == WebSocketState.Open)
                {
                    sb.Clear();
                    WebSocketReceiveResult res;
                    do
                    {
                        res = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                        if (res.MessageType == WebSocketMessageType.Close)
                        {
                            if (ws == _nativeWs)
                            {
                                _connected = false;
                                _mainThreadActions.Enqueue(() => OnBattleDisconnected?.Invoke("server_closed"));
                            }
                            return;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, res.Count));
                    } while (!res.EndOfMessage);

                    _incomingQueue.Enqueue(sb.ToString());
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (ws == _nativeWs)
                {
                    _connected = false;
                    _mainThreadActions.Enqueue(() => OnBattleDisconnected?.Invoke(ex.Message));
                }
            }
        }
#endif
    }
}
