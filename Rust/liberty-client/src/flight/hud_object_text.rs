use crate::common::FormattedStringExtensionsTrait;
use crate::common::ResourceStrings;
use crate::common::WString;
use crate::common::utf16_length;
use crate::flight::ClientObjectCast;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectNames;
use crate::flight::ObjectTextLines;
use crate::flight::Space;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetNavMap;
use crate::screens::Player;
use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::FormattedText;
use liberty_game::common::Loot;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::Solar;
use liberty_game::common::StringId;
use liberty_game::common::Universe;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static HUD_OBJECT_TEXT_LAST_DOCK_TARGET: Cell<BaseId> = Cell::new(Default::default());
    static HUD_OBJECT_TEXT_LAST_DOCK_BASE_NAME: Cell<StringId> = Cell::new(Default::default());
}

pub struct HudObjectText;

impl HudObjectText {
    pub const IDS_SYSTEM_SEPARATOR: StringId = StringId(1377);
    pub const IDS_BASE_SUFFIX: StringId = StringId(1378);
    pub fn last_dock_target() -> BaseId {
        HUD_OBJECT_TEXT_LAST_DOCK_TARGET.with(Cell::get)
    }
    pub fn set_last_dock_target(value: BaseId) {
        HUD_OBJECT_TEXT_LAST_DOCK_TARGET.with(|cell| cell.set(value));
    }
    pub fn last_dock_base_name() -> StringId {
        HUD_OBJECT_TEXT_LAST_DOCK_BASE_NAME.with(Cell::get)
    }
    pub fn set_last_dock_base_name(value: StringId) {
        HUD_OBJECT_TEXT_LAST_DOCK_BASE_NAME.with(|cell| cell.set(value));
    }
    pub fn type_name(r#type: ObjectType) -> StringId {
        match r#type {
            ObjectType::Moon => StringId(0x563),
            ObjectType::Planet => StringId(0x44B),
            ObjectType::Sun => StringId(0x564),
            ObjectType::BlackHole => StringId(0x565),
            ObjectType::Satellite | ObjectType::MissionSatellite => StringId(0x566),
            ObjectType::DockingRing => StringId(0x567),
            ObjectType::JumpGate => StringId(0x568),
            ObjectType::TradelaneRing => StringId(0x4FA),
            ObjectType::Station => StringId(0x44C),
            ObjectType::Waypoint => ResourceStrings::IDS_WAYPOINT,
            ObjectType::AirlockGate => StringId(0x56A),
            ObjectType::JumpHole => StringId(0x56B),
            ObjectType::WeaponsPlatform => StringId(0x56C),
            ObjectType::DestroyableDepot => StringId(0x56D),
            _ => StringId::None,
        }
    }
    pub fn append_faction(text: &mut String, short_name: StringId) {
        let faction = ResourceStrings::load(short_name, 128);
        if faction != " " {
            text.push_str(&faction);
            text.push_str(" - ");
        }
    }
    pub fn append_units(object: Option<&Rc<dyn SimpleObject>>, text: &mut String) {
        if let Some(loot) =
            Loot::cast_game_object(object.map(|object| object.game_object_rc()).as_ref())
            && loot.units.get() > 1
        {
            text.push_str(&format!(" ({})", loot.units.get() as i32));
        }
    }
    pub fn append_location(object: &Rc<dyn SimpleObject>, text: &mut String) {
        let mut buffer = String::new();
        if let Some(system) = Universe::get_system(Player::system()) {
            text.push_str(&ResourceStrings::load(
                system.get_name(),
                NeuroNet::BUFFER_SIZE,
            ));
            buffer = ResourceStrings::load(Self::IDS_SYSTEM_SEPARATOR, NeuroNet::BUFFER_SIZE);
            text.push_str(&buffer);
        }
        NeuroNetNavMap::get_grid_square(object.get_position(), &mut buffer);
        text.push_str(&buffer);
    }
    pub fn dock_base_name(target: BaseId, name: StringId) -> StringId {
        if target == Self::last_dock_target() {
            return Self::last_dock_base_name();
        }
        let mut name = name;
        let mut other = ObjectDatabase::first(ObjectKind::Solar);
        while let Some(object) = other {
            let mut base = BaseId::none();
            object.get_base(&mut base);
            if base == target {
                if let Some(solar) = SimpleObjectBase::cast(object.common_object().as_ref()) {
                    name = ObjectNames::get_name_resource_id(Some(&solar));
                    Self::set_last_dock_target(target);
                    Self::set_last_dock_base_name(name);
                }
                break;
            }
            other = object.client_game_object_base().next.borrow().clone();
        }
        name
    }
    pub fn get_lane_end_name(ring: &Rc<Solar>, next: bool, name: &mut StringId) -> bool {
        let mut ring = ring.clone();
        loop {
            let id = if next {
                ring.get_next_trade_ring()
            } else {
                ring.get_previous_trade_ring()
            };
            if id == ObjectId::none() {
                break;
            }
            let Some(following) = ObjectDatabase::find_by_id(id, ObjectKind::Any)
                .and_then(|object| Solar::cast_game_object_2(object.common_object().as_ref()))
            else {
                return false;
            };
            ring = following;
        }
        *name = ring.tradelane_space_name.get();
        true
    }
    pub fn get_lane_name(object: &Rc<dyn SimpleObject>, name: &mut String, size: i32) -> bool {
        let solar = Solar::cast_game_object_2(Some(&object.game_object_rc()));
        let (Some(player), Some(solar)) = (Space::get_player(), solar) else {
            return false;
        };

        let mut forward = object.get_orientation() * Vector::new(0.0, 0.0, -1.0);
        forward.normalize();
        let center = object.get_position();
        let offset = -(forward.x * center.x + forward.y * center.y + forward.z * center.z);
        let position = player.get_position();
        let ahead =
            position.x * forward.x + position.y * forward.y + position.z * forward.z + offset > 0.0;

        let mut start_name = StringId::None;
        if !Self::get_lane_end_name(&solar, false, &mut start_name) {
            return false;
        }
        let mut end_name = StringId::None;
        if !Self::get_lane_end_name(&solar, true, &mut end_name) {
            return false;
        }
        if start_name == StringId::None || end_name == StringId::None {
            return false;
        }
        if ahead {
            std::mem::swap(&mut start_name, &mut end_name);
        }

        let mut buffer = ResourceStrings::load(start_name, 255);
        let length = utf16_length(&buffer) as i32 + 2;
        if length >= size {
            return false;
        }
        *name = buffer;
        name.push_str("->");
        buffer = ResourceStrings::load(end_name, 255);
        if utf16_length(&buffer) as i32 + length >= size {
            return false;
        }
        name.push_str(&buffer);
        true
    }
    pub fn get(
        object: &Rc<dyn SimpleObject>,
        text: &Rc<WString>,
        lines: ObjectTextLines,
        with_faction: bool,
    ) -> bool {
        let size = NeuroNet::BUFFER_SIZE;
        let mut result = String::new();
        let mut buffer = String::new();
        let name_line = lines == ObjectTextLines::Name || lines == ObjectTextLines::Both;
        let details = lines == ObjectTextLines::Details || lines == ObjectTextLines::Both;
        let r#type = object.simple_object_base().r#type.get();
        let name = ObjectNames::get_name_resource_id(Some(object));
        let game_object = object.game_object_rc();

        let mut listed = false;
        if let Some(simple) = ObjectDatabase::find_kind(Some(&game_object), ObjectKind::Any)
            .and_then(|client| client.as_client_simple())
            && r#type.is_solar()
        {
            listed = simple.client_simple_base().listed.get();
        }

        if (r#type == ObjectType::MissionSatellite || listed) && name != StringId::None {
            if name_line {
                result = ResourceStrings::load(name, size);
            }
            if lines == ObjectTextLines::Both {
                result.push('\n');
            }
            if details {
                Self::append_location(object, &mut result);
            }
            text.copy_from_text(Some(&result));
            return true;
        }

        let equipped = EquippedObjectBase::cast_game_object(Some(&game_object));
        let mut affiliation = ReputationGroupId::default();
        let known = equipped.as_ref().is_some_and(|equipped| {
            ReputationVibe::get_affiliation(equipped.get_vibe(), &mut affiliation, false)
        }) && affiliation != ReputationGroupId::none();
        let Some(known_object) = equipped.clone().filter(|_| known) else {
            if name == StringId::None {
                return false;
            }
            if let Some(equipped) = equipped.filter(|_| r#type.is_ship()) {
                if details {
                    let first = FormattedText::new();
                    let second = FormattedText::new();
                    let mut player = None;
                    if ReputationVibe::get_name(equipped.get_vibe(), &first, &second, &mut player)
                        && object.get_owner_player() != ClientId::none()
                        && player.is_some()
                    {
                        text.copy_from_text(player.as_deref());
                        return true;
                    }
                }
                return false;
            }
            if name_line {
                result = ResourceStrings::load(name, size);
            }
            if r#type == ObjectType::Loot {
                if !name_line {
                    return false;
                }
                Self::append_units(Some(object), &mut result);
                text.copy_from_text(Some(&result));
                return true;
            }
            if lines == ObjectTextLines::Both {
                result.push('\n');
            }
            if details {
                Self::append_location(object, &mut result);
            }
            text.copy_from_text(Some(&result));
            return true;
        };
        let equipped = known_object;

        let short_name = Reputation::get_short_name(affiliation);
        if r#type.is_ship() {
            let first = FormattedText::new();
            let second = FormattedText::new();
            let mut player = None;
            if ReputationVibe::get_name(equipped.get_vibe(), &first, &second, &mut player) {
                let empty = first.string_id.get() == StringId::None;
                if name_line && !empty {
                    first.format(&mut result, size);
                }
                if lines == ObjectTextLines::Both && !empty {
                    result.push('\n');
                }
                if details {
                    if let Some(player) =
                        player.filter(|_| object.get_owner_player() != ClientId::none())
                    {
                        result.push_str(&player);
                    } else {
                        if empty
                            && short_name != StringId::None
                            && short_name != StringId::Invalid
                            && with_faction
                        {
                            Self::append_faction(&mut result, short_name);
                        }
                        second.format(&mut buffer, size);
                        result.push_str(&buffer);
                    }
                }
                text.copy_from_text(Some(&result));
                return true;
            }
        }

        if equipped.is_base() && short_name != StringId::None {
            if name_line {
                result = ResourceStrings::load(short_name, size);
                result.push_str(&ResourceStrings::load(Self::IDS_BASE_SUFFIX, size));
            }
            if lines == ObjectTextLines::Both {
                result.push('\n');
            }
            if details {
                result.push_str(&ResourceStrings::load(name, size));
            }
            text.copy_from_text(Some(&result));
            return true;
        }

        let type_name = Self::type_name(r#type);
        let ids = if type_name != StringId::None {
            type_name
        } else {
            name
        };
        if name_line {
            let mut base_name = short_name;
            if r#type == ObjectType::DockingRing && equipped.get_dock_target() != BaseId::none() {
                base_name = Self::dock_base_name(equipped.get_dock_target(), base_name);
            }
            result = ResourceStrings::load(base_name, size);
            buffer = ResourceStrings::load(ids, size);
            result.push(' ');
            result.push_str(&buffer);
        }
        if r#type == ObjectType::Loot {
            if !name_line {
                return false;
            }
            Self::append_units(Some(object), &mut result);
            text.copy_from_text(Some(&result));
            return true;
        }
        if lines == ObjectTextLines::Both {
            result.push('\n');
        }
        if details {
            if r#type == ObjectType::TradelaneRing && Self::get_lane_name(object, &mut buffer, size)
            {
                result.push_str(&buffer);
                text.copy_from_text(Some(&result));
                return true;
            }
            if matches!(
                r#type,
                ObjectType::TradelaneRing | ObjectType::JumpGate | ObjectType::JumpHole
            ) {
                result.push_str(&ResourceStrings::load(name, size));
                text.copy_from_text(Some(&result));
                return true;
            }
            Self::append_location(object, &mut result);
        }
        text.copy_from_text(Some(&result));
        true
    }
    pub fn is_shown_faction(short_name: StringId) -> bool {
        const UNKNOWN_FACTION_NAME: StringId = StringId(0x30386);
        const UNKNOWN_FACTION_SHORT_NAME: StringId = StringId(0x303B8);
        short_name != StringId::None
            && short_name != StringId::Invalid
            && short_name != UNKNOWN_FACTION_NAME
            && short_name != UNKNOWN_FACTION_SHORT_NAME
    }
}
