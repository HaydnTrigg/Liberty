use crate::common::BaseId;
use crate::common::GoodId;
use crate::common::ICommReferrable;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::content::ControlledObject;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::VoiceFlags;
use crate::content::VoiceProperties;
use crate::content::bases::BaseInfo;
use crate::content::comms::CallSignPart;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsSpeakers;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::FactionLegality;
use crate::content::random_missions::FactionProperties;
use crate::game_random::GameRandom;
use crate::server::GameApi;
use crate::server::ShipAiIContentCallbackFleeReason;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::MathConstants;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::rc::Rc;

pub struct GcsLineParts;

impl GcsLineParts {
    pub const RECORD_EXTRA_TIME: f32 = 1.25;
    pub const DEFAULT_LINE_LENGTH: f32 = 5.0;
    pub const FORMATION_DESIGNATION_BASE: StringId = StringId(197807);
    pub fn pick_variant(count: i32) -> i32 {
        let max = count as f32;
        let angle = GameRandom::next_single() as f64 * (MathConstants::PI as f64 / 2.0);
        FloatConversion::double_to_int(
            (max as f64 - angle.cos() * (max - 1.0) as f64 + 0.5).floor(),
        )
    }
    pub fn add_legality(line: &mut String, npc: &Rc<NpcShip>) {
        let properties = FactionProperties::find(npc.required_reputation().get_affiliation());
        match properties {
            None => *line = String::new(),
            Some(properties) if properties.legality.get() == FactionLegality::Lawful => {
                line.push_str("_leg")
            }
            Some(_) => line.push_str("_ill"),
        }
    }
    pub fn use_sender_voice(line: &Rc<dyn GcsLine>, flags: VoiceFlags) -> bool {
        let base = line.gcs_line_base();
        let mut voice = base.voice.get();
        SpaceObjects::get_voice_id(base.sender.get(), &mut voice);
        base.voice.set(voice);
        let info = VoiceProperties::find_voice(base.voice.get());
        match info {
            Some(info) if info.has(flags) => true,
            _ => {
                base.system.replace(None);
                false
            }
        }
    }
    pub fn begin_line(line: &Rc<dyn GcsLine>, count: i32) {
        let base = line.gcs_line_base();
        base.text_id.set(StringId(
            GcsLineBase::TEXT_BASE.0.wrapping_add(count as u32),
        ));
        base.lines.borrow_mut().reserve(count as usize);
    }
    pub fn add_single_line(line: &Rc<dyn GcsLine>, flags: VoiceFlags, name: &str) {
        if !Self::use_sender_voice(line, flags) {
            return;
        }

        GcsLineBase::draw_single_variant();
        Self::begin_line(line, 1);
        let voice = line.gcs_line_base().voice.get();
        line.add_line(&Self::get_line_variant(name, "-", voice));
    }
    pub fn get_line_variant(line: &str, suffix: &str, voice: u32) -> String {
        Self::get_line_variant_variant(line, suffix, voice).1
    }
    pub fn get_line_variant_variant(line: &str, suffix: &str, voice: u32) -> (bool, String) {
        let info = VoiceProperties::find_voice(voice);
        if let Some(info) = info {
            let count = info.get_line_count(GameApi::get_nickname_id(Some(line)));
            if count > 0 {
                return (
                    true,
                    format!(
                        "{}_{}{}",
                        line,
                        format_d2(Self::pick_variant(count)),
                        suffix
                    ),
                );
            }
        }

        (false, String::new())
    }
    pub fn get_base_prefix(base: BaseId, prefix: &mut String) {
        let Some(info) = BaseInfo::find(base) else {
            return;
        };
        *prefix = ICommReferrable::get_message_id_prefix(&*info);
    }
    pub fn get_faction_prefix(faction: ReputationGroupId, prefix: &mut String) -> bool {
        let Some(info) = FactionProperties::find(faction) else {
            return false;
        };
        *prefix = ICommReferrable::get_message_id_prefix(&*info);
        true
    }
    pub fn get_faction_line(npc: &Rc<dyn ControlledObject>) -> String {
        let mut line = String::new();
        if !Self::get_faction_prefix(npc.required_reputation().get_affiliation(), &mut line) {
            line = "gcs_refer_faction_player".to_string();
        }
        line.push_str("_short");
        line
    }
    pub fn get_destination_line(object_id: ObjectId) -> String {
        let mut line = String::new();
        let mut base = BaseId::none();
        SpaceObjects::get_docking_target(object_id, &mut base);
        if base != BaseId::none() {
            Self::get_base_prefix(base, &mut line);
        } else {
            let mut r#type = ObjectType::None;
            SpaceObjects::get_type(object_id, &mut r#type);
            if !r#type.is_gate() {
                return line;
            }

            let mut system = SystemId::none();
            let mut gate = ObjectId::none();
            SpaceObjects::get_jump_target(object_id, &mut system, &mut gate);
            GameApi::translate_system_to_message_id_prefix(system, &mut line);
        }

        line.push('-');
        line
    }
    pub fn get_ship_line(npc: &Rc<dyn NpcDirectives>) -> String {
        let mut line = String::new();
        GameApi::translate_ship_to_message_id_prefix(
            npc.npc_directives_base().ship_archetype,
            &mut line,
        );
        line
    }
    pub fn get_system_line(system: SystemId) -> String {
        let mut line = String::new();
        GameApi::translate_system_to_message_id_prefix(system, &mut line);
        line.push('-');
        line
    }
    pub fn get_good_line(good: GoodId) -> String {
        let mut line = String::new();
        GameApi::translate_good_to_message_id_prefix(good, &mut line);
        line
    }
    pub fn number_line(line: &str, plural: bool, suffix: &str) -> String {
        format!("{}{}{}", line, if plural { "_p" } else { "_s" }, suffix)
    }
    pub fn number_text(number: i32, suffix: &str) -> String {
        format!("gcs_misc_number_{}{}", number, suffix)
    }
    pub fn dock_type_line(dock_type: TerminalType, suffix: &str) -> String {
        match dock_type {
            TerminalType::Berth => format!("gcs_dockrequest_todock{}", suffix),
            TerminalType::MoorSmall | TerminalType::MoorMedium | TerminalType::MoorLarge => {
                format!("gcs_dockrequest_tomoor{}", suffix)
            }
            TerminalType::Ring => format!("gcs_dockrequest_toland{}", suffix),
            _ => String::new(),
        }
    }
    pub fn dock_clear_line(dock_type: TerminalType, voice: u32) -> String {
        let line = match dock_type {
            TerminalType::Berth => "gcs_docklaunch_clear_berth",
            TerminalType::MoorSmall | TerminalType::MoorMedium | TerminalType::MoorLarge => {
                "gcs_docklaunch_clear_moor"
            }
            TerminalType::Ring => "gcs_docklaunch_clear_ring",
            _ => "",
        };
        Self::get_line_variant(line, "-", voice)
    }
    pub fn flee_reason_line(reason: ShipAiIContentCallbackFleeReason, voice: u32) -> String {
        match reason {
            ShipAiIContentCallbackFleeReason::SceneTooTough => {
                Self::get_line_variant("gcs_combat_fleereason_tough", "-", voice)
            }
            ShipAiIContentCallbackFleeReason::Damaged => {
                Self::get_line_variant("gcs_combat_fleereason_damaged", "-", voice)
            }
            ShipAiIContentCallbackFleeReason::NoWeapons => {
                Self::get_line_variant("gcs_combat_fleereason_noweapons", "-", voice)
            }
            _ => Self::get_line_variant("gcs_combat_fleereason_other", "-", voice),
        }
    }
    pub fn health_line(ship: ObjectId, voice: u32) -> String {
        let mut health = 0.0f32;
        SpaceObjects::get_relative_health(ship, &mut health);
        if (health as f64) < 0.3 {
            return Self::get_line_variant("gcs_fidget_saystatus_damagelarge", "-", voice);
        }
        if (health as f64) < 0.75 {
            return Self::get_line_variant("gcs_fidget_saystatus_damagemedium", "-", voice);
        }
        if health < 1.0 {
            return Self::get_line_variant("gcs_fidget_saystatus_damagesmall", "-", voice);
        }
        Self::get_line_variant("gcs_fidget_saystatus_damagenone", "-", voice)
    }
    pub fn get_call_sign_line(
        part: CallSignPart,
        ship: &Rc<dyn NpcDirectives>,
        suffix: Option<&str>,
    ) -> String {
        let npc = if ship.is_npc_ship() {
            Some(
                (ship.clone() as Rc<dyn Any>)
                    .downcast::<NpcShip>()
                    .unwrap_or_else(|_| panic!("Unable to cast object to type 'NpcShip'.")),
            )
        } else {
            None
        };
        let mut line = String::new();
        match part {
            CallSignPart::Kind => {
                if let Some(npc) = &npc {
                    match npc.get_behavior_type() {
                        MetaBehaviorType::Trade => {
                            line = if GcsSpeakers::in_group(&npc.npc_directives_rc()) {
                                "gcs_dhail_mbid_traders"
                            } else {
                                "gcs_dhail_mbid_trader"
                            }
                            .to_string();
                            Self::add_legality(&mut line, npc);
                        }
                        MetaBehaviorType::PatrolPath
                        | MetaBehaviorType::Wander
                        | MetaBehaviorType::PatrolGuide => {
                            line = if GcsSpeakers::in_group(&npc.npc_directives_rc()) {
                                "gcs_dhail_mbid_patrollers"
                            } else {
                                "gcs_dhail_mbid_patrol"
                            }
                            .to_string();
                            Self::add_legality(&mut line, npc);
                        }
                        _ => {}
                    }
                }
            }
            CallSignPart::Designation => {
                if let Some(npc) = &npc {
                    let mut designation = StringId::None;
                    if npc
                        .get_ship_reputation()
                        .try_get_formation_designation(&mut designation)
                    {
                        line = format!(
                            "gcs_refer_formationdesig_{}",
                            format_d2(
                                designation
                                    .0
                                    .wrapping_sub(Self::FORMATION_DESIGNATION_BASE.0)
                                    as i32
                            )
                        );
                    }
                } else {
                    line = "gcs_refer_formationdesig_01".to_string();
                }
            }
            CallSignPart::Wing => {
                if let Some(npc) = &npc {
                    let mut number = 0;
                    if npc
                        .get_ship_reputation()
                        .try_get_formation_number(&mut number)
                    {
                        if let Some(suffix) = suffix {
                            line = format!("gcs_misc_number_{}{}", number, suffix);
                        } else {
                            line = format!("gcs_misc_number_{}", number);
                        }
                    }
                } else {
                    let player = ContentPlayer::find_by_ship(ship.get_id());
                    if let Some(player) = player {
                        line = format!("gcs_misc_number_{}", player.client.slot() % 20 + 1);
                    }
                }
            }
            CallSignPart::Number => {
                if let Some(npc) = &npc {
                    let mut number = 0;
                    npc.get_ship_reputation().get_wing_number(&mut number);
                    line = format!("gcs_misc_number_{}-", number);
                } else {
                    line = "gcs_misc_number_1-".to_string();
                }
            }
        }
        line
    }
    pub fn get_number_lines(number: i32, suffix: &str) -> Vec<String> {
        if number == 0 {
            return vec![Self::number_text(number, suffix)];
        }

        let mut lines = Vec::new();
        let mut number = number;
        let mut last = true;
        while number > 0 {
            let mut line = format!("gcs_misc_number_{}", number % 10);
            if last {
                line.push_str(suffix);
                last = false;
            }
            lines.insert(0, line);
            number /= 10;
        }
        lines
    }
}

fn format_d2(value: i32) -> String {
    if value < 0 {
        format!("-{:02}", value.unsigned_abs())
    } else {
        format!("{:02}", value)
    }
}
