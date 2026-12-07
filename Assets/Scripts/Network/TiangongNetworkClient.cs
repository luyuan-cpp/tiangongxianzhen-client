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
    /// </summary>
    public sealed class TiangongNetworkClient : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int TG_WsConnect(string url, string goName);
        [DllImport("__Internal")] private static extern int TG_WsSend(string msg);
        [DllImport("__Internal")] private static extern void TG_WsClose();
#endif

        [Header("Endpoints (Override at runtime or via config)")]
        public string platformBaseUrl = "http://127.0.0.1:19180";
        public string battleWsBaseUrl = "ws://127.0.0.1:19200";

        public event Action OnBattleConnected;
        public event Action<string> OnBattleDisconnected;
        public event Action<BattleSnapshotDto> OnBattleSnapshot;

        private readonly ConcurrentQueue<string> _incomingQueue = new ConcurrentQueue<string>();
        private ClientWebSocket _nativeWs;
        private CancellationTokenSource _wsCts;
        private bool _connected;
        private int _seq;
        private float _pingTimer;

        public bool IsBattleConnected => _connected;

        private void Update()
        {
            while (_incomingQueue.TryDequeue(out string raw))
            {
                if (string.IsNullOrEmpty(raw)) continue;
                try
                {
                    var snap = JsonUtility.FromJson<BattleSnapshotDto>(raw);
                    if (snap != null)
                    {
                        if (snap.combat_bonus != 0)
                        {
                            Debug.LogError("[FairPlay] Rejected snapshot with non-zero combat_bonus!");
                            continue;
                        }
                        OnBattleSnapshot?.Invoke(snap);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[TiangongNet] Failed to parse battle snapshot: {ex.Message}");
                }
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
            _ = ConnectNativeAsync(target, _wsCts.Token);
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
            if (_nativeWs != null && _nativeWs.State == WebSocketState.Open)
            {
                var buf = new ArraySegment<byte>(Encoding.UTF8.GetBytes(json));
                _ = _nativeWs.SendAsync(buf, WebSocketMessageType.Text, true, CancellationToken.None);
            }
#endif
        }

        public void DisconnectBattle()
        {
            _connected = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            TG_WsClose();
#else
            try { _wsCts?.Cancel(); } catch { }
            try { _nativeWs?.Dispose(); } catch { }
            _nativeWs = null;
#endif
        }

        // JS bridge callbacks for WebGL / WeChat / Douyin / Kuaishou / Poki / Discord
        public void OnWebSocketOpen(string _)
        {
            _connected = true;
            OnBattleConnected?.Invoke();
        }

        public void OnWebSocketMessage(string payload) => _incomingQueue.Enqueue(payload);

        public void OnWebSocketClose(string reason)
        {
            _connected = false;
            OnBattleDisconnected?.Invoke(reason);
        }

        public void OnWebSocketError(string err)
        {
            _connected = false;
            OnBattleDisconnected?.Invoke(err);
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private async Task ConnectNativeAsync(string url, CancellationToken ct)
        {
            try
            {
                _nativeWs = new ClientWebSocket();
                await _nativeWs.ConnectAsync(new Uri(url), ct);
                _connected = true;
                OnBattleConnected?.Invoke();

                var buffer = new byte[65536];
                var sb = new StringBuilder();
                while (!ct.IsCancellationRequested && _nativeWs.State == WebSocketState.Open)
                {
                    sb.Clear();
                    WebSocketReceiveResult res;
                    do
                    {
                        res = await _nativeWs.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                        if (res.MessageType == WebSocketMessageType.Close)
                        {
                            _connected = false;
                            OnBattleDisconnected?.Invoke("server_closed");
                            return;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, res.Count));
                    } while (!res.EndOfMessage);

                    _incomingQueue.Enqueue(sb.ToString());
                }
            }
            catch (Exception ex)
            {
                _connected = false;
                OnBattleDisconnected?.Invoke(ex.Message);
            }
        }
#endif
    }
}
