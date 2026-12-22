use crate::common::CensusScope;
use crate::common::CensusWriter;
use crate::common::Costume;
use crate::common::FormattedText;
use crate::common::Universe;
use crate::common::ai::DirectionWeights;
use crate::content::BonusLoot;
use crate::content::ContentModule;
use crate::content::CriticalLoot;
use crate::content::Formation;
use crate::content::KillableSolar;
use crate::content::ScriptSegment;
use crate::content::ShipClasses;
use crate::content::SolarFormation;
use crate::content::VoiceProperties;
use crate::content::bases::BaseInfo;
use crate::content::bases::GenericScripts;
use crate::content::bases::News;
use crate::content::encounters::EncounterText;
use crate::content::personalities::Pilots;
use crate::content::players::ContentPlayerStats;
use crate::content::random_missions::Empathy;
use crate::content::random_missions::FactionNames;
use crate::content::random_missions::FactionProperties;
use crate::content::random_missions::MissionDifficulty;
use crate::content::random_missions::NameRange;
use crate::content::random_missions::VignetteDecisionTree;
use crate::content::space::VoiceLines;
use crate::content::systems::SystemInfo;
use crate::content::systems::SystemPaths;
use crate::server::AttackSubtarget;
use crate::server::AttackTarget;
use crate::server::ConnectionType;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiPersonalityJobSettings;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static CONTENT_CENSUS_PATH_TABLE_KEYS: RefCell<Vec<String>> = RefCell::new(vec!["shortest_path".to_string(), "legal_path".to_string(), "illegal_path".to_string()]);
}

pub struct ContentCensus;

