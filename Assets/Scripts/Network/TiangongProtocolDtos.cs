using System;

namespace Tiangong.Network
{
    // All DTOs strictly use flat fields and typed arrays for Unity JsonUtility compatibility.

    [Serializable]
    public class AuthLoginRequest
    {
        public string channel;
        public string platform_tier;
        public string external_user_id;
        public string nickname;
        public string auth_ticket;
    }

    [Serializable]
    public class AuthLoginResponse
    {
        public bool ok;
        public string player_id;
        public string session_token;
        public string nickname;
        public string platform_tier;
        public int spirit_jade;
        public int pass_xp;
        public string active_pass_volume_id;
        public bool owns_ad_free_card;
        public string equipped_skin_id;
        public string equipped_map_skin_id;
        public string equipped_room_theme_id;
        public string[] owned_skus;
        public string[] achievements;
    }

    [Serializable]
    public class CloudSaveRequest
    {
        public string player_id;
        public int expected_revision;
        public string payload_json;
    }

    [Serializable]
    public class CloudSaveResponse
    {
        public bool ok;
        public string player_id;
        public int revision;
        public string payload_json;
        public string error;
    }

    [Serializable]
    public class FairPlayPolicyResponse
    {
        public bool ok;
        public bool stamina_gate;
        public bool daily_chore_chain;
        public bool fomo_login_penalty;
        public bool power_leaderboard;
        public bool pay_to_win;
        public bool gacha_enabled;
        public bool forced_interstitial_ads;
        public bool pass_expires;
        public int max_combat_bonus_allowed;
        public string summary;
    }

    [Serializable]
    public class StoreItemDto
    {
        public string sku_id;
        public string name;
        public string category; // dlc | coop_4pack | ad_free_card | map_skin_set | skin | vfx_skin | banner | mvp_pose | frame | title | bubble | emote_pack | room_theme | bundle | permanent_pass
        public string platform_tier; // pc_console | minigame_web | all
        public int price_cents;
        public int spirit_jade_price;
        public int combat_bonus; // HARD INVARIANT: ALWAYS 0
        public bool is_gacha;    // HARD INVARIANT: ALWAYS false
        public bool expires;     // HARD INVARIANT: ALWAYS false
        public bool shares_visual_with_party;
        public bool shares_dlc_access_with_party;
        public int bundle_seats;
        public string map_id;
        public string pass_volume_id;
        public string icon_key;
        public string description;
    }

    [Serializable]
    public class StoreCatalogResponse
    {
        public bool ok;
        public string platform_tier;
        public bool fairplay_verified;
        public int max_combat_bonus;
        public StoreItemDto[] items;
    }

    [Serializable]
    public class StorePurchaseRequest
    {
        public string player_id;
        public string sku_id;
        public string receipt_id;
        public string gift_to_player_id;
    }

    [Serializable]
    public class StorePurchaseResponse
    {
        public bool ok;
        public string sku_id;
        public int combat_bonus;
        public bool owns_ad_free_card;
        public string equipped_map_skin_id;
        public string equipped_room_theme_id;
        public string active_pass_volume_id;
        public string message;
        public string error;
        public string[] owned_skus;
    }

    [Serializable]
    public class CosmeticsEquipRequest
    {
        public string player_id;
        public string skin_id;
        public string map_skin_id;
        public string room_theme_id;
    }

    [Serializable]
    public class CosmeticsEquipResponse
    {
        public bool ok;
        public string equipped_skin_id;
        public string equipped_map_skin_id;
        public string equipped_room_theme_id;
        public int combat_bonus;
    }

    [Serializable]
    public class RewardedAdRequest
    {
        public string player_id;
        public string placement_id;
    }

    [Serializable]
    public class RewardedAdResponse
    {
        public bool ok;
        public bool ad_skipped_via_card;
        public string placement_id;
        public int bonus_spirit_jade;
        public int bonus_pass_xp;
        public string granted_trial_map_skin;
        public bool granted_extra_reroll;
        public int combat_bonus;
        public string message;
    }

    [Serializable]
    public class PassTierDto
    {
        public int tier;
        public int required_xp;
        public string reward_sku_id;
        public string reward_name;
        public int combat_bonus;
        public bool unlocked;
        public bool claimed;
    }

    [Serializable]
    public class PassStatusResponse
    {
        public bool ok;
        public string volume_id;
        public string title;
        public bool owned;
        public bool expires; // Always false: permanent pass
        public int current_xp;
        public PassTierDto[] tiers;
    }

    [Serializable]
    public class PassVolumeDto
    {
        public string volume_id;
        public string title;
        public string sku_id;
        public bool owned;
        public bool active;
        public bool expires;
        public int current_xp;
        public string description;
        public PassTierDto[] tiers;
    }

