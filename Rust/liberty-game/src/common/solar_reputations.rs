use crate::common::Archetype;
use crate::common::ArchetypeSolar;
use crate::common::FormattedText;
use crate::common::IdString;
use crate::common::Reputation;
use crate::common::ReputationVibe;
use crate::common::Side;
use crate::common::StringId;
use liberty_files::ini::IniReader;
use std::rc::Rc;

pub struct SolarReputations;

impl SolarReputations {
    pub fn find(nickname: IdString) -> i32 {
        if ReputationVibe::verify(nickname.get_id() as i32) {
            return nickname.get_id() as i32;
        }
        -1
    }
    pub fn create_vibe(
        nickname: IdString,
        ids_name: StringId,
        group: &str,
        infocard: StringId,
        solar_archetype: Option<&Rc<ArchetypeSolar>>,
    ) {
        let vibe = nickname.get_id() as i32;
        let name = FormattedText::new();
        let short_name = FormattedText::new();
        name.begin_mad_lib(ids_name);
        Side::each(|| {
            ReputationVibe::alloc(vibe);
            ReputationVibe::set_affiliation(vibe, Reputation::get_id(group), false);
            ReputationVibe::set_name(vibe, &name, &short_name, None);
            ReputationVibe::set_infocard(vibe, infocard);
            if let Some(solar_archetype) = solar_archetype {
                ReputationVibe::set_rank(vibe, solar_archetype.toughness.get() as u32);
            }
        });
    }
    pub fn read_object_reputation(ini: &mut IniReader) {
        let mut nickname = IdString::new();
        let mut group = String::new();
        let mut ids_name = StringId::None;
        let mut infocard = StringId::None;
        let mut solar_archetype: Option<Rc<ArchetypeSolar>> = None;

        while ini.read_value() {
            if ids_name != StringId::None && !nickname.is_empty() && !group.is_empty() {
                break;
            }

            if ini.is_value("nickname") {
                nickname = IdString::new_name(Some(&ini.value()));
            } else if ini.is_value("ids_name") {
                ids_name = StringId::from(ini.get_int(0) as u32);
            } else if ini.is_value("infocard_ids") || ini.is_value("ids_info") {
                infocard = StringId::from(ini.get_int(0) as u32);
            } else if ini.is_value("group") {
                group = ini.value();
            } else if ini.is_value("archetype") {
                solar_archetype = Archetype::get_solar(Archetype::get_solar_id(
                    IdString::new_name(Some(&ini.value())),
                ));
            }
        }

        if !nickname.is_empty() {
            Self::create_vibe(
                nickname,
                ids_name,
                &group,
                infocard,
                solar_archetype.as_ref(),
            );
        }
    }
    pub fn load(ini: &mut IniReader) {
        while ini.read_header() {
            if ini.is_header("Object") {
                Self::read_object_reputation(ini);
            }
        }
    }
    pub fn clear() {
        Reputation::free_static_vibes();
    }
}
