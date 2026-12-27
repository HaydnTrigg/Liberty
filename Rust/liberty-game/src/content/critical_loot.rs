use crate::GameRandom;
use crate::common::ReputationGroupId;
use crate::content::ContentModule;
use crate::content::KillableSolar;
use crate::content::encounters::LootGoal;
use crate::content::random_missions::VignetteCriticalLoot;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;

pub struct CriticalLoot;

impl CriticalLoot {
    pub const FILE: &str = "RandomMissions\\VignetteCriticalLoot.ini";
    pub fn read(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("critical_loot") {
                continue;
            }
            let loot = VignetteCriticalLoot::new();
            ContentModule::current()
                .critical_loots
                .borrow_mut()
                .push(loot.clone());
            while ini.read_value() {
                if ini.is_value("faction") {
                    let mut all_factions = loot.all_factions.get();
                    KillableSolar::read_factions(ini, &mut all_factions, &loot.factions);
                    loot.all_factions.set(all_factions);
                } else if ini.is_value("archetype") {
                    let mut archetype = loot.archetype.get();
                    GameApi::get_equipment_id(&mut archetype, Some(&ini.get_string(0)));
                    loot.archetype.set(archetype);
                } else if ini.is_value("name") {
                    loot.description_index.set(ini.get_int(0));
                } else if ini.is_value("type") {
                    let mut value_index: u32 = 0;
                    while !ini.is_empty(value_index) {
                        let r#type = ini.get_string(value_index);
                        if eq_ignore_case(&r#type, "destroy") {
                            loot.goals.add_unique(&LootGoal::Destroy);
                        } else if eq_ignore_case(&r#type, "tractor") {
                            loot.goals.add_unique(&LootGoal::Tractor);
                        } else if eq_ignore_case(&r#type, "return") {
                            loot.goals.add_unique(&LootGoal::Return);
                        }
                        value_index += 1;
                    }
                }
            }
        }
    }
    pub fn find(faction: ReputationGroupId, goal: LootGoal) -> Option<Rc<VignetteCriticalLoot>> {
        let mut found = Vec::new();
        for loot in ContentModule::current().critical_loots.borrow().iter() {
            if (loot.all_factions.get() || loot.factions.base.borrow().contains(&faction))
                && loot.goals.base.borrow().contains(&goal)
            {
                found.push(loot.clone());
            }
        }
        if !found.is_empty() {
            Some(found[GameRandom::element_index(&found) as usize].clone())
        } else {
            None
        }
    }
    pub fn census() -> Vec<Rc<VignetteCriticalLoot>> {
        ContentModule::current().critical_loots.borrow().clone()
    }
}
