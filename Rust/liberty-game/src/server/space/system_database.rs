use crate::common::AnimationDatabase;
use crate::common::GameMode;
use crate::common::SystemId;
use crate::common::Universe;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::space::ObjectList;
use indexmap::IndexSet;
use std::rc::Rc;

pub struct SystemDatabase;

impl SystemDatabase {
    pub fn startup() {
        let module = ServerModule::current();
        let mut system = Universe::get_first_system();
        while let Some(current) = system {
            let id = current.get_id();
            let existing = module.system_map.borrow().get(&id).cloned();
            let star_system = match existing {
                Some(star_system) => star_system,
                None => {
                    let star_system = Self::copy_of_new_system();
                    module
                        .system_map
                        .borrow_mut()
                        .insert(id, star_system.clone());
                    star_system
                }
            };
            star_system.set_system(id);
            system = Universe::get_next_system();
        }
    }
    pub fn shutdown() {
        let module = ServerModule::current();
        let systems: Vec<Rc<StarSystem>> = module.system_map.borrow().values().cloned().collect();
        for system in &systems {
            if system.started.get() {
                system.shutdown();
            }
        }
        let systems: Vec<Rc<StarSystem>> = module.system_map.borrow().values().cloned().collect();
        for system in systems.iter().rev() {
            system.delete();
        }
        module.system_map.borrow_mut().clear();
        module.global_solar_map.borrow_mut().clear();
        module.global_non_solar_map.borrow_mut().clear();
    }
    pub fn update(delta: f32) {
        if !GameMode::is_single_player() {
            AnimationDatabase::update(delta);
        }

        let module = ServerModule::current();
        let mut updated: IndexSet<SystemId> = IndexSet::new();
        let mut player = module.players.next_active_player(None);
        while let Some(current) = player {
            if updated.insert(current.system.get()) {
                let system = module
                    .system_map
                    .borrow()
                    .get(&current.system.get())
                    .cloned();
                if let Some(system) = system {
                    system.update(delta);
                }
            }
            player = module.players.next_active_player(Some(&current));
        }
    }
    pub fn copy_of_new_system() -> Rc<StarSystem> {
        let system = StarSystem::new();
        *system.ships.borrow_mut() = ObjectList::new();
        *system.loot.borrow_mut() = ObjectList::new();
        *system.solars.borrow_mut() = ObjectList::new();
        *system.guided.borrow_mut() = ObjectList::new();
        *system.bullets.borrow_mut() = ObjectList::new();
        *system.mines.borrow_mut() = ObjectList::new();
        *system.counter_measures.borrow_mut() = ObjectList::new();
        *system.asteroids.borrow_mut() = ObjectList::new();
        system.active.borrow_mut().clear();
        system.dead.borrow_mut().clear();
        system
    }
}
