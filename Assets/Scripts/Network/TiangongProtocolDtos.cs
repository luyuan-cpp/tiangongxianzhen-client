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
        public bool light_card_active;
        public long light_card_remaining_sec;
        public string equipped_skin_id;
        public string equipped_map_skin_id;
        public string equipped_room_theme_id;
        public string equipped_core_sigil_id;
        public string equipped_card_bg_id;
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
        public bool giftable;
        public int bundle_seats;
        public int perk_duration_days;
        public int vault_slot_delta;
        public int max_purchases;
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
        public bool iap_enabled;
        public bool fairplay_verified;
        public int max_combat_bonus;
        public StoreItemDto[] items;
    }

    [Serializable]
    public class StorePurchaseRequest
    {
        public string player_id;
        public string sku_id;
        public string payment_method; // "" | "rmb" | "spirit_jade"
        public string channel;
        public string receipt_id;
        public string receipt_sig;
        public string gift_to_player_id;
    }

    [Serializable]
    public class StorePurchaseResponse
    {
        public bool ok;
        public bool duplicate;
        public string sku_id;
        public string gift_id;
        public int combat_bonus;
        public int spirit_jade;
        public bool owns_ad_free_card;
        public bool light_card_active;
        public long light_card_remaining_sec;
        public string equipped_map_skin_id;
        public string equipped_room_theme_id;
        public string equipped_core_sigil_id;
        public string equipped_card_bg_id;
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
        public string core_sigil_id;
        public string card_bg_id;
    }

    [Serializable]
    public class CosmeticsEquipResponse
    {
        public bool ok;
        public string equipped_skin_id;
        public string equipped_map_skin_id;
        public string equipped_room_theme_id;
        public string equipped_core_sigil_id;
        public string equipped_card_bg_id;
        public int combat_bonus;
    }

    [Serializable]
    public class RewardedAdRequest
    {
        public string player_id;
        public string placement_id;
        public string target_sku_id;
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
        public int weekly_used;
        public int weekly_cap;
        public int combat_bonus;
        public string message;
    }

    [Serializable]
    public class PassTierDto
    {
        public int tier;
        public int required_xp;
        public int free_reward_jade;
        public string free_reward_name;
        public string reward_sku_id;
        public string reward_name;
        public int combat_bonus;
        public bool unlocked;
        public bool free_claimed;
        public bool premium_claimed;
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
        public string core_sigil_id;
        public string card_bg_id;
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
        public int vow_mask;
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
    public class BlueprintBlockDto
    {
        public int dx;
        public int dy;
        public string block_type;
        public int rotation;
    }

    [Serializable]
    public class CheerBroadcastDto
    {
        public string player_id;
        public string nickname;
        public string cheer_id;
        public int tick;
    }

    [Serializable]
    public class BattleClientMessage
    {
        public string type;
        public int seq;
        public float x;
        public float y;
        public int tile_x;
        public int tile_y;
        public int end_tile_x;
        public int end_tile_y;
        public string block_type;
        public int rotation;
        public string blueprint_id;
        public string blueprint_seal_id;
        public BlueprintBlockDto[] custom_blocks;
        public string skill_id;
        public string choice_id;
        public string emote_id;
        public string cheer_id;
        public long client_ms;
    }

    [Serializable] public class ResourceEntryDto { public string item_id; public int amount; }
    [Serializable] public class BattlePlayerDto { public string player_id; public string nickname; public string skin_id; public string turret_vfx_id; public string build_beam_id; public string voice_pack_id; public string blueprint_seal_id; public bool is_friend_pass; public bool online; public bool is_bot; public string bot_persona; public float x; public float y; public int built_count; public int kills_assist; public string skill_1_id; public float skill_1_cd; public string skill_2_id; public float skill_2_cd; public string seal_id; public int resonance_triggers; public int combat_bonus; }
    [Serializable] public class BuildingDto { public int id; public string block_type; public string sprite_key; public int tile_x; public int tile_y; public int rotation; public int hp; public int max_hp; public bool powered; public string synergy_tag; public float pulse_alpha; public float shield_load; public string owner_id; public string owner_vfx_id; public string owner_seal_id; }
    [Serializable] public class EnemyDto { public int id; public string unit_type; public string sprite_key; public float x; public float y; public int hp; public int max_hp; public int armor; public bool is_flying; public float weapon_heat; public bool is_boss; }
    [Serializable] public class ProjectileDto { public int id; public string projectile_type; public string front_sprite_key; public string back_sprite_key; public float x; public float y; public float angle_deg; public bool from_enemy; public string owner_vfx_id; }
    [Serializable] public class EncounterOptionDto { public string id; public string title; public string description; public string icon_key; }
    [Serializable] public class EncounterStateDto { public bool active; public int rerolls_left; public int skip_copper_bonus; public int skip_lead_bonus; public EncounterOptionDto[] options; }
    [Serializable] public class EmoteBroadcastDto { public string player_id; public string nickname; public string emote_id; public int tick; }
    [Serializable] public class PlayerSettlementDto { public string player_id; public string nickname; public int built_count; public int kills_assist; public int pass_xp_earned; public int spirit_jade; }
    [Serializable] public class SettlementSummaryDto { public bool settled; public bool victory; public int waves_cleared; public int enemies_slain; public int duration_sec; public string map_id; public int vow_mask; public string puzzle_id; public int copper_spent; public int synergy_triggers; public string shared_theme_id; public string shared_map_skin_id; public PlayerSettlementDto[] players; }

    [Serializable]
    public class BattleSnapshotDto
    {
        public string type;
        public string room_id;
        public string room_code;
        public string mode;
        public string map_id;
        public int weekly_affix_id;
        public int season_id;
        public int vow_mask;
        public string puzzle_id;
        public int spectator_count;
        public int synergy_triggers;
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
        public string last_skill_event;
        public string last_firework_by;
        public string last_voice_cue;
        public string next_wave_preview;
        public string ai_persona;
        public string ai_tactic;
        public string ai_intent_hint;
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
        public CheerBroadcastDto last_cheer;
        public SettlementSummaryDto settlement;
    }

    // Xuanming-inspired rotation, 4-week rollover pool, 7 free loadouts, backfill matchmaking & 8.5x series bundle DTOs
    [Serializable] public class WeeklyWuxingAffixDto { public int id; public string element; public string name; public string positive_effect; public string challenge_twist; public string recommended_build; public long week_start_ms; public long next_rotate_ms; }
    [Serializable] public class SeasonThemeDto { public int season_id; public string name; public string honor_title; public string badge_key; public string focus; }
    [Serializable] public class ActiveSeasonInfoDto { public int season_term; public int cycle_index; public int active_season_id; public SeasonThemeDto theme; public long term_start_ms; public long term_end_ms; public int max_points; }
    [Serializable] public class RolloverPoolDto { public long week_start_ms; public int pool_cap; public int used; }
    [Serializable] public class SeasonHonorViewDto { public int season_id; public string name; public string honor_title; public string badge_key; public bool unlocked; public bool is_active; public int retro_progress; public int max_points; }

    [Serializable]
    public class RotationStatusResponse
    {
        public bool ok;
        public WeeklyWuxingAffixDto weekly_affix;
        public ActiveSeasonInfoDto season;
        public int season_points;
        public int retro_target_season_id;
        public RolloverPoolDto rollover_pool;
        public int rollover_remaining;
        public int combat_bonus;
        public SeasonHonorViewDto[] honors;
    }

    [Serializable] public class CommanderSkillDefDto { public string skill_id; public string name; public int cooldown_sec; public string description; public int combat_bonus; }
    [Serializable] public class ArraySealDefDto { public string seal_id; public string name; public string resonance_skill_id; public string effect_desc; public string resonance_desc; public int combat_bonus; }
    [Serializable] public class BuildLoadoutPresetDto { public int slot; public string name; public string skill_1_id; public string skill_2_id; public string seal_id; public string blueprint_id; }

    [Serializable]
    public class LoadoutListResponse
    {
        public bool ok;
        public int active_slot;
        public int max_free_slots;
        public int max_total_slots;
        public int combat_bonus;
        public CommanderSkillDefDto[] free_skills;
        public ArraySealDefDto[] free_seals;
        public BuildLoadoutPresetDto[] saved_presets;
    }

    [Serializable] public class MatchEnqueueRequest { public string player_id; public string room_code; public int target_team_size; }
    [Serializable] public class MatchTicketDto { public string player_id; public string unit_id; public string state; public int target_team_size; public string room_id; public string room_code; public string battle_ws_url; public string join_ticket; }
    [Serializable] public class MatchStatusResponse { public bool ok; public MatchTicketDto ticket; }

    [Serializable]
    public class SeriesBundleQuoteResponse
    {
        public bool ok;
        public string series_id;
        public string name;
        public int discount_bps;
        public string[] missing_skus;
        public int original_price_cents;
        public int discount_price_cents;
        public int combat_bonus;
        public bool complete;
    }

    [Serializable]
    public class BuySeriesBundleRequest
    {
        public string player_id;
        public string series_id;
        public int expected_price_cents;
        public string channel;
        public string receipt_id;
        public string receipt_sig;
    }

    [Serializable]
    public class BuySeriesBundleResponse
    {
        public bool ok;
        public string series_id;
        public string[] granted_skus;
        public int paid_cents;
        public int combat_bonus;
        public string[] owned_skus;
    }

    [Serializable]
    public class FireworkClaimRequest
    {
        public string player_id;
    }

    [Serializable]
    public class FireworkClaimResponse
    {
        public bool ok;
        public int granted_jade;
        public int weekly_used;
        public int weekly_cap;
        public bool cap_reached;
        public int combat_bonus;
    }

    [Serializable]
    public class LoadoutEquipRequest
    {
        public string player_id;
        public int slot;
    }

    [Serializable]
    public class LoadoutEquipResponse
    {
        public bool ok;
        public int active_slot;
        public BuildLoadoutPresetDto preset;
    }

    // Zero-chore Light Card, Cosmetic Trials, Dual-Track Pass Claim, Scheduled/Choose-One Offers & Multi-Series Bundles
    [Serializable]
    public class PassClaimRequest
    {
        public string player_id;
        public string volume_id;
        public int tier;
        public string track; // free | premium | both
    }

    [Serializable]
    public class PassClaimResponse
    {
        public bool ok;
        public string volume_id;
        public string track;
        public bool owned;
        public bool expires;
        public int current_xp;
        public int claimed_count;
        public int granted_jade;
        public string[] granted_skus;
        public int combat_bonus;
        public PassTierDto[] tiers;
    }

    [Serializable]
    public class LightCardStatusResponse
    {
        public bool ok;
        public bool active;
        public long expires_at_ms;
        public long remaining_sec;
        public int max_stack_days;
        public int weekly_trial_quota;
        public int weekly_trial_remaining;
        public int bonus_vault_slots;
        public int max_total_loadout_slots;
        public bool daily_login_chore; // Always false
        public int combat_bonus;       // Always 0
        public string summary;
    }

    [Serializable]
    public class CosmeticTrialRequest
    {
        public string player_id;
        public string sku_id;
    }

    [Serializable]
    public class CosmeticTrialResponse
    {
        public bool ok;
        public string trial_map_skin_id;
        public string source;
        public bool permanent_granted; // Always false
        public int light_card_trials_left;
        public int combat_bonus;
        public string message;
    }

    [Serializable]
    public class FestivalOfferDto
    {
        public string offer_id;
        public string name;
        public string description;
        public string grant_mode; // all | choose_one
        public int price_cents;
        public int original_price_cents;
        public int lifetime_limit;
        public int bought_count;
        public int remaining_limit;
        public long start_time_ms;
        public long end_time_ms;
        public string[] candidate_skus;
        public int combat_bonus; // Always 0
        public bool is_gacha;    // Always false
    }

    [Serializable]
    public class StoreOffersResponse
    {
        public bool ok;
        public bool iap_enabled;
        public long server_time_ms;
        public FestivalOfferDto[] offers;
    }

    [Serializable]
    public class BuyOfferRequest
    {
        public string player_id;
        public string offer_id;
        public string chosen_sku_id;
        public int expected_price_cents;
        public string channel;
        public string receipt_id;
        public string receipt_sig;
    }

    [Serializable]
    public class BuyOfferResponse
    {
        public bool ok;
        public bool duplicate;
        public string offer_id;
        public string[] granted_skus;
        public int paid_cents;
        public int combat_bonus;
        public string[] owned_skus;
    }

    [Serializable]
    public class SeriesBundlesListResponse
    {
        public bool ok;
        public int combat_bonus;
        public SeriesBundleQuoteResponse[] series;
    }

    // Payment Audit Ledger, Tactical Puzzle Workshop (#TGZ:) & Self-Imposed Trial Vows (#TGV:) DTOs
    [Serializable]
    public class PaymentAuditRecordDto
    {
        public string receipt_id;
        public string channel;
        public string player_id;
        public string recipient_id;
        public string target_kind;
        public string target_id;
        public string[] granted_skus;
        public int amount_cents;
        public string gift_id;
        public string status; // settled | refunded
        public long created_at_ms;
        public long refunded_at_ms;
    }

    [Serializable]
    public class PaymentAuditListResponse
    {
        public bool ok;
        public PaymentAuditRecordDto[] records;
    }

    [Serializable]
    public class PuzzleSpecDto
    {
        public int copper_budget;
        public int lead_budget;
        public int wave_count;
        public int core_hp_pct;
        public int enemy_count;
        public int vow_mask;
        public string map_id;
    }

    [Serializable]
    public class PuzzleViewDto
    {
        public string puzzle_id;
        public string author_id;
        public string author_nickname;
        public string author_card_bg_id;
        public string title;
        public string hint;
        public string state;
        public int spec_revision;
        public PuzzleSpecDto spec;
        public int verified_copper_spent;
        public int best_copper_spent;
        public string best_holder_name;
        public int attempt_count;
        public int clear_count;
        public int like_count;
        public string share_code;
        public bool player_cleared;
        public bool player_liked;
        public int player_best_copper;
        public int combat_bonus; // Always 0
    }

    [Serializable]
    public class PuzzleListResponse
    {
        public bool ok;
        public string tab;
        public int total_cleared;
        public int total_author_likes;
        public string honor_title;
        public int combat_bonus;
        public PuzzleViewDto[] puzzles;
    }

    [Serializable]
    public class PuzzleClearRequest
    {
        public string player_id;
        public string puzzle_id;
        public bool victory;
        public int copper_spent;
    }

    [Serializable]
    public class PuzzleClearResponse
    {
        public bool ok;
        public bool new_server_record;
        public int granted_jade; // Always 0 (anti-farming)
        public int combat_bonus; // Always 0
        public PuzzleViewDto puzzle;
    }

    [Serializable]
    public class TrialVowDefDto
    {
        public int bit;
        public string name;
        public string description;
        public int combat_bonus; // Always 0
    }

    [Serializable]
    public class VowChallengeCardDto
    {
        public string card_id;
        public string share_code;
        public string owner_id;
        public string owner_nickname;
        public string owner_card_bg_id;
        public string owner_core_sigil_id;
        public string map_id;
        public int vow_mask;
        public int vow_count;
        public int waves_cleared;
        public int copper_spent;
        public long created_at_ms;
        public int combat_bonus; // Always 0
    }

    [Serializable]
    public class VowStatusResponse
    {
        public bool ok;
        public int best_vow_mask;
        public int best_vow_count;
        public int best_vow_copper_spent;
        public int combat_bonus;
        public TrialVowDefDto[] vows;
        public VowChallengeCardDto[] share_cards;
    }

    [Serializable]
    public class VowRecordRequest
    {
        public string player_id;
        public string map_id;
        public int vow_mask;
        public bool victory;
        public int waves_cleared;
        public int copper_spent;
    }

    [Serializable]
    public class VowRecordResponse
    {
        public bool ok;
        public bool new_best;
        public int granted_jade; // Always 0
        public int combat_bonus; // Always 0
        public VowChallengeCardDto card;
    }
}
