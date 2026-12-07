using System;
using System.Collections.Generic;
using System.IO;
using Tiangong.Art;
using Tiangong.Gameplay;
using Tiangong.InputSystemBridge;
using Tiangong.Network;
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

        [MenuItem("天工仙阵/1. 扫描 Assets/Art 并生成联机主场景")]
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
                Debug.Log("[TiangongSceneBuilder] BuildAllFromCli SUCCEEDED.");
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

            // Verify all 19 repaired combat sprites are bound in Unity
            int repairedBound = 0;
            foreach (string rk in RequiredRepairedKeys)
            {
                if (seen.Contains(rk)) repairedBound++;
                else Debug.LogWarning($"[TiangongSceneBuilder] Missing repaired sprite in registry: {rk}");
            }

            // 2. Build Main Scene with UGUI Canvas, EventSystem + StandaloneInputModule, SafeArea, FocusNavigator, NetworkClient & GameApp
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 13f;
            cam.backgroundColor = new Color(0.95f, 0.92f, 0.85f);
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            // Mandatory UGUI EventSystem + StandaloneInputModule for PC/Mobile/WebGL/Console UI focus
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

            // Root UGUI Canvas (1920x1080 responsive) + SafeAreaFitter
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
            safeRect.anchorMin = Vector2.zero;
            safeRect.anchorMax = Vector2.one;
            safeRect.offsetMin = Vector2.zero;
            safeRect.offsetMax = Vector2.zero;
            safeGo.AddComponent<TiangongSafeAreaFitter>();

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Top Brand Header + Window Frame (9-sliced design-kit)
            var topBar = CreateSlicedPanel(safeGo.transform, "TopHeaderPanel",
                registry.GetSprite("design-kit/window_frame"),
                new Vector2(0.02f, 0.84f), new Vector2(0.98f, 0.98f));

            var logoGo = new GameObject("BrandLogo");
            logoGo.transform.SetParent(topBar.transform, false);
            var logoImg = logoGo.AddComponent<Image>();
            logoImg.sprite = registry.GetSprite("brand/logo");
            logoImg.preserveAspect = true;
            SetAnchors(logoGo.GetComponent<RectTransform>(), new Vector2(0.01f, 0.1f), new Vector2(0.22f, 0.9f));

            app.statusBannerText = CreateText(topBar.transform, "StatusBanner", "天工仙阵 · 多人联机道家Q版仙阵塔防工坊", uiFont, 22,
                new Vector2(0.24f, 0.50f), new Vector2(0.98f, 0.92f));
            app.resourceBarText = CreateText(topBar.transform, "ResourceBar", "波次 0/5 · 仙核 1200/1200 · 灵铜 260 · 仙铅 160", uiFont, 20,
                new Vector2(0.24f, 0.08f), new Vector2(0.98f, 0.48f));

            // Spring Festival Resonance & Fair Monetization Footer Bar
            var bottomBar = CreateSlicedPanel(safeGo.transform, "BottomControlPanel",
                registry.GetSprite("design-kit/window_frame"),
                new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.18f));

            app.resonanceBannerText = CreateText(bottomBar.transform, "ResonanceBanner",
                "春节招财视觉共鸣：任意队友装备房间主题即可全队共享（0 数值加成）", uiFont, 18,
                new Vector2(0.02f, 0.58f), new Vector2(0.55f, 0.92f));
            app.fairStoreText = CreateText(bottomBar.transform, "FairStoreBanner",
                "良心商业化硬约束：0 数值直购 / 0 抽卡 / 战令永不过期 / 无强制插屏广告", uiFont, 18,
                new Vector2(0.02f, 0.12f), new Vector2(0.55f, 0.50f));

            Sprite primaryBtn = registry.GetSprite("design-kit/button_primary");
            Sprite secondaryBtn = registry.GetSprite("design-kit/button_secondary");

            app.createPartyButton = CreateButton(bottomBar.transform, "BtnCreateParty", "创建开黑房", primaryBtn, uiFont,
                new Vector2(0.57f, 0.20f), new Vector2(0.67f, 0.82f));
            app.startBattleButton = CreateButton(bottomBar.transform, "BtnStartBattle", "开启仙阵联机", primaryBtn, uiFont,
                new Vector2(0.68f, 0.20f), new Vector2(0.78f, 0.82f));
            app.fairStoreButton = CreateButton(bottomBar.transform, "BtnFairStore", "0数值纯外观", secondaryBtn, uiFont,
                new Vector2(0.79f, 0.20f), new Vector2(0.88f, 0.82f));
            app.voluntaryAdOrDlcButton = CreateButton(bottomBar.transform, "BtnTieredPerk", "激励/DLC", secondaryBtn, uiFont,
                new Vector2(0.89f, 0.20f), new Vector2(0.98f, 0.82f));

            // Wire default console/gamepad UI focus target
            focusNav.defaultFocusTarget = app.createPartyButton;

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            AssetDatabase.SaveAssets();

            string reportJson = "{\n" +
                $"  \"unityVersion\": \"{Application.unityVersion}\",\n" +
                $"  \"artRegistryCount\": {registry.Count},\n" +
                $"  \"repairedCombatSpritesBound\": {repairedBound},\n" +
                $"  \"repairedCombatSpritesExpected\": {RequiredRepairedKeys.Length},\n" +
                $"  \"mainScenePath\": \"{MainScenePath}\",\n" +
                "  \"hasEventSystem\": true,\n" +
                "  \"hasSafeAreaFitter\": true,\n" +
                "  \"hasGamepadFocusNavigator\": true,\n" +
                $"  \"status\": \"{(repairedBound == RequiredRepairedKeys.Length && registry.Count > 0 ? "PASS" : "WARN")}\"\n" +
                "}\n";
            File.WriteAllText("IntegrationReports/unity_build_verification.json", reportJson);
            Debug.Log($"[TiangongSceneBuilder] Bound {registry.Count} sprites ({repairedBound}/{RequiredRepairedKeys.Length} repaired combat sprites), saved {MainScenePath}.");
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
