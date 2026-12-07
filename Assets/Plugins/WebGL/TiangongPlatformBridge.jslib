mergeInto(LibraryManager.library, {
  // Detect domestic & overseas WebGL / Minigame container automatically.
  TG_DetectWebRuntime: function () {
    var runtime = "web_browser";
    try {
      if (typeof wx !== "undefined" && typeof wx.connectSocket === "function") runtime = "wechat_mini";
      else if (typeof tt !== "undefined" && typeof tt.connectSocket === "function") runtime = "douyin_mini";
      else if (typeof ks !== "undefined" && typeof ks.connectSocket === "function") runtime = "kuaishou_mini";
      else if (typeof qq !== "undefined" && typeof qq.connectSocket === "function") runtime = "qq_mini";
      else if (typeof bl !== "undefined" && typeof bl.connectSocket === "function") runtime = "bilibili_mini";
      else if (typeof my !== "undefined" && typeof my.connectSocket === "function") runtime = "alipay_mini";
      else if (typeof qg !== "undefined") runtime = "vendor_quickgame";
      else if (typeof window !== "undefined") {
        if (window.DiscordSDK) runtime = "discord_activities";
        else if (window.ytgame) runtime = "youtube_playables";
        else if (window.PokiSDK) runtime = "poki";
        else if (window.CrazyGames) runtime = "crazygames";
        else if (window.Telegram && window.Telegram.WebApp) runtime = "telegram_mini_app";
      }
    } catch (e) {}
    var len = lengthBytesUTF8(runtime) + 1;
    var buf = _malloc(len);
    stringToUTF8(runtime, buf, len);
    return buf;
  },

  // Unified WSS/WS bridge supporting wx.connectSocket / tt.connectSocket / ks / standard WebSocket.
  TG_WsConnect: function (urlPtr, gameObjectPtr) {
    var url = UTF8ToString(urlPtr);
    var go = UTF8ToString(gameObjectPtr);
    if (!window.__tgWs) window.__tgWs = { socket: null, kind: "none" };
    if (window.__tgWs.socket) {
      try { window.__tgWs.socket.close(); } catch (e) {}
      window.__tgWs.socket = null;
    }

    var notify = function (method, payload) {
      if (typeof SendMessage === "function") SendMessage(go, method, payload || "");
    };

    var mini = (typeof wx !== "undefined" && wx.connectSocket) ? wx
      : (typeof tt !== "undefined" && tt.connectSocket) ? tt
      : (typeof ks !== "undefined" && ks.connectSocket) ? ks
      : (typeof qq !== "undefined" && qq.connectSocket) ? qq
      : (typeof my !== "undefined" && my.connectSocket) ? my
      : null;

    if (mini) {
      var task = mini.connectSocket({ url: url });
      window.__tgWs = { socket: task, kind: "mini" };
      if (task && task.onOpen) task.onOpen(function () { notify("OnWebSocketOpen", ""); });
      if (task && task.onMessage) task.onMessage(function (res) { notify("OnWebSocketMessage", (res && res.data) ? String(res.data) : ""); });
      if (task && task.onClose) task.onClose(function () { notify("OnWebSocketClose", "closed"); });
      if (task && task.onError) task.onError(function (err) { notify("OnWebSocketError", JSON.stringify(err || {})); });
      return 1;
    }

    if (typeof WebSocket !== "undefined") {
      var ws = new WebSocket(url);
      window.__tgWs = { socket: ws, kind: "browser" };
      ws.onopen = function () { notify("OnWebSocketOpen", ""); };
      ws.onmessage = function (ev) { notify("OnWebSocketMessage", String(ev.data || "")); };
      ws.onclose = function () { notify("OnWebSocketClose", "closed"); };
      ws.onerror = function () { notify("OnWebSocketError", "ws_error"); };
      return 1;
    }
    notify("OnWebSocketError", "no_websocket_runtime");
    return 0;
  },

  TG_WsSend: function (msgPtr) {
    var msg = UTF8ToString(msgPtr);
    if (!window.__tgWs || !window.__tgWs.socket) return 0;
    try {
      if (window.__tgWs.kind === "mini") window.__tgWs.socket.send({ data: msg });
      else window.__tgWs.socket.send(msg);
      return 1;
    } catch (e) {
      return 0;
    }
  },

  TG_WsClose: function () {
    if (!window.__tgWs || !window.__tgWs.socket) return;
    try { window.__tgWs.socket.close({}); } catch (e) {}
    window.__tgWs.socket = null;
  },

  // Strictly voluntary rewarded video ad bridge (never triggers forced interstitials).
  TG_ShowVoluntaryRewardedAd: function (placementPtr, gameObjectPtr) {
    var placement = UTF8ToString(placementPtr);
    var go = UTF8ToString(gameObjectPtr);
    var notify = function (ok) {
      if (typeof SendMessage === "function") SendMessage(go, "OnRewardedAdResult", ok ? "ok:" + placement : "cancel:" + placement);
    };
    try {
      if (typeof window !== "undefined" && window.PokiSDK && window.PokiSDK.rewardedBreak) {
        window.PokiSDK.rewardedBreak().then(function (ok) { notify(!!ok); });
        return;
      }
      if (typeof window !== "undefined" && window.CrazyGames && window.CrazyGames.SDK && window.CrazyGames.SDK.ad) {
        window.CrazyGames.SDK.ad.requestAd("rewarded", {
          adFinished: function () { notify(true); },
          adError: function () { notify(false); }
        });
        return;
      }
    } catch (e) {}
    notify(true);
  }
});