    [Serializable]
    public class PassVolumesResponse
    {
        public bool ok;
        public string active_pass_volume_id;
        public bool any_volume_expires;
        public PassVolumeDto[] volumes;
    }

    [Serializable]
    public class PassActivateRequest
    {
        public string player_id;
        public string volume_id;
    }

    [Serializable]
    public class PassActivateResponse
    {
        public bool ok;
        public string active_pass_volume_id;
        public int current_xp;
        public bool expires;
    }

    [Serializable]
    public class PartyMemberDto
    {
        public string player_id;
        public string nickname;
        public string skin_id;
        public string map_skin_id;
        public string room_theme_id;
        public bool ready;
        public int combat_bonus;
    }

    [Serializable]
    public class PartyActionRequest
    {
        public string player_id;
        public string room_code;
        public string mode;
        public string map_id;
        public int max_waves;
        public string[] affixes;
        public bool ready;
    }

    [Serializable]
    public class PartyStateResponse
    {
        public bool ok;
        public string room_id;
        public string room_code;
        public string mode;
        public string map_id;
        public int max_waves;
        public string status;
        public string shared_theme_id;
        public string shared_theme_provider;
        public string shared_map_skin_id;
        public string shared_map_skin_provider;
        public int shared_theme_combat_bonus; // Always 0
        public string[] shared_dlc_ids;
        public string[] affixes;
        public PartyMemberDto[] members;
        public string battle_ws_url;
        public string join_ticket;
        public string error;
    }

    // Battle Server flat DTOs (exact match to server-battle/internal/protocol/protocol.go)
    [Serializable]
    public class BattleClientMessage
    {
        public string type;
        public int seq;
        public float x;
        public float y;
        public int tile_x;
        public int tile_y;
        public string block_type;
        public int rotation;
        public string blueprint_id;
        public string choice_id;
        public string emote_id;
        public long client_ms;
    }

    [Serializable] public class ResourceEntryDto { public string item_id; public int amount; }
    [Serializable] public class BattlePlayerDto { public string player_id; public string nickname; public string skin_id; public bool online; public float x; public float y; public int built_count; public int kills_assist; public int combat_bonus; }
    [Serializable] public class BuildingDto { public int id; public string block_type; public string sprite_key; public int tile_x; public int tile_y; public int rotation; public int hp; public int max_hp; public bool powered; public float pulse_alpha; public float shield_load; public string owner_id; }
    [Serializable] public class EnemyDto { public int id; public string unit_type; public string sprite_key; public float x; public float y; public int hp; public int max_hp; public float weapon_heat; public bool is_boss; }
    [Serializable] public class ProjectileDto { public int id; public string projectile_type; public string front_sprite_key; public string back_sprite_key; public float x; public float y; public float angle_deg; public bool from_enemy; }
    [Serializable] public class EncounterOptionDto { public string id; public string title; public string description; public string icon_key; }
    [Serializable] public class EncounterStateDto { public bool active; public int rerolls_left; public int skip_copper_bonus; public int skip_lead_bonus; public EncounterOptionDto[] options; }
    [Serializable] public class EmoteBroadcastDto { public string player_id; public string nickname; public string emote_id; public int tick; }
    [Serializable] public class PlayerSettlementDto { public string player_id; public string nickname; public int built_count; public int kills_assist; public int pass_xp_earned; public int spirit_jade; }
    [Serializable] public class SettlementSummaryDto { public bool settled; public bool victory; public int waves_cleared; public int enemies_slain; public int duration_sec; public string map_id; public string shared_theme_id; public string shared_map_skin_id; public PlayerSettlementDto[] players; }

    [Serializable]
    public class BattleSnapshotDto
    {
        public string type;
        public string room_id;
        public string room_code;
        public string map_id;
        public int tick;
        public string phase;
        public int wave;
        public int max_waves;
        public bool endless;
        public int grid_width;
        public int grid_height;
        public int core_hp;
        public int core_max_hp;
        public string shared_theme_id;
        public string shared_map_skin_id;
        public int combat_bonus;
        public long server_ms;
        public long echo_client_ms;
        public string error_message;
        public string[] affixes;
        public string[] active_buffs;
        public ResourceEntryDto[] resources;
        public BattlePlayerDto[] players;
        public BuildingDto[] buildings;
        public EnemyDto[] enemies;
        public ProjectileDto[] projectiles;
        public EncounterStateDto encounter;
        public EmoteBroadcastDto last_emote;
        public SettlementSummaryDto settlement;
    }
}
