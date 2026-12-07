using System;
using System.Collections.Generic;
using System.IO;
using Tiangong.Art;
using Tiangong.Gameplay;
using Tiangong.InputSystemBridge;
using Tiangong.Network;
using Tiangong.Platform;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Tiangong.Editor
{
    public static class TiangongSceneBuilder
    {
        private const string RegistryAssetPath = "Assets/Resources/TiangongArtRegistry.asset";
        private const string MainScenePath = "Assets/Scenes/TiangongMain.unity";

        private static readonly string[] RequiredRepairedKeys =
        {
            "runtime/effects/error",
            "runtime/blocks/defense/regen-projector-glow",
            "runtime/units/weapons/merui-weapon-heat",
            "runtime/effects/bullet",
            "runtime/effects/bullet-back",
            "runtime/effects/circle-bullet",
            "runtime/effects/circle-bullet-back",
            "runtime/effects/large-bomb",
            "runtime/effects/large-bomb-back",
            "runtime/effects/large-orb",
            "runtime/effects/large-orb-back",
            "runtime/effects/mine-bullet",
            "runtime/effects/mine-bullet-back",
            "runtime/effects/missile",
            "runtime/effects/missile-back",
            "runtime/effects/missile-large",
            "runtime/effects/missile-large-back",
            "runtime/effects/shell",
            "runtime/effects/shell-back"
        };

        private static readonly string[] RequiredNineSliceKeys =
        {
            "design-kit/window_frame",
            "design-kit/button_primary",
            "design-kit/button_primary-over",
            "design-kit/button_primary-down",
            "design-kit/button_primary-disabled",
            "design-kit/button_secondary",
            "design-kit/button_secondary-over",
            "design-kit/button_secondary-down",
            "design-kit/button_secondary-disabled",
            "design-kit/stat_field",
            "design-kit/stat_field-over",
            "design-kit/stat_field-down",
            "design-kit/stat_field-disabled",
            "design-kit/tab_horizontal",
            "design-kit/tab_horizontal-over",
            "design-kit/tab_horizontal-down",
            "design-kit/tab_horizontal-disabled"
        };

        [MenuItem("天工仙阵/1. 扫描 Assets/Art 并生成联机主场景与自检")]
        public static void BuildAllFromMenu()
        {
            BuildAllInternal();
        }

        /// <summary>CLI batchmode entrypoint: -executeMethod Tiangong.Editor.TiangongSceneBuilder.BuildAllFromCli</summary>
        public static void BuildAllFromCli()
        {
            try
            {
                BuildAllInternal();
                Debug.Log("[TiangongSceneBuilder] BuildAllFromCli + SelfChecks SUCCEEDED.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[TiangongSceneBuilder] BuildAllFromCli FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAllInternal()
        {
            EnsureDir("Assets/Resources");
            EnsureDir("Assets/Scenes");
            EnsureDir("IntegrationReports");

            // 1. Scan Assets/Art/ and build TiangongArtRegistry.asset
            var registry = AssetDatabase.LoadAssetAtPath<TiangongArtRegistry>(RegistryAssetPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<TiangongArtRegistry>();
                AssetDatabase.CreateAsset(registry, RegistryAssetPath);
            }
            registry.entries.Clear();

            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Art" });
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp == null) continue;
                string key = path.Substring("Assets/Art/".Length);
                if (key.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    key = key.Substring(0, key.Length - 4);
                key = key.Replace("\\", "/");
                if (seen.Add(key))
                {
                    registry.entries.Add(new ArtSpriteEntry { key = key, sprite = sp });
                }
            }
            registry.RebuildIndex();
            registry.fallbackErrorSprite = registry.GetSprite("runtime/effects/error");
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();

            // Verify all 19 repaired combat sprites & 17 9-slice UI borders
            int repairedBound = 0;
            foreach (string rk in RequiredRepairedKeys)
                if (seen.Contains(rk)) repairedBound++;

            int nineSliceVerified = 0;
            foreach (string nk in RequiredNineSliceKeys)
            {
                Sprite sp = registry.GetSprite(nk);
                if (sp != null && sp.border != Vector4.zero) nineSliceVerified++;
            }

            // 2. Build Main Scene with full UGUI Canvas, EventSystem, SafeArea, FocusNavigator, NetworkClient & GameApp
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 13f;
            cam.backgroundColor = new Color(0.95f, 0.92f, 0.85f);
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            var appGo = new GameObject("TiangongAppRoot");
            var net = appGo.AddComponent<TiangongNetworkClient>();
            var loader = appGo.AddComponent<TiangongRemoteAssetLoader>();
            var inputCtrl = appGo.AddComponent<TiangongUnifiedInputController>();
            var focusNav = appGo.AddComponent<TiangongUiFocusNavigator>();
            var app = appGo.AddComponent<TiangongGameApp>();
            app.artRegistry = registry;
            app.networkClient = net;
            app.remoteAssetLoader = loader;
            app.inputController = inputCtrl;
            app.focusNavigator = focusNav;

            var canvasGo = new GameObject("TiangongMainCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRect = safeGo.AddComponent<RectTransform>();
            SetAnchors(safeRect, Vector2.zero, Vector2.one);
            safeGo.AddComponent<TiangongSafeAreaFitter>();

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Top Header Panel
            var topBar = CreateSlicedPanel(safeGo.transform, "TopHeaderPanel",
                registry.GetSprite("design-kit/window_frame"),
                new Vector2(0.02f, 0.84f), new Vector2(0.98f, 0.98f));

            var logoGo = new GameObject("BrandLogo");
            logoGo.transform.SetParent(topBar.transform, false);
            var logoImg = logoGo.AddComponent<Image>();
            logoImg.sprite = registry.GetSprite("brand/logo");
            logoImg.preserveAspect = true;
            SetAnchors(logoGo.GetComponent<RectTransform>(), new Vector2(0.01f, 0.10f), new Vector2(0.20f, 0.90f));

            app.statusBannerText = CreateText(topBar.transform, "StatusBanner", "天工仙阵 · 全平台多人联机道家Q版仙阵塔防工坊", uiFont, 20,
                new Vector2(0.22f, 0.50f), new Vector2(0.98f, 0.92f));
            app.resourceBarText = CreateText(topBar.transform, "ResourceBar", "波次 0/5 · 仙核 1200/1200 · 灵铜 260 · 仙铅 160", uiFont, 19,
                new Vector2(0.22f, 0.08f), new Vector2(0.98f, 0.48f));

            // Bottom Control, Fair Store, Pass Volumes & Quick-Build Bar
            var bottomBar = CreateSlicedPanel(safeGo.transform, "BottomControlPanel",
                registry.GetSprite("design-kit/window_frame"),
                new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.21f));

            app.resonanceBannerText = CreateText(bottomBar.transform, "ResonanceBanner",
                "全队视觉共享：任意队友装备招财全图套装/房主题或DLC即可全队共享（0 数值）", uiFont, 17,
                new Vector2(0.02f, 0.62f), new Vector2(0.56f, 0.92f));
            app.fairStoreText = CreateText(bottomBar.transform, "FairStoreBanner",
                "良心商业化硬约束：全图外观直购 / 多卷永久通行证 / 房主共享DLC / 无强制插屏", uiFont, 17,
                new Vector2(0.02f, 0.34f), new Vector2(0.56f, 0.60f));

            Sprite primaryBtn = registry.GetSprite("design-kit/button_primary");
            Sprite secondaryBtn = registry.GetSprite("design-kit/button_secondary");

            // Row 1 (right): Co-op + Solo Quick-Play + Blueprint + Wave Start
            app.createPartyButton = CreateButton(bottomBar.transform, "BtnCreateParty", "创建开黑房", primaryBtn, uiFont,
                new Vector2(0.57f, 0.52f), new Vector2(0.67f, 0.90f));
            app.startBattleButton = CreateButton(bottomBar.transform, "BtnStartBattle", "开启联机", primaryBtn, uiFont,
                new Vector2(0.68f, 0.52f), new Vector2(0.77f, 0.90f));
            app.soloQuickPlayButton = CreateButton(bottomBar.transform, "BtnSoloQuickPlay", "单人秒开", secondaryBtn, uiFont,
                new Vector2(0.78f, 0.52f), new Vector2(0.87f, 0.90f));
            app.startWaveButton = CreateButton(bottomBar.transform, "BtnStartWave", "开启波次", secondaryBtn, uiFont,
                new Vector2(0.88f, 0.52f), new Vector2(0.98f, 0.90f));

            // Row 2 (right): Full-Map Skin Set + Multi-Volume Permanent Pass + Tiered Trial/DLC + Blueprint
            app.fairStoreButton = CreateButton(bottomBar.transform, "BtnMapSkinSet", "招财全图套", primaryBtn, uiFont,
                new Vector2(0.57f, 0.10f), new Vector2(0.67f, 0.48f));
            app.passVolumeSwitchButton = CreateButton(bottomBar.transform, "BtnPassVolumes", "永久通行证卷", secondaryBtn, uiFont,
                new Vector2(0.68f, 0.10f), new Vector2(0.78f, 0.48f));
            app.voluntaryAdOrDlcButton = CreateButton(bottomBar.transform, "BtnTieredPerk", "试用/共享DLC", secondaryBtn, uiFont,
                new Vector2(0.79f, 0.10f), new Vector2(0.88f, 0.48f));
            app.deployBlueprintButton = CreateButton(bottomBar.transform, "BtnBlueprint", "一键蓝图", secondaryBtn, uiFont,
                new Vector2(0.89f, 0.10f), new Vector2(0.98f, 0.48f));

            focusNav.defaultFocusTarget = app.createPartyButton;

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            AssetDatabase.SaveAssets();

            // 3. Run automated C# client self-checks (Platform Services, JsonUtility DTO round-trip, 0-P2W guard)
            bool selfChecksOk = RunClientSelfChecks(out string selfCheckSummary);
            if (!selfChecksOk || repairedBound != RequiredRepairedKeys.Length || nineSliceVerified != RequiredNineSliceKeys.Length)
            {
                throw new InvalidOperationException($"Client verification failed: selfChecks={selfChecksOk} ({selfCheckSummary}), repaired={repairedBound}/{RequiredRepairedKeys.Length}, nineSlice={nineSliceVerified}/{RequiredNineSliceKeys.Length}");
            }

            string reportJson = "{\n" +
                $"  \"unityVersion\": \"{Application.unityVersion}\",\n" +
                $"  \"artRegistryCount\": {registry.Count},\n" +
                $"  \"repairedCombatSpritesBound\": {repairedBound},\n" +
                $"  \"repairedCombatSpritesExpected\": {RequiredRepairedKeys.Length},\n" +
                $"  \"designKitNineSliceVerified\": {nineSliceVerified},\n" +
                $"  \"designKitNineSliceExpected\": {RequiredNineSliceKeys.Length},\n" +
                $"  \"clientSelfChecksPassed\": true,\n" +
                $"  \"clientSelfCheckSummary\": \"{selfCheckSummary}\",\n" +
                $"  \"mainScenePath\": \"{MainScenePath}\",\n" +
                "  \"hasEventSystem\": true,\n" +
                "  \"hasSafeAreaFitter\": true,\n" +
                "  \"hasGamepadFocusNavigator\": true,\n" +
                "  \"status\": \"PASS\"\n" +
                "}\n";
            File.WriteAllText("IntegrationReports/unity_build_verification.json", reportJson);
            Debug.Log($"[TiangongSceneBuilder] Bound {registry.Count} sprites, 19/19 repaired, 17/17 9-slice, self-checks PASS.");
        }

        private static bool RunClientSelfChecks(out string summary)
        {
            // Check 1: All 3 runtime bases + console-ready adapter instantiate & obey voluntary-ad/ad-free semantics
            IPlatformService[] services =
            {
                new PcDesktopPlatformService(),
                new MobileNativePlatformService(),
                new WebGLMinigamePlatformService(),
                new ConsoleReadyPlatformService()
            };
            foreach (var svc in services)
            {
                bool loggedIn = false;
                svc.Login(r => loggedIn = r.ok && !string.IsNullOrEmpty(r.authTicket));
                if (!loggedIn) { summary = $"login_failed:{svc.ChannelWireName}"; return false; }
                svc.HasPermanentAdFreeCard = true;
                string adMsg = "";
                svc.ShowVoluntaryRewardedAd("trial_map_skin_1match", (_, m) => adMsg = m);
                if (string.IsNullOrEmpty(adMsg)) { summary = $"ad_skip_failed:{svc.ChannelWireName}"; return false; }
            }

            // Check 2: Unity JsonUtility flat DTO round-trip for upgraded Store, Multi-Volume Pass, Party & Battle Snapshot
            var sampleCat = JsonUtility.FromJson<StoreCatalogResponse>(
                "{\"ok\":true,\"platform_tier\":\"all\",\"fairplay_verified\":true,\"max_combat_bonus\":0,\"items\":[{\"sku_id\":\"map_skin_spring_wealth_set\",\"combat_bonus\":0,\"is_gacha\":false,\"expires\":false,\"shares_visual_with_party\":true},{\"sku_id\":\"dlc_spring_jade_realm\",\"combat_bonus\":0,\"is_gacha\":false,\"expires\":false,\"shares_dlc_access_with_party\":true,\"map_id\":\"jade_spring_realm\"}]}");
            if (sampleCat == null || !sampleCat.ok || sampleCat.items == null || sampleCat.items.Length != 2 || !TiangongGameApp.ValidateCatalogFairPlay(sampleCat.items))
            {
                summary = "dto_store_roundtrip_failed";
                return false;
            }

            // Check 3: Zero-P2W client guard rejects injected combat_bonus > 0
            var badItems = new[] { new StoreItemDto { sku_id = "bad_p2w", combat_bonus = 10, is_gacha = false, expires = false } };
            if (TiangongGameApp.ValidateCatalogFairPlay(badItems))
            {
                summary = "fairplay_guard_failed_to_reject_p2w";
                return false;
            }

            var sampleVols = JsonUtility.FromJson<PassVolumesResponse>(
                "{\"ok\":true,\"active_pass_volume_id\":\"vol2_qingcheng_artisan\",\"any_volume_expires\":false,\"volumes\":[{\"volume_id\":\"vol1_spring_fortune\",\"expires\":false,\"current_xp\":120},{\"volume_id\":\"vol2_qingcheng_artisan\",\"expires\":false,\"active\":true,\"current_xp\":0}]}");
            if (sampleVols == null || sampleVols.any_volume_expires || sampleVols.volumes == null || sampleVols.volumes.Length != 2)
            {
                summary = "dto_pass_volumes_failed";
                return false;
            }

            summary = "4_platform_adapters+jsonutility_dtos+0p2w_guard_passed";
            return true;
        }

        private static GameObject CreateSlicedPanel(Transform parent, string name, Sprite sprite, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = sprite != null ? Color.white : new Color(0.18f, 0.14f, 0.12f, 0.9f);
            SetAnchors(go.GetComponent<RectTransform>(), min, max);
            return go;
        }

        private static Text CreateText(Transform parent, string name, string content, Font font, int size, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = size;
            txt.color = new Color(0.22f, 0.14f, 0.08f);
            txt.alignment = TextAnchor.MiddleLeft;
            SetAnchors(go.GetComponent<RectTransform>(), min, max);
            return txt;
        }

        private static Button CreateButton(Transform parent, string name, string label, Sprite sprite, Font font, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            SetAnchors(go.GetComponent<RectTransform>(), min, max);

            var lbl = CreateText(go.transform, "Label", label, font, 16, Vector2.zero, Vector2.one);
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = Color.white;
            return btn;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }
}
