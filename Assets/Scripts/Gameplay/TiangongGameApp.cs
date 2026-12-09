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

        [Header("Bound HUD References")]
        public Text statusBannerText;
        public Text resourceBarText;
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

        private IPlatformService _platform;
        private AuthLoginResponse _auth;
        private PartyStateResponse _party;
        private BattleSnapshotDto _lastSnapshot;
        private string _activePassVolume = "vol1_spring_fortune";
        private string _activeMapSkinId = "";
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

        private Transform _worldRoot;
        private readonly Dictionary<int, GameObject> _buildingViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _enemyViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _projViews = new Dictionary<int, GameObject>();

        private static readonly string[] BuildPalette =
        {
            "duo", "mechanical-drill", "conveyor", "copper-wall", "regen-projector", "force-projector"
        };

        private static readonly Dictionary<string, string> BlockSpriteMap = new Dictionary<string, string>
        {
            { "core-shard", "blocks/storage/core-shard" },
            { "mechanical-drill", "blocks/drills/mechanical-drill" },
            { "conveyor", "blocks/distribution/conveyor-0-0" },
            { "copper-wall", "blocks/walls/copper-wall" },
            { "duo", "blocks/turrets/duo" },
            { "regen-projector", "blocks/defense/regen-projector" },
            { "force-projector", "blocks/defense/force-projector" }
        };

        private void Start()
        {
            if (artRegistry == null)
                artRegistry = Resources.Load<TiangongArtRegistry>("TiangongArtRegistry");
            if (artRegistry != null)
                artRegistry.RebuildIndex();

            _platform = PlatformServiceFactory.Create();
            _worldRoot = new GameObject("TiangongBattlefield").transform;
            BuildFloorGrid();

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
            }

            WireButtons();
            BeginPlatformLogin();
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.Q)) CastSkill1();
            if (UnityEngine.Input.GetKeyDown(KeyCode.E)) CastSkill2();
            if (UnityEngine.Input.GetKeyDown(KeyCode.F)) CastPartyFirework();
            if (UnityEngine.Input.GetKeyDown(KeyCode.R)) ReconnectCoopBattle();
            if (UnityEngine.Input.GetKeyDown(KeyCode.Tab)) CycleFreeLoadoutPreset();
            if (UnityEngine.Input.GetKeyDown(KeyCode.V)) ToggleEndlessAndAffix();
            if (_lastSnapshot != null && _lastSnapshot.encounter != null && _lastSnapshot.encounter.active)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1)) ChooseEncounterOption(0);
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2)) ChooseEncounterOption(1);
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3)) ChooseEncounterOption(2);
                else if (UnityEngine.Input.GetKeyDown(KeyCode.T)) RerollEncounter();
                else if (UnityEngine.Input.GetKeyDown(KeyCode.X)) SkipEncounter();
            }

            if (!_offlineSandbox) return;
            _offlineSimAccum += Time.deltaTime;
            while (_offlineSimAccum >= 0.05f)
            {
                _offlineSimAccum -= 0.05f;
                StepOfflineSandbox(0.05f);
            }
        }

        private void WireButtons()
        {
            if (createPartyButton != null) createPartyButton.onClick.AddListener(CreateCoopParty);
            if (startBattleButton != null) startBattleButton.onClick.AddListener(StartCoopBattle);
            if (soloQuickPlayButton != null) soloQuickPlayButton.onClick.AddListener(StartOfflineQuickPlay);
            if (quickMatchButton != null) quickMatchButton.onClick.AddListener(QuickMatchBackfill);
            if (fairStoreButton != null) fairStoreButton.onClick.AddListener(BuyOrPreviewFullMapSkinSet);
            if (seriesBundleButton != null) seriesBundleButton.onClick.AddListener(BuySeriesCompleteBundle);
            if (passVolumeSwitchButton != null) passVolumeSwitchButton.onClick.AddListener(SwitchPermanentPassVolume);
            if (voluntaryAdOrDlcButton != null) voluntaryAdOrDlcButton.onClick.AddListener(HandleTieredMonetizationAction);
            if (deployBlueprintButton != null) deployBlueprintButton.onClick.AddListener(HandleDeployBlueprint);
            if (startWaveButton != null) startWaveButton.onClick.AddListener(HandleStartWave);
            if (castSkill1Button != null) castSkill1Button.onClick.AddListener(CastSkill1);
            if (castSkill2Button != null) castSkill2Button.onClick.AddListener(CastSkill2);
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
                    if (b.block_type != "duo") continue;
                    float dx = target.x - b.tile_x;
                    float dy = target.y - b.tile_y;
                    _offlineProjs.Add(new ProjectileDto
                    {
                        id = _offlineNextId++,
                        projectile_type = "bullet",
                        front_sprite_key = "effects/bullet",
                        back_sprite_key = "effects/bullet-back",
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

            if (_offlineTick % 2 == 0) EmitOfflineSnapshot();
        }

        private void EmitOfflineSnapshot()
        {
            RenderSnapshot(new BattleSnapshotDto
            {
                type = "snapshot",
                room_id = "offline_sandbox",
                map_id = "default_spirit_valley",
                tick = _offlineTick,
                phase = _offlineEnemies.Count > 0 ? "wave" : "prep",
                wave = _offlineWave,
                max_waves = 5,
                core_hp = _offlineCoreHp,
                core_max_hp = 1200,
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
            Vector2Int tile = inputController != null ? inputController.CursorTile : new Vector2Int(16, 12);
            if (_offlineSandbox)
            {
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
                    receipt_id = payRes.receiptId
                }, (ok, resp, _) =>
                {
                    if (ok && resp != null && resp.ok && resp.combat_bonus == 0)
                        SetStatus($"自选匣直购成功！已精准入柜 {resp.granted_skus?.Length ?? 0} 件纯外观（0抽卡/0数值）");
                });
            });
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
            if (_offlineSandbox)
            {
                if (_offlineCopper >= 20)
                {
                    _offlineCopper -= 20;
                    AddOfflineBuilding(block, tile.x, tile.y);
                    EmitOfflineSnapshot();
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
            if (_offlineSandbox)
            {
                _offlineWave++;
                _offlineEnemies.Add(new EnemyDto { id = _offlineNextId++, unit_type = "dagger", sprite_key = "units/dagger", x = 3f, y = 12f, hp = 90, max_hp = 90 });
                _offlineEnemies.Add(new EnemyDto { id = _offlineNextId++, unit_type = "merui", sprite_key = "units/merui", x = 28f, y = 12f, hp = 140, max_hp = 140 });
                EmitOfflineSnapshot();
                return;
            }
            networkClient?.SendBattleMessage(new BattleClientMessage { type = "start_wave" });
        }

        private void BuildFloorGrid()
        {
            if (artRegistry == null) return;
            Sprite grass = artRegistry.GetSprite("runtime/blocks/environment/grass1");
            Sprite ore = artRegistry.GetSprite("runtime/blocks/environment/ore-copper1");
            if (grass == null) return;

            for (int x = 0; x < 32; x += 2)
            {
                for (int y = 0; y < 24; y += 2)
                {
                    var go = new GameObject($"Tile_{x}_{y}");
                    go.transform.SetParent(_worldRoot, false);
                    go.transform.position = new Vector3(x - 16f, y - 12f, 2f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ((x + y) % 8 == 0 && ore != null) ? ore : grass;
                    sr.sortingOrder = -10;
                }
            }
        }

        private void RenderSnapshot(BattleSnapshotDto snap)
        {
            if (snap == null || snap.type != "snapshot") return;
            _lastSnapshot = snap;
            if (!string.IsNullOrEmpty(snap.shared_map_skin_id))
                _activeMapSkinId = snap.shared_map_skin_id;

            int copper = 0, lead = 0, silicon = 0;
            if (snap.resources != null)
            {
                foreach (var r in snap.resources)
                {
                    if (r.item_id == "copper") copper = r.amount;
                    else if (r.item_id == "lead") lead = r.amount;
                    else if (r.item_id == "silicon") silicon = r.amount;
                }
            }
            if (resourceBarText != null)
            {
                string skinTag = string.IsNullOrEmpty(_activeMapSkinId) ? "经典仙阵" : "招财全图换皮(0数值)";
                resourceBarText.text = $"[{snap.map_id} · {skinTag}] 波次 {snap.wave}/{snap.max_waves} ({snap.phase}) · 仙核 {snap.core_hp}/{snap.core_max_hp} · 灵铜 {copper} · 仙铅 {lead} · 灵硅 {silicon}";
            }

            bool springWealthSkin = _activeMapSkinId == "map_skin_spring_wealth_set";
            if (snap.encounter != null && snap.encounter.active && snap.encounter.options != null && snap.encounter.options.Length > 0)
            {
                var labels = new List<string>(snap.encounter.options.Length);
                for (int i = 0; i < snap.encounter.options.Length; i++)
                    labels.Add($"[{i + 1}]{snap.encounter.options[i].title}");
                SetStatus($"波次奇遇：{string.Join(" ", labels)} | T重随(剩{snap.encounter.rerolls_left}) | X跳过(+{snap.encounter.skip_copper_bonus}铜/{snap.encounter.skip_lead_bonus}铅)");
            }
            else if (!string.IsNullOrEmpty(snap.ai_intent_hint) && snap.ai_intent_hint != _lastAiIntentHint)
            {
                _lastAiIntentHint = snap.ai_intent_hint;
                SetStatus($"敌军动向：{snap.ai_intent_hint}");
            }
            SyncBuildings(snap.buildings, springWealthSkin);
            SyncEnemies(snap.enemies);
            SyncProjectiles(snap.projectiles, springWealthSkin);
        }

        private void SyncBuildings(BuildingDto[] list, bool springWealthSkin)
        {
            var alive = new HashSet<int>();
            Color visualTint = springWealthSkin ? new Color(1f, 0.92f, 0.72f) : Color.white;
            if (list != null)
            {
                foreach (var b in list)
                {
                    alive.Add(b.id);
                    if (!_buildingViews.TryGetValue(b.id, out var go))
                    {
                        go = new GameObject($"B_{b.block_type}_{b.id}");
                        go.transform.SetParent(_worldRoot, false);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = artRegistry != null ? artRegistry.GetSprite("runtime/" + b.sprite_key) : null;
                        sr.sortingOrder = 1;

                        if (b.block_type == "regen-projector" && artRegistry != null)
                        {
                            var glow = new GameObject("PulseGlow");
                            glow.transform.SetParent(go.transform, false);
                            var gsr = glow.AddComponent<SpriteRenderer>();
                            gsr.sprite = artRegistry.GetSprite("runtime/blocks/defense/regen-projector-glow");
                            gsr.sortingOrder = 2;
                        }
                        _buildingViews[b.id] = go;
                    }
                    go.transform.position = new Vector3(b.tile_x - 16f, b.tile_y - 12f, 0f);
                    var mainSr = go.GetComponent<SpriteRenderer>();
                    if (mainSr != null) mainSr.color = visualTint;

                    var pulseTf = go.transform.Find("PulseGlow");
                    if (pulseTf != null)
                    {
                        var gsr = pulseTf.GetComponent<SpriteRenderer>();
                        if (gsr != null)
                            gsr.color = springWealthSkin
                                ? new Color(1f, 0.78f, 0.35f, Mathf.Clamp01(b.pulse_alpha))
                                : new Color(0.55f, 1f, 0.72f, Mathf.Clamp01(b.pulse_alpha));
                    }
                }
            }
            CleanupStale(_buildingViews, alive);
        }

        private void SyncEnemies(EnemyDto[] list)
        {
            var alive = new HashSet<int>();
            if (list != null)
            {
                foreach (var e in list)
                {
                    alive.Add(e.id);
                    if (!_enemyViews.TryGetValue(e.id, out var go))
                    {
                        go = new GameObject($"E_{e.unit_type}_{e.id}");
                        go.transform.SetParent(_worldRoot, false);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = artRegistry != null ? artRegistry.GetSprite("runtime/" + e.sprite_key) : null;
                        sr.sortingOrder = 3;

                        if (e.unit_type == "merui" && artRegistry != null)
                        {
                            var heat = new GameObject("WeaponHeat");
                            heat.transform.SetParent(go.transform, false);
                            var hsr = heat.AddComponent<SpriteRenderer>();
                            hsr.sprite = artRegistry.GetSprite("runtime/units/weapons/merui-weapon-heat");
                            hsr.sortingOrder = 4;
                        }
                        _enemyViews[e.id] = go;
                    }
                    go.transform.position = new Vector3(e.x - 16f, e.y - 12f, 0f);
                    var heatTf = go.transform.Find("WeaponHeat");
                    if (heatTf != null)
                    {
                        var hsr = heatTf.GetComponent<SpriteRenderer>();
                        if (hsr != null) hsr.color = new Color(1f, 0.55f, 0.2f, Mathf.Clamp01(e.weapon_heat));
                    }
                }
            }
            CleanupStale(_enemyViews, alive);
        }

        private void SyncProjectiles(ProjectileDto[] list, bool springWealthSkin)
        {
            var alive = new HashSet<int>();
            if (list != null)
            {
                foreach (var p in list)
                {
                    alive.Add(p.id);
                    if (!_projViews.TryGetValue(p.id, out var go))
                    {
                        go = new GameObject($"P_{p.projectile_type}_{p.id}");
                        go.transform.SetParent(_worldRoot, false);

                        var backGo = new GameObject("Back");
                        backGo.transform.SetParent(go.transform, false);
                        var bsr = backGo.AddComponent<SpriteRenderer>();
                        bsr.sprite = artRegistry != null ? artRegistry.GetSprite("runtime/" + p.back_sprite_key) : null;
                        bsr.color = p.from_enemy
                            ? new Color(1f, 0.42f, 0.35f)
                            : (springWealthSkin ? new Color(1f, 0.72f, 0.2f) : new Color(0.45f, 0.72f, 1f));
                        bsr.sortingOrder = 5;

                        var frontGo = new GameObject("Front");
                        frontGo.transform.SetParent(go.transform, false);
                        var fsr = frontGo.AddComponent<SpriteRenderer>();
                        fsr.sprite = artRegistry != null ? artRegistry.GetSprite("runtime/" + p.front_sprite_key) : null;
                        fsr.color = p.from_enemy
                            ? new Color(1f, 0.85f, 0.65f)
                            : (springWealthSkin ? new Color(1f, 0.96f, 0.78f) : new Color(0.95f, 0.98f, 1f));
                        fsr.sortingOrder = 6;

                        _projViews[p.id] = go;
                    }
                    go.transform.position = new Vector3(p.x - 16f, p.y - 12f, -0.5f);
                    go.transform.rotation = Quaternion.Euler(0f, 0f, p.angle_deg - 90f);
                }
            }
            CleanupStale(_projViews, alive);
        }

        private static void CleanupStale(Dictionary<int, GameObject> pool, HashSet<int> alive)
        {
            var toRemove = new List<int>();
            foreach (var kv in pool)
            {
                if (!alive.Contains(kv.Key))
                {
                    if (kv.Value != null) Destroy(kv.Value);
                    toRemove.Add(kv.Key);
                }
            }
            foreach (int id in toRemove) pool.Remove(id);
        }

        private void UpdateResonanceBanner(PartyStateResponse resp)
        {
            if (resonanceBannerText == null || resp == null) return;
            string dlcNote = (resp.shared_dlc_ids != null && resp.shared_dlc_ids.Length > 0)
                ? $" · 房主共享秘境DLC: {string.Join(",", resp.shared_dlc_ids)}"
                : "";
            if (!string.IsNullOrEmpty(resp.shared_map_skin_id) || !string.IsNullOrEmpty(resp.shared_theme_id))
            {
                resonanceBannerText.text = $"全队视觉共享生效: 主题[{resp.shared_theme_id}] 全图套装[{resp.shared_map_skin_id}]{dlcNote}（0 数值）";
            }
            else
            {
                resonanceBannerText.text = $"队伍视觉共享：任意队友装备招财全图套装/房主题或DLC即可全队共享体验{dlcNote}（0 数值）";
            }
        }

        private void SetStatus(string msg)
        {
            if (statusBannerText != null) statusBannerText.text = msg;
            Debug.Log("[TiangongGameApp] " + msg);
        }
    }
}
