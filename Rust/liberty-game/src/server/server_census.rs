use crate::common::BaseId;
use crate::common::CensusScope;
use crate::common::CensusWriter;
use crate::common::CommonCensus;
use crate::common::FuseAction;
use crate::common::FuseDatabaseBase;
use crate::common::RoomId;
use crate::common::SpaceObjectDatabase;
use crate::common::SystemId;
use crate::content::ContentCensus;
use crate::content::ContentModule;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::bases::BaseDatabase;
use crate::server::bases::BaseRoom;
use crate::server::bases::BroadcastRecord;
use crate::server::bases::IBroadcastRecord;
use crate::server::bases::RecordList;
use crate::server::bases::ServerBaseInfo;
use crate::server::space::DamageGroupAction;
use crate::server::space::DamageHardpointAttachmentAction;
use crate::server::space::DamageRootAction;
use crate::server::space::DestroyGroupAction;
use crate::server::space::DestroyHardpointAttachmentAction;
use crate::server::space::DestroyRootAction;
use crate::server::space::DumpCargoAction;
use crate::server::space::GameServer;
use crate::server::space::IgniteFuseAction;
use crate::server::space::ImpulseAction;
use crate::server::space::MakeInvincibleAction;
use crate::server::space::ServerFuseDatabase;
use crate::server::space::TumbleAction;
use liberty_files::DataFolder;
use liberty_platform::Log;
use liberty_platform::starts_with_ignore_case;
use std::any::Any;
use std::rc::Rc;

pub struct ServerCensus;

