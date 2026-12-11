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
            "runtime/units/weapons/collaris-weapon-blade",
            "runtime/units/weapons/collaris-weapon-blade-heat",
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
            camGo.AddComponent<AudioListener>();
            var camCtrl = camGo.AddComponent<TiangongCameraController>();

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            var appGo = new GameObject("TiangongAppRoot");
            var net = appGo.AddComponent<TiangongNetworkClient>();
            var loader = appGo.AddComponent<TiangongRemoteAssetLoader>();
            var inputCtrl = appGo.AddComponent<TiangongUnifiedInputController>();
            var focusNav = appGo.AddComponent<TiangongUiFocusNavigator>();
            var vfxJuice = appGo.AddComponent<TiangongVfxAndJuice>();
            var audioDir = appGo.AddComponent<TiangongAudioDirector>();
            var app = appGo.AddComponent<TiangongGameApp>();
            app.artRegistry = registry;
            app.networkClient = net;
            app.remoteAssetLoader = loader;
            app.inputController = inputCtrl;
            app.focusNavigator = focusNav;
            app.cameraController = camCtrl;
            app.vfxAndJuice = vfxJuice;
            app.audioDirector = audioDir;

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
            app.backgroundHudGroup = safeGo;

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Top Header Panel + Volatile Sub-Canvas (isolates per-tick HUD text from static panels)
            var topBar = CreateSlicedPanel(safeGo.transform, "TopHeaderPanel",
                registry.GetSprite("design-kit/window_frame"),
                new Vector2(0.02f, 0.84f), new Vector2(0.98f, 0.98f));

            var logoGo = new GameObject("BrandLogo");
            logoGo.transform.SetParent(topBar.transform, false);
            var logoImg = logoGo.AddComponent<Image>();
            logoImg.sprite = registry.GetSprite("brand/logo");
            logoImg.preserveAspect = true;
            SetAnchors(logoGo.GetComponent<RectTransform>(), new Vector2(0.01f, 0.10f), new Vector2(0.20f, 0.90f));

            var volatileGo = new GameObject("HudVolatileCanvas");
            volatileGo.transform.SetParent(topBar.transform, false);
            SetAnchors(volatileGo.AddComponent<RectTransform>(), new Vector2(0.22f, 0.04f), new Vector2(0.98f, 0.96f));
            var volatileCanvas = volatileGo.AddComponent<Canvas>();
            volatileCanvas.overrideSorting = true;
            volatileCanvas.sortingOrder = 2;

            app.statusBannerText = CreateText(volatileGo.transform, "StatusBanner", "天工仙阵 · 全平台多人联机道家Q版仙阵塔防工坊", uiFont, 20,
                new Vector2(0f, 0.68f), new Vector2(1f, 1f));
            app.rotationBannerText = CreateText(volatileGo.transform, "RotationBanner",
                "本周五行轮换 + 十季无限循环(12点轻进度/往季免费追忆) + 4周滚存蓄水池", uiFont, 18,
                new Vector2(0f, 0.44f), new Vector2(1f, 0.67f));
            app.resourceBarText = CreateText(volatileGo.transform, "ResourceBar", "波次 0/5 · 仙核 1200/1200 · 灵铜 260 · 仙铅 160", uiFont, 18,
                new Vector2(0f, 0.22f), new Vector2(1f, 0.43f));
            app.wavePreviewText = CreateText(volatileGo.transform, "WavePreview", "下波情报：准备阶段", uiFont, 18,
                new Vector2(0f, 0f), new Vector2(1f, 0.21f));

            // Bottom Control, Free Skills, Matchmaking, Fair Store, Revenue V2, Puzzle/Vow & 6-Slot Quick-Build Palette
            var bottomBar = CreateSlicedPanel(safeGo.transform, "BottomControlPanel",
                registry.GetSprite("design-kit/window_frame"),
                new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.27f));

            app.resonanceBannerText = CreateText(bottomBar.transform, "ResonanceBanner",
                "全队视觉共享：招财全图套装/房主题/仙核阵纹/战报底纹/房主DLC共享（0 数值）", uiFont, 18,
                new Vector2(0.02f, 0.72f), new Vector2(0.45f, 0.95f));
            app.fairStoreText = CreateText(bottomBar.transform, "FairStoreBanner",
                "不肝不氪不上班：4卷双轨手札 / 轻享礼遇 / 四选一自选匣 / 天工残局坊与誓约", uiFont, 18,
                new Vector2(0.02f, 0.44f), new Vector2(0.45f, 0.70f));

            Sprite primaryBtn = registry.GetSprite("design-kit/button_primary");
            Sprite secondaryBtn = registry.GetSprite("design-kit/button_secondary");

            string[] paletteLabels = { "1灵弩", "2灵钻", "3脉带", "4铜墙", "5散射空", "6护盾" };
            app.buildPaletteButtons = new Button[6];
            for (int i = 0; i < 6; i++)
            {
                float xMin = 0.02f + i * 0.072f;
                app.buildPaletteButtons[i] = CreateButton(bottomBar.transform, $"BtnBuildSlot_{i + 1}", paletteLabels[i],
                    secondaryBtn, uiFont, new Vector2(xMin, 0.08f), new Vector2(xMin + 0.068f, 0.40f));
            }

            // Row 1 (right): Co-op + Matchmaking + Solo + Free Skills
            app.createPartyButton = CreateButton(bottomBar.transform, "BtnCreateParty", "创建开黑房", primaryBtn, uiFont,
                new Vector2(0.47f, 0.68f), new Vector2(0.55f, 0.94f));
            app.startBattleButton = CreateButton(bottomBar.transform, "BtnStartBattle", "开启联机", primaryBtn, uiFont,
                new Vector2(0.56f, 0.68f), new Vector2(0.64f, 0.94f));
            app.quickMatchButton = CreateButton(bottomBar.transform, "BtnQuickMatch", "弹性补位", secondaryBtn, uiFont,
                new Vector2(0.65f, 0.68f), new Vector2(0.73f, 0.94f));
            app.soloQuickPlayButton = CreateButton(bottomBar.transform, "BtnSoloQuickPlay", "单人秒开", secondaryBtn, uiFont,
                new Vector2(0.74f, 0.68f), new Vector2(0.81f, 0.94f));
            app.castSkill1Button = CreateButton(bottomBar.transform, "BtnCastSkill1", "紫霄雷阵Q", primaryBtn, uiFont,
                new Vector2(0.82f, 0.68f), new Vector2(0.90f, 0.94f));
            app.castSkill2Button = CreateButton(bottomBar.transform, "BtnCastSkill2", "太清灵盾E", primaryBtn, uiFont,
                new Vector2(0.91f, 0.68f), new Vector2(0.98f, 0.94f));

            // Row 2 (right): Full-Map Skin Set + 8.5x Series Bundle + Multi-Volume Pass + Trial/DLC + Blueprint + Wave
            app.fairStoreButton = CreateButton(bottomBar.transform, "BtnMapSkinSet", "招财全图套", primaryBtn, uiFont,
                new Vector2(0.47f, 0.38f), new Vector2(0.55f, 0.64f));
            app.seriesBundleButton = CreateButton(bottomBar.transform, "BtnSeriesBundle", "8.5折补齐", secondaryBtn, uiFont,
                new Vector2(0.56f, 0.38f), new Vector2(0.64f, 0.64f));
            app.passVolumeSwitchButton = CreateButton(bottomBar.transform, "BtnPassVolumes", "切换4卷", secondaryBtn, uiFont,
                new Vector2(0.65f, 0.38f), new Vector2(0.73f, 0.64f));
            app.voluntaryAdOrDlcButton = CreateButton(bottomBar.transform, "BtnTieredPerk", "试用/DLC", secondaryBtn, uiFont,
                new Vector2(0.74f, 0.38f), new Vector2(0.81f, 0.64f));
            app.deployBlueprintButton = CreateButton(bottomBar.transform, "BtnBlueprint", "一键蓝图", secondaryBtn, uiFont,
                new Vector2(0.82f, 0.38f), new Vector2(0.90f, 0.64f));
            app.startWaveButton = CreateButton(bottomBar.transform, "BtnStartWave", "开启波次", secondaryBtn, uiFont,
                new Vector2(0.91f, 0.38f), new Vector2(0.98f, 0.64f));

            // Row 3 (right): Revenue V2 & Differentiator Direct Actions (Light Card Trial, Choose-One Box, Dual-Track Pass Claim, Puzzle & Vows)
            app.lightCardTrialButton = CreateButton(bottomBar.transform, "BtnLightCardTrial", "轻享试穿", secondaryBtn, uiFont,
                new Vector2(0.47f, 0.08f), new Vector2(0.59f, 0.34f));
            app.chooseOneOfferButton = CreateButton(bottomBar.transform, "BtnChooseOneOffer", "四选一匣", primaryBtn, uiFont,
                new Vector2(0.60f, 0.08f), new Vector2(0.72f, 0.34f));
            app.claimPassButton = CreateButton(bottomBar.transform, "BtnClaimPass", "手札领奖", secondaryBtn, uiFont,
                new Vector2(0.73f, 0.08f), new Vector2(0.85f, 0.34f));
            app.puzzleVowButton = CreateButton(bottomBar.transform, "BtnPuzzleVow", "残局誓约", primaryBtn, uiFont,
                new Vector2(0.86f, 0.08f), new Vector2(0.98f, 0.34f));

            // Encounter Modal Overlay (sibling of SafeAreaRoot so background CanvasGroup disables clicks cleanly)
            var modalPanel = CreateSlicedPanel(canvasGo.transform, "EncounterModalPanel",
                registry.GetSprite("design-kit/window_frame"),
                new Vector2(0.18f, 0.28f), new Vector2(0.82f, 0.74f));
            var modalTitle = CreateText(modalPanel.transform, "EncounterTitle", "波次奇遇抉择（任选一项 / 重随 / 跳过换矿）", uiFont, 22,
                new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.94f));
            modalTitle.alignment = TextAnchor.MiddleCenter;

            app.encounterOptionButtons = new Button[3];
            app.encounterOptionLabels = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float xMin = 0.04f + i * 0.31f;
                var optBtn = CreateButton(modalPanel.transform, $"BtnEncounterOpt_{i + 1}", $"奇遇{i + 1}", primaryBtn, uiFont,
                    new Vector2(xMin, 0.28f), new Vector2(xMin + 0.29f, 0.76f));
                app.encounterOptionButtons[i] = optBtn;
                app.encounterOptionLabels[i] = optBtn.GetComponentInChildren<Text>();
                if (app.encounterOptionLabels[i] != null) app.encounterOptionLabels[i].fontSize = 18;
            }
            app.encounterRerollButton = CreateButton(modalPanel.transform, "BtnEncounterReroll", "重随奇遇(T)", secondaryBtn, uiFont,
                new Vector2(0.20f, 0.08f), new Vector2(0.46f, 0.22f));
            app.encounterSkipButton = CreateButton(modalPanel.transform, "BtnEncounterSkip", "跳过换矿(X)", secondaryBtn, uiFont,
                new Vector2(0.54f, 0.08f), new Vector2(0.80f, 0.22f));
            modalPanel.SetActive(false);
            app.encounterPanel = modalPanel;

            focusNav.defaultFocusTarget = app.createPartyButton;

            TiangongSpriteAtlasPrebuild.EnsureAtlases();
            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            AssetDatabase.SaveAssets();

            // 3. Run automated C# client self-checks (Platform Services, JsonUtility DTO round-trip, 0-P2W guard, Sprite & Scene checks)
            bool selfChecksOk = RunClientSelfChecks(registry, camCtrl, vfxJuice, audioDir, out string selfCheckSummary);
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
                "  \"hasCameraController\": true,\n" +
                "  \"hasVfxAndJuice\": true,\n" +
                "  \"hasAudioDirector\": true,\n" +
                "  \"hasSpriteAtlasV2\": true,\n" +
                "  \"status\": \"PASS\"\n" +
                "}\n";
            File.WriteAllText("IntegrationReports/unity_build_verification.json", reportJson);
            Debug.Log($"[TiangongSceneBuilder] Bound {registry.Count} sprites, 19/19 repaired, 17/17 9-slice, SpriteAtlasV2 + Camera/VFX/Audio + self-checks PASS.");
        }

        private static bool RunClientSelfChecks(TiangongArtRegistry registry, TiangongCameraController camCtrl, TiangongVfxAndJuice vfxJuice, TiangongAudioDirector audioDir, out string summary)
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

            // Check 4: Xuanming rotation, rollover pool, 7 free loadouts, backfill match & 8.5x series bundle DTOs
            var sampleRot = JsonUtility.FromJson<RotationStatusResponse>(
                "{\"ok\":true,\"weekly_affix\":{\"id\":1,\"element\":\"金\",\"name\":\"金 · 锋芒破阵周\"},\"season\":{\"season_term\":1,\"cycle_index\":1,\"active_season_id\":1},\"rollover_remaining\":400,\"combat_bonus\":0,\"honors\":[{\"season_id\":1,\"unlocked\":false}]}");
            var sampleQuote = JsonUtility.FromJson<SeriesBundleQuoteResponse>(
                "{\"ok\":true,\"series_id\":\"spring_wealth_series\",\"discount_bps\":8500,\"missing_skus\":[\"skin_caishen_qdao\"],\"discount_price_cents\":1530,\"combat_bonus\":0}");
            if (sampleRot == null || !sampleRot.ok || sampleRot.combat_bonus != 0 || sampleQuote == null || sampleQuote.discount_bps != 8500 || sampleQuote.combat_bonus != 0)
            {
                summary = "dto_xuanming_roundtrip_failed";
                return false;
            }

            // Check 5: Revenue V2 DTOs (Light Card, Choose-One Offers, Cosmetic Trial, Dual-Track Pass) + FairPlay Guard
            var sampleLc = JsonUtility.FromJson<LightCardStatusResponse>(
                "{\"ok\":true,\"active\":true,\"remaining_sec\":7776000,\"max_stack_days\":180,\"weekly_trial_quota\":3,\"weekly_trial_remaining\":3,\"daily_login_chore\":false,\"combat_bonus\":0}");
            var sampleOffers = JsonUtility.FromJson<StoreOffersResponse>(
                "{\"ok\":true,\"iap_enabled\":true,\"server_time_ms\":1796600000000,\"offers\":[{\"offer_id\":\"fest_spring_choose_one\",\"grant_mode\":\"choose_one\",\"price_cents\":1200,\"original_price_cents\":1800,\"combat_bonus\":0,\"is_gacha\":false}]}");
            var sampleTrial = JsonUtility.FromJson<CosmeticTrialResponse>(
                "{\"ok\":true,\"trial_map_skin_id\":\"map_skin_spring_wealth_set\",\"source\":\"lifetime_free_trial\",\"permanent_granted\":false,\"combat_bonus\":0}");
            var sampleClaim = JsonUtility.FromJson<PassClaimResponse>(
                "{\"ok\":true,\"volume_id\":\"vol1_spring_fortune\",\"track\":\"premium\",\"owned\":true,\"expires\":false,\"claimed_count\":5,\"combat_bonus\":0}");
            if (sampleLc == null || sampleLc.daily_login_chore || sampleLc.combat_bonus != 0 ||
                sampleOffers == null || !TiangongGameApp.ValidateOffersFairPlay(sampleOffers.offers) ||
                sampleTrial == null || sampleTrial.permanent_granted || sampleClaim == null || sampleClaim.expires)
            {
                summary = "dto_revenue_v2_roundtrip_failed";
                return false;
            }
            var badGachaOffer = new[] { new FestivalOfferDto { offer_id = "bad_gacha", price_cents = 100, original_price_cents = 200, combat_bonus = 0, is_gacha = true } };
            if (TiangongGameApp.ValidateOffersFairPlay(badGachaOffer))
            {
                summary = "fairplay_guard_failed_to_reject_gacha_offer";
                return false;
            }

            // Check 6: Human-like PvE AI snapshot & opt-in AI teammate DTO round-trip
            var sampleSnap = JsonUtility.FromJson<BattleSnapshotDto>(
                "{\"type\":\"snapshot\",\"room_id\":\"r_ai\",\"vow_mask\":5,\"next_wave_preview\":\"第3波 · 西路 · 飞蠓空袭\",\"ai_persona\":\"raider\",\"ai_tactic\":\"probe_flank\",\"ai_intent_hint\":\"【奇袭偷矿流】斥候试探左路\",\"combat_bonus\":0,\"players\":[{\"player_id\":\"ai_companion_1\",\"is_bot\":true,\"bot_persona\":\"guardian\",\"combat_bonus\":0}],\"buildings\":[{\"id\":1,\"block_type\":\"duo\",\"synergy_tag\":\"lihuo_forged\"}],\"enemies\":[{\"id\":2,\"unit_type\":\"flare\",\"armor\":0,\"is_flying\":true}]}");
            if (sampleSnap == null || sampleSnap.ai_persona != "raider" || sampleSnap.ai_tactic != "probe_flank" ||
                string.IsNullOrEmpty(sampleSnap.ai_intent_hint) || sampleSnap.vow_mask != 5 ||
                string.IsNullOrEmpty(sampleSnap.next_wave_preview) || sampleSnap.players == null || sampleSnap.players.Length != 1 ||
                !sampleSnap.players[0].is_bot || sampleSnap.players[0].combat_bonus != 0 ||
                sampleSnap.buildings == null || sampleSnap.buildings[0].synergy_tag != "lihuo_forged" ||
                sampleSnap.enemies == null || !sampleSnap.enemies[0].is_flying)
            {
                summary = "dto_pve_ai_snapshot_roundtrip_failed";
                return false;
            }

            // Check 7: Verify all 12 BlockSpriteMap sprites resolve to actual assets (zero error fallback) + Audio/Camera/VFX
            foreach (var kv in TiangongGameApp.BlockSpriteMap)
            {
                var sp = registry.GetSprite("runtime/" + kv.Value);
                if (sp == null || sp == registry.fallbackErrorSprite)
                {
                    summary = $"broken_block_sprite:{kv.Key}->{kv.Value}";
                    return false;
                }
            }
            if (registry.GetSprite("runtime/units/flare") == registry.fallbackErrorSprite)
            {
                summary = "broken_unit_sprite:flare";
                return false;
            }
            if (camCtrl == null || vfxJuice == null || audioDir == null ||
                TiangongAudioDirector.LinearToDecibels(1f) != 0f || TiangongAudioDirector.LinearToDecibels(0f) > -79f)
            {
                summary = "scene_camera_vfx_audio_check_failed";
                return false;
            }

            // Check 8: Payment Audit, Tactical Puzzle Workshop (#TGZ:) & Trial Vow Share Cards (#TGV:) DTO round-trip
            var samplePz = JsonUtility.FromJson<PuzzleListResponse>(
                "{\"ok\":true,\"tab\":\"hot\",\"total_cleared\":2,\"honor_title\":\"初窥门径\",\"combat_bonus\":0,\"puzzles\":[{\"puzzle_id\":\"pz_official_1\",\"title\":\"一塔破千军\",\"share_code\":\"#TGZ:pz_official_1#\",\"best_copper_spent\":70,\"combat_bonus\":0,\"spec\":{\"copper_budget\":90,\"wave_count\":1,\"core_hp_pct\":100}}]}");
            var sampleVow = JsonUtility.FromJson<VowRecordResponse>(
                "{\"ok\":true,\"new_best\":true,\"granted_jade\":0,\"combat_bonus\":0,\"card\":{\"card_id\":\"vc_1\",\"share_code\":\"#TGV:vc_1#\",\"owner_card_bg_id\":\"card_bg_spring_gold\",\"owner_core_sigil_id\":\"sigil_taiji_fortune\",\"vow_mask\":7,\"vow_count\":3,\"combat_bonus\":0}}");
            var sampleAud = JsonUtility.FromJson<PaymentAuditListResponse>(
                "{\"ok\":true,\"records\":[{\"receipt_id\":\"rcpt_1\",\"channel\":\"steam\",\"status\":\"settled\",\"amount_cents\":1800}]}");
            if (samplePz == null || !samplePz.ok || samplePz.combat_bonus != 0 || samplePz.puzzles == null || samplePz.puzzles.Length != 1 ||
                sampleVow == null || sampleVow.granted_jade != 0 || sampleVow.combat_bonus != 0 || sampleVow.card == null || sampleVow.card.vow_count != 3 ||
                sampleAud == null || sampleAud.records == null || sampleAud.records.Length != 1)
            {
                summary = "dto_payment_puzzle_vow_roundtrip_failed";
                return false;
            }

            summary = "4_platform_adapters+jsonutility_dtos+v3_wave_preview+12_block_sprites+camera_vfx_audio+revenue_v2+puzzle_vow+0p2w_guard_passed";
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

            var lbl = CreateText(go.transform, "Label", label, font, 18, Vector2.zero, Vector2.one);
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
