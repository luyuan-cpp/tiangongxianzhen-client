using System.Collections.Generic;
using Tiangong.Art;
using Tiangong.InputSystemBridge;
using Tiangong.Network;
using Tiangong.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Tiangong.Gameplay
{
    /// <summary>
    /// Main client coordinator connecting IPlatformService, Platform Server (lobby/fair-store/multi-volume pass/cloudsave),
    /// Standalone Go Battle Server (WSS/WS 20Hz co-op simulation), and an offline quick-play sandbox so Play mode
    /// works immediately with all 19 repaired combat textures and full-map Spring Festival visual sets.
    /// </summary>
    public sealed class TiangongGameApp : MonoBehaviour
    {
        public TiangongArtRegistry artRegistry;
        public TiangongNetworkClient networkClient;
        public TiangongRemoteAssetLoader remoteAssetLoader;
        public TiangongUnifiedInputController inputController;
        public TiangongUiFocusNavigator focusNavigator;
        public TiangongCameraController cameraController;
        public TiangongVfxAndJuice vfxAndJuice;
        public TiangongAudioDirector audioDirector;

        [Header("Bound HUD References")]
        public Text statusBannerText;
        public Text resourceBarText;
        public Text wavePreviewText;
        public Text rotationBannerText;
        public Text resonanceBannerText;
        public Text fairStoreText;
        public Button createPartyButton;
        public Button startBattleButton;
        public Button soloQuickPlayButton;
        public Button quickMatchButton;
        public Button fairStoreButton;
        public Button seriesBundleButton;
        public Button passVolumeSwitchButton;
        public Button voluntaryAdOrDlcButton;
        public Button deployBlueprintButton;
        public Button startWaveButton;
        public Button castSkill1Button;
        public Button castSkill2Button;
        public Button lightCardTrialButton;
        public Button chooseOneOfferButton;
        public Button claimPassButton;
        public Button puzzleVowButton;
        public Button[] buildPaletteButtons;

        [Header("Encounter Modal Panel")]
        public GameObject backgroundHudGroup;
        public GameObject encounterPanel;
        public Button[] encounterOptionButtons;
        public Text[] encounterOptionLabels;
        public Button encounterRerollButton;
        public Button encounterSkipButton;

        private IPlatformService _platform;
        private AuthLoginResponse _auth;
        private PartyStateResponse _party;
        private BattleSnapshotDto _lastSnapshot;
        private string _activePassVolume = "vol1_spring_fortune";
        private string _activeMapSkinId = "";
        private string _activeCoreSigilId = "";
        private string _activeCardBgId = "";
        private PuzzleViewDto _activePuzzle;
        private int _activeVowMask;
        private int _offlineCopperSpent;
        private int _offlineMaxWaves = 5;
        private int _offlineCoreMaxHp = 1200;
        private bool _offlineChallengeReported;
        private BuildLoadoutPresetDto[] _savedLoadouts;
        private int _activeLoadoutIdx;
        private string _activeSkill1Id = "skill_pozhen_leizhen";
        private string _activeSkill2Id = "skill_taiping_lingdun";
        private string _activeSealId = "seal_pozhen_rui";
        private string _activeBlueprintId = "twin_duo_bunker";
        private string _lastAiIntentHint = "";
        private bool _endlessMode;
        private string[] _partyAffixes = { "rich_veins" };

        // Offline local quick-play sandbox state (active when playing solo without Go server)
        private bool _offlineSandbox;
        private float _offlineSimAccum;
        private int _offlineTick;
        private int _offlineWave;
        private int _offlineCopper = 260;
        private int _offlineLead = 160;
        private int _offlineCoreHp = 1200;
        private int _offlineNextId = 1;
        private readonly List<BuildingDto> _offlineBuildings = new List<BuildingDto>();
        private readonly List<EnemyDto> _offlineEnemies = new List<EnemyDto>();
        private readonly List<ProjectileDto> _offlineProjs = new List<ProjectileDto>();

        private sealed class BuildingView
        {
            public GameObject root;
            public Transform tf;
            public SpriteRenderer mainSr;
            public SpriteRenderer pulseSr;
            public SpriteRenderer shieldSr;
            public SpriteRenderer auraSr;
            public string blockType;
            public bool isTurret;
            public bool isPowerNode;
            public bool powered;
            public Vector3 worldPos;
        }

        private sealed class EnemyView
        {
            public GameObject root;
            public Transform tf;
            public SpriteRenderer sr;
            public SpriteRenderer heatSr;
            public SpriteRenderer hpFillSr;
            public GameObject hpBarGo;
            public Vector3 prevPos;
            public Vector3 targetPos;
            public float lastSnapTime;
            public float hitFlashTimer;
            public int lastHp;
            public int maxHp;
            public Color baseColor;
        }

        private sealed class ProjView
        {
            public GameObject root;
            public Transform tf;
            public SpriteRenderer backSr;
            public SpriteRenderer frontSr;
            public Vector3 prevPos;
            public Vector3 targetPos;
            public float lastSnapTime;
            public string frontKey;
            public string backKey;
        }

        private Transform _worldRoot;
        private SpriteRenderer _cursorMarkerSr;
        private readonly List<SpriteRenderer> _floorRenderers = new List<SpriteRenderer>(768);
        private readonly Dictionary<int, BuildingView> _buildingViews = new Dictionary<int, BuildingView>();
        private readonly Dictionary<int, EnemyView> _enemyViews = new Dictionary<int, EnemyView>();
        private readonly Dictionary<int, ProjView> _projViews = new Dictionary<int, ProjView>();
        private readonly Stack<BuildingView> _buildingPool = new Stack<BuildingView>(64);
        private readonly Stack<EnemyView> _enemyPool = new Stack<EnemyView>(32);
        private readonly Stack<ProjView> _projPool = new Stack<ProjView>(64);
        private readonly HashSet<int> _aliveScratch = new HashSet<int>();
        private readonly List<int> _removeScratch = new List<int>(64);
        private readonly List<BuildingView> _powerNodeBuf = new List<BuildingView>(16);
        private readonly List<BuildingView> _poweredBuf = new List<BuildingView>(48);

        private bool _encounterModalOpen;
        private int _prevCoreHp = -1;
        private string _appliedFloorThemeKey = "";
        private string _lastHudKey = "";
        private string _lastWavePreviewStr = "";
        private string _lastPhase = "";

        private static readonly string[] BuildPalette =
        {
            "duo", "mechanical-drill", "conveyor", "copper-wall", "scatter", "force-projector"
        };

        private static readonly Dictionary<string, int> OfflineCopperCosts = new Dictionary<string, int>
        {
            { "duo", 35 },
            { "mechanical-drill", 18 },
            { "conveyor", 4 },
            { "copper-wall", 12 },
            { "scatter", 40 },
            { "force-projector", 60 }
        };

        public static readonly Dictionary<string, string> BlockSpriteMap = new Dictionary<string, string>
        {
            { "core-shard", "blocks/storage/core-shard" },
            { "mechanical-drill", "blocks/drills/mechanical-drill" },
            { "conveyor", "blocks/distribution/conveyors/conveyor-0-0" },
            { "kiln", "blocks/production/kiln" },
            { "copper-wall", "blocks/walls/copper-wall" },
            { "power-node", "blocks/power/power-node" },
            { "duo", "blocks/turrets/duo/duo-preview" },
            { "scatter", "blocks/turrets/scatter/scatter-preview" },
            { "arc", "blocks/turrets/arc" },
            { "hail", "blocks/turrets/hail" },
            { "regen-projector", "blocks/defense/regen-projector" },
            { "force-projector", "blocks/defense/force-projector" }
        };

        private void Start()
        {
            if (artRegistry == null)
                artRegistry = Resources.Load<TiangongArtRegistry>("TiangongArtRegistry");
            if (artRegistry != null)
                artRegistry.RebuildIndex();
            if (cameraController == null && Camera.main != null)
                cameraController = Camera.main.GetComponent<TiangongCameraController>();
            if (vfxAndJuice == null)
                vfxAndJuice = GetComponent<TiangongVfxAndJuice>();
            if (audioDirector == null)
                audioDirector = GetComponent<TiangongAudioDirector>();

            _platform = PlatformServiceFactory.Create();
            _worldRoot = new GameObject("TiangongBattlefield").transform;
            BuildFloorGrid();
            CreateCursorMarker();

            if (networkClient != null)
            {
                networkClient.OnBattleConnected += () =>
                {
                    _offlineSandbox = false;
                    SetStatus("已连接独立多人实时战斗服（WSS/WS · 20Hz）");
                };
                networkClient.OnBattleDisconnected += reason => SetStatus($"战斗服连接断开({reason})，按 R 键通过重连票据一键恢复");
                networkClient.OnBattleSnapshot += RenderSnapshot;
            }
            if (inputController != null)
            {
                inputController.OnPlaceRequested += HandlePlaceTile;
                inputController.OnRemoveRequested += HandleRemoveTile;
                inputController.OnDeployBlueprintRequested += HandleDeployBlueprint;
                inputController.OnStartWaveRequested += HandleStartWave;
                inputController.OnBuildSlotChanged += UpdateBuildSlotHighlight;
                UpdateBuildSlotHighlight(inputController.SelectedBuildSlot);
            }

            WireButtons();
            if (encounterPanel != null) encounterPanel.SetActive(false);
            BeginPlatformLogin();
        }

        private void Update()
        {
            UpdateCursorMarker();

            if (_encounterModalOpen)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1)) ChooseEncounterOption(0);
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2)) ChooseEncounterOption(1);
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3)) ChooseEncounterOption(2);
                else if (UnityEngine.Input.GetKeyDown(KeyCode.T)) RerollEncounter();
                else if (UnityEngine.Input.GetKeyDown(KeyCode.X)) SkipEncounter();
            }
            else
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Q)) CastSkill1();
                if (UnityEngine.Input.GetKeyDown(KeyCode.E)) CastSkill2();
                if (UnityEngine.Input.GetKeyDown(KeyCode.F)) CastPartyFirework();
                if (UnityEngine.Input.GetKeyDown(KeyCode.R)) ReconnectCoopBattle();
                if (UnityEngine.Input.GetKeyDown(KeyCode.Tab)) CycleFreeLoadoutPreset();
                if (UnityEngine.Input.GetKeyDown(KeyCode.V)) ToggleEndlessAndAffix();
            }

            if (!_offlineSandbox) return;
            _offlineSimAccum += Time.deltaTime;
            while (_offlineSimAccum >= 0.05f)
            {
                _offlineSimAccum -= 0.05f;
                StepOfflineSandbox(0.05f);
            }
        }

        private void LateUpdate()
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            foreach (var kv in _enemyViews)
            {
                var ev = kv.Value;
                if (ev == null || ev.tf == null || !ev.root.activeSelf) continue;
                float t = Mathf.Clamp01((now - ev.lastSnapTime) / 0.10f);
                ev.tf.position = Vector3.Lerp(ev.prevPos, ev.targetPos, t);
                if (ev.hitFlashTimer > 0f)
                {
                    ev.hitFlashTimer -= dt;
                    if (ev.sr != null)
                        ev.sr.color = ev.hitFlashTimer > 0f ? Color.white : ev.baseColor;
                }
            }

            foreach (var kv in _projViews)
            {
                var pv = kv.Value;
                if (pv == null || pv.tf == null || !pv.root.activeSelf) continue;
                float t = Mathf.Clamp01((now - pv.lastSnapTime) / 0.10f);
                pv.tf.position = Vector3.Lerp(pv.prevPos, pv.targetPos, t);
            }
        }

        private void WireButtons()
        {
            if (createPartyButton != null) createPartyButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); CreateCoopParty(); });
            if (startBattleButton != null) startBattleButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); StartCoopBattle(); });
            if (soloQuickPlayButton != null) soloQuickPlayButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); StartOfflineQuickPlay(); });
            if (quickMatchButton != null) quickMatchButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); QuickMatchBackfill(); });
            if (fairStoreButton != null) fairStoreButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); BuyOrPreviewFullMapSkinSet(); });
            if (seriesBundleButton != null) seriesBundleButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); BuySeriesCompleteBundle(); });
            if (passVolumeSwitchButton != null) passVolumeSwitchButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); SwitchPermanentPassVolume(); });
            if (voluntaryAdOrDlcButton != null) voluntaryAdOrDlcButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); HandleTieredMonetizationAction(); });
            if (deployBlueprintButton != null) deployBlueprintButton.onClick.AddListener(HandleDeployBlueprint);
            if (startWaveButton != null) startWaveButton.onClick.AddListener(HandleStartWave);
            if (castSkill1Button != null) castSkill1Button.onClick.AddListener(CastSkill1);
            if (castSkill2Button != null) castSkill2Button.onClick.AddListener(CastSkill2);
            if (lightCardTrialButton != null) lightCardTrialButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); OpenLightCardOrTrial(); });
            if (chooseOneOfferButton != null) chooseOneOfferButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); TriggerChooseOneOffer(); });
            if (claimPassButton != null) claimPassButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); TriggerClaimPermanentPass(); });
            if (puzzleVowButton != null) puzzleVowButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); StartFeaturedPuzzleOrCycleVow(); });

            if (buildPaletteButtons != null)
            {
                for (int i = 0; i < buildPaletteButtons.Length; i++)
                {
                    int slotIdx = i;
                    var btn = buildPaletteButtons[i];
                    if (btn == null) continue;
                    btn.onClick.AddListener(() =>
                    {
                        audioDirector?.PlayUiClick();
                        inputController?.SelectBuildSlot(slotIdx);
                    });
                }
            }

            if (encounterOptionButtons != null)
            {
                for (int i = 0; i < encounterOptionButtons.Length; i++)
                {
                    int optIdx = i;
                    var btn = encounterOptionButtons[i];
                    if (btn == null) continue;
                    btn.onClick.AddListener(() =>
                    {
                        audioDirector?.PlayUiClick();
                        ChooseEncounterOption(optIdx);
                    });
                }
            }
            if (encounterRerollButton != null) encounterRerollButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); RerollEncounter(); });
            if (encounterSkipButton != null) encounterSkipButton.onClick.AddListener(() => { audioDirector?.PlayUiClick(); SkipEncounter(); });
        }

        private void UpdateBuildSlotHighlight(int activeSlot)
        {
            if (buildPaletteButtons == null) return;
            for (int i = 0; i < buildPaletteButtons.Length; i++)
            {
                var btn = buildPaletteButtons[i];
                if (btn == null || btn.targetGraphic == null) continue;
                btn.targetGraphic.color = (i == activeSlot)
                    ? new Color(1f, 0.90f, 0.45f, 1f)
                    : new Color(0.86f, 0.86f, 0.86f, 0.92f);
            }
        }

        private void BeginPlatformLogin()
        {
            _platform.Login(authRes =>
            {
                SetStatus($"[{_platform.TierWireName}/{_platform.ChannelWireName}] 登录平台服中...");
                if (networkClient == null)
                {
                    StartOfflineQuickPlay();
                    return;
                }
                networkClient.PostJson<AuthLoginRequest, AuthLoginResponse>("/api/v1/auth/login", new AuthLoginRequest
                {
                    channel = authRes.channel,
                    platform_tier = authRes.platformTier,
                    external_user_id = authRes.externalUserId,
                    nickname = authRes.displayName,
                    auth_ticket = authRes.authTicket
                }, (ok, resp, err) =>
                {
                    if (!ok || resp == null || !resp.ok)
                    {
                        SetStatus($"单人离线试玩已就绪（平台服未启动: {err}）· 已加载 {artRegistry?.Count ?? 0} 张高清美术");
                        StartOfflineQuickPlay();
                        return;
                    }
                    _auth = resp;
                    _activePassVolume = string.IsNullOrEmpty(resp.active_pass_volume_id) ? "vol1_spring_fortune" : resp.active_pass_volume_id;
                    _activeMapSkinId = resp.equipped_map_skin_id ?? "";
                    _activeCoreSigilId = resp.equipped_core_sigil_id ?? "";
                    _activeCardBgId = resp.equipped_card_bg_id ?? "";
                    _platform.HasPermanentAdFreeCard = resp.owns_ad_free_card;
                    SetStatus($"欢迎 {resp.nickname} · 灵玉 {resp.spirit_jade} · 永久通行证[{_activePassVolume}] XP {resp.pass_xp} · 0数值公平");
                    LoadFairStoreCatalog();
                    LoadLightCardAndOffers();
                    LoadRotationStatus();
                    LoadFreeLoadouts();
                });
            });
        }

        public void StartOfflineQuickPlay()
        {
            networkClient?.DisconnectBattle();
            _offlineSandbox = true;
            _activePuzzle = null;
            _activeVowMask = 0;
            _offlineMaxWaves = 5;
            _offlineCoreMaxHp = 1200;
            _offlineCopperSpent = 0;
            _offlineChallengeReported = false;
            _offlineTick = 0;
            _offlineWave = 0;
            _offlineCopper = 260;
            _offlineLead = 160;
            _offlineCoreHp = 1200;
            _offlineNextId = 1;
            _offlineBuildings.Clear();
            _offlineEnemies.Clear();
            _offlineProjs.Clear();

            AddOfflineBuilding("core-shard", 16, 12);
            AddOfflineBuilding("mechanical-drill", 14, 12);
            AddOfflineBuilding("conveyor", 15, 12);
            AddOfflineBuilding("duo", 18, 12);
            AddOfflineBuilding("regen-projector", 16, 11);
            SetStatus("单人秒开离线演练已启动：左键/手柄A 建造，B 一键蓝图，G 开启波次（含 19 张修复实战图）");
            EmitOfflineSnapshot();
        }

        private void AddOfflineBuilding(string blockType, int tx, int ty)
        {
            foreach (var ex in _offlineBuildings)
                if (ex.tile_x == tx && ex.tile_y == ty) return;
            _offlineBuildings.Add(new BuildingDto
            {
                id = _offlineNextId++,
                block_type = blockType,
                sprite_key = BlockSpriteMap.TryGetValue(blockType, out var sp) ? sp : "effects/error",
                tile_x = tx,
                tile_y = ty,
                hp = blockType == "core-shard" ? 1200 : 240,
                max_hp = blockType == "core-shard" ? 1200 : 240
            });
        }

        private void StepOfflineSandbox(float dt)
        {
            _offlineTick++;
            if (_offlineTick % 30 == 0)
            {
                _offlineCopper += 6;
                _offlineLead += 4;
                foreach (var b in _offlineBuildings)
                    if (b.block_type == "regen-projector") b.pulse_alpha = 1f;
            }
            foreach (var b in _offlineBuildings)
                if (b.pulse_alpha > 0f) b.pulse_alpha = Mathf.Max(0f, b.pulse_alpha - dt * 1.4f);

            // Turrets fire bullet at nearest enemy
            if (_offlineTick % 12 == 0 && _offlineEnemies.Count > 0)
            {
                var target = _offlineEnemies[0];
                foreach (var b in _offlineBuildings)
                {
                    if (b.block_type != "duo" && b.block_type != "scatter" && b.block_type != "arc" && b.block_type != "hail") continue;
                    float dx = target.x - b.tile_x;
                    float dy = target.y - b.tile_y;
                    string pt = b.block_type == "scatter" ? "shell" : (b.block_type == "arc" ? "large-orb" : (b.block_type == "hail" ? "large-bomb" : "bullet"));
                    _offlineProjs.Add(new ProjectileDto
                    {
                        id = _offlineNextId++,
                        projectile_type = pt,
                        front_sprite_key = $"effects/{pt}",
                        back_sprite_key = $"effects/{pt}-back",
                        x = b.tile_x,
                        y = b.tile_y,
                        angle_deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg
                    });
                }
            }

            for (int i = _offlineEnemies.Count - 1; i >= 0; i--)
            {
                var e = _offlineEnemies[i];
                Vector2 dir = new Vector2(16f - e.x, 12f - e.y).normalized;
                e.x += dir.x * 1.4f * dt;
                e.y += dir.y * 1.4f * dt;
                e.weapon_heat = e.unit_type == "merui" ? Mathf.PingPong(Time.time * 1.5f, 1f) : 0f;
                if (Vector2.Distance(new Vector2(e.x, e.y), new Vector2(16f, 12f)) < 1.2f)
                {
                    _offlineCoreHp = Mathf.Max(0, _offlineCoreHp - 15);
                    _offlineEnemies.RemoveAt(i);
                }
            }

            for (int i = _offlineProjs.Count - 1; i >= 0; i--)
            {
                var p = _offlineProjs[i];
                float rad = p.angle_deg * Mathf.Deg2Rad;
                p.x += Mathf.Cos(rad) * 12f * dt;
                p.y += Mathf.Sin(rad) * 12f * dt;
                bool hit = false;
                for (int j = _offlineEnemies.Count - 1; j >= 0; j--)
                {
                    if (Vector2.Distance(new Vector2(p.x, p.y), new Vector2(_offlineEnemies[j].x, _offlineEnemies[j].y)) < 0.8f)
                    {
                        _offlineEnemies[j].hp -= 25;
                        if (_offlineEnemies[j].hp <= 0) _offlineEnemies.RemoveAt(j);
                        hit = true;
                        break;
                    }
                }
                if (hit || p.x < 0 || p.x > 32 || p.y < 0 || p.y > 24) _offlineProjs.RemoveAt(i);
            }

            if (_offlineWave >= _offlineMaxWaves && _offlineEnemies.Count == 0 && _offlineCoreHp > 0 && !_offlineChallengeReported)
            {
                _offlineChallengeReported = true;
                ReportOfflinePuzzleOrVowClear();
            }

            if (_offlineTick % 2 == 0) EmitOfflineSnapshot();
        }

        private void EmitOfflineSnapshot()
        {
            RenderSnapshot(new BattleSnapshotDto
            {
                type = "snapshot",
                room_id = _activePuzzle != null ? _activePuzzle.puzzle_id : "offline_sandbox",
                map_id = (_activePuzzle != null && _activePuzzle.spec != null && !string.IsNullOrEmpty(_activePuzzle.spec.map_id))
                    ? _activePuzzle.spec.map_id : "default_spirit_valley",
                vow_mask = _activeVowMask,
                tick = _offlineTick,
                phase = _offlineEnemies.Count > 0 ? "wave" : "prep",
                wave = _offlineWave,
                max_waves = _offlineMaxWaves,
                core_hp = _offlineCoreHp,
                core_max_hp = _offlineCoreMaxHp,
                shared_map_skin_id = _activeMapSkinId,
                combat_bonus = 0,
                resources = new[]
                {
                    new ResourceEntryDto { item_id = "copper", amount = _offlineCopper },
                    new ResourceEntryDto { item_id = "lead", amount = _offlineLead },
                    new ResourceEntryDto { item_id = "silicon", amount = 40 }
                },
                buildings = _offlineBuildings.ToArray(),
                enemies = _offlineEnemies.ToArray(),
                projectiles = _offlineProjs.ToArray()
            });
        }

        public void LoadRotationStatus()
        {
            if (_auth == null || networkClient == null) return;
            networkClient.GetJson<RotationStatusResponse>($"/api/v1/rotation/status?player_id={_auth.player_id}", (ok, resp, _) =>
            {
                if (!ok || resp == null || !resp.ok || rotationBannerText == null) return;
                string wk = resp.weekly_affix != null ? resp.weekly_affix.name : "五行轮换";
                string sn = resp.season != null && resp.season.theme != null ? $"{resp.season.theme.name}(第{resp.season.season_term}届)" : "十季循环";
                rotationBannerText.text = $"本周轮换: {wk} | {sn} 轻进度 {resp.season_points}/12(溢出免费追忆往季) | 4周滚存蓄水池剩余 {resp.rollover_remaining}";
            });
        }

        public void QuickMatchBackfill()
        {
            if (_auth == null || networkClient == null)
            {
                StartOfflineQuickPlay();
                return;
            }
            string rc = _party != null ? _party.room_code : "";
            int targetSize = string.IsNullOrEmpty(rc) ? 1 : 5;
            networkClient.PostJson<MatchEnqueueRequest, MatchStatusResponse>("/api/v1/match/enqueue", new MatchEnqueueRequest
            {
                player_id = _auth.player_id,
                room_code = rc,
                target_team_size = targetSize
            }, (ok, resp, err) =>
            {
                if (!ok || resp == null || !resp.ok || resp.ticket == null)
                {
                    SetStatus($"弹性匹配请求失败: {err}");
                    return;
                }
                if (resp.ticket.state == "matched")
                {
                    SetStatus($"匹配成功！房号 {resp.ticket.room_code}（人数档 {resp.ticket.target_team_size}）正在进入仙阵...");
                    networkClient.ConnectBattle(resp.ticket.battle_ws_url, resp.ticket.join_ticket);
                }
                else
                {
                    SetStatus($"已进入 {resp.ticket.target_team_size} 人弹性补位队列（整队不拆散，随时可取消）");
                }
            });
        }

        public void BuySeriesCompleteBundle()
        {
            if (_auth == null || networkClient == null)
            {
                SetStatus("Steam 式按缺口 8.5 折补齐包：自动扣除已拥有件，绝不多扣一分钱（0 数值）");
                return;
            }
            networkClient.GetJson<SeriesBundleQuoteResponse>($"/api/v1/store/series_bundle?player_id={_auth.player_id}&series_id=spring_wealth_series", (ok, quote, _) =>
            {
                if (!ok || quote == null || !quote.ok || quote.combat_bonus != 0) return;
                if (quote.complete)
                {
                    SetStatus($"{quote.name} 已全部集齐！");
                    return;
                }
                networkClient.PostJson<BuySeriesBundleRequest, BuySeriesBundleResponse>("/api/v1/store/buy_series_bundle", new BuySeriesBundleRequest
                {
                    player_id = _auth.player_id,
                    series_id = quote.series_id,
                    expected_price_cents = quote.discount_price_cents
                }, (bok, bresp, _) =>
                {
                    if (bok && bresp != null && bresp.ok && bresp.combat_bonus == 0)
                        SetStatus($"8.5折补齐成功！补领 {bresp.granted_skus?.Length ?? 0} 件纯外观（0数值）");
                });
            });
        }

        public void CastSkill1()
        {
            audioDirector?.PlaySkill();
            cameraController?.AddTrauma(0.22f);
            Vector2Int tile = inputController != null ? inputController.CursorTile : new Vector2Int(16, 12);
            if (vfxAndJuice != null)
            {
                vfxAndJuice.SpawnBurst(new Vector3(tile.x - 16f, tile.y - 12f, -0.2f), new Color(0.75f, 0.5f, 1f), 10, 3.8f);
            }
            if (_offlineSandbox)
            {
                if ((_activeVowMask & 1) != 0)
                {
                    SetStatus("试炼誓约【禁技破阵】生效中：本局禁用掌阵主动技，纯凭阵图破局！");
                    return;
                }
                for (int i = _offlineEnemies.Count - 1; i >= 0; i--)
                {
                    _offlineEnemies[i].hp -= 60;
                    if (_offlineEnemies[i].hp <= 0) _offlineEnemies.RemoveAt(i);
                }
                SetStatus($"释放免费五行掌阵技【{_activeSkill1Id}】+【{_activeSealId}】触发技印共鸣（0 付费数值）！");
                EmitOfflineSnapshot();
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage
            {
                type = "cast_skill",
                skill_id = _activeSkill1Id,
                x = tile.x,
                y = tile.y
            });
        }

        public void CastSkill2()
        {
            audioDirector?.PlaySkill();
            Vector2Int tile = inputController != null ? inputController.CursorTile : new Vector2Int(16, 12);
            if (_offlineSandbox)
            {
                _offlineCoreHp = Mathf.Min(1200, _offlineCoreHp + 180);
                SetStatus($"释放免费五行掌阵技【{_activeSkill2Id}】护体/支援（0 付费数值）！");
                EmitOfflineSnapshot();
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage
            {
                type = "cast_skill",
                skill_id = _activeSkill2Id,
                x = tile.x,
                y = tile.y
            });
        }

        public void LoadFreeLoadouts()
        {
            if (_auth == null || networkClient == null) return;
            networkClient.GetJson<LoadoutListResponse>($"/api/v1/loadout/list?player_id={_auth.player_id}", (ok, resp, _) =>
            {
                if (!ok || resp == null || !resp.ok || resp.saved_presets == null || resp.saved_presets.Length == 0) return;
                _savedLoadouts = resp.saved_presets;
                for (int i = 0; i < _savedLoadouts.Length; i++)
                {
                    if (_savedLoadouts[i].slot == resp.active_slot)
                    {
                        _activeLoadoutIdx = i;
                        ApplyPresetLocal(_savedLoadouts[i]);
                        break;
                    }
                }
            });
        }

        public void CycleFreeLoadoutPreset()
        {
            if (_savedLoadouts == null || _savedLoadouts.Length == 0)
            {
                _activeSkill1Id = _activeSkill1Id == "skill_pozhen_leizhen" ? "skill_lihuo_fenzhen" : "skill_pozhen_leizhen";
                _activeSealId = _activeSkill1Id == "skill_lihuo_fenzhen" ? "seal_lihuo_zhuo" : "seal_pozhen_rui";
                SetStatus($"已切换免费五行流派：Q={_activeSkill1Id} E={_activeSkill2Id} 阵印={_activeSealId}");
                return;
            }
            _activeLoadoutIdx = (_activeLoadoutIdx + 1) % _savedLoadouts.Length;
            var preset = _savedLoadouts[_activeLoadoutIdx];
            ApplyPresetLocal(preset);
            if (_auth != null && networkClient != null)
            {
                networkClient.PostJson<LoadoutEquipRequest, LoadoutEquipResponse>("/api/v1/loadout/equip", new LoadoutEquipRequest
                {
                    player_id = _auth.player_id,
                    slot = preset.slot
                }, (ok, resp, _) =>
                {
                    if (ok && resp != null && resp.ok && resp.preset != null)
                        SetStatus($"已装配免费流派槽 {resp.active_slot}【{resp.preset.name}】(Q:{resp.preset.skill_1_id} E:{resp.preset.skill_2_id} 印:{resp.preset.seal_id})");
                });
            }
        }

        private void ApplyPresetLocal(BuildLoadoutPresetDto p)
        {
            if (p == null) return;
            if (!string.IsNullOrEmpty(p.skill_1_id)) _activeSkill1Id = p.skill_1_id;
            if (!string.IsNullOrEmpty(p.skill_2_id)) _activeSkill2Id = p.skill_2_id;
            if (!string.IsNullOrEmpty(p.seal_id)) _activeSealId = p.seal_id;
            if (!string.IsNullOrEmpty(p.blueprint_id)) _activeBlueprintId = p.blueprint_id;
        }

        public void ToggleEndlessAndAffix()
        {
            _endlessMode = !_endlessMode;
            _partyAffixes = _endlessMode ? new[] { "rich_veins", "fast_waves", "endless_mode" } : new[] { "rich_veins" };
            string modeStr = _endlessMode ? "endless" : "standard";
            if (_auth == null || _party == null || networkClient == null)
            {
                SetStatus($"下次建房模式已切为 [{modeStr}] · 词缀: {string.Join(",", _partyAffixes)}");
                return;
            }
            networkClient.PostJson<PartyActionRequest, PartyStateResponse>("/api/v1/party/affix", new PartyActionRequest
            {
                player_id = _auth.player_id,
                room_code = _party.room_code,
                mode = modeStr,
                map_id = _party.map_id,
                affixes = _partyAffixes
            }, (ok, resp, _) =>
            {
                if (ok && resp != null && resp.ok)
                {
                    _party = resp;
                    SetStatus($"房间 {resp.room_code} 已切换模式 [{resp.mode}] · 词缀: {string.Join(",", resp.affixes)}");
                }
            });
        }

        public void ChooseEncounterOption(int idx)
        {
            if (_lastSnapshot?.encounter == null || !_lastSnapshot.encounter.active || _lastSnapshot.encounter.options == null) return;
            if (idx < 0 || idx >= _lastSnapshot.encounter.options.Length) return;
            var opt = _lastSnapshot.encounter.options[idx];
            networkClient?.SendBattleMessage(new BattleClientMessage { type = "choose_encounter", choice_id = opt.id });
            SetStatus($"已选择波次奇遇【{opt.title}】");
        }

        public void RerollEncounter()
        {
            networkClient?.SendBattleMessage(new BattleClientMessage { type = "reroll_encounter" });
            SetStatus("已触发波次奇遇重随");
        }

        public void SkipEncounter()
        {
            networkClient?.SendBattleMessage(new BattleClientMessage { type = "skip_encounter" });
            SetStatus("已跳过波次奇遇并兑换灵矿补给");
        }

        public void CastPartyFirework()
        {
            if (_offlineSandbox)
            {
                SetStatus("燃放春节同乐烟花！联机全队同庆可领灵玉（300/周软顶防挂机，0数值）");
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage { type = "cast_firework" });
            if (_auth != null && networkClient != null)
            {
                networkClient.PostJson<FireworkClaimRequest, FireworkClaimResponse>("/api/v1/social/firework_claim", new FireworkClaimRequest
                {
                    player_id = _auth.player_id
                }, (ok, resp, _) =>
                {
                    if (ok && resp != null && resp.ok && resp.combat_bonus == 0)
                        SetStatus($"燃放同乐烟花！领取灵玉 +{resp.granted_jade}（本周 {resp.weekly_used}/{resp.weekly_cap} 软顶）");
                });
            }
        }

        public void ReconnectCoopBattle()
        {
            if (_auth == null || _party == null || networkClient == null) return;
            networkClient.PostJson<PartyActionRequest, PartyStateResponse>("/api/v1/party/reconnect", new PartyActionRequest
            {
                player_id = _auth.player_id,
                room_code = _party.room_code
            }, (ok, resp, err) =>
            {
                if (!ok || resp == null || !resp.ok || string.IsNullOrEmpty(resp.join_ticket))
                {
                    SetStatus($"重连票据获取失败: {err}");
                    return;
                }
                _party = resp;
                SetStatus($"已获取重连票据，正在恢复房号 {resp.room_code} 联机战斗...");
                networkClient.ConnectBattle(resp.battle_ws_url, resp.join_ticket);
            });
        }

        public void CreateCoopParty()
        {
            if (_auth == null || networkClient == null) return;
            networkClient.PostJson<PartyActionRequest, PartyStateResponse>("/api/v1/party/create", new PartyActionRequest
            {
                player_id = _auth.player_id,
                mode = _endlessMode ? "endless" : "standard",
                map_id = "jade_spring_realm",
                max_waves = 5,
                affixes = _partyAffixes
            }, (ok, resp, err) =>
            {
                if (!ok || resp == null || !resp.ok)
                {
                    SetStatus($"创建开黑房失败: {err}");
                    return;
                }
                _party = resp;
                _platform.InviteFriend(resp.room_code, (_, msg) => SetStatus($"开黑房 {resp.room_code} 已创建 · {msg}"));
                UpdateResonanceBanner(resp);
            });
        }

        public void StartCoopBattle()
        {
            if (_auth == null || _party == null || networkClient == null) return;
            networkClient.PostJson<PartyActionRequest, PartyStateResponse>("/api/v1/party/start", new PartyActionRequest
            {
                player_id = _auth.player_id,
                room_code = _party.room_code,
                map_id = _party.map_id
            }, (ok, resp, err) =>
            {
                if (!ok || resp == null || !resp.ok)
                {
                    SetStatus($"开启多人战斗失败: {err}");
                    return;
                }
                _party = resp;
                UpdateResonanceBanner(resp);
                networkClient.ConnectBattle(resp.battle_ws_url, resp.join_ticket);
            });
        }

        public void LoadFairStoreCatalog()
        {
            if (networkClient == null) return;
            networkClient.GetJson<StoreCatalogResponse>($"/api/v1/store/catalog?platform_tier={_platform.TierWireName}", (ok, resp, err) =>
            {
                if (!ok || resp == null || !resp.ok || resp.items == null) return;
                if (!resp.iap_enabled)
                {
                    if (fairStoreText != null)
                        fairStoreText.text = "无版号小游戏合规纯 IAA 模式（隐藏内购，仅开放按需自愿激励视频 · 0数值）";
                    return;
                }
                if (!ValidateCatalogFairPlay(resp.items))
                {
                    Debug.LogError("[FairPlay] Blocked non-compliant store catalog!");
                    return;
                }
                if (fairStoreText != null)
                {
                    fairStoreText.text = $"良心商城已核验 {resp.items.Length} 项（4卷永久手札/轻享卡/四选一自选匣/阵纹底纹/房主共享DLC · 0数值/0抽卡）";
                }
            });
        }

        public static bool ValidateCatalogFairPlay(StoreItemDto[] items)
        {
            if (items == null) return false;
            foreach (var item in items)
            {
                if (item.combat_bonus != 0 || item.is_gacha || item.expires)
                    return false;
            }
            return true;
        }

        public static bool ValidateOffersFairPlay(FestivalOfferDto[] offers)
        {
            if (offers == null) return false;
            foreach (var offer in offers)
            {
                if (offer.combat_bonus != 0 || offer.is_gacha)
                    return false;
                if (offer.original_price_cents > 0 && offer.original_price_cents <= offer.price_cents)
                    return false;
            }
            return true;
        }

        public void LoadLightCardAndOffers()
        {
            if (_auth == null || networkClient == null) return;
            networkClient.GetJson<LightCardStatusResponse>($"/api/v1/lightcard/status?player_id={_auth.player_id}", (ok, lc, _) =>
            {
                if (!ok || lc == null || !lc.ok || lc.combat_bonus != 0 || lc.daily_login_chore) return;
                if (lc.active && fairStoreText != null)
                    fairStoreText.text = $"仙途轻享生效中（剩 {lc.remaining_sec / 86400} 天 · 本周随心试穿余 {lc.weekly_trial_remaining}/{lc.weekly_trial_quota} · 云蓝图槽 {lc.max_total_loadout_slots}）";
            });
            networkClient.GetJson<StoreOffersResponse>($"/api/v1/store/offers?player_id={_auth.player_id}&platform_tier={_platform.TierWireName}", (ok, resp, _) =>
            {
                if (!ok || resp == null || !resp.ok || !resp.iap_enabled || resp.offers == null) return;
                if (!ValidateOffersFairPlay(resp.offers))
                    Debug.LogError("[FairPlay] Blocked non-compliant festival offers!");
            });
        }

        public void TryBeforeBuyMapSkin(string skuId)
        {
            if (_auth == null || networkClient == null)
            {
                _activeMapSkinId = skuId;
                SetStatus($"离线单局试穿【{skuId}】（先试后买，0数值）");
                return;
            }
            networkClient.PostJson<CosmeticTrialRequest, CosmeticTrialResponse>("/api/v1/cosmetics/trial", new CosmeticTrialRequest
            {
                player_id = _auth.player_id,
                sku_id = skuId
            }, (ok, resp, err) =>
            {
                if (!ok || resp == null || !resp.ok || resp.combat_bonus != 0 || resp.permanent_granted)
                {
                    SetStatus($"试穿未触发: {err}");
                    return;
                }
                _activeMapSkinId = resp.trial_map_skin_id;
                SetStatus(resp.message);
            });
        }

        public void ClaimPermanentPassRewards(string track = "free", int tier = 0)
        {
            if (_auth == null || networkClient == null) return;
            networkClient.PostJson<PassClaimRequest, PassClaimResponse>("/api/v1/pass/claim", new PassClaimRequest
            {
                player_id = _auth.player_id,
                volume_id = _activePassVolume,
                tier = tier,
                track = track
            }, (ok, resp, err) =>
            {
                if (!ok || resp == null || !resp.ok || resp.expires || resp.combat_bonus != 0)
                {
                    SetStatus($"手札领奖提示: {err}");
                    return;
                }
                SetStatus($"游历手札[{resp.volume_id}]已领取 {resp.claimed_count} 项（灵玉+{resp.granted_jade} · 永久不过期）");
            });
        }

        public void BuyChooseOneFestivalOffer(string offerId, string chosenSkuId, int expectedPriceCents)
        {
            if (_auth == null || networkClient == null) return;
            _platform.OpenPurchase(offerId, expectedPriceCents, payRes =>
            {
                if (!payRes.ok) return;
                networkClient.PostJson<BuyOfferRequest, BuyOfferResponse>("/api/v1/store/buy_offer", new BuyOfferRequest
                {
                    player_id = _auth.player_id,
                    offer_id = offerId,
                    chosen_sku_id = chosenSkuId,
                    expected_price_cents = expectedPriceCents,
                    channel = _platform.ChannelWireName,
                    receipt_id = payRes.receiptId
                }, (ok, resp, _) =>
                {
                    if (ok && resp != null && resp.ok && resp.combat_bonus == 0)
                    {
                        if (chosenSkuId.StartsWith("sigil_")) _activeCoreSigilId = chosenSkuId;
                        else if (chosenSkuId.StartsWith("card_bg_")) _activeCardBgId = chosenSkuId;
                        SetStatus($"自选匣直购成功！已精准入柜 {resp.granted_skus?.Length ?? 0} 件纯外观（0抽卡/0数值）");
                    }
                });
            });
        }

        public void OpenLightCardOrTrial()
        {
            if (_auth == null || networkClient == null)
            {
                _activeCoreSigilId = string.IsNullOrEmpty(_activeCoreSigilId) ? "sigil_taiji_fortune" : "sigil_qingcheng_star";
                _activeMapSkinId = "map_skin_spring_wealth_set";
                SetStatus($"离线体验仙途轻享试穿：全图招财皮肤 + 仙核阵纹[{_activeCoreSigilId}]（零每日登录打卡，0数值）");
                if (_offlineSandbox) EmitOfflineSnapshot();
                return;
            }
            TryBeforeBuyMapSkin("map_skin_spring_wealth_set");
            LoadLightCardAndOffers();
        }

        public void TriggerChooseOneOffer()
        {
            if (_auth == null || networkClient == null)
            {
                _activeCardBgId = "card_bg_spring_gold";
                SetStatus("离线预览「新春秘宝四选一自选匣」(¥12/原¥18·零抽卡)：已预览金箔春联分享卡底纹（0数值）");
                return;
            }
            networkClient.GetJson<StoreOffersResponse>($"/api/v1/store/offers?player_id={_auth.player_id}&platform_tier={_platform.TierWireName}", (ok, resp, _) =>
            {
                if (!ok || resp == null || !resp.ok || !resp.iap_enabled || resp.offers == null || resp.offers.Length == 0)
                {
                    SetStatus("当前渠道无在售自选匣（无版号小游戏期自动隐藏真钱内购，纯合规 IAA）");
                    return;
                }
                foreach (var off in resp.offers)
                {
                    if (off.grant_mode == "choose_one" && off.remaining_limit > 0 && off.candidate_skus != null && off.candidate_skus.Length > 0)
                    {
                        BuyChooseOneFestivalOffer(off.offer_id, off.candidate_skus[0], off.price_cents);
                        return;
                    }
                }
                SetStatus("四选一自选匣已达诚实限购上限（拒绝诱导连抽）");
            });
        }

        public void TriggerClaimPermanentPass()
        {
            if (_auth == null || networkClient == null)
            {
                SetStatus($"游历手札[{_activePassVolume}]双轨制：先玩满XP再决定是否解锁¥18典藏轨，永不过期！");
                return;
            }
            ClaimPermanentPassRewards("free", 0);
        }

        public void StartFeaturedPuzzleOrCycleVow()
        {
            if (_auth == null || networkClient == null)
            {
                _activeVowMask = (_activeVowMask == 0) ? 3 : ((_activeVowMask == 3) ? 7 : 0);
                StartOfflinePuzzleOrVowSandbox(null, _activeVowMask);
                return;
            }
            networkClient.GetJson<PuzzleListResponse>($"/api/v1/puzzle/list?player_id={_auth.player_id}&tab=hot", (ok, resp, _) =>
            {
                if (ok && resp != null && resp.ok && resp.puzzles != null && resp.puzzles.Length > 0)
                {
                    StartOfflinePuzzleOrVowSandbox(resp.puzzles[0], resp.puzzles[0].spec != null ? resp.puzzles[0].spec.vow_mask : 0);
                    return;
                }
                _activeVowMask = (_activeVowMask == 0) ? 3 : 7;
                StartOfflinePuzzleOrVowSandbox(null, _activeVowMask);
            });
        }

        public void StartOfflinePuzzleOrVowSandbox(PuzzleViewDto puzzle, int vowMask)
        {
            networkClient?.DisconnectBattle();
            _offlineSandbox = true;
            _activePuzzle = puzzle;
            _activeVowMask = vowMask & 0x0F;
            _offlineTick = 0;
            _offlineWave = 0;
            _offlineCopperSpent = 0;
            _offlineChallengeReported = false;
            _offlineNextId = 1;
            _offlineBuildings.Clear();
            _offlineEnemies.Clear();
            _offlineProjs.Clear();

            if (puzzle != null && puzzle.spec != null)
            {
                _offlineCopper = puzzle.spec.copper_budget;
                _offlineLead = puzzle.spec.lead_budget;
                _offlineMaxWaves = Mathf.Max(1, puzzle.spec.wave_count);
                _offlineCoreMaxHp = 1200;
                _offlineCoreHp = Mathf.Max(100, 1200 * Mathf.Clamp(puzzle.spec.core_hp_pct, 15, 100) / 100);
                AddOfflineBuilding("core-shard", 16, 12);
                SetStatus($"【天工残局坊】{puzzle.title} {puzzle.share_code} · 预算{_offlineCopper}铜 · 全服最低{puzzle.best_copper_spent}铜({puzzle.best_holder_name}) · 按G开波");
            }
            else
            {
                bool halfCopper = (_activeVowMask & 2) != 0;
                bool halfCore = (_activeVowMask & 4) != 0;
                _offlineCopper = halfCopper ? 130 : 260;
                _offlineLead = 120;
                _offlineMaxWaves = 3;
                _offlineCoreMaxHp = halfCore ? 600 : 1200;
                _offlineCoreHp = _offlineCoreMaxHp;
                AddOfflineBuilding("core-shard", 16, 12);
                AddOfflineBuilding("duo", 18, 12);
                SetStatus($"【试炼誓约挑战】誓约掩码 0x{_activeVowMask:X}（禁技={(_activeVowMask & 1) != 0} 极简铜={halfCopper} 脆核={halfCore}）· 0数值荣誉 · 按G开波");
            }
            EmitOfflineSnapshot();
        }

        private void ReportOfflinePuzzleOrVowClear()
        {
            int spent = Mathf.Max(20, _offlineCopperSpent);
            if (_auth == null || networkClient == null)
            {
                SetStatus($"挑战通关！本次耗铜 {spent}（登录平台服可刷新全服最低灵铜榜并生成权威分享码）");
                return;
            }
            if (_activePuzzle != null)
            {
                networkClient.PostJson<PuzzleClearRequest, PuzzleClearResponse>("/api/v1/puzzle/clear", new PuzzleClearRequest
                {
                    player_id = _auth.player_id,
                    puzzle_id = _activePuzzle.puzzle_id,
                    victory = true,
                    copper_spent = spent
                }, (ok, resp, _) =>
                {
                    if (ok && resp != null && resp.ok && resp.combat_bonus == 0)
                        SetStatus($"残局破局成功！耗铜 {spent} · 分享码 {resp.puzzle.share_code}（新纪录={resp.new_server_record} · 0刷金纯荣誉）");
                });
            }
            else if (_activeVowMask > 0)
            {
                networkClient.PostJson<VowRecordRequest, VowRecordResponse>("/api/v1/vow/record", new VowRecordRequest
                {
                    player_id = _auth.player_id,
                    map_id = "default_spirit_valley",
                    vow_mask = _activeVowMask,
                    victory = true,
                    waves_cleared = _offlineWave,
                    copper_spent = spent
                }, (ok, resp, _) =>
                {
                    if (ok && resp != null && resp.ok && resp.card != null && resp.combat_bonus == 0)
                        SetStatus($"试炼誓约达成！签发权威约战卡 {resp.card.share_code}（底纹[{resp.card.owner_card_bg_id}] 阵纹[{resp.card.owner_core_sigil_id}]）");
                });
            }
        }

        public void BuyOrPreviewFullMapSkinSet()
        {
            if (_auth == null || networkClient == null)
            {
                _activeMapSkinId = string.IsNullOrEmpty(_activeMapSkinId) ? "map_skin_spring_wealth_set" : "";
                SetStatus(string.IsNullOrEmpty(_activeMapSkinId)
                    ? "已切回经典道家Q版仙阵外观（0数值）"
                    : "离线预览「招财进宝·全图仙阵视觉套装」已启用（0数值纯换皮）");
                if (_offlineSandbox) EmitOfflineSnapshot();
                return;
            }
            _platform.OpenPurchase("map_skin_spring_wealth_set", 2800, payRes =>
            {
                if (!payRes.ok) return;
                networkClient.PostJson<StorePurchaseRequest, StorePurchaseResponse>("/api/v1/store/purchase", new StorePurchaseRequest
                {
                    player_id = _auth.player_id,
                    sku_id = "map_skin_spring_wealth_set",
                    receipt_id = payRes.receiptId
                }, (ok, resp, _) =>
                {
                    if (!ok || resp == null || !resp.ok || resp.combat_bonus != 0) return;
                    _activeMapSkinId = resp.equipped_map_skin_id;
                    SetStatus($"{resp.message} · 全队联机共享满屏招财视觉！");
                });
            });
        }

        private static readonly string[] PermanentPassVolumeCycle =
        {
            "vol1_spring_fortune", "vol2_qingcheng_artisan", "vol3_xuanshui_vein", "vol4_lihuo_furnace"
        };

        public void SwitchPermanentPassVolume()
        {
            int curIdx = System.Array.IndexOf(PermanentPassVolumeCycle, _activePassVolume);
            string nextVol = PermanentPassVolumeCycle[(curIdx + 1) % PermanentPassVolumeCycle.Length];
            if (_auth == null || networkClient == null)
            {
                _activePassVolume = nextVol;
                SetStatus($"永久游历通行证已切换至 [{nextVol}]（永不过期、旧卷进度永久保留）");
                return;
            }
            networkClient.PostJson<PassActivateRequest, PassActivateResponse>("/api/v1/pass/activate", new PassActivateRequest
            {
                player_id = _auth.player_id,
                volume_id = nextVol
            }, (ok, resp, _) =>
            {
                if (!ok || resp == null || !resp.ok || resp.expires) return;
                _activePassVolume = resp.active_pass_volume_id;
                SetStatus($"已切换永久游历通行证至 [{_activePassVolume}]（当前XP {resp.current_xp} · 绝不清零）");
            });
        }

        public void HandleTieredMonetizationAction()
        {
            if (_auth == null || networkClient == null)
            {
                SetStatus("PC/主机: 买断+房主共享DLC+四人/五行五黑包 | 小游戏: 纯自愿激励试用+12元永久免广告卡");
                return;
            }
            if (_platform.SupportsVoluntaryRewardedAd)
            {
                _platform.ShowVoluntaryRewardedAd("trial_map_skin_1match", (ok, _) =>
                {
                    if (!ok) return;
                    networkClient.PostJson<RewardedAdRequest, RewardedAdResponse>("/api/v1/ads/rewarded", new RewardedAdRequest
                    {
                        player_id = _auth.player_id,
                        placement_id = "trial_map_skin_1match"
                    }, (reqOk, resp, _) =>
                    {
                        if (reqOk && resp != null && resp.ok && resp.combat_bonus == 0)
                        {
                            _activeMapSkinId = resp.granted_trial_map_skin;
                            SetStatus($"{resp.message}（获得全图招财皮肤单局试用 · 免广告卡跳过={resp.ad_skipped_via_card}）");
                        }
                    });
                });
            }
            else
            {
                _platform.OpenPurchase("dlc_spring_jade_realm", 1800, res =>
                {
                    if (!res.ok) return;
                    networkClient.PostJson<StorePurchaseRequest, StorePurchaseResponse>("/api/v1/store/purchase", new StorePurchaseRequest
                    {
                        player_id = _auth.player_id,
                        sku_id = "dlc_spring_jade_realm",
                        receipt_id = res.receiptId
                    }, (reqOk, resp, _) =>
                    {
                        if (reqOk && resp != null && resp.ok)
                            SetStatus($"房主共享秘境 DLC 已解锁：{resp.message}（开黑全队最多 5 人均可同游玉京春节秘境）");
                    });
                });
            }
        }

        private void HandlePlaceTile(Vector2Int tile, int slot)
        {
            string block = BuildPalette[Mathf.Clamp(slot, 0, BuildPalette.Length - 1)];
            audioDirector?.PlayBuild();
            if (_offlineSandbox)
            {
                int cost = OfflineCopperCosts.TryGetValue(block, out int c) ? c : 20;
                if (_offlineCopper >= cost)
                {
                    _offlineCopper -= cost;
                    _offlineCopperSpent += cost;
                    AddOfflineBuilding(block, tile.x, tile.y);
                    EmitOfflineSnapshot();
                }
                else
                {
                    SetStatus($"灵铜不足（需要 {cost} 灵铜建造 {block}）");
                }
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage
            {
                type = "place_block",
                block_type = block,
                tile_x = tile.x,
                tile_y = tile.y
            });
        }

        private void HandleRemoveTile(Vector2Int tile)
        {
            audioDirector?.PlayUiClick();
            if (_offlineSandbox)
            {
                _offlineBuildings.RemoveAll(b => b.tile_x == tile.x && b.tile_y == tile.y && b.block_type != "core-shard");
                EmitOfflineSnapshot();
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage
            {
                type = "remove_block",
                tile_x = tile.x,
                tile_y = tile.y
            });
        }

        private void HandleDeployBlueprint()
        {
            audioDirector?.PlayBuild();
            Vector2Int origin = inputController != null ? inputController.CursorTile : new Vector2Int(13, 12);
            if (_offlineSandbox)
            {
                AddOfflineBuilding("duo", origin.x, origin.y);
                AddOfflineBuilding("duo", origin.x + 1, origin.y);
                AddOfflineBuilding("copper-wall", origin.x, origin.y + 1);
                AddOfflineBuilding("copper-wall", origin.x + 1, origin.y + 1);
                EmitOfflineSnapshot();
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage
            {
                type = "deploy_blueprint",
                blueprint_id = _activeBlueprintId,
                tile_x = origin.x,
                tile_y = origin.y
            });
        }

        private void HandleStartWave()
        {
            audioDirector?.PlayWaveStart();
            if (_offlineSandbox)
            {
                _offlineWave++;
                _offlineEnemies.Add(new EnemyDto { id = _offlineNextId++, unit_type = "dagger", sprite_key = "units/dagger", x = 3f, y = 12f, hp = 110, max_hp = 110 });
                _offlineEnemies.Add(new EnemyDto { id = _offlineNextId++, unit_type = "merui", sprite_key = "units/merui", x = 28f, y = 12f, hp = 170, max_hp = 170, armor = 3 });
                if (_offlineWave >= 2)
                {
                    _offlineEnemies.Add(new EnemyDto { id = _offlineNextId++, unit_type = "flare", sprite_key = "units/flare", x = 16f, y = 2f, hp = 105, max_hp = 105, is_flying = true });
                }
                EmitOfflineSnapshot();
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage { type = "start_wave" });
        }

        private void BuildFloorGrid()
        {
            if (artRegistry == null) return;
            Sprite grass = artRegistry.GetSprite("runtime/blocks/environment/grass1");
            Sprite stone = artRegistry.GetSprite("runtime/blocks/environment/stone1");
            Sprite oreCopper = artRegistry.GetSprite("runtime/blocks/environment/ore-copper1");
            Sprite oreLead = artRegistry.GetSprite("runtime/blocks/environment/ore-lead1");
            if (grass == null) return;

            for (int x = 0; x < 32; x++)
            {
                for (int y = 0; y < 24; y++)
                {
                    var go = new GameObject($"Tile_{x}_{y}");
                    go.transform.SetParent(_worldRoot, false);
                    go.transform.position = new Vector3(x - 16f, y - 12f, 2f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    if ((x + y) % 13 == 0 && oreCopper != null) sr.sprite = oreCopper;
                    else if ((x * 3 + y) % 17 == 0 && oreLead != null) sr.sprite = oreLead;
                    else if ((x + y) % 5 == 0 && stone != null) sr.sprite = stone;
                    else sr.sprite = grass;
                    sr.sortingOrder = -10;
                    _floorRenderers.Add(sr);
                }
            }
        }

        private void ApplyFloorTheme(string mapId, string skinId)
        {
            string key = (mapId ?? "") + "|" + (skinId ?? "");
            if (_appliedFloorThemeKey == key) return;
            _appliedFloorThemeKey = key;

            Color tint = Color.white;
            if (skinId == "map_skin_spring_wealth_set") tint = new Color(1.0f, 0.94f, 0.80f);
            else if (mapId == "jade_spring_realm") tint = new Color(0.84f, 0.96f, 0.92f);
            else if (mapId == "artisan_foundry") tint = new Color(0.95f, 0.88f, 0.78f);

            for (int i = 0; i < _floorRenderers.Count; i++)
            {
                if (_floorRenderers[i] != null) _floorRenderers[i].color = tint;
            }
        }

        private void CreateCursorMarker()
        {
            var go = new GameObject("CursorTileMarker");
            go.transform.SetParent(_worldRoot, false);
            _cursorMarkerSr = go.AddComponent<SpriteRenderer>();
            Sprite sp = vfxAndJuice != null ? vfxAndJuice.GetRingSprite() : null;
            if (sp == null && artRegistry != null) sp = artRegistry.GetSprite("design-kit/icon-blueprint");
            _cursorMarkerSr.sprite = sp;
            _cursorMarkerSr.color = new Color(0.35f, 1f, 0.72f, 0.75f);
            _cursorMarkerSr.sortingOrder = 0;
        }

        private void UpdateCursorMarker()
        {
            if (_cursorMarkerSr == null || inputController == null) return;
            Vector2Int tile = inputController.CursorTile;
            _cursorMarkerSr.transform.position = new Vector3(tile.x - 16f, tile.y - 12f, -0.05f);
            float pulse = 1.05f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);
            _cursorMarkerSr.transform.localScale = Vector3.one * pulse;
        }

        private void RenderSnapshot(BattleSnapshotDto snap)
        {
            if (snap == null || snap.type != "snapshot") return;
            _lastSnapshot = snap;
            if (!string.IsNullOrEmpty(snap.shared_map_skin_id))
                _activeMapSkinId = snap.shared_map_skin_id;

            ApplyFloorTheme(snap.map_id, _activeMapSkinId);

            if (_prevCoreHp > 0 && snap.core_hp < _prevCoreHp)
            {
                cameraController?.AddTrauma(0.26f);
                vfxAndJuice?.HitStop(0.04f, 0.12f);
                audioDirector?.PlayHit();
            }
            _prevCoreHp = snap.core_hp;

            int copper = 0, lead = 0, silicon = 0;
            if (snap.resources != null)
            {
                for (int i = 0; i < snap.resources.Length; i++)
                {
                    var r = snap.resources[i];
                    if (r.item_id == "copper") copper = r.amount;
                    else if (r.item_id == "lead") lead = r.amount;
                    else if (r.item_id == "silicon") silicon = r.amount;
                }
            }
            if (resourceBarText != null)
            {
                string hudKey = $"{snap.map_id}|{_activeMapSkinId}|{snap.wave}/{snap.max_waves}|{snap.phase}|{snap.core_hp}/{snap.core_max_hp}|{copper}|{lead}|{silicon}|{snap.synergy_triggers}";
                if (hudKey != _lastHudKey)
                {
                    _lastHudKey = hudKey;
                    string skinTag = string.IsNullOrEmpty(_activeMapSkinId) ? "经典仙阵" : "招财全图换皮(0数值)";
                    string synTag = snap.synergy_triggers > 0 ? $" · 合击x{snap.synergy_triggers}" : "";
                    resourceBarText.text = $"[{snap.map_id} · {skinTag}] 波次 {snap.wave}/{snap.max_waves} ({snap.phase}) · 仙核 {snap.core_hp}/{snap.core_max_hp} · 铜 {copper} · 铅 {lead} · 硅 {silicon}{synTag}";
                }
            }
            if (wavePreviewText != null)
            {
                string preview = string.IsNullOrEmpty(snap.next_wave_preview) ? "" : $"下波情报：{snap.next_wave_preview}";
                if (preview != _lastWavePreviewStr)
                {
                    _lastWavePreviewStr = preview;
                    wavePreviewText.text = preview;
                }
            }

            bool springWealthSkin = _activeMapSkinId == "map_skin_spring_wealth_set";
            bool encActive = snap.encounter != null && snap.encounter.active && snap.encounter.options != null && snap.encounter.options.Length > 0;
            if (encActive != _encounterModalOpen)
            {
                _encounterModalOpen = encActive;
                if (encounterPanel != null) encounterPanel.SetActive(encActive);
                if (inputController != null) inputController.ModalInputBlocked = encActive;
                if (encActive)
                {
                    Selectable firstOpt = (encounterOptionButtons != null && encounterOptionButtons.Length > 0) ? encounterOptionButtons[0] : null;
                    focusNavigator?.PushModalFocus(firstOpt, backgroundHudGroup);
                }
                else
                {
                    focusNavigator?.PopModalFocus();
                }
            }

            if (encActive)
            {
                if (encounterOptionLabels != null)
                {
                    for (int i = 0; i < encounterOptionLabels.Length; i++)
                    {
                        if (encounterOptionLabels[i] == null) continue;
                        bool hasOpt = i < snap.encounter.options.Length;
                        if (encounterOptionButtons != null && i < encounterOptionButtons.Length && encounterOptionButtons[i] != null)
                            encounterOptionButtons[i].gameObject.SetActive(hasOpt);
                        if (hasOpt)
                            encounterOptionLabels[i].text = $"[{i + 1}] {snap.encounter.options[i].title}\n{snap.encounter.options[i].description}";
                    }
                }
            }
            else if (!string.IsNullOrEmpty(snap.ai_intent_hint) && snap.ai_intent_hint != _lastAiIntentHint)
            {
                _lastAiIntentHint = snap.ai_intent_hint;
                SetStatus($"敌军动向：{snap.ai_intent_hint}");
            }
            if (!string.IsNullOrEmpty(snap.last_voice_cue) && snap.last_voice_cue != _lastPhase)
            {
                _lastPhase = snap.last_voice_cue;
                SetStatus(snap.last_voice_cue);
            }

            SyncBuildings(snap.buildings, springWealthSkin);
            SyncEnemies(snap.enemies, snap.phase == "wave");
            SyncProjectiles(snap.projectiles, springWealthSkin);
            RenderPowerBeams();
        }

        private void SyncBuildings(BuildingDto[] list, bool springWealthSkin)
        {
            _aliveScratch.Clear();
            _powerNodeBuf.Clear();
            _poweredBuf.Clear();
            Color visualTint = springWealthSkin ? new Color(1f, 0.92f, 0.72f) : Color.white;
            Sprite ringSp = vfxAndJuice != null ? vfxAndJuice.GetRingSprite() : null;

            if (list != null)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    var b = list[i];
                    _aliveScratch.Add(b.id);
                    if (!_buildingViews.TryGetValue(b.id, out var bv))
                    {
                        bv = PopOrCreateBuildingView();
                        bv.root.name = $"B_{b.block_type}_{b.id}";
                        bv.blockType = b.block_type;
                        bv.isTurret = b.block_type == "duo" || b.block_type == "scatter" || b.block_type == "arc" || b.block_type == "hail";
                        bv.isPowerNode = b.block_type == "power-node";
                        if (bv.mainSr != null && artRegistry != null)
                            bv.mainSr.sprite = artRegistry.GetSprite("runtime/" + b.sprite_key);
                        if (bv.pulseSr != null)
                        {
                            bool hasPulse = b.block_type == "regen-projector" && artRegistry != null;
                            bv.pulseSr.gameObject.SetActive(hasPulse);
                            if (hasPulse) bv.pulseSr.sprite = artRegistry.GetSprite("runtime/blocks/defense/regen-projector-glow");
                        }
                        if (bv.shieldSr != null)
                        {
                            bv.shieldSr.sprite = ringSp;
                            bv.shieldSr.gameObject.SetActive(b.block_type == "force-projector" && ringSp != null);
                            bv.shieldSr.transform.localScale = new Vector3(11f, 11f, 1f);
                        }
                        if (bv.auraSr != null)
                        {
                            bv.auraSr.sprite = ringSp;
                            bv.auraSr.transform.localScale = new Vector3(1.45f, 1.45f, 1f);
                        }
                        _buildingViews[b.id] = bv;
                        bv.worldPos = new Vector3(b.tile_x - 16f, b.tile_y - 12f, 0f);
                        bv.tf.position = bv.worldPos;
                        bv.tf.localScale = Vector3.one;
                        vfxAndJuice?.PlayBuildPop(bv.tf);
                    }

                    bv.powered = b.powered;
                    bv.worldPos = new Vector3(b.tile_x - 16f, b.tile_y - 12f, 0f);
                    bv.tf.position = bv.worldPos;
                    if (!bv.isTurret)
                        bv.tf.rotation = Quaternion.Euler(0f, 0f, -b.rotation * 90f);
                    if (bv.mainSr != null)
                        bv.mainSr.color = visualTint;
                    if (bv.pulseSr != null && bv.pulseSr.gameObject.activeSelf)
                    {
                        bv.pulseSr.color = springWealthSkin
                            ? new Color(1f, 0.78f, 0.35f, Mathf.Clamp01(b.pulse_alpha))
                            : new Color(0.55f, 1f, 0.72f, Mathf.Clamp01(b.pulse_alpha));
                    }
                    if (bv.shieldSr != null && bv.shieldSr.gameObject.activeSelf)
                    {
                        float alpha = Mathf.Clamp01(1f - b.shield_load) * 0.24f;
                        bv.shieldSr.color = new Color(0.35f, 0.85f, 1f, alpha);
                    }
                    if (bv.auraSr != null)
                    {
                        bool isCoreWithSigil = b.block_type == "core-shard" && !string.IsNullOrEmpty(_activeCoreSigilId);
                        bool hasSyn = !string.IsNullOrEmpty(b.synergy_tag);
                        bv.auraSr.gameObject.SetActive(isCoreWithSigil || hasSyn);
                        if (isCoreWithSigil)
                        {
                            bv.auraSr.transform.localScale = new Vector3(2.3f, 2.3f, 1f);
                            bv.auraSr.transform.rotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 24f);
                            bv.auraSr.color = ResolveCoreSigilColor(_activeCoreSigilId);
                        }
                        else if (hasSyn)
                        {
                            bv.auraSr.transform.localScale = new Vector3(1.45f, 1.45f, 1f);
                            bv.auraSr.transform.rotation = Quaternion.identity;
                            bv.auraSr.color = b.synergy_tag == "lihuo_forged"
                                ? new Color(1f, 0.55f, 0.15f, 0.55f)
                                : new Color(0.45f, 0.78f, 1f, 0.55f);
                        }
                    }

                    if (bv.isPowerNode) _powerNodeBuf.Add(bv);
                    if (b.powered && !bv.isPowerNode) _poweredBuf.Add(bv);
                }
            }

            _removeScratch.Clear();
            foreach (var kv in _buildingViews)
            {
                if (!_aliveScratch.Contains(kv.Key)) _removeScratch.Add(kv.Key);
            }
            for (int i = 0; i < _removeScratch.Count; i++)
            {
                int id = _removeScratch[i];
                var view = _buildingViews[id];
                _buildingViews.Remove(id);
                if (view != null && view.root != null)
                {
                    view.root.SetActive(false);
                    _buildingPool.Push(view);
                }
            }
        }

        private void RenderPowerBeams()
        {
            if (vfxAndJuice == null) return;
            vfxAndJuice.BeginFrameBeams();
            Color beamStart = new Color(0.45f, 0.92f, 1f, 0.45f);
            Color beamEnd = new Color(0.60f, 1f, 0.78f, 0.25f);
            for (int i = 0; i < _powerNodeBuf.Count; i++)
            {
                var pn = _powerNodeBuf[i];
                for (int j = 0; j < _poweredBuf.Count; j++)
                {
                    var dst = _poweredBuf[j];
                    if (Vector2.Distance(pn.worldPos, dst.worldPos) <= 4.6f)
                    {
                        vfxAndJuice.DrawPowerBeam(pn.worldPos, dst.worldPos, beamStart, beamEnd);
                    }
                }
            }
            vfxAndJuice.EndFrameBeams();
        }

        private void SyncEnemies(EnemyDto[] list, bool isWave)
        {
            _aliveScratch.Clear();
            float now = Time.unscaledTime;
            if (list != null)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    var e = list[i];
                    _aliveScratch.Add(e.id);
                    Vector3 newPos = new Vector3(e.x - 16f, e.y - 12f, e.is_flying ? -0.3f : 0f);
                    if (!_enemyViews.TryGetValue(e.id, out var ev))
                    {
                        ev = PopOrCreateEnemyView();
                        ev.root.name = $"E_{e.unit_type}_{e.id}";
                        ev.baseColor = e.is_flying ? new Color(1f, 0.96f, 0.85f) : Color.white;
                        if (ev.sr != null && artRegistry != null)
                        {
                            ev.sr.sprite = artRegistry.GetSprite("runtime/" + e.sprite_key);
                            ev.sr.color = ev.baseColor;
                            ev.sr.sortingOrder = e.is_flying ? 5 : 3;
                        }
                        if (ev.heatSr != null)
                        {
                            bool hasHeat = e.unit_type == "merui" && artRegistry != null;
                            ev.heatSr.gameObject.SetActive(hasHeat);
                            if (hasHeat) ev.heatSr.sprite = artRegistry.GetSprite("runtime/units/weapons/merui-weapon-heat");
                        }
                        ev.prevPos = newPos;
                        ev.targetPos = newPos;
                        ev.tf.position = newPos;
                        ev.lastSnapTime = now;
                        ev.lastHp = e.hp;
                        ev.maxHp = Mathf.Max(1, e.max_hp);
                        ev.hitFlashTimer = 0f;
                        _enemyViews[e.id] = ev;
                    }
                    else
                    {
                        ev.prevPos = ev.tf.position;
                        ev.targetPos = newPos;
                        ev.lastSnapTime = now;
                        if (e.hp < ev.lastHp)
                        {
                            if (vfxAndJuice != null && vfxAndJuice.CanTriggerFlash())
                                ev.hitFlashTimer = 0.08f;
                            vfxAndJuice?.SpawnBurst(newPos, new Color(1f, 0.85f, 0.4f), 3, 1.8f);
                            audioDirector?.PlayHit();
                        }
                        ev.lastHp = e.hp;
                        ev.maxHp = Mathf.Max(1, e.max_hp);
                    }

                    if (ev.hpFillSr != null && ev.hpBarGo != null)
                    {
                        bool damaged = e.hp < ev.maxHp;
                        ev.hpBarGo.SetActive(damaged);
                        if (damaged)
                        {
                            float ratio = Mathf.Clamp01(e.hp / (float)ev.maxHp);
                            ev.hpFillSr.transform.localScale = new Vector3(ratio, 1f, 1f);
                        }
                    }
                    if (ev.heatSr != null && ev.heatSr.gameObject.activeSelf)
                    {
                        ev.heatSr.color = new Color(1f, 0.55f, 0.2f, Mathf.Clamp01(e.weapon_heat));
                    }
                }
            }

            _removeScratch.Clear();
            foreach (var kv in _enemyViews)
            {
                if (!_aliveScratch.Contains(kv.Key)) _removeScratch.Add(kv.Key);
            }
            for (int i = 0; i < _removeScratch.Count; i++)
            {
                int id = _removeScratch[i];
                var ev = _enemyViews[id];
                _enemyViews.Remove(id);
                if (ev != null && ev.root != null)
                {
                    if (isWave && vfxAndJuice != null)
                    {
                        vfxAndJuice.SpawnBurst(ev.tf.position, new Color(1f, 0.45f, 0.25f), 6, 3.2f);
                        cameraController?.AddTrauma(0.10f);
                    }
                    ev.root.SetActive(false);
                    _enemyPool.Push(ev);
                }
            }
        }

        private void SyncProjectiles(ProjectileDto[] list, bool springWealthSkin)
        {
            _aliveScratch.Clear();
            float now = Time.unscaledTime;
            if (list != null)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    var p = list[i];
                    _aliveScratch.Add(p.id);
                    Vector3 newPos = new Vector3(p.x - 16f, p.y - 12f, -0.5f);
                    if (!_projViews.TryGetValue(p.id, out var pv))
                    {
                        pv = PopOrCreateProjView();
                        pv.root.name = $"P_{p.projectile_type}_{p.id}";
                        pv.prevPos = newPos;
                        pv.targetPos = newPos;
                        pv.tf.position = newPos;
                        pv.lastSnapTime = now;
                        _projViews[p.id] = pv;
                    }
                    else
                    {
                        pv.prevPos = pv.tf.position;
                        pv.targetPos = newPos;
                        pv.lastSnapTime = now;
                    }

                    if (pv.backSr != null)
                    {
                        if (pv.backKey != p.back_sprite_key && artRegistry != null)
                        {
                            pv.backKey = p.back_sprite_key;
                            pv.backSr.sprite = artRegistry.GetSprite("runtime/" + p.back_sprite_key);
                        }
                        pv.backSr.color = p.from_enemy
                            ? new Color(1f, 0.42f, 0.35f)
                            : (springWealthSkin ? new Color(1f, 0.72f, 0.2f) : new Color(0.45f, 0.72f, 1f));
                    }
                    if (pv.frontSr != null)
                    {
                        if (pv.frontKey != p.front_sprite_key && artRegistry != null)
                        {
                            pv.frontKey = p.front_sprite_key;
                            pv.frontSr.sprite = artRegistry.GetSprite("runtime/" + p.front_sprite_key);
                        }
                        pv.frontSr.color = p.from_enemy
                            ? new Color(1f, 0.85f, 0.65f)
                            : (springWealthSkin ? new Color(1f, 0.96f, 0.78f) : new Color(0.95f, 0.98f, 1f));
                    }
                    pv.tf.rotation = Quaternion.Euler(0f, 0f, p.angle_deg - 90f);
                }
            }

            _removeScratch.Clear();
            foreach (var kv in _projViews)
            {
                if (!_aliveScratch.Contains(kv.Key)) _removeScratch.Add(kv.Key);
            }
            for (int i = 0; i < _removeScratch.Count; i++)
            {
                int id = _removeScratch[i];
                var pv = _projViews[id];
                _projViews.Remove(id);
                if (pv != null && pv.root != null)
                {
                    pv.root.SetActive(false);
                    _projPool.Push(pv);
                }
            }
        }

        private BuildingView PopOrCreateBuildingView()
        {
            if (_buildingPool.Count > 0)
            {
                var reused = _buildingPool.Pop();
                reused.root.SetActive(true);
                return reused;
            }
            var go = new GameObject("BuildingView");
            go.transform.SetParent(_worldRoot, false);
            var mainSr = go.AddComponent<SpriteRenderer>();
            mainSr.sortingOrder = 1;

            var glowGo = new GameObject("PulseGlow");
            glowGo.transform.SetParent(go.transform, false);
            var pulseSr = glowGo.AddComponent<SpriteRenderer>();
            pulseSr.sortingOrder = 2;
            glowGo.SetActive(false);

            var shieldGo = new GameObject("ShieldRing");
            shieldGo.transform.SetParent(go.transform, false);
            var shieldSr = shieldGo.AddComponent<SpriteRenderer>();
            shieldSr.sortingOrder = 0;
            shieldGo.SetActive(false);

            var auraGo = new GameObject("SynergyAura");
            auraGo.transform.SetParent(go.transform, false);
            var auraSr = auraGo.AddComponent<SpriteRenderer>();
            auraSr.sortingOrder = 0;
            auraGo.SetActive(false);

            return new BuildingView
            {
                root = go,
                tf = go.transform,
                mainSr = mainSr,
                pulseSr = pulseSr,
                shieldSr = shieldSr,
                auraSr = auraSr
            };
        }

        private EnemyView PopOrCreateEnemyView()
        {
            if (_enemyPool.Count > 0)
            {
                var reused = _enemyPool.Pop();
                reused.root.SetActive(true);
                return reused;
            }
            var go = new GameObject("EnemyView");
            go.transform.SetParent(_worldRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 3;

            var heatGo = new GameObject("WeaponHeat");
            heatGo.transform.SetParent(go.transform, false);
            var heatSr = heatGo.AddComponent<SpriteRenderer>();
            heatSr.sortingOrder = 4;
            heatGo.SetActive(false);

            var hpBarGo = new GameObject("HpBar");
            hpBarGo.transform.SetParent(go.transform, false);
            hpBarGo.transform.localPosition = new Vector3(0f, 0.55f, -0.1f);
            var hpFillGo = new GameObject("Fill");
            hpFillGo.transform.SetParent(hpBarGo.transform, false);
            var hpFillSr = hpFillGo.AddComponent<SpriteRenderer>();
            hpFillSr.sprite = vfxAndJuice != null ? vfxAndJuice.GetPixelSprite() : null;
            hpFillSr.color = new Color(0.95f, 0.28f, 0.24f, 0.92f);
            hpFillSr.sortingOrder = 6;
            hpFillGo.transform.localScale = Vector3.one;
            hpBarGo.transform.localScale = new Vector3(0.8f, 0.10f, 1f);
            hpBarGo.SetActive(false);

            return new EnemyView
            {
                root = go,
                tf = go.transform,
                sr = sr,
                heatSr = heatSr,
                hpFillSr = hpFillSr,
                hpBarGo = hpBarGo
            };
        }

        private ProjView PopOrCreateProjView()
        {
            if (_projPool.Count > 0)
            {
                var reused = _projPool.Pop();
                reused.root.SetActive(true);
                return reused;
            }
            var go = new GameObject("ProjView");
            go.transform.SetParent(_worldRoot, false);

            var backGo = new GameObject("Back");
            backGo.transform.SetParent(go.transform, false);
            var backSr = backGo.AddComponent<SpriteRenderer>();
            backSr.sortingOrder = 5;

            var frontGo = new GameObject("Front");
            frontGo.transform.SetParent(go.transform, false);
            var frontSr = frontGo.AddComponent<SpriteRenderer>();
            frontSr.sortingOrder = 6;

            return new ProjView
            {
                root = go,
                tf = go.transform,
                backSr = backSr,
                frontSr = frontSr
            };
        }

        private static Color ResolveCoreSigilColor(string sigilId)
        {
            switch (sigilId)
            {
                case "sigil_taiji_fortune": return new Color(1f, 0.78f, 0.22f, 0.72f);
                case "sigil_qingcheng_star": return new Color(0.42f, 0.90f, 0.72f, 0.72f);
                case "sigil_xuanshui_lotus": return new Color(0.36f, 0.76f, 1f, 0.72f);
                case "sigil_lihuo_vermilion": return new Color(1f, 0.42f, 0.20f, 0.72f);
                default: return new Color(1f, 0.88f, 0.55f, 0.55f);
            }
        }

        private void UpdateResonanceBanner(PartyStateResponse resp)
        {
            if (resp != null && resp.members != null)
            {
                for (int i = 0; i < resp.members.Length; i++)
                {
                    if (string.IsNullOrEmpty(_activeCoreSigilId) && !string.IsNullOrEmpty(resp.members[i].core_sigil_id))
                        _activeCoreSigilId = resp.members[i].core_sigil_id;
                    if (string.IsNullOrEmpty(_activeCardBgId) && !string.IsNullOrEmpty(resp.members[i].card_bg_id))
                        _activeCardBgId = resp.members[i].card_bg_id;
                }
            }
            if (resonanceBannerText == null || resp == null) return;
            string dlcNote = (resp.shared_dlc_ids != null && resp.shared_dlc_ids.Length > 0)
                ? $" · 房主共享秘境DLC: {string.Join(",", resp.shared_dlc_ids)}"
                : "";
            string showcaseNote = (!string.IsNullOrEmpty(_activeCoreSigilId) || !string.IsNullOrEmpty(_activeCardBgId))
                ? $" · 阵纹[{_activeCoreSigilId}] 底纹[{_activeCardBgId}]"
                : "";
            if (!string.IsNullOrEmpty(resp.shared_map_skin_id) || !string.IsNullOrEmpty(resp.shared_theme_id))
            {
                resonanceBannerText.text = $"全队视觉共享生效: 主题[{resp.shared_theme_id}] 全图套装[{resp.shared_map_skin_id}]{showcaseNote}{dlcNote}（0 数值）";
            }
            else
            {
                resonanceBannerText.text = $"队伍视觉共享：任意队友装备招财全图套装/房主题或DLC即可全队共享体验{showcaseNote}{dlcNote}（0 数值）";
            }
        }

        private void SetStatus(string msg)
        {
            if (statusBannerText != null) statusBannerText.text = msg;
            Debug.Log("[TiangongGameApp] " + msg);
        }
    }
}
