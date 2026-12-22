use crate::GameRandom;
use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::FormattedTextArgument;
use crate::common::ObjectType;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::content::NpcNameInfo;
use crate::content::NpcReputationInfo;
use crate::content::random_missions::FactionNames;
use crate::content::random_missions::FactionProperties;
use crate::server::GameApi;
use std::rc::Rc;

pub struct NpcNames;

type MadLib = NpcNamesNameMadLib;

impl NpcNames {
    pub fn pick_gender(faction: ReputationGroupId, info: &Rc<NpcReputationInfo>) {
        if let Some(properties) = FactionProperties::find(faction) {
            let mut gender = info.gender.get();
            properties.pick_gender(&mut gender);
            info.gender.set(gender);
        }
    }
    pub fn create(
        faction: ReputationGroupId,
        name: NpcNameInfo,
        info: &Rc<NpcReputationInfo>,
        personal: bool,
    ) -> bool {
        info.affiliation.set(faction);
        let names = FactionNames::require(faction);
        if name.rank == 0 {
            if personal {
                info.name.begin_mad_lib(MadLib::NAME_PERSONAL);
                info.name.append_string(names.get_short_name());
                Self::append_formation(&info.name, &names, name);
            }
            if name.level != 0 {
                info.call_sign.begin_mad_lib(MadLib::CALL_SIGN_RANKED);
                info.call_sign
                    .append_string(names.get_rank_designation(name.level));
            } else {
                info.call_sign.begin_mad_lib(MadLib::CALL_SIGN_PLAIN);
            }
            let (first, last) = names.pick_name(info.gender.get(), true);
            info.call_sign.append_string(first);
            info.call_sign.append_string(last);
            return true;
        }
        let mut r#type = ObjectType::None;
        GameApi::get_type(name.ship_archetype, &mut r#type);
        let fighter = r#type.is_fighter_or_freighter();
        if name.ship_count == 1 {
            info.name.begin_mad_lib(if fighter {
                MadLib::NAME_FIGHTER
            } else {
                MadLib::NAME_LARGE_SHIP
            });
        } else if fighter {
            info.name.begin_mad_lib(if name.number == 0 {
                MadLib::NAME_FIGHTER_WING
            } else {
                MadLib::NAME_FIGHTER_NUMBERED
            });
        } else {
            info.name.begin_mad_lib(MadLib::NAME_LARGE_SHIP_WING);
        }
        info.name.append_string(names.get_short_name());
        info.name.append_string(names.get_text(name.rank as i32));
        Self::append_formation(&info.name, &names, name);
        let call_sign = info.call_sign.clone();
        if fighter {
            if name.ship_count == 1 {
                call_sign.begin_mad_lib(MadLib::CALL_SIGN_FIGHTER);
            } else {
                call_sign.begin_mad_lib(if name.number == 0 {
                    MadLib::CALL_SIGN_FIGHTER_WING
                } else {
                    MadLib::CALL_SIGN_FIGHTER_NUMBERED
                });
            }
            if call_sign.string_id.get() != MadLib::CALL_SIGN_FIGHTER_NUMBERED {
                call_sign.append_string(names.get_rank_designation(name.level));
                let (first, last) = names.pick_name(info.gender.get(), true);
                call_sign.append_string(first);
                call_sign.append_string(last);
            } else {
                call_sign.append_string(MadLib::NUMBER_TEXT);
                call_sign.append_int(name.number);
                call_sign.append_string(names.get_rank_designation(name.level));
                call_sign.append_string(names.pick_last_name(info.gender.get(), true));
            }
            return true;
        }
        call_sign.begin_mad_lib(if name.ship_count == 1 {
            MadLib::CALL_SIGN_LARGE_SHIP
        } else {
            MadLib::CALL_SIGN_LARGE_SHIP_WING
        });
        let mut archetype_name_id = StringId::None;
        GameApi::get_ship_name_id(name.ship_archetype, &mut archetype_name_id);
        call_sign.append_string(archetype_name_id);
        call_sign.append_string(names.large_ship_designation.get());
        let mut ship_name = StringId::None;
        names.pick_large_ship_name(&mut ship_name, true);
        call_sign.append_string(ship_name);
        true
    }
    pub fn get_call_sign(
        call_sign: &Rc<FormattedText>,
        first_name: &mut StringId,
        last_name: &mut StringId,
    ) {
        *last_name = FormattedStringIds::IDS_SPACE;
        *first_name = FormattedStringIds::IDS_SPACE;
        match call_sign.string_id.get() {
            MadLib::CALL_SIGN_FIGHTER
            | MadLib::CALL_SIGN_FIGHTER_WING
            | MadLib::CALL_SIGN_RANKED => {
                *first_name = Self::string_of(call_sign, 1);
                *last_name = Self::string_of(call_sign, 2);
            }
            MadLib::CALL_SIGN_PLAIN => {
                *first_name = Self::string_of(call_sign, 0);
                *last_name = Self::string_of(call_sign, 1);
            }
            MadLib::CALL_SIGN_FIGHTER_NUMBERED => {
                *last_name = Self::string_of(call_sign, 3);
            }
            _ => {}
        }
    }
    pub fn get_large_ship_name(call_sign: &Rc<FormattedText>, ship_name: &mut StringId) {
        *ship_name = FormattedStringIds::IDS_SPACE;
        if let MadLib::CALL_SIGN_LARGE_SHIP | MadLib::CALL_SIGN_LARGE_SHIP_WING =
            call_sign.string_id.get()
        {
            *ship_name = Self::string_of(call_sign, 2);
        }
    }
    pub fn get_formation_designation(name: &Rc<FormattedText>, designation: &mut StringId) -> bool {
        *designation = FormattedStringIds::IDS_SPACE;
        match name.string_id.get() {
            MadLib::NAME_FIGHTER
            | MadLib::NAME_LARGE_SHIP
            | MadLib::NAME_LARGE_SHIP_WING
            | MadLib::NAME_FIGHTER_NUMBERED
            | MadLib::NAME_FIGHTER_WING => {
                *designation = Self::string_of(name, 2);
                true
            }
            MadLib::NAME_PERSONAL => {
                *designation = Self::string_of(name, 1);
                true
            }
            _ => false,
        }
    }
    pub fn get_formation_number(name: &Rc<FormattedText>, number: &mut i32) -> bool {
        *number = -1;
        match name.string_id.get() {
            MadLib::NAME_FIGHTER
            | MadLib::NAME_LARGE_SHIP
            | MadLib::NAME_LARGE_SHIP_WING
            | MadLib::NAME_FIGHTER_NUMBERED
            | MadLib::NAME_FIGHTER_WING => {
                *number = Self::value_of(name, 3);
                true
            }
            MadLib::NAME_PERSONAL => {
                *number = Self::value_of(name, 2);
                true
            }
            _ => false,
        }
    }
    pub fn get_wing_number(value: &mut i32) {
        *value = GameRandom::index(5) + 1;
    }
    fn string_of(text: &Rc<FormattedText>, position: i32) -> StringId {
        Self::argument_at(text, position).string_id()
    }
    fn value_of(text: &Rc<FormattedText>, position: i32) -> i32 {
        Self::argument_at(text, position).number.get() as i32
    }
    fn argument_at(text: &Rc<FormattedText>, position: i32) -> Rc<FormattedTextArgument> {
        let mut value = text.arguments.borrow().clone();
        let mut index = 0;
        while index < position {
            let Some(current) = value else {
                break;
            };
            value = current.next.borrow().clone();
            index += 1;
        }
        value.expect("The text lacks an argument.")
    }
    fn append_formation(name: &Rc<FormattedText>, names: &Rc<FactionNames>, info: NpcNameInfo) {
        let mut designation = info.first_name;
        let mut number = info.last_name as i32;
        if designation != StringId::None {
            names.use_formation(designation, number);
        } else {
            names.pick_formation(&mut designation, &mut number, true);
        }
        name.append_string(designation);
        name.append_int(number as u32);
    }
}

pub struct NpcNamesNameMadLib;

impl NpcNamesNameMadLib {
    pub const NAME_FIGHTER: StringId = StringId(16151);
    pub const CALL_SIGN_FIGHTER: StringId = StringId(16152);
    pub const NAME_LARGE_SHIP: StringId = StringId(16153);
    pub const CALL_SIGN_LARGE_SHIP: StringId = StringId(16154);
    pub const NAME_LARGE_SHIP_WING: StringId = StringId(16155);
    pub const CALL_SIGN_LARGE_SHIP_WING: StringId = StringId(16156);
    pub const NAME_FIGHTER_NUMBERED: StringId = StringId(16157);
    pub const CALL_SIGN_FIGHTER_NUMBERED: StringId = StringId(16158);
    pub const NUMBER_TEXT: StringId = StringId(16159);
    pub const NAME_FIGHTER_WING: StringId = StringId(16160);
    pub const CALL_SIGN_FIGHTER_WING: StringId = StringId(16161);
    pub const CALL_SIGN_RANKED: StringId = StringId(16162);
    pub const CALL_SIGN_PLAIN: StringId = StringId(16163);
    pub const NAME_PERSONAL: StringId = StringId(16164);
}