impl ContentCensus {
    fn with_path_table_keys<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        CONTENT_CENSUS_PATH_TABLE_KEYS.with(f)
    }
    pub fn write_formatted_text(census: &Rc<CensusWriter>, key: &str, text: &Rc<FormattedText>) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer_value(Some("strid"), text.string_id.get());

        let mut buffer = vec![0u8; (text.get_flattened_size() + 16) as usize];
        let length = buffer.len() as u32;
        let size = text.flatten(&mut buffer, length);
        let mut hex = String::new();
        for byte_index in 0..size {
            let digits = format!("{:02x}", buffer[byte_index as usize]);
            hex += &digits;
        }
        census.text(Some("flattened"), Some(&hex));
    }
    pub fn write_vignette_tree(census: &Rc<CensusWriter>) {
        let generator = ContentModule::current().vignette_generator.borrow().clone();
        let tree = generator.and_then(|generator| {
            (generator as Rc<dyn Any>)
                .downcast::<VignetteDecisionTree>()
                .ok()
        });
        let _scope = CensusScope::new(census.clone(), "vignette_tree");
        census.flag(Some("present"), tree.is_some());
        let Some(tree) = tree else {
            return;
        };

        census.flag(Some("built"), tree.built.get());
        census.hex(Some("root"), tree.root.get());
        {
            let _leaves = CensusScope::new(census.clone(), "leaf");
            let leaves = tree.leaves.borrow();
            census.integer(Some("count"), leaves.len() as i64);
            for (leaf_index, leaf) in leaves.iter().enumerate() {
                let key = format!("[{}]", leaf_index);
                census.hex(Some(&key), *leaf);
            }
        }

        let write_text = |key: &str, text: &Rc<dyn EncounterText>| {
            let text = text.encounter_text_base();
            let _element = CensusScope::new(census.clone(), key);
            census.integer_value(Some("strid"), text.string_id.get());
            Self::write_formatted_text(census, "text", &text.text);
            let parameters = text.parameters.borrow();
            census.integer(Some("params"), parameters.len() as i64);
            for (parameter_index, parameter) in parameters.iter().enumerate() {
                let name = format!("param[{}]", parameter_index);
                census.integer(Some(&name), *parameter as i64);
            }
        };

        let nodes = tree.nodes.borrow();
        census.integer(Some("node_count"), nodes.len() as i64);
        for (key, node) in nodes.iter() {
            let _element = CensusScope::new(census.clone(), &format!("node 0x{:08x}", key));
            census.hex(Some("nickname"), node.nickname.get().id);
            census.hex(Some("id"), node.id.get());
            {
                let ids = node.parents.borrow();
                let _list = CensusScope::new(census.clone(), "parent");
                census.integer(Some("count"), ids.len() as i64);
                for (id_index, id) in ids.iter().enumerate() {
                    let key = format!("[{}]", id_index);
                    census.hex(Some(&key), *id);
                }
            }
            {
                let children = node.children.borrow();
                let _list = CensusScope::new(census.clone(), "child");
                census.integer(Some("count"), children.len() as i64);
                for (child_index, child) in children.iter().enumerate() {
                    let key = format!("[{}]", child_index);
                    census.hex(Some(&key), *child);
                }
            }
            census.flag(Some("implemented"), node.implemented.get());
            {
                let ranges = node.ranges.ranges.borrow();
                let _list = CensusScope::new(census.clone(), "range");
                census.integer(Some("count"), ranges.len() as i64);
                for (index, range) in ranges.iter().enumerate() {
                    let _item = CensusScope::new(census.clone(), &format!("[{}]", index));
                    census.real(Some("low"), range.low);
                    census.real(Some("high"), range.high);
                }
            }

            let data = &node.data;
            let _data_scope = CensusScope::new(census.clone(), "data");
            census.real(Some("weight"), data.weight.get());
            {
                let offer_texts = data.offer_texts.borrow();
                let _list = CensusScope::new(census.clone(), "offer_text");
                census.integer(Some("count"), offer_texts.len() as i64);
                for (offer_text_index, offer) in offer_texts.iter().enumerate() {
                    let _item =
                        CensusScope::new(census.clone(), &format!("[{}]", offer_text_index));
                    census.flag(Some("append"), offer.append_mode.get());
                    let lines = offer.lines.borrow();
                    census.integer(Some("lines"), lines.len() as i64);
                    for (line_index, line) in lines.iter().enumerate() {
                        let _line_scope =
                            CensusScope::new(census.clone(), &format!("line[{}]", line_index));
                        census.integer_value(Some("strid"), line.string_id.get());
                        census.integer(Some("number"), line.grammatical_number.get() as i64);
                        let parameters = line.parameters.borrow();
                        census.integer(Some("params"), parameters.len() as i64);
                        for (parameter_index, parameter) in parameters.iter().enumerate() {
                            let key = format!("param[{}]", parameter_index);
                            census.integer(Some(&key), *parameter as i64);
                        }
                    }
                }
            }
            {
                let objective_texts = data.objective_texts.base.borrow();
                let _list = CensusScope::new(census.clone(), "objective_text");
                census.integer(Some("count"), objective_texts.len() as i64);
                for (kind, text) in objective_texts.iter() {
                    let key = format!("[{}]", *kind as i32);
                    write_text(&key, text);
                }
            }
            write_text("failure_text", &data.failure_text);
            write_text("reward_text", &data.reward_text);
            census.real(Some("difficulty.low"), data.difficulty.get().low);
            census.real(Some("difficulty.high"), data.difficulty.get().high);
            {
                let groups = data.offer_groups.base.borrow();
                let _list = CensusScope::new(census.clone(), "offer_group");
                census.integer(Some("count"), groups.len() as i64);
                for (offer_group_index, group) in groups.iter().enumerate() {
                    let key = format!("[{}]", offer_group_index);
                    census.hex(Some(&key), group.value);
                }
            }
            {
                let groups = data.hostile_groups.base.borrow();
                let _list = CensusScope::new(census.clone(), "hostile_group");
                census.integer(Some("count"), groups.len() as i64);
                for (hostile_group_index, group) in groups.iter().enumerate() {
                    let key = format!("[{}]", hostile_group_index);
                    census.hex(Some(&key), group.value);
                }
            }
            {
                let sequence = data.comm_sequence.borrow();
                let _list = CensusScope::new(census.clone(), "comm_sequence");
                census.integer(Some("count"), sequence.len() as i64);
                for (comm_sequence_index, comm) in sequence.iter().enumerate() {
                    let _item =
                        CensusScope::new(census.clone(), &format!("[{}]", comm_sequence_index));
                    census.integer(Some("event"), comm.event.get() as i64);
                    census.integer(Some("receiver"), comm.audience.get() as i64);
                    census.real(Some("min_delay"), comm.min_delay.get());
                    census.real(Some("max_delay"), comm.max_delay.get());
                    let lines = comm.lines.borrow();
                    census.integer(Some("lines"), lines.len() as i64);
                    for (line_index, line) in lines.iter().enumerate() {
                        let _line_scope =
                            CensusScope::new(census.clone(), &format!("line[{}]", line_index));
                        census.integer(Some("id"), line.0 as i32 as i64);
                        census.text(Some("text"), Some(&line.1));
                    }
                }
            }
            census.hex(Some("zone_types"), data.zone_types.get().0);
        }
    }
    pub fn write(census: &Rc<CensusWriter>) {
        Self::write_voices_section(census);

        census.section(Some("content.empathy"));
        Empathy::census(census);

        Self::write_formation_section(census);
        Self::write_pilot_section(census);
        Self::write_npc_section(census);
        Self::write_faction_section(census);
        Self::write_ship_class_section(census);
        Self::write_loot_section(census);
        Self::write_script_section(census);
        Self::write_rank_section(census);

        census.section(Some("content.news"));
        News::census(census);

        Self::write_mission_base_section(census);
        Self::write_system_section(census);
        Self::write_vignette_section(census);
    }
    #[cfg(feature = "testing")]
    pub fn write_sections(census: &Rc<CensusWriter>, sections: &[&str]) {
        for section in sections {
            match *section {
                "voice" => Self::write_voices_section(census),
                "empathy" => {
                    census.section(Some("content.empathy"));
                    Empathy::census(census);
                }
                "formation" => Self::write_formation_section(census),
                "pilot" => Self::write_pilot_section(census),
                "npc" => Self::write_npc_section(census),
                "faction" => Self::write_faction_section(census),
                "ship_class" => Self::write_ship_class_section(census),
                "loot" => Self::write_loot_section(census),
                "generic_script" => Self::write_script_section(census),
                "rank" => Self::write_rank_section(census),
                "news" => {
                    census.section(Some("content.news"));
                    News::census(census);
                }
                "mbase" => Self::write_mission_base_section(census),
                "system" => Self::write_system_section(census),
                "vignette" => Self::write_vignette_section(census),
                other => panic!("Unknown content census section {other}."),
            }
        }
    }
    fn write_id_list(census: &Rc<CensusWriter>, key: &str, ids: &[u32]) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), ids.len() as i64);
        for (index, id) in ids.iter().enumerate() {
            let name = format!("[{}]", index);
            census.hex(Some(&name), *id);
        }
    }
    fn bits(switches: &[bool]) -> u32 {
        let mut bits = 0u32;
        for (bit, switch) in switches.iter().enumerate() {
            bits |= if *switch { 1u32 << bit } else { 0 };
        }
        bits
    }
    fn write_direction_weights(census: &Rc<CensusWriter>, key: &str, weights: DirectionWeights) {
        Self::write_reals(
            census,
            key,
            &[weights.left, weights.right, weights.up, weights.down],
            4,
        );
    }
    fn write_reals(census: &Rc<CensusWriter>, key: &str, values: &[f32], count: i32) {
        for value_index in 0..count {
            let name = format!("{}[{}]", key, value_index);
            census.real(Some(&name), values[value_index as usize]);
        }
    }
    fn write_costume(census: &Rc<CensusWriter>, key: &str, costume: &Costume) {
        let _scope = CensusScope::new(census.clone(), key);
        census.hex(Some("head"), costume.head);
        census.hex(Some("body"), costume.body);
        census.hex(Some("left_hand"), costume.left_hand);
        census.hex(Some("right_hand"), costume.right_hand);
        census.integer(Some("accessories"), costume.accessory_count() as i64);
        let accessories = costume.accessories();
        let mut accessory_index = 0;
        while accessory_index < costume.accessory_count()
            && accessory_index < Costume::MAX_ACCESSORIES
        {
            let name = format!("accessory[{}]", accessory_index);
            census.hex(Some(&name), accessories[accessory_index as usize]);
            accessory_index += 1;
        }
    }
    fn write_personality(census: &Rc<CensusWriter>, personality: &Rc<ShipAiPersonality>) {
        {
            let evade_dodge = &personality.evade_dodge;
            let _scope = CensusScope::new(census.clone(), "evade_dodge");
            census.real(
                Some("evade_activate_range"),
                evade_dodge.evade_activate_range.get(),
            );
            Self::write_reals(
                census,
                "evade_dodge_style_weight",
                &evade_dodge.evade_dodge_style_weight.borrow(),
                4,
            );
            census.real(
                Some("evade_dodge_cone_angle"),
                evade_dodge.evade_dodge_cone_angle.get(),
            );
            census.real(
                Some("evade_dodge_cone_angle_variance_percent"),
                evade_dodge.evade_dodge_cone_angle_variance_percent.get(),
            );
            census.real(
                Some("evade_dodge_waggle_axis_cone_angle"),
                evade_dodge.evade_dodge_waggle_axis_cone_angle.get(),
            );
            census.real(
                Some("evade_dodge_roll_angle"),
                evade_dodge.evade_dodge_roll_angle.get(),
            );
            census.real(
                Some("evade_dodge_interval_time"),
                evade_dodge.evade_dodge_interval_time.get(),
            );
            census.real(
                Some("evade_dodge_interval_time_variance_percent"),
                evade_dodge.evade_dodge_interval_time_variance_percent.get(),
            );
            census.real(
                Some("evade_dodge_distance"),
                evade_dodge.evade_dodge_distance.get(),
            );
            census.real(Some("evade_dodge_time"), evade_dodge.evade_dodge_time.get());
            census.real(
                Some("evade_dodge_slide_throttle"),
                evade_dodge.evade_dodge_slide_throttle.get(),
            );
            census.real(
                Some("evade_dodge_turn_throttle"),
                evade_dodge.evade_dodge_turn_throttle.get(),
            );
            census.real(
                Some("evade_dodge_corkscrew_turn_throttle"),
                evade_dodge.evade_dodge_corkscrew_turn_throttle.get(),
            );
            census.real(
                Some("evade_dodge_corkscrew_roll_throttle"),
                evade_dodge.evade_dodge_corkscrew_roll_throttle.get(),
            );
            census.flag(
                Some("evade_dodge_corkscrew_roll_flip_direction"),
                evade_dodge.evade_dodge_corkscrew_roll_flip_direction.get(),
            );
            Self::write_direction_weights(
                census,
                "evade_dodge_direction_weight",
                evade_dodge.evade_dodge_direction_weight.get(),
            );
        }
        {
            let evade_break = &personality.evade_break;
            let _scope = CensusScope::new(census.clone(), "evade_break");
            census.real(Some("evade_break_time"), evade_break.evade_break_time.get());
            census.real(
                Some("evade_break_interval_time"),
                evade_break.evade_break_interval_time.get(),
            );
            census.real(
                Some("evade_break_afterburner_delay"),
                evade_break.evade_break_afterburner_delay.get(),
            );
            census.real(
                Some("evade_break_afterburner_delay_variance_percent"),
                evade_break
                    .evade_break_afterburner_delay_variance_percent
                    .get(),
            );
            Self::write_direction_weights(
                census,
                "evade_break_direction_weight",
                evade_break.evade_break_direction_weight.get(),
            );
            census.real(
                Some("evade_break_roll_throttle"),
                evade_break.evade_break_roll_throttle.get(),
            );
            census.real(
                Some("evade_break_turn_throttle"),
                evade_break.evade_break_turn_throttle.get(),
            );
            Self::write_reals(
                census,
                "evade_break_style_weight",
                &evade_break.evade_break_style_weight.borrow(),
                3,
            );
            census.real(
                Some("evade_break_attempt_reverse_time"),
                evade_break.evade_break_attempt_reverse_time.get(),
            );
            census.real(
                Some("evade_break_reverse_distance"),
                evade_break.evade_break_reverse_distance.get(),
            );
        }
        {
            let buzz_head_toward = &personality.buzz_head_toward;
            let _scope = CensusScope::new(census.clone(), "buzz_head_toward");
            census.real(
                Some("buzz_max_time_to_head_away"),
                buzz_head_toward.buzz_max_time_to_head_away.get(),
            );
            Self::write_reals(
                census,
                "buzz_head_toward_style_weight",
                &buzz_head_toward.buzz_head_toward_style_weight.borrow(),
                3,
            );
            census.real(
                Some("buzz_min_distance_to_head_toward"),
                buzz_head_toward.buzz_min_distance_to_head_toward.get(),
            );
            census.real(
                Some("buzz_min_distance_to_head_toward_variance_percent"),
                buzz_head_toward
                    .buzz_min_distance_to_head_toward_variance_percent
                    .get(),
            );
            census.real(
                Some("buzz_head_toward_engine_throttle"),
                buzz_head_toward.buzz_head_toward_engine_throttle.get(),
            );
            census.real(
                Some("buzz_head_toward_turn_throttle"),
                buzz_head_toward.buzz_head_toward_turn_throttle.get(),
            );
            census.real(
                Some("buzz_head_toward_roll_throttle"),
                buzz_head_toward.buzz_head_toward_roll_throttle.get(),
            );
            census.flag(
                Some("buzz_head_toward_roll_flip_direction"),
                buzz_head_toward.buzz_head_toward_roll_flip_direction.get(),
            );
            Self::write_direction_weights(
                census,
                "buzz_dodge_direction_weight",
                buzz_head_toward.buzz_dodge_direction_weight.get(),
            );
            census.real(
                Some("buzz_dodge_turn_throttle"),
                buzz_head_toward.buzz_dodge_turn_throttle.get(),
            );
            census.real(
                Some("buzz_dodge_cone_angle"),
                buzz_head_toward.buzz_dodge_cone_angle.get(),
            );
            census.real(
                Some("buzz_dodge_cone_angle_variance_percent"),
                buzz_head_toward
                    .buzz_dodge_cone_angle_variance_percent
                    .get(),
            );
            census.real(
                Some("buzz_dodge_waggle_axis_cone_angle"),
                buzz_head_toward.buzz_dodge_waggle_axis_cone_angle.get(),
            );
            census.real(
                Some("buzz_dodge_roll_angle"),
                buzz_head_toward.buzz_dodge_roll_angle.get(),
            );
            census.real(
                Some("buzz_dodge_interval_time"),
                buzz_head_toward.buzz_dodge_interval_time.get(),
            );
            census.real(
                Some("buzz_dodge_interval_time_variance_percent"),
                buzz_head_toward
                    .buzz_dodge_interval_time_variance_percent
                    .get(),
            );
            census.real(
                Some("buzz_slide_throttle"),
                buzz_head_toward.buzz_slide_throttle.get(),
            );
            census.real(
                Some("buzz_slide_interval_time"),
                buzz_head_toward.buzz_slide_interval_time.get(),
            );
            census.real(
                Some("buzz_slide_interval_time_variance_percent"),
                buzz_head_toward
                    .buzz_slide_interval_time_variance_percent
                    .get(),
            );
        }
        {
            let buzz_pass_by = &personality.buzz_pass_by;
            let _scope = CensusScope::new(census.clone(), "buzz_pass_by");
            Self::write_reals(
                census,
                "buzz_pass_by_style_weight",
                &buzz_pass_by.buzz_pass_by_style_weight.borrow(),
                3,
            );
            census.real(
                Some("buzz_distance_to_pass_by"),
                buzz_pass_by.buzz_distance_to_pass_by.get(),
            );
            census.real(
                Some("buzz_pass_by_time"),
                buzz_pass_by.buzz_pass_by_time.get(),
            );
            census.flag(
                Some("buzz_drop_bomb_on_pass_by"),
                buzz_pass_by.buzz_drop_bomb_on_pass_by.get(),
            );
            Self::write_direction_weights(
                census,
                "buzz_break_direction_weight",
                buzz_pass_by.buzz_break_direction_weight.get(),
            );
            census.real(
                Some("buzz_break_turn_throttle"),
                buzz_pass_by.buzz_break_turn_throttle.get(),
            );
            census.real(
                Some("buzz_pass_by_roll_throttle"),
                buzz_pass_by.buzz_pass_by_roll_throttle.get(),
            );
        }
        {
            let trail = &personality.trail;
            let _scope = CensusScope::new(census.clone(), "trail");
            census.real(
                Some("trail_lock_cone_angle"),
                trail.trail_lock_cone_angle.get(),
            );
            census.real(Some("trail_break_time"), trail.trail_break_time.get());
            census.real(
                Some("trail_min_no_lock_time"),
                trail.trail_min_no_lock_time.get(),
            );
            census.real(
                Some("trail_break_roll_throttle"),
                trail.trail_break_roll_throttle.get(),
            );
            census.flag(
                Some("trail_break_afterburner"),
                trail.trail_break_afterburner.get(),
            );
            census.real(
                Some("trail_max_turn_throttle"),
                trail.trail_max_turn_throttle.get(),
            );
            census.real(Some("trail_distance"), trail.trail_distance.get());
        }
        {
            let strafe = &personality.strafe;
            let _scope = CensusScope::new(census.clone(), "strafe");
            census.real(
                Some("strafe_run_away_distance"),
                strafe.strafe_run_away_distance.get(),
            );
            census.real(
                Some("strafe_attack_throttle"),
                strafe.strafe_attack_throttle.get(),
            );
            census.real(
                Some("strafe_turn_throttle"),
                strafe.strafe_turn_throttle.get(),
            );
        }
        {
            let engine_kill = &personality.engine_kill;
            let _scope = CensusScope::new(census.clone(), "engine_kill");
            census.real(
                Some("engine_kill_search_time"),
                engine_kill.engine_kill_search_time.get(),
            );
            census.real(
                Some("engine_kill_face_time"),
                engine_kill.engine_kill_face_time.get(),
            );
            census.real(
                Some("engine_kill_use_afterburner"),
                if engine_kill.engine_kill_use_afterburner.get() {
                    1.0
                } else {
                    0.0
                },
            );
            census.real(
                Some("engine_kill_afterburner_time"),
                engine_kill.engine_kill_afterburner_time.get(),
            );
            census.real(
                Some("engine_kill_max_target_distance"),
                engine_kill.engine_kill_max_target_distance.get(),
            );
        }
        {
            let repair = &personality.repair;
            let _scope = CensusScope::new(census.clone(), "repair");
            census.real(
                Some("use_shield_repair_pre_delay"),
                repair.use_shield_repair_pre_delay.get(),
            );
            census.real(
                Some("use_shield_repair_at_damage_percent"),
                repair.use_shield_repair_at_damage_percent.get(),
            );
            census.real(
                Some("use_shield_repair_post_delay"),
                repair.use_shield_repair_post_delay.get(),
            );
            census.real(
                Some("use_hull_repair_pre_delay"),
                repair.use_hull_repair_pre_delay.get(),
            );
            census.real(
                Some("use_hull_repair_at_damage_percent"),
                repair.use_hull_repair_at_damage_percent.get(),
            );
            census.real(
                Some("use_hull_repair_post_delay"),
                repair.use_hull_repair_post_delay.get(),
            );
        }
        {
            let gun = &personality.gun;
            let _scope = CensusScope::new(census.clone(), "gun");
            census.integer(Some("fire_style"), gun.fire_style.get() as i64);
            census.real(
                Some("gun_fire_interval_time"),
                gun.gun_fire_interval_time.get(),
            );
            census.real(
                Some("gun_fire_interval_variance_percent"),
                gun.gun_fire_interval_variance_percent.get(),
            );
            census.real(
                Some("gun_fire_burst_interval_time"),
                gun.gun_fire_burst_interval_time.get(),
            );
            census.real(
                Some("gun_fire_burst_interval_variance_percent"),
                gun.gun_fire_burst_interval_variance_percent.get(),
            );
            census.real(
                Some("gun_fire_no_burst_interval_time"),
                gun.gun_fire_no_burst_interval_time.get(),
            );
            census.real(
                Some("gun_fire_accuracy_cone_angle"),
                gun.gun_fire_accuracy_cone_angle.get(),
            );
            census.real(
                Some("gun_fire_accuracy_power"),
                gun.gun_fire_accuracy_power.get(),
            );
            census.real(
                Some("gun_fire_accuracy_power_npc"),
                gun.gun_fire_accuracy_power_npc.get(),
            );
            census.real(Some("gun_range_threshold"), gun.gun_range_threshold.get());
            census.real(
                Some("gun_range_threshold_variance_percent"),
                gun.gun_range_threshold_variance_percent.get(),
            );
            census.real(
                Some("gun_target_point_switch_time"),
                gun.gun_target_point_switch_time.get(),
            );
            census.real(
                Some("auto_turret_interval_time"),
                gun.auto_turret_interval_time.get(),
            );
            census.real(
                Some("auto_turret_burst_interval_time"),
                gun.auto_turret_burst_interval_time.get(),
            );
            census.real(
                Some("auto_turret_no_burst_interval_time"),
                gun.auto_turret_no_burst_interval_time.get(),
            );
            census.real(
                Some("auto_turret_burst_interval_variance_percent"),
                gun.auto_turret_burst_interval_variance_percent.get(),
            );
        }
        {
            let mine = &personality.mine;
            let _scope = CensusScope::new(census.clone(), "mine");
            census.real(
                Some("mine_launch_cone_angle"),
                mine.mine_launch_cone_angle.get(),
            );
            census.real(Some("mine_launch_range"), mine.mine_launch_range.get());
        }
        {
            let missile = &personality.missile;
            let _scope = CensusScope::new(census.clone(), "missile");
            census.real(
                Some("missile_launch_range"),
                missile.missile_launch_range.get(),
            );
            census.real(
                Some("missile_launch_interval_time"),
                missile.missile_launch_interval_time.get(),
            );
            census.real(
                Some("missile_launch_interval_variance_percent"),
                missile.missile_launch_interval_variance_percent.get(),
            );
            census.real(
                Some("missile_launch_cone_angle"),
                missile.missile_launch_cone_angle.get(),
            );
            census.real(
                Some("anti_cruise_missile_min_distance"),
                missile.anti_cruise_missile_min_distance.get(),
            );
            census.real(
                Some("anti_cruise_missile_max_distance"),
                missile.anti_cruise_missile_max_distance.get(),
            );
            census.real(
                Some("anti_cruise_missile_pre_fire_delay"),
                missile.anti_cruise_missile_pre_fire_delay.get(),
            );
            census.real(
                Some("anti_cruise_missile_interval_time"),
                missile.anti_cruise_missile_interval_time.get(),
            );
        }
        {
            let damage_reaction = &personality.damage_reaction;
            let _scope = CensusScope::new(census.clone(), "damage_reaction");
            census.real(
                Some("evade_break_damage_trigger_percent"),
                damage_reaction.evade_break_damage_trigger_percent.get(),
            );
            census.real(
                Some("evade_dodge_more_damage_trigger_percent"),
                damage_reaction
                    .evade_dodge_more_damage_trigger_percent
                    .get(),
            );
            census.real(
                Some("drop_mines_damage_trigger_percent"),
                damage_reaction.drop_mines_damage_trigger_percent.get(),
            );
            census.real(
                Some("drop_mines_damage_trigger_time"),
                damage_reaction.drop_mines_damage_trigger_time.get(),
            );
            census.real(
                Some("engine_kill_face_damage_trigger_percent"),
                damage_reaction
                    .engine_kill_face_damage_trigger_percent
                    .get(),
            );
            census.real(
                Some("engine_kill_face_damage_trigger_time"),
                damage_reaction.engine_kill_face_damage_trigger_time.get(),
            );
            census.real(
                Some("roll_damage_trigger_percent"),
                damage_reaction.roll_damage_trigger_percent.get(),
            );
            census.real(
                Some("roll_damage_trigger_time"),
                damage_reaction.roll_damage_trigger_time.get(),
            );
            census.real(
                Some("afterburner_damage_trigger_percent"),
                damage_reaction.afterburner_damage_trigger_percent.get(),
            );
            census.real(
                Some("afterburner_damage_trigger_time"),
                damage_reaction.afterburner_damage_trigger_time.get(),
            );
            census.real(
                Some("brake_reverse_damage_trigger_percent"),
                damage_reaction.brake_reverse_damage_trigger_percent.get(),
            );
            census.real(
                Some("fire_missiles_damage_trigger_percent"),
                damage_reaction.fire_missiles_damage_trigger_percent.get(),
            );
            census.real(
                Some("fire_missiles_damage_trigger_time"),
                damage_reaction.fire_missiles_damage_trigger_time.get(),
            );
            census.real(
                Some("fire_guns_damage_trigger_percent"),
                damage_reaction.fire_guns_damage_trigger_percent.get(),
            );
            census.real(
                Some("fire_guns_damage_trigger_time"),
                damage_reaction.fire_guns_damage_trigger_time.get(),
            );
        }
        {
            let missile_reaction = &personality.missile_reaction;
            let _scope = CensusScope::new(census.clone(), "missile_reaction");
            census.real(
                Some("evade_break_missile_reaction_time"),
                missile_reaction.evade_break_missile_reaction_time.get(),
            );
            census.real(
                Some("evade_slide_missile_reaction_time"),
                missile_reaction.evade_slide_missile_reaction_time.get(),
            );
            census.real(
                Some("evade_afterburn_missile_reaction_time"),
                missile_reaction.evade_afterburn_missile_reaction_time.get(),
            );
            census.real(
                Some("evade_missile_distance"),
                missile_reaction.evade_missile_distance.get(),
            );
        }
        {
            let countermeasure = &personality.countermeasure;
            let _scope = CensusScope::new(census.clone(), "countermeasure");
            census.real(
                Some("countermeasure_active_time"),
                countermeasure.countermeasure_active_time.get(),
            );
            census.real(
                Some("countermeasure_unactive_time"),
                countermeasure.countermeasure_unactive_time.get(),
            );
        }
        {
            let formation = &personality.formation;
            let _scope = CensusScope::new(census.clone(), "formation");
            census.real(
                Some("force_attack_formation_active_time"),
                formation.force_attack_formation_active_time.get(),
            );
            census.real(
                Some("force_attack_formation_unactive_time"),
                formation.force_attack_formation_unactive_time.get(),
            );
            census.real(
                Some("break_formation_damage_trigger_percent"),
                formation.break_formation_damage_trigger_percent.get(),
            );
            census.real(
                Some("break_formation_damage_trigger_time"),
                formation.break_formation_damage_trigger_time.get(),
            );
            census.real(
                Some("break_apart_formation_damage_trigger_percent"),
                formation.break_apart_formation_damage_trigger_percent.get(),
            );
            census.real(
                Some("break_apart_formation_damage_trigger_time"),
                formation.break_apart_formation_damage_trigger_time.get(),
            );
            census.real(
                Some("break_formation_missile_reaction_time"),
                formation.break_formation_missile_reaction_time.get(),
            );
            census.real(
                Some("break_apart_formation_missile_reaction_time"),
                formation.break_apart_formation_missile_reaction_time.get(),
            );
            census.flag(
                Some("break_apart_formation_on_buzz_head_toward"),
                formation.break_apart_formation_on_buzz_head_toward.get(),
            );
            census.real(
                Some("break_formation_on_buzz_head_toward_time"),
                formation.break_formation_on_buzz_head_toward_time.get(),
            );
            census.flag(
                Some("regroup_formation_on_buzz_head_toward"),
                formation.regroup_formation_on_buzz_head_toward.get(),
            );
            census.flag(
                Some("break_apart_formation_on_buzz_pass_by"),
                formation.break_apart_formation_on_buzz_pass_by.get(),
            );
            census.real(
                Some("break_formation_on_buzz_pass_by_time"),
                formation.break_formation_on_buzz_pass_by_time.get(),
            );
            census.flag(
                Some("regroup_formation_on_buzz_pass_by"),
                formation.regroup_formation_on_buzz_pass_by.get(),
            );
            census.flag(
                Some("break_apart_formation_on_evade_dodge"),
                formation.break_apart_formation_on_evade_dodge.get(),
            );
            census.real(
                Some("break_formation_on_evade_dodge_time"),
                formation.break_formation_on_evade_dodge_time.get(),
            );
            census.flag(
                Some("regroup_formation_on_evade_dodge"),
                formation.regroup_formation_on_evade_dodge.get(),
            );
            census.flag(
                Some("break_apart_formation_on_evade_break"),
                formation.break_apart_formation_on_evade_break.get(),
            );
            census.real(
                Some("break_formation_on_evade_break_time"),
                formation.break_formation_on_evade_break_time.get(),
            );
            census.flag(
                Some("regroup_formation_on_evade_break"),
                formation.regroup_formation_on_evade_break.get(),
            );
            census.integer(
                Some("formation_exit_mode"),
                formation.formation_exit_mode.get() as i64,
            );
            census.real(
                Some("formation_exit_top_turn_break_away_throttle"),
                formation.formation_exit_top_turn_break_away_throttle.get(),
            );
            census.real(
                Some("formation_exit_roll_outrun_throttle"),
                formation.formation_exit_roll_outrun_throttle.get(),
            );
            census.real(
                Some("formation_exit_max_time"),
                formation.formation_exit_max_time.get(),
            );
            census.flag(
                Some("leader_makes_me_tougher"),
                formation.leader_makes_me_tougher.get(),
            );
        }
        {
            let job = &personality.job;
            let _scope = CensusScope::new(census.clone(), "job");
            census.integer(Some("range_threshold"), job.range_threshold.get() as i64);
            census.integer(
                Some("scene_toughness_threshold"),
                job.scene_toughness_threshold.get() as i64,
            );
            census.real(
                Some("combat_drift_distance"),
                job.combat_drift_distance.get(),
            );
            for order_index in 0..ShipAiPersonalityJobSettings::ATTACK_ORDER_CAPACITY {
                let order = job.attack_orders.borrow()[order_index as usize];
                let _order =
                    CensusScope::new(census.clone(), &format!("attack_order[{}]", order_index));
                census.integer(Some("type"), order.r#type as i64);
                if order.r#type == AttackTarget::End {
                    break;
                }
                census.real(Some("distance"), order.distance);
                let weapons = order.weapons;
                census.hex(
                    Some("weapons"),
                    Self::bits(&[
                        weapons.guns,
                        weapons.guided,
                        weapons.unguided,
                        weapons.torpedo,
                    ]),
                );
            }
            for subtarget_index in 0..ShipAiPersonalityJobSettings::SUBTARGET_CAPACITY {
                let subtarget = job.attack_subtarget_order.borrow()[subtarget_index as usize];
                let key = format!("attack_subtarget_order[{}]", subtarget_index);
                census.integer(Some(&key), subtarget as i64);
                if subtarget == AttackSubtarget::End {
                    break;
                }
            }
            census.flag(
                Some("wait_for_leader_target"),
                job.wait_for_leader_target.get(),
            );
            census.real(
                Some("maximum_leader_target_distance"),
                job.maximum_leader_target_distance.get(),
            );
            census.integer(Some("field_targeting"), job.field_targeting.get() as i64);
            let loot_preference = job.loot_preference.get();
            census.hex(
                Some("loot_preference"),
                Self::bits(&[
                    loot_preference.commodities,
                    loot_preference.equipment,
                    loot_preference.potions,
                ]),
            );
            census.integer(
                Some("loot_flee_threshold"),
                job.loot_flee_threshold.get() as i64,
            );
            census.integer(
                Some("wanted_good_count"),
                job.wanted_cargo_count.get() as i64,
            );
            let mut good_index = 0;
            while good_index < job.wanted_cargo_count.get()
                && good_index < ShipAiPersonalityJobSettings::WANTED_CARGO_CAPACITY
            {
                let key = format!("wanted_good[{}]", good_index);
                census.hex(
                    Some(&key),
                    job.wanted_cargo.borrow()[good_index as usize].value,
                );
                good_index += 1;
            }
            census.integer(
                Some("flee_scene_threat_style"),
                job.flee_scene_threat_style.get() as i64,
            );
            census.real(
                Some("flee_when_hull_damaged_percent"),
                job.flee_when_hull_damaged_percent.get(),
            );
            census.flag(
                Some("flee_when_leader_flees_style"),
                job.flee_when_leader_flees_style.get(),
            );
            census.flag(
                Some("flee_no_weapons_style"),
                job.flee_no_weapons_style.get(),
            );
            census.flag(
                Some("allow_player_targeting"),
                job.allow_player_targeting.get(),
            );
            census.real(Some("scan_chance"), job.scan_chance.get());
            census.flag(
                Some("force_attack_formation"),
                job.force_attack_formation.get(),
            );
            census.flag(
                Some("force_attack_formation_used"),
                job.force_attack_formation_used.get(),
            );
        }
    }
    fn write_voices_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.voice"));
        VoiceLines::census(census);

        let voices = VoiceProperties::census();
        for (voice_index, voice) in voices.iter().enumerate() {
            let _scope = CensusScope::new(census.clone(), &format!("voice[{}]", voice_index));
            census.hex(Some("voice"), voice.voice.get());
            census.hex(Some("flags"), voice.flags.get().0);
            let lines = voice.lines.borrow();
            census.integer(Some("lines"), lines.len() as i64);
            for (line, length) in lines.iter() {
                let key = format!("line 0x{:08x}", line);
                census.integer(Some(&key), *length as i64);
            }
        }
        let _voice_scope = CensusScope::new(census.clone(), "voice");
        census.integer(Some("count"), voices.len() as i64);
    }
    fn write_formation_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.formation"));
        let formations = Formation::census();
        for (id, formation) in formations.iter() {
            let _scope = CensusScope::new(census.clone(), &format!("formation 0x{:08x}", id));
            census.hex(Some("id"), formation.id.get().id);
            census.vector(Some("pos"), formation.position);
            census.matrix(Some("orient"), formation.orientation);
            let positions = formation.positions.borrow();
            census.integer(Some("positions"), positions.len() as i64);
            for (position_index, position) in positions.iter().enumerate() {
                let _element =
                    CensusScope::new(census.clone(), &format!("pos[{}]", position_index));
                census.vector(Some("pos"), position.position);
                census.matrix(Some("orient"), position.orientation);
                census.flag(Some("player"), position.player);
            }
        }
        let _formation_scope = CensusScope::new(census.clone(), "formation");
        census.integer(Some("count"), formations.len() as i64);
    }
    fn write_pilot_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.pilot"));
        let ids = Pilots::census_ids();
        for id in &ids {
            let personality = ShipAiPersonality::new();

            let _scope = CensusScope::new(census.clone(), &format!("pilot 0x{:08x}", id));
            let loaded = Pilots::load_personality(*id, &personality);
            census.flag(Some("loaded"), loaded);
            Self::write_personality(census, &personality);
        }
        let _pilot_scope = CensusScope::new(census.clone(), "pilot");
        census.integer(Some("count"), ids.len() as i64);
    }
    fn write_npc_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.npc"));
        let module = ContentModule::current();
        let archetypes = module.npc_ship_archetypes.borrow();
        for (id, archetype) in archetypes.iter() {
            let _scope = CensusScope::new(census.clone(), &format!("npc_ship 0x{:08x}", id));
            census.hex(Some("nickname"), archetype.nickname.get().id);
            census.hex(Some("ship_archetype"), archetype.ship_archetype.get().value);
            census.hex(Some("loadout"), archetype.loadout.get());
            census.hex(Some("pilot"), archetype.pilot.get().id);
            census.integer(Some("state_graph"), archetype.state_graph.get() as i64);
            Self::write_id_list(census, "npc_class", &archetype.npc_class.base.borrow());
            census.integer(Some("level"), archetype.level.get() as i64);
        }
        {
            let _scope = CensusScope::new(census.clone(), "npc_ship");
            census.integer(Some("count"), archetypes.len() as i64);
        }

        let characters = module.npc_characters.borrow();
        for (id, npc) in characters.iter() {
            let npc = npc.npc_character_base();
            let _scope = CensusScope::new(census.clone(), &format!("npc_character 0x{:08x}", id));
            Self::write_costume(census, "costume", &npc.costume.borrow());
            census.hex(Some("voice"), npc.voice.get());
            census.integer_value(Some("individual_name"), npc.individual_name.get());
            census.hex(Some("affiliation"), npc.affiliation.get().value);
            census.hex(Some("nickname"), npc.nickname.get().id);
        }
        let _npc_character_scope = CensusScope::new(census.clone(), "npc_character");
        census.integer(Some("count"), characters.len() as i64);
    }
    fn write_name_range(census: &Rc<CensusWriter>, key: &str, range: &Rc<NameRange>) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), range.count.get() as i64);
        let ranges = range.ranges.borrow();
        census.integer(Some("ranges"), ranges.len() as i64);
        for (range_index, entry) in ranges.iter().enumerate() {
            let _element = CensusScope::new(census.clone(), &format!("[{}]", range_index));
            census.integer_value(Some("first"), entry.0);
            census.integer_value(Some("last"), entry.1);
        }
    }
    fn write_faction_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.faction"));
        let groups: Vec<_> = FactionProperties::get_groups().base.borrow().clone();
        for group in &groups {
            let _scope =
                CensusScope::new(census.clone(), &format!("faction 0x{:08x}", group.value));
            let properties = FactionProperties::find(*group);
            census.flag(Some("has_props"), properties.is_some());
            if let Some(properties) = properties {
                let _properties_scope = CensusScope::new(census.clone(), "props");
                census.text(
                    Some("msg_id_prefix"),
                    Some(&properties.comm_referrable_state.message_id_prefix.borrow()),
                );
                Self::write_id_list(census, "npc_ship", &properties.npc_ships.borrow());
                census.integer(
                    Some("jump_preference"),
                    properties.jump_preference.get().0 as i64,
                );
                {
                    let _scan = CensusScope::new(census.clone(), "scan");
                    let cargo = properties.scan.cargo.base.borrow();
                    census.integer(Some("cargo"), cargo.len() as i64);
                    for (cargo_index, item) in cargo.iter().enumerate() {
                        let _element =
                            CensusScope::new(census.clone(), &format!("cargo[{}]", cargo_index));
                        census.hex(Some("archetype"), item.archetype.get().value);
                        census.integer(Some("level"), item.level.get() as i64);
                    }
                    census.real(Some("chance"), properties.scan.chance.get());
                    census.flag(Some("announce"), properties.scan.announce.get());
                }
                let goods: Vec<u32> = properties
                    .goods
                    .borrow()
                    .iter()
                    .map(|good| good.value)
                    .collect();
                Self::write_id_list(census, "good", &goods);
                census.integer(Some("legality"), properties.legality.get() as i64);
                census.flag(Some("singular"), properties.singular.get());
                {
                    let _formations = CensusScope::new(census.clone(), "formation");
                    census.integer(Some("count"), properties.formations.borrow().len() as i64);
                    for (key, value) in properties.formations.borrow().iter() {
                        let key = format!("0x{:08x}", key);
                        census.hex(Some(&key), *value);
                    }
                }
                {
                    let _costumes = CensusScope::new(census.clone(), "space_costume");
                    let costumes = properties.costumes.borrow();
                    census.integer(Some("count"), costumes.len() as i64);
                    for (costume_index, costume) in costumes.iter().enumerate() {
                        let key = format!("[{}]", costume_index);
                        Self::write_costume(census, &key, costume);
                    }
                }
                Self::write_id_list(census, "voice", &properties.voices.borrow());
                census.integer(Some("mc_costume"), properties.mc_costume.get() as i64);
            }

            let names = FactionNames::find(*group);
            census.flag(Some("has_names"), names.is_some());
            if let Some(names) = names {
                let _names_scope = CensusScope::new(census.clone(), "names");
                census.hex(Some("group"), names.group.get().value);
                Self::write_name_range(census, "firstname_female", &names.female_names);
                Self::write_name_range(census, "firstname_male", &names.male_names);
                Self::write_name_range(census, "lastname", &names.last_names);
                Self::write_name_range(census, "formation_desig", &names.formation_designations);
                Self::write_name_range(census, "large_ship_names", &names.large_ship_names);
                census.integer_value(Some("large_ship_desig"), names.large_ship_designation.get());
                census.integer_value(Some("short_name"), names.short_name.get());
                for rank_index in 0..3 {
                    let key = format!("rank_desig[{}]", rank_index);
                    census.integer_value(Some(&key), names.rank_designations.borrow()[rank_index]);
                }
                for text_index in 0..8 {
                    let key = format!("text[{}]", text_index);
                    census.integer_value(Some(&key), names.texts.borrow()[text_index]);
                }
                census.integer(Some("middle_rank"), names.first_middle_rank.get() as i64);
                census.integer(Some("high_rank"), names.first_high_rank.get() as i64);
                census.integer(
                    Some("large_ships_used"),
                    names.large_ships_used.count() as i64,
                );
                census.integer(Some("names_used"), names.names_used.count() as i64);
                census.integer(
                    Some("formations_used"),
                    names.formations_used.count() as i64,
                );
            }
        }
        let _faction_scope = CensusScope::new(census.clone(), "faction");
        census.integer(Some("count"), groups.len() as i64);
    }
    fn write_ship_class_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.ship_class"));
        let classes = ShipClasses::census();
        for (id, members) in classes.iter() {
            Self::write_id_list(
                census,
                &format!("ship_class 0x{:08x}", id),
                &members.base.borrow(),
            );
        }
        {
            let _scope = CensusScope::new(census.clone(), "ship_class");
            census.integer(Some("count"), classes.len() as i64);
        }

        let properties = ShipClasses::census_properties();
        for (archetype, properties_of) in properties.iter() {
            Self::write_id_list(
                census,
                &format!("ship_property 0x{:08x}", archetype.value),
                properties_of,
            );
        }
        let _ship_property_scope = CensusScope::new(census.clone(), "ship_property");
        census.integer(Some("count"), properties.len() as i64);
    }
    fn write_loot_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.loot"));
        let module = ContentModule::current();
        let loot_properties = module.loot_properties.borrow();
        for (loot_property_index, loot) in loot_properties.iter().enumerate() {
            let _scope = CensusScope::new(
                census.clone(),
                &format!("loot_props[{}]", loot_property_index),
            );
            census.hex(Some("nickname"), loot.nickname.get().value);
            census.real(Some("drop_chance"), loot.drop_chance.get());
            census.integer(Some("min_worth"), loot.min_worth.get() as i64);
            census.integer(Some("worth_mult"), loot.worth_multiplier.get() as i64);
            census.integer(Some("min_drop"), loot.min_drop.get() as i64);
            census.integer(Some("max_drop"), loot.max_drop.get() as i64);
            census.integer(Some("max_drop_large"), loot.max_drop_large.get() as i64);
        }
        {
            let _scope = CensusScope::new(census.clone(), "loot_props");
            census.integer(Some("count"), loot_properties.len() as i64);
        }
        let phantom_loot = module.phantom_loot.borrow();
        for (phantom_loot_index, loot) in phantom_loot.iter().enumerate() {
            let _scope = CensusScope::new(
                census.clone(),
                &format!("phantom_loot[{}]", phantom_loot_index),
            );
            census.hex(Some("nickname"), loot.nickname.get().id);
            census.integer(Some("min_toughness"), loot.min_toughness.get() as i64);
            census.integer(Some("max_toughness"), loot.max_toughness.get() as i64);
            census.real(Some("chance"), loot.chance.get());
            census.integer(Some("min_drop"), loot.min_drop.get() as i64);
            census.integer(Some("max_drop"), loot.max_drop.get() as i64);
        }
        let _phantom_loot_scope = CensusScope::new(census.clone(), "phantom_loot");
        census.integer(Some("count"), phantom_loot.len() as i64);
    }
    fn write_script_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.generic_script"));
        for segment in 0..ScriptSegment::Count.0 {
            for gender in 0..GenericScripts::GENDER_COUNT {
                for posture in 0..GenericScripts::POSTURE_COUNT {
                    let scripts = GenericScripts::census(segment, gender, posture);
                    let _scope = CensusScope::new(
                        census.clone(),
                        &format!("generic_script[{}][{}][{}]", segment, gender, posture),
                    );
                    census.integer(Some("count"), scripts.len() as i64);
                    for (script_index, script) in scripts.iter().enumerate() {
                        let key = format!("[{}]", script_index);
                        census.text(Some(&key), Some(script));
                    }
                }
            }
        }

        let exclusions = GenericScripts::census_gcs_exclusions();
        for (voice, scripts) in exclusions.iter() {
            let _scope =
                CensusScope::new(census.clone(), &format!("gcs_exclusion 0x{:08x}", voice));
            census.integer(Some("count"), scripts.len() as i64);
            for (script_index, script) in scripts.iter().enumerate() {
                let key = format!("[{}]", script_index);
                census.text(Some(&key), Some(script));
            }
        }
        let _gcs_exclusion_scope = CensusScope::new(census.clone(), "gcs_exclusion");
        census.integer(Some("count"), exclusions.len() as i64);
    }
    fn write_rank_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.rank"));
        let scale = ContentPlayerStats::census_toughness_scale();
        {
            let _scope = CensusScope::new(census.clone(), "toughness_scale");
            census.integer(Some("count"), scale.len() as i64);
            for (scale_index, point) in scale.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", scale_index));
                census.integer(Some("worth"), point.worth as i64);
                census.integer(Some("rank"), point.rank as i64);
            }
        }

        let difficulties = MissionDifficulty::census_rank_difficulties();
        let _rank_difficulty_scope = CensusScope::new(census.clone(), "rank_difficulty");
        census.integer(Some("count"), difficulties.len() as i64);
        for (difficulty_index, difficulty) in difficulties.iter().enumerate() {
            let _element = CensusScope::new(census.clone(), &format!("[{}]", difficulty_index));
            census.integer(Some("state"), difficulty.story_state.0 as i64);
            census.real(Some("difficulty"), difficulty.difficulty);
        }
    }
    fn write_mission_base_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.mbase"));
        let mut count = 0;
        let mut universe_base = Universe::get_first_base();
        while let Some(current) = universe_base {
            universe_base = Universe::get_next_base();
            let Some(base) = BaseInfo::find(current.get_id()) else {
                continue;
            };
            count += 1;
            let _scope = CensusScope::new(
                census.clone(),
                &format!("mbase 0x{:08x}", current.get_id().value),
            );
            census.hex(Some("base"), base.base_2.value);
            census.text(
                Some("msg_id_prefix"),
                Some(&base.comm_referrable_state.message_id_prefix.borrow()),
            );
            census.integer(Some("users"), base.load_count.get() as i64);
            census.hex(Some("local_faction"), base.local_faction.get().value);
            census.integer(Some("min_offers"), base.offers.get().min_offers as i64);
            census.integer(Some("max_offers"), base.offers.get().max_offers as i64);
            census.integer(Some("rooms"), base.rooms.borrow().len() as i64);
            census.integer(Some("npcs"), base.npcs.borrow().len() as i64);
            census.integer(Some("mrooms"), base.mission_rooms.borrow().len() as i64);

            let _factions = CensusScope::new(census.clone(), "faction");
            let factions = base.factions.base.borrow();
            census.integer(Some("count"), factions.len() as i64);
            for (faction_index, (faction, weight)) in factions.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", faction_index));
                census.real(Some("weight"), *weight);
                census.hex(Some("faction"), faction.faction.get().value);
                Self::write_id_list(census, "npc", &faction.npcs.base.borrow());
                let missions = faction.missions.base.borrow();
                census.integer(Some("missions"), missions.len() as i64);
                for (mission_index, (mission, weight)) in missions.iter().enumerate() {
                    let _mission =
                        CensusScope::new(census.clone(), &format!("mission[{}]", mission_index));
                    census.real(Some("weight"), *weight);
                    census.real(Some("min_difficulty"), mission.min_difficulty.get());
                    census.real(Some("max_difficulty"), mission.max_difficulty.get());
                    census.text(Some("type"), Some(&mission.r#type.borrow()));
                }
            }
        }
        let _mission_base_scope = CensusScope::new(census.clone(), "mbase");
        census.integer(Some("count"), count);
    }
    fn write_system_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.system"));
        let systems: Vec<u32> = SystemInfo::get_all()
            .keys()
            .map(|system| system.value)
            .collect();
        Self::write_id_list(census, "system_info", &systems);

        let module = ContentModule::current();
        let npc_locked_gates: Vec<u32> = module
            .npc_locked_gates
            .base
            .borrow()
            .iter()
            .map(|gate| gate.value)
            .collect();
        Self::write_id_list(census, "npc_locked_gate", &npc_locked_gates);
        {
            let locked_gates = module.locked_gates.borrow();
            let _scope = CensusScope::new(census.clone(), "locked_gate");
            census.integer(Some("count"), locked_gates.len() as i64);
            for (locked_gate_index, gate) in locked_gates.iter().enumerate() {
                let _element =
                    CensusScope::new(census.clone(), &format!("[{}]", locked_gate_index));
                census.hex(Some("gate"), gate.gate.value);
                let clients: Vec<u32> = gate
                    .clients
                    .base
                    .borrow()
                    .iter()
                    .map(|client| client.value)
                    .collect();
                Self::write_id_list(census, "client", &clients);
            }
        }

        let keys = Self::with_path_table_keys(|keys| keys.borrow().clone());
        for table_type in 0..3 {
            let table = SystemPaths::get_table(ConnectionType(table_type));
            let _scope = CensusScope::new(census.clone(), &keys[table_type as usize]);
            census.integer(
                Some("count"),
                table.as_ref().map_or(-1, |table| table.len() as i64),
            );
            let Some(table) = table else {
                continue;
            };
            for (from_system, to_systems) in table.iter() {
                for (to_system, systems) in to_systems.iter() {
                    let mut path = String::new();
                    for system in systems {
                        path += &if path.is_empty() {
                            format!("{:08x}", system.value)
                        } else {
                            format!(" {:08x}", system.value)
                        };
                    }
                    let key = format!("0x{:08x} 0x{:08x}", from_system.value, to_system.value);
                    census.text(Some(&key), Some(&path));
                }
            }
        }
    }
    fn write_vignette_section(census: &Rc<CensusWriter>) {
        census.section(Some("content.vignette"));
        let module = ContentModule::current();
        {
            let money = module.difficulty_money.borrow();
            let _scope = CensusScope::new(census.clone(), "money");
            census.integer(Some("count"), money.len() as i64);
            for (index, (difficulty, value)) in money.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
                census.real(Some("difficulty"), *difficulty);
                census.integer(Some("money"), *value as i64);
            }
        }
        {
            let rank_difficulty = module.rank_difficulty.borrow();
            let _scope = CensusScope::new(census.clone(), "rank_difficulty");
            census.integer(Some("count"), rank_difficulty.len() as i64);
            for (rank, values) in rank_difficulty.iter() {
                let _element = CensusScope::new(census.clone(), &format!("rank {}", rank));
                census.integer(Some("count"), values.len() as i64);
                for (value_index, value) in values.iter().enumerate() {
                    let key = format!("[{}]", value_index);
                    census.real(Some(&key), *value);
                }
            }
        }

        census.real(Some("bonus_loot.chance"), BonusLoot::get_chance());
        let bonus = BonusLoot::census();
        for (group, group_loots) in bonus.iter() {
            let _scope =
                CensusScope::new(census.clone(), &format!("bonus_loot 0x{:08x}", group.value));
            census.integer(Some("count"), group_loots.len() as i64);
            for (group_loot_index, (loot, weight)) in group_loots.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", group_loot_index));
                census.real(Some("weight"), *weight);
                census.hex(Some("archetype"), loot.archetype.get().value);
                census.integer(Some("min_count"), loot.min_count.get() as i64);
                census.integer(Some("max_count"), loot.max_count.get() as i64);
                census.real(Some("min_difficulty"), loot.min_difficulty.get());
                census.real(Some("max_difficulty"), loot.max_difficulty.get());
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "bonus_loot");
            census.integer(Some("count"), bonus.len() as i64);
        }

        let formations = SolarFormation::get_all();
        for (id, formation) in formations.iter() {
            let _scope = CensusScope::new(census.clone(), &format!("solar_formation 0x{:08x}", id));
            census.hex(Some("nickname"), formation.nickname.get().id);
            census.integer(Some("type"), formation.r#type.get() as i64);
            let entries = formation.entries.borrow();
            census.integer(Some("entries"), entries.len() as i64);
            for (entry_index, item) in entries.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("entry[{}]", entry_index));
                census.flag(Some("required"), item.required);
                census.vector(Some("pos"), item.transform.translation);

                census.matrix(Some("orient"), item.transform.orientation);
                census.integer(Some("kind"), item.kind as i64);
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "solar_formation");
            census.integer(Some("count"), formations.len() as i64);
        }

        let solars = KillableSolar::census();
        for (id, solar) in solars.iter() {
            let _scope = CensusScope::new(census.clone(), &format!("killable_solar 0x{:08x}", id));
            census.hex(Some("nickname"), solar.nickname.get().id);
            census.integer(Some("kind"), solar.kind.get() as i64);
            census.integer(Some("string_id"), solar.description_index.get() as i64);
            census.flag(Some("all_factions"), solar.all_factions.get());
            let factions: Vec<u32> = solar
                .factions
                .base
                .borrow()
                .iter()
                .map(|faction| faction.value)
                .collect();
            Self::write_id_list(census, "faction", &factions);
            census.hex(Some("archetype"), solar.archetype.get().value);
            census.hex(Some("loadout"), solar.loadout.get());
            census.real(Some("min_hit_points"), solar.min_hit_points.get());
            census.real(Some("max_hit_points"), solar.max_hit_points.get());
            census.real(Some("min_difficulty"), solar.min_difficulty.get());
            census.real(Some("max_difficulty"), solar.max_difficulty.get());
            census.hex(Some("zone_types"), solar.zone_types.get().0);
            census.integer(Some("pilot_choices"), solar.pilot_choices.get() as i64);
        }
        {
            let _scope = CensusScope::new(census.clone(), "killable_solar");
            census.integer(Some("count"), solars.len() as i64);
        }

        let loots = CriticalLoot::census();
        for (loot_index, loot) in loots.iter().enumerate() {
            let _scope =
                CensusScope::new(census.clone(), &format!("critical_loot[{}]", loot_index));
            census.integer(Some("name"), loot.description_index.get() as i64);
            census.hex(Some("archetype"), loot.archetype.get().value);
            let goals: Vec<u32> = loot
                .goals
                .base
                .borrow()
                .iter()
                .map(|goal| *goal as u32)
                .collect();
            Self::write_id_list(census, "type", &goals);
            census.flag(Some("all_factions"), loot.all_factions.get());
            let factions: Vec<u32> = loot
                .factions
                .base
                .borrow()
                .iter()
                .map(|faction| faction.value)
                .collect();
            Self::write_id_list(census, "faction", &factions);
        }
        {
            let _scope = CensusScope::new(census.clone(), "critical_loot");
            census.integer(Some("count"), loots.len() as i64);
        }

        Self::write_vignette_tree(census);
    }
}
