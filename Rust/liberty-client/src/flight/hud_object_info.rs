use crate::flight::ClientObjectCast;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::screens::Player;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::ShieldEquip;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_game::common::StringId;
use liberty_game::common::VisitState;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static HUD_OBJECT_INFO_NO_SHIELDS_ID: Cell<ObjectId> = Cell::new(ObjectId::from_nickname(Some("Ku07_02")));
}

pub struct HudObjectInfo;

impl HudObjectInfo {
    pub const IDS_TYPE_MOON: StringId = StringId(1184);
    pub const IDS_TYPE_PLANET: StringId = StringId(1185);
    pub const IDS_TYPE_SUN: StringId = StringId(1186);
    pub const IDS_TYPE_SATELLITE: StringId = StringId(1187);
    pub const IDS_TYPE_JUMP_GATE: StringId = StringId(1188);
    pub const IDS_TYPE_TRADELANE_RING: StringId = StringId(1189);
    pub const IDS_TYPE_STATION: StringId = StringId(1190);
    pub const IDS_TYPE_OTHER: StringId = StringId(1191);
    pub fn no_shields_id() -> ObjectId {
        HUD_OBJECT_INFO_NO_SHIELDS_ID.with(Cell::get)
    }
    pub fn set_no_shields_id(value: ObjectId) {
        HUD_OBJECT_INFO_NO_SHIELDS_ID.with(|cell| cell.set(value));
    }
    pub fn get_shield_points(object: &Rc<dyn EquippedObject>) -> (f32, f32, bool) {
        let mut capacity = 0.0;
        let mut strength = 0.0;
        let mut active = false;
        if object.get_id() == Self::no_shields_id() {
            return (capacity, strength, active);
        }

        for equipment in object
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Shield, false)
        {
            let Some(shield) = ShieldEquip::cast_equip_2(Some(&equipment)) else {
                continue;
            };

            let max = shield.get_max_hit_points();
            let offline =
                FloatConversion::float_to_int(shield.offline_threshold.get() * max) as f32;
            let mut points = max - offline;
            if points < 0.0 {
                points = 0.0;
            }
            capacity += points;
            if shield.is_active() {
                active = true;
            }
            if shield.is_functioning() {
                points = shield.get_hit_points() - offline;
                if points < 0.0 {
                    points = 0.0;
                }
                strength += points;
            }
        }
        (capacity, strength, active)
    }
    pub fn is_unvisited_solar(object: &Rc<dyn SimpleObject>) -> bool {
        let game_object = object.game_object_rc();
        if let Some(client) = ObjectDatabase::find_kind(Some(&game_object), ObjectKind::Any) {
            let mut r#type = ObjectType::None;
            client.query_object_type(&mut r#type);
            if (r#type.is_solar() || r#type.is_ship() || r#type == ObjectType::Loot)
                && client
                    .require_client_simple()
                    .client_simple_base()
                    .listed
                    .get()
            {
                return false;
            }
        }
        if let Some(solar) = Solar::cast_game_object_2(Some(&game_object)) {
            let visit = solar.visit_value.get();
            let mut state = VisitState::default();
            Player::get_visited_state(object.get_id().value, &mut state);
            if !state.contains(VisitState::Seen) && !visit.contains(VisitState::Seen) {
                return true;
            }
        }
        false
    }
    pub fn get_visit_state(object: Option<&Rc<dyn SimpleObject>>) -> VisitState {
        if let Some(solar) =
            Solar::cast_game_object_2(object.map(|object| object.game_object_rc()).as_ref())
        {
            let visit = solar.visit_value.get();
            let mut state = VisitState::default();
            Player::get_visited_state(solar.get_id().value, &mut state);
            return state | visit;
        }
        VisitState::Seen
    }
    pub fn get_type_name(object: &Rc<dyn SimpleObject>) -> StringId {
        match object.get_object_type() {
            ObjectType::Moon => Self::IDS_TYPE_MOON,
            ObjectType::Planet => Self::IDS_TYPE_PLANET,
            ObjectType::Sun => Self::IDS_TYPE_SUN,
            ObjectType::Satellite | ObjectType::MissionSatellite => Self::IDS_TYPE_SATELLITE,
            ObjectType::JumpGate => Self::IDS_TYPE_JUMP_GATE,
            ObjectType::TradelaneRing => Self::IDS_TYPE_TRADELANE_RING,
            ObjectType::Station => Self::IDS_TYPE_STATION,
            _ => Self::IDS_TYPE_OTHER,
        }
    }
}
