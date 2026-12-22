use crate::common::FormattedStringIds;
use crate::content::SpaceNpc;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionNag;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;

pub struct MissionNags;

impl MissionNags {
    pub const NAG_DISTANCE: f32 = 4000.0;
    pub const NAG_TIME: f32 = 20.0;
    pub const NAG_APPROACH: f32 = 900.0;
    pub const NAG_COUNT: i32 = 4;
    pub fn find_nag_npc(mission: &Rc<dyn MissionBase>, object_name: &str) -> Option<Rc<SpaceNpc>> {
        if eq_ignore_case(object_name, "none") {
            return None;
        }
        let ship = mission.find_mission_ship(object_name)?;
        let id = ship.mission_ship_base().npc_nickname.get().id;
        mission.mission_base().npcs.borrow().get(&id).cloned()
    }
    pub fn set_nag_speaker(
        nag: &Rc<dyn MissionNag>,
        mission: &Rc<dyn MissionBase>,
        npc: Option<&Rc<SpaceNpc>>,
    ) {
        let base = nag.mission_nag_base();
        base.client.set(mission.mission_base().owner_client.get());
        base.system.set(mission.owner_system().get_id());
        *base.costume.borrow_mut() = npc.map(|npc| npc.costume.borrow().clone());
        base.voice.set(match npc {
            Some(npc) => npc.voice.get(),
            None => 0,
        });
        base.individual_name.set(match npc {
            Some(npc) => npc.individual_name.get(),
            None => FormattedStringIds::IDS_SPACE,
        });
    }
    pub fn read_nag_combat(
        ini: &mut IniReader,
        index: u32,
        in_combat: &mut bool,
        out_of_combat: &mut bool,
    ) {
        if ini.is_empty(index) {
            return;
        }
        let value = ini.get_string(index);
        if eq_ignore_case(&value, "NAG_IN_COMBAT") {
            *in_combat = true;
            *out_of_combat = false;
        } else if eq_ignore_case(&value, "NAG_OUT_OF_COMBAT") {
            *in_combat = false;
            *out_of_combat = true;
        } else if eq_ignore_case(&value, "NAG_ALWAYS") {
            *in_combat = true;
            *out_of_combat = true;
        }
    }
}
