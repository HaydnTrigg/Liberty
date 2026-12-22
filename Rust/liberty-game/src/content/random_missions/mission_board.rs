use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::MissionCreateInfo;
use crate::content::MissionCreator;
use crate::content::random_missions::DestroyMissionCreator;
use crate::content::systems::SystemInfo;
use liberty_files::ini::Numbers;
use std::rc::Rc;

pub struct MissionBoard;

impl MissionBoard {
    pub const RANDOM_MISSION_TIME: f32 = 360.0;
    pub fn create_mission_creator(info: &Rc<dyn MissionCreateInfo>) -> bool {
        let creator: Rc<dyn MissionCreator> = DestroyMissionCreator::new();
        *info.mission_create_info_base().creator.borrow_mut() = Some(creator);
        true
    }
    pub fn load_pending_system(system: SystemId) {
        let module = ContentModule::current();
        if module.loaded_systems.borrow().contains(&system) {
            return;
        }
        module.loaded_systems.borrow_mut().push(system);
        SystemInfo::require(system).load(false);
    }
    pub fn unload_pending_systems() {
        let module = ContentModule::current();
        loop {
            let first = match module.loaded_systems.borrow().first() {
                Some(first) => *first,
                None => break,
            };
            SystemInfo::require(first).unload();
            module.loaded_systems.borrow_mut().remove(0);
        }
    }
    pub fn write_float(file: &mut String, name: Option<&str>, value: f32) {
        file.push_str(&format!(
            "{} = {}\r\n",
            name.unwrap_or(""),
            Numbers::format_g(value as f64)
        ));
    }
}
