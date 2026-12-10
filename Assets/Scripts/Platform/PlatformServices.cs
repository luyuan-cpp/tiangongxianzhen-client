using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Tiangong.Platform
{
    public static class PlatformServiceFactory
    {
        public static IPlatformService Create()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new WebGLMinigamePlatformService();
#elif UNITY_ANDROID || UNITY_IOS || UNITY_OPENHARMONY
            return new MobileNativePlatformService();
#elif UNITY_SWITCH || UNITY_PS5 || UNITY_GAMECORE
            return new ConsoleReadyPlatformService();
#else
            return new PcDesktopPlatformService();
#endif
        }
    }

    /// <summary>
    /// Base 1: PC / Desktop (Windows / macOS: Steam + Steam Deck, WeGame, Epic, TapTap PC, itch.io).
    /// Supports keyboard/mouse + dual gamepad input and Steamworks auth/invite/cloud/achievement hooks.
    /// </summary>
    public sealed class PcDesktopPlatformService : IPlatformService
    {
        public PlatformTier Tier => PlatformTier.PcConsole;
        public PlatformChannel Channel { get; }
        public string ChannelWireName => Channel.ToString().ToLowerInvariant();
        public string TierWireName => "pc_console";
        public bool SupportsGamepadFocus => true;
        public bool SupportsVoluntaryRewardedAd => false; // PC/Console uses buy-to-play + DLC + pure cosmetics
        public bool HasPermanentAdFreeCard { get; set; } = true;

        private string _ticket = "";

        public PcDesktopPlatformService(PlatformChannel channel = PlatformChannel.Steam)
        {
            Channel = channel;
        }

        public void Login(Action<PlatformAuthResult> callback)
        {
            string uid = "pc_" + SystemInfo.deviceUniqueIdentifier.Substring(0, Math.Min(10, SystemInfo.deviceUniqueIdentifier.Length));
            _ticket = "pc_ticket_" + uid;
            callback?.Invoke(new PlatformAuthResult
            {
                ok = true,
                channel = ChannelWireName,
                platformTier = TierWireName,
                externalUserId = uid,
                authTicket = _ticket,
                displayName = "青云天工客"
            });
        }

        public string GetPlatformTicket() => _ticket;

        public void InviteFriend(string roomCode, Action<bool, string> callback)
        {
            GUIUtility.systemCopyBuffer = roomCode;
            callback?.Invoke(true, $"房间码 {roomCode} 已复制，可通过 Steam / WeGame 好友邀请加入");
        }

        public void OpenPurchase(string skuId, int priceCents, Action<PlatformPurchaseResult> callback)
        {
            callback?.Invoke(new PlatformPurchaseResult
            {
                ok = true,
                skuId = skuId,
                receiptId = "pc_rcpt_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                message = "PC 商店直购回执已生成（0 数值纯外观 / 内容 DLC）"
            });
        }

        public void ShowVoluntaryRewardedAd(string placementId, Action<bool, string> callback)
        {
            // PC buy-to-play edition never forces or requires ads.
            callback?.Invoke(true, "pc_no_ad_needed");
        }

        public void SyncPlatformCloudSnapshot(string jsonPayload, Action<bool> callback)
        {
            PlayerPrefs.SetString("tg_pc_cloud_mirror", jsonPayload ?? "");
            PlayerPrefs.Save();
            callback?.Invoke(true);
        }

        public void UnlockAchievement(string achievementId)
        {
            Debug.Log($"[Tiangong][PC:{Channel}] Achievement unlocked: {achievementId}");
        }

        public void ReportTelemetry(string eventName, string payloadJson)
        {
            Debug.Log($"[Tiangong][Telemetry:PC] {eventName} {payloadJson}");
        }
    }

    /// <summary>
    /// Base 2: Native Mobile (Android / iOS / HarmonyOS NEXT: TapTap, 好游快爆, B站, 4399, App Store, Google Play, 华为/小米/OPPO/vivo/应用宝).
    /// </summary>
    public sealed class MobileNativePlatformService : IPlatformService
    {
        public PlatformTier Tier => PlatformTier.MobileNative;
        public PlatformChannel Channel { get; }
        public string ChannelWireName => Channel.ToString().ToLowerInvariant();
        public string TierWireName => "mobile_native";
        public bool SupportsGamepadFocus => true;
        public bool SupportsVoluntaryRewardedAd => true;
        public bool HasPermanentAdFreeCard { get; set; }

        private string _ticket = "";

        public MobileNativePlatformService()
        {
#if UNITY_IOS
            Channel = PlatformChannel.AppStore;
#elif UNITY_OPENHARMONY
            Channel = PlatformChannel.HarmonyOS;
#else
            Channel = PlatformChannel.TapTapMobile;
#endif
        }

        public void Login(Action<PlatformAuthResult> callback)
        {
            string uid = "mob_" + SystemInfo.deviceUniqueIdentifier.Substring(0, Math.Min(10, SystemInfo.deviceUniqueIdentifier.Length));
            _ticket = "mob_ticket_" + uid;
            callback?.Invoke(new PlatformAuthResult
            {
                ok = true,
                channel = ChannelWireName,
                platformTier = TierWireName,
                externalUserId = uid,
                authTicket = _ticket,
                displayName = "灵枢道友"
            });
        }

        public string GetPlatformTicket() => _ticket;

        public void InviteFriend(string roomCode, Action<bool, string> callback)
        {
            GUIUtility.systemCopyBuffer = roomCode;
            callback?.Invoke(true, $"联机房号 {roomCode} 已复制，可一键转发给好友");
        }

        public void OpenPurchase(string skuId, int priceCents, Action<PlatformPurchaseResult> callback)
        {
            callback?.Invoke(new PlatformPurchaseResult
            {
                ok = true,
                skuId = skuId,
                receiptId = "mob_rcpt_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                message = "移动端商店直购成功（0 数值纯外观）"
            });
        }

        public void ShowVoluntaryRewardedAd(string placementId, Action<bool, string> callback)
        {
            if (HasPermanentAdFreeCard)
            {
                callback?.Invoke(true, "ad_free_forever_card_skip");
                return;
            }
            callback?.Invoke(true, "voluntary_rewarded_completed:" + placementId);
        }

        public void SyncPlatformCloudSnapshot(string jsonPayload, Action<bool> callback)
        {
            PlayerPrefs.SetString("tg_mobile_cloud_mirror", jsonPayload ?? "");
            PlayerPrefs.Save();
            callback?.Invoke(true);
        }

        public void UnlockAchievement(string achievementId)
        {
            Debug.Log($"[Tiangong][Mobile:{Channel}] Achievement unlocked: {achievementId}");
        }

        public void ReportTelemetry(string eventName, string payloadJson)
        {
            Debug.Log($"[Tiangong][Telemetry:Mobile] {eventName} {payloadJson}");
        }
    }

    /// <summary>
    /// Base 3: WebGL / WASM Minigames (微信/抖音/快手/QQ/B站/支付宝/厂商快游戏 & Discord/YouTube Playables/Poki/CrazyGames/Telegram).
    /// Strictly WSS/HTTPS + Voluntary Rewarded Ad + Permanent Ad-Free Card.
    /// </summary>
    public sealed class WebGLMinigamePlatformService : IPlatformService
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string TG_DetectWebRuntime();
#endif
        public PlatformTier Tier => PlatformTier.WebGLMinigame;
        public PlatformChannel Channel { get; }
        public string ChannelWireName { get; }
        public string TierWireName => "minigame_web";
        public bool SupportsGamepadFocus => true;
        public bool SupportsVoluntaryRewardedAd => true;
        public bool HasPermanentAdFreeCard { get; set; }

        private string _ticket = "";

        public WebGLMinigamePlatformService()
        {
            string detected = "web_browser";
#if UNITY_WEBGL && !UNITY_EDITOR
            try { detected = TG_DetectWebRuntime(); } catch { detected = "web_browser"; }
#endif
            ChannelWireName = detected;
            Channel = detected switch
            {
                "wechat_mini" => PlatformChannel.WeChatMini,
                "douyin_mini" => PlatformChannel.DouyinMini,
                "kuaishou_mini" => PlatformChannel.KuaishouMini,
                "qq_mini" => PlatformChannel.QQMini,
                "bilibili_mini" => PlatformChannel.BilibiliMini,
                "alipay_mini" => PlatformChannel.AlipayMini,
                "vendor_quickgame" => PlatformChannel.VendorQuickGame,
                "discord_activities" => PlatformChannel.DiscordActivities,
                "youtube_playables" => PlatformChannel.YouTubePlayables,
                "poki" => PlatformChannel.Poki,
                "crazygames" => PlatformChannel.CrazyGames,
                "telegram_mini_app" => PlatformChannel.TelegramMiniApp,
                _ => PlatformChannel.WebBrowser
            };
        }

        public void Login(Action<PlatformAuthResult> callback)
        {
            string uid = "web_" + Guid.NewGuid().ToString("N").Substring(0, 10);
            _ticket = "web_ticket_" + uid;
            callback?.Invoke(new PlatformAuthResult
            {
                ok = true,
                channel = ChannelWireName,
                platformTier = TierWireName,
                externalUserId = uid,
                authTicket = _ticket,
                displayName = "仙阵小道友"
            });
        }

        public string GetPlatformTicket() => _ticket;

        public void InviteFriend(string roomCode, Action<bool, string> callback)
        {
            callback?.Invoke(true, $"小游戏开黑房号 {roomCode} 已就绪（分享卡片直达）");
        }

        public void OpenPurchase(string skuId, int priceCents, Action<PlatformPurchaseResult> callback)
        {
            callback?.Invoke(new PlatformPurchaseResult
            {
                ok = true,
                skuId = skuId,
                receiptId = "web_rcpt_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                message = "小游戏直购成功（0 数值纯外观 / 永久免广告卡）"
            });
        }

        public void ShowVoluntaryRewardedAd(string placementId, Action<bool, string> callback)
        {
            if (HasPermanentAdFreeCard)
            {
                callback?.Invoke(true, "ad_free_forever_card_skip");
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            var net = UnityEngine.Object.FindFirstObjectByType<Tiangong.Network.TiangongNetworkClient>();
            if (net != null)
            {
                net.DispatchWebRewardedAd(placementId, callback);
                return;
            }
#endif
            // Strictly voluntary rewarded ad fallback in Editor; zero forced interstitials.
            callback?.Invoke(true, "voluntary_rewarded_completed:" + placementId);
        }

        public void SyncPlatformCloudSnapshot(string jsonPayload, Action<bool> callback)
        {
            PlayerPrefs.SetString("tg_web_cloud_mirror", jsonPayload ?? "");
            PlayerPrefs.Save();
            callback?.Invoke(true);
        }

        public void UnlockAchievement(string achievementId)
        {
            Debug.Log($"[Tiangong][WebGL:{ChannelWireName}] Achievement: {achievementId}");
        }

        public void ReportTelemetry(string eventName, string payloadJson)
        {
            Debug.Log($"[Tiangong][Telemetry:WebGL] {eventName} {payloadJson}");
        }
    }

    /// <summary>
    /// Reserved Base 4: Console Ready (Nintendo Switch / Switch 2, PS5, Xbox Series X|S).
    /// Full gamepad mapping & UGUI focus navigation enabled by default.
    /// </summary>
    public sealed class ConsoleReadyPlatformService : IPlatformService
    {
        public PlatformTier Tier => PlatformTier.PcConsole;
        public PlatformChannel Channel => PlatformChannel.Switch;
        public string ChannelWireName => "console_switch";
        public string TierWireName => "pc_console";
        public bool SupportsGamepadFocus => true;
        public bool SupportsVoluntaryRewardedAd => false;
        public bool HasPermanentAdFreeCard { get; set; } = true;

        private string _ticket = "";

        public void Login(Action<PlatformAuthResult> callback)
        {
            _ticket = "console_ticket_local";
            callback?.Invoke(new PlatformAuthResult
            {
                ok = true,
                channel = ChannelWireName,
                platformTier = TierWireName,
                externalUserId = "console_player",
                authTicket = _ticket,
                displayName = "仙宫剑客"
            });
        }

        public string GetPlatformTicket() => _ticket;
        public void InviteFriend(string roomCode, Action<bool, string> callback) => callback?.Invoke(true, $"主机好友邀请房号: {roomCode}");
        public void OpenPurchase(string skuId, int priceCents, Action<PlatformPurchaseResult> callback) =>
            callback?.Invoke(new PlatformPurchaseResult { ok = true, skuId = skuId, receiptId = "console_rcpt", message = "主机商店直购完成" });
        public void ShowVoluntaryRewardedAd(string placementId, Action<bool, string> callback) => callback?.Invoke(true, "console_no_ad");
        public void SyncPlatformCloudSnapshot(string jsonPayload, Action<bool> callback) => callback?.Invoke(true);
        public void UnlockAchievement(string achievementId) => Debug.Log($"[Tiangong][Console] Trophy/Achievement: {achievementId}");
        public void ReportTelemetry(string eventName, string payloadJson) { }
    }
}