impl ServerCensus {
    pub fn write_records<T: BroadcastRecord + IBroadcastRecord + ?Sized + 'static>(
        census: &Rc<CensusWriter>,
        key: &str,
        records: &Rc<RecordList<T>>,
    ) {
        let scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), records.get_records().len() as i64);
        for (index, record) in records.get_records().into_iter().enumerate() {
            let element = CensusScope::new(census.clone(), &format!("[{}]", index));
            census.hex(Some("id"), record.get_id());
            census.integer(
                Some("client"),
                record.broadcast_record_base().client.get().value as i64,
            );
            element.dispose();
        }
        scope.dispose();
    }
    pub fn data_relative(path: &str) -> String {
        let directory = DataFolder::root();
        if !directory.is_empty() && starts_with_ignore_case(path, &directory) {
            return path[directory.len()..]
                .trim_start_matches(['\\', '/'])
                .to_string();
        }
        path.to_string()
    }
    pub fn census_game(census: &Rc<CensusWriter>) {
        census.section(Some("server.game"));
        let module = ServerModule::current();
        let initial_world = module.initial_world.borrow().clone();
        census.text(Some("game.initial_world"), Some(&initial_world));
        census.double(Some("game.time"), GameServer::get_game_time());

        census.section(Some("server.system"));
        let systems: Vec<(SystemId, Rc<StarSystem>)> = module
            .system_map
            .borrow()
            .iter()
            .map(|(id, system)| (*id, system.clone()))
            .collect();
        for (id, system) in &systems {
            let scope = CensusScope::new(census.clone(), &format!("system 0x{:08x}", id.value));
            census.hex(
                Some("id"),
                match system.get_system() {
                    Some(universe_system) => universe_system.get_id().value,
                    None => 0,
                },
            );
            census.flag(Some("started"), system.started.get());
            census.integer(Some("ships"), system.ships.borrow().count() as i64);
            census.integer(Some("solars"), system.solars.borrow().count() as i64);
            census.integer(Some("loot"), system.loot.borrow().count() as i64);
            census.integer(Some("asteroids"), system.asteroids.borrow().count() as i64);
            scope.dispose();
        }
        let list_scope = CensusScope::new(census.clone(), "system");
        census.integer(Some("count"), systems.len() as i64);
        list_scope.dispose();
    }
    pub fn action_name(action: &Rc<dyn FuseAction>) -> Option<String> {
        let any: &dyn Any = action.as_ref();
        let name = if any.is::<IgniteFuseAction>() {
            "ignite_fuse"
        } else if any.is::<DestroyRootAction>() {
            "destroy_root"
        } else if any.is::<DamageRootAction>() {
            "damage_root"
        } else if any.is::<DestroyGroupAction>() {
            "destroy_group"
        } else if any.is::<DamageGroupAction>() {
            "damage_group"
        } else if any.is::<DestroyHardpointAttachmentAction>() {
            "destroy_hp_attachment"
        } else if any.is::<DamageHardpointAttachmentAction>() {
            "damage_hp_attachment"
        } else if any.is::<ImpulseAction>() {
            "impulse"
        } else if any.is::<TumbleAction>() {
            "tumble"
        } else if any.is::<MakeInvincibleAction>() {
            "make_invincible"
        } else if any.is::<DumpCargoAction>() {
            "dump_cargo"
        } else {
            "unknown"
        };
        Some(name.to_string())
    }
    pub fn write_census(path: &str, with_common: bool) -> bool {
        let Some(census) = CensusWriter::create(path) else {
            Log::error(&format!("cannot write the census to '{}'", path));
            return false;
        };

        if with_common {
            CommonCensus::write(&census);
        }

        let mut complete = true;
        if ContentModule::is_loaded() {
            ContentCensus::write(&census);
        } else {
            Log::error("Content.dll is not loaded or has no census");
            complete = false;
        }

        Self::census_game(&census);
        Self::write_bases(&census);
        Self::write_fuses(&census);

        if !census.close() {
            Log::error(&format!("cannot write the census to '{}'", path));
            return false;
        }
        complete
    }
    pub fn write_bases(census: &Rc<CensusWriter>) {
        census.section(Some("server.base"));
        let database = BaseDatabase::get();
        let mut index = 0;
        let bases = database.bases.borrow().clone();
        for base in &bases {
            let scope = CensusScope::new(census.clone(), &format!("base[{}]", index));
            index += 1;
            census.hex(Some("id"), base.id.value);
            census.hex(Some("data"), base.data.get_base_id().value);
            Self::write_records(census, "mission", &base.missions);
            Self::write_records(census, "news", &base.news);
            census.integer(Some("clients"), base.clients.borrow().len() as i64);

            let rooms = CensusScope::new(census.clone(), "room");
            census.integer(Some("count"), base.rooms.len() as i64);
            for (room_index, room) in base.rooms.iter().enumerate() {
                let element = CensusScope::new(census.clone(), &format!("[{}]", room_index));
                census.hex(Some("id"), room.id.value);
                census.hex(Some("data"), room.data.room_id.get().value);
                census.hex(Some("start_room"), room.get_start_room().value);
                census.integer(Some("placements"), room.get_placement_count() as i64);
                Self::write_records(census, "character", &room.characters);
                Self::write_records(census, "behavior", &room.behaviors);
                Self::write_records(census, "ambient", &room.ambients);
                census.integer(Some("clients"), room.clients.borrow().len() as i64);
                element.dispose();
            }
            rooms.dispose();
            scope.dispose();
        }
        {
            let scope = CensusScope::new(census.clone(), "base");
            census.integer(Some("count"), index as i64);
            scope.dispose();
        }

        let list_scope = CensusScope::new(census.clone(), "base_db");
        let base_map: Vec<(BaseId, Rc<ServerBaseInfo>)> = database
            .base_map
            .borrow()
            .iter()
            .map(|(id, base)| (*id, base.clone()))
            .collect();
        census.integer(Some("base_map"), base_map.len() as i64);
        for (id, base) in &base_map {
            census.hex(
                Some(&format!("base_map 0x{:08x}", id.value)),
                base.get_id().value,
            );
        }
        let room_map: Vec<(RoomId, Rc<BaseRoom>)> = database
            .room_map
            .borrow()
            .iter()
            .map(|(id, room)| (*id, room.clone()))
            .collect();
        census.integer(Some("room_map"), room_map.len() as i64);
        for (id, room) in &room_map {
            census.hex(
                Some(&format!("room_map 0x{:08x}", id.value)),
                room.get_id().value,
            );
        }
        census.integer(
            Some("character_map"),
            database.character_rooms.borrow().len() as i64,
        );
        census.integer(
            Some("behavior_map"),
            database.behavior_rooms.borrow().len() as i64,
        );
        census.integer(
            Some("mission_map"),
            database.mission_bases.borrow().len() as i64,
        );
        census.integer(Some("news_map"), database.news_bases.borrow().len() as i64);
        census.integer(
            Some("ambient_map"),
            database.ambient_rooms.borrow().len() as i64,
        );
        list_scope.dispose();
    }
    pub fn write_fuses(census: &Rc<CensusWriter>) {
        census.section(Some("server.fuse"));
        {
            let scope = CensusScope::new(census.clone(), "fuse_file");
            let files = FuseDatabaseBase::with_fuse_ini_files(|files| files.borrow().clone());
            census.integer(Some("count"), files.len() as i64);
            for (index, file) in files.iter().enumerate() {
                census.text(
                    Some(&format!("[{}]", index)),
                    Some(&Self::data_relative(file)),
                );
            }
            scope.dispose();
        }

        let fuses = ServerFuseDatabase::get_fuses();
        for (id, fuse) in &fuses {
            let scope = CensusScope::new(census.clone(), &format!("fuse 0x{:08x}", id));
            census.hex(Some("name"), fuse.base.name.get().id);
            census.real(Some("lifetime"), fuse.base.lifetime.get());
            census.flag(Some("death_fuse"), fuse.base.death_fuse.get());
            census.flag(Some("randomize"), fuse.base.randomize.get());
            census.flag(Some("destroy_root"), fuse.destroy_root.get());
            census.integer(Some("burnings"), fuse.base.burnings.borrow().len() as i64);

            let actions_scope = CensusScope::new(census.clone(), "action");
            let actions = fuse.base.actions.borrow().clone();
            census.integer(Some("count"), actions.len() as i64);
            for (index, (time, action)) in actions.iter().enumerate() {
                let element = CensusScope::new(census.clone(), &format!("[{}]", index));
                let name = Self::action_name(action);
                census.text(Some("kind"), name.as_deref());
                census.real(Some("key"), *time);
                census.real(Some("at_t"), action.fuse_action_base().trigger_time.get());
                census.real(
                    Some("at_t_max"),
                    action.fuse_action_base().trigger_time_max.get(),
                );

                let any: &dyn Any = action.as_ref();
                if let Some(ignite) = any.downcast_ref::<IgniteFuseAction>() {
                    census.hex(Some("fuse"), ignite.fuse.get().id);
                    census.real(Some("fuse_t"), ignite.fuse_start_time.get());
                } else if let Some(damage) = any.downcast_ref::<DamageRootAction>() {
                    census.integer(Some("hitpoints"), damage.hitpoints.get() as i64);
                    census.flag(Some("relative"), damage.relative.get());
                } else if let Some(destroy) = any.downcast_ref::<DestroyGroupAction>() {
                    census.text(
                        Some("group_name"),
                        Some(&destroy.group_name.borrow().value()),
                    );
                    census.integer(Some("fate"), destroy.fate.get().0 as i64);
                } else if let Some(damage) = any.downcast_ref::<DamageGroupAction>() {
                    census.text(
                        Some("group_name"),
                        Some(&damage.group_name.borrow().value()),
                    );
                    census.integer(Some("hitpoints"), damage.hitpoints.get() as i64);
                    census.flag(Some("relative"), damage.relative.get());
                } else if let Some(destroy) = any.downcast_ref::<DestroyHardpointAttachmentAction>()
                {
                    census.text(Some("hardpoint"), Some(&destroy.hardpoint.borrow().value()));
                    census.integer(Some("fate"), destroy.fate.get().0 as i64);
                } else if let Some(damage) = any.downcast_ref::<DamageHardpointAttachmentAction>() {
                    census.text(Some("hardpoint"), Some(&damage.hardpoint.borrow().value()));
                    census.integer(Some("hitpoints"), damage.hitpoints.get() as i64);
                    census.flag(Some("relative"), damage.relative.get());
                } else if let Some(impulse) = any.downcast_ref::<ImpulseAction>() {
                    census.text(Some("hardpoint"), Some(&impulse.hardpoint.borrow().value()));
                    census.real(Some("force"), impulse.force.get());
                    census.real(Some("radius"), impulse.radius.get());
                    census.real(Some("damage"), impulse.damage.get());
                    census.vector(Some("pos_offset"), impulse.position_offset.get());
                } else if let Some(tumble) = any.downcast_ref::<TumbleAction>() {
                    census.real(Some("ang_drag_scale"), tumble.angular_drag_scale.get());
                    census.vector(Some("turn_throttle_low"), tumble.turn_throttle_low.get());
                    census.vector(Some("turn_throttle_high"), tumble.turn_throttle_high.get());
                    census.real(Some("throttle_low"), tumble.throttle_low.get());
                    census.real(Some("throttle_high"), tumble.throttle_high.get());
                    census.flag(Some("engine_kill"), tumble.engine_kill.get());
                } else if let Some(invincible) = any.downcast_ref::<MakeInvincibleAction>() {
                    census.flag(Some("turn_on"), invincible.turn_on.get());
                } else if let Some(dump) = any.downcast_ref::<DumpCargoAction>() {
                    census.text(
                        Some("origin_hardpoint"),
                        Some(&dump.origin_hardpoint.borrow().value()),
                    );
                }
                element.dispose();
            }
            actions_scope.dispose();
            scope.dispose();
        }
        let list_scope = CensusScope::new(census.clone(), "fuse");
        census.integer(Some("count"), fuses.len() as i64);
        list_scope.dispose();
    }
}
