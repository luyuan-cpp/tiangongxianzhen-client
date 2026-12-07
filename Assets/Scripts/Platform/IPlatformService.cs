using System;

namespace Tiangong.Platform
{
    public enum PlatformTier
    {
        PcConsole = 0,
        MobileNative = 1,
        WebGLMinigame = 2
    }

    public enum PlatformChannel
    {
        // PC / Desktop Base
        Steam,
        WeGame,
        Epic,
        TapTapPC,
        Itch,
        // Native Mobile / HarmonyOS Base
        TapTapMobile,
        Hykb,
        BilibiliMobile,
        Store4399,
        AppStore,
        GooglePlay,
        Huawei,
        Xiaomi,
        Oppo,
        Vivo,
        Yingyongbao,
        HarmonyOS,
        // WebGL / Minigame Base
        WeChatMini,
        DouyinMini,
        KuaishouMini,
        QQMini,
        BilibiliMini,
        AlipayMini,
        VendorQuickGame,
        DiscordActivities,
        YouTubePlayables,
        Poki,
        CrazyGames,
        TelegramMiniApp,
        WebBrowser,
        // Console Ready Base (Switch / Switch 2 / PS5 / Xbox Series X|S)
        Switch,
        PS5,
        Xbox,
        LocalGuest
    }

    [Serializable]
    public struct PlatformAuthResult
    {
        public bool ok;
        public string channel;
        public string platformTier;
        public string externalUserId;
        public string authTicket;
        public string displayName;
    }

    [Serializable]
    public struct PlatformPurchaseResult
    {
        public bool ok;
        public string skuId;
        public string receiptId;
        public string message;
    }

    /// <summary>
    /// Unified cross-platform adapter layer decoupling all 3 runtime bases + console-ready
    /// hosts from gameplay & multiplayer synchronization logic.
    /// </summary>
    public interface IPlatformService
    {
        PlatformTier Tier { get; }
        PlatformChannel Channel { get; }
        string ChannelWireName { get; }
        string TierWireName { get; }
        bool SupportsGamepadFocus { get; }
        bool SupportsVoluntaryRewardedAd { get; }
        bool HasPermanentAdFreeCard { get; set; }

        void Login(Action<PlatformAuthResult> callback);
        string GetPlatformTicket();
        void InviteFriend(string roomCode, Action<bool, string> callback);
        void OpenPurchase(string skuId, int priceCents, Action<PlatformPurchaseResult> callback);
        void ShowVoluntaryRewardedAd(string placementId, Action<bool, string> callback);
        void SyncPlatformCloudSnapshot(string jsonPayload, Action<bool> callback);
        void UnlockAchievement(string achievementId);
        void ReportTelemetry(string eventName, string payloadJson);
    }
}
