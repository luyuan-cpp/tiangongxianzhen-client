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
    /// Main client coordinator connecting IPlatformService, Platform Server (lobby/fair-store/pass/cloudsave),
    /// Standalone Go Battle Server (WSS/WS 20Hz co-op simulation), and 2D Sprite rendering (including all 19 repaired combat textures).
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
        public Text resonanceBannerText;
        public Text fairStoreText;
        public Button createPartyButton;
        public Button startBattleButton;
        public Button fairStoreButton;
        public Button voluntaryAdOrDlcButton;

        private IPlatformService _platform;
        private AuthLoginResponse _auth;
        private PartyStateResponse _party;
        private BattleSnapshotDto _lastSnapshot;

        private Transform _worldRoot;
        private readonly Dictionary<int, GameObject> _buildingViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _enemyViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _projViews = new Dictionary<int, GameObject>();

        private static readonly string[] BuildPalette =
        {
            "duo", "mechanical-drill", "conveyor", "copper-wall", "regen-projector", "force-projector"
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
                networkClient.OnBattleConnected += () => SetStatus("已连接独立多人实时战斗服（WSS/WS · 20Hz）");
                networkClient.OnBattleDisconnected += reason => SetStatus($"战斗服连接断开({reason})，可通过重连票据一键恢复");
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

        private void WireButtons()
        {
            if (createPartyButton != null) createPartyButton.onClick.AddListener(CreateCoopParty);
            if (startBattleButton != null) startBattleButton.onClick.AddListener(StartCoopBattle);
            if (fairStoreButton != null) fairStoreButton.onClick.AddListener(LoadFairStoreCatalog);
            if (voluntaryAdOrDlcButton != null) voluntaryAdOrDlcButton.onClick.AddListener(HandleTieredMonetizationAction);
        }

        private void BeginPlatformLogin()
        {
            _platform.Login(authRes =>
            {
                SetStatus($"[{_platform.TierWireName}/{_platform.ChannelWireName}] 登录平台服中...");
                if (networkClient == null) return;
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
                        SetStatus($"离线预览模式（平台服未启动: {err}）· 已加载 {artRegistry?.Count ?? 0} 张高清道家Q版美术");
                        return;
                    }
                    _auth = resp;
                    _platform.HasPermanentAdFreeCard = resp.owns_ad_free_card;
                    SetStatus($"欢迎 {resp.nickname} · 灵玉 {resp.spirit_jade} · 永不过期通行证XP {resp.pass_xp} · 0数值公平环境");
                    LoadFairStoreCatalog();
                });
            });
        }

        public void CreateCoopParty()
        {
            if (_auth == null || networkClient == null) return;
            networkClient.PostJson<PartyActionRequest, PartyStateResponse>("/api/v1/party/create", new PartyActionRequest
            {
                player_id = _auth.player_id,
                mode = "standard",
                max_waves = 5,
                affixes = new[] { "rich_veins" }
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
                room_code = _party.room_code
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
                // Client-side zero Pay-to-Win hard guard
                int verifiedCount = 0;
                foreach (var item in resp.items)
                {
                    if (item.combat_bonus != 0 || item.is_gacha || item.expires)
                    {
                        Debug.LogError($"[FairPlay] Blocked non-compliant SKU {item.sku_id}");
                        return;
                    }
                    verifiedCount++;
                }
                if (fairStoreText != null)
                {
                    fairStoreText.text = $"良心商城已核验 {verifiedCount} 项（0数值/0抽卡/战令永不过期 · 当前端: {_platform.TierWireName}）";
                }
            });
        }

        public void HandleTieredMonetizationAction()
        {
            if (_auth == null || networkClient == null) return;
            if (_platform.SupportsVoluntaryRewardedAd)
            {
                _platform.ShowVoluntaryRewardedAd("post_wave_bonus", (ok, _) =>
                {
                    if (!ok) return;
                    networkClient.PostJson<RewardedAdRequest, RewardedAdResponse>("/api/v1/ads/rewarded", new RewardedAdRequest
                    {
                        player_id = _auth.player_id,
                        placement_id = "post_wave_bonus"
                    }, (reqOk, resp, _) =>
                    {
                        if (reqOk && resp != null && resp.ok)
                            SetStatus($"{resp.message} (+{resp.bonus_spirit_jade} 灵玉, 免广告卡跳过={resp.ad_skipped_via_card})");
                    });
                });
            }
            else
            {
                _platform.OpenPurchase("dlc_spring_jade_realm", 1800, res =>
                {
                    if (res.ok) SetStatus($"PC/主机内容扩展包验证通过: {res.message}");
                });
            }
        }

        private void HandlePlaceTile(Vector2Int tile, int slot)
        {
            string block = BuildPalette[Mathf.Clamp(slot, 0, BuildPalette.Length - 1)];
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
            networkClient?.SendBattleMessage(new BattleClientMessage
            {
                type = "remove_block",
                tile_x = tile.x,
                tile_y = tile.y
            });
        }

        private void HandleDeployBlueprint()
        {
            if (inputController == null) return;
            networkClient?.SendBattleMessage(new BattleClientMessage
            {
                type = "deploy_blueprint",
                blueprint_id = "twin_duo_bunker",
                tile_x = inputController.CursorTile.x,
                tile_y = inputController.CursorTile.y
            });
        }

        private void HandleStartWave()
        {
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
                resourceBarText.text = $"波次 {snap.wave}/{snap.max_waves} ({snap.phase}) · 仙核 {snap.core_hp}/{snap.core_max_hp} · 灵铜 {copper} · 仙铅 {lead} · 灵硅 {silicon}";
            }

            SyncBuildings(snap.buildings);
            SyncEnemies(snap.enemies);
            SyncProjectiles(snap.projectiles);
        }

        private void SyncBuildings(BuildingDto[] list)
        {
            var alive = new HashSet<int>();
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

                        // Attach repaired regen-projector-glow overlay for regen-projector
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
                    var pulseTf = go.transform.Find("PulseGlow");
                    if (pulseTf != null)
                    {
                        var gsr = pulseTf.GetComponent<SpriteRenderer>();
                        if (gsr != null) gsr.color = new Color(0.55f, 1f, 0.72f, Mathf.Clamp01(b.pulse_alpha));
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

                        // Attach repaired merui-weapon-heat.png glow layer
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

        private void SyncProjectiles(ProjectileDto[] list)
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

                        // Dual-layer front + back rendering for all 8 repaired projectile classes
                        var backGo = new GameObject("Back");
                        backGo.transform.SetParent(go.transform, false);
                        var bsr = backGo.AddComponent<SpriteRenderer>();
                        bsr.sprite = artRegistry != null ? artRegistry.GetSprite("runtime/" + p.back_sprite_key) : null;
                        bsr.color = p.from_enemy ? new Color(1f, 0.42f, 0.35f) : new Color(0.45f, 0.72f, 1f);
                        bsr.sortingOrder = 5;

                        var frontGo = new GameObject("Front");
                        frontGo.transform.SetParent(go.transform, false);
                        var fsr = frontGo.AddComponent<SpriteRenderer>();
                        fsr.sprite = artRegistry != null ? artRegistry.GetSprite("runtime/" + p.front_sprite_key) : null;
                        fsr.color = p.from_enemy ? new Color(1f, 0.85f, 0.65f) : new Color(0.95f, 0.98f, 1f);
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
            if (!string.IsNullOrEmpty(resp.shared_theme_id))
            {
                resonanceBannerText.text = $"春节招财房视觉共鸣生效: {resp.shared_theme_id}（由 {resp.shared_theme_provider} 共享 · 0 数值纯氛围）";
            }
            else
            {
                resonanceBannerText.text = "队伍视觉共鸣：任意队友装备春节招财房皮肤即可全队共享（0 数值加成）";
            }
        }

        private void SetStatus(string msg)
        {
            if (statusBannerText != null) statusBannerText.text = msg;
            Debug.Log("[TiangongGameApp] " + msg);
        }
    }
}
