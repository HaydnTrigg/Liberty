use crate::LinkedListNode;
use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::ArchetypeRoot;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::CostumeDescriptions;
use crate::common::EquipmentItemVector;
use crate::common::FormattedStringIds;
use crate::common::GameMode;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::GoodType;
use crate::common::Hierarchy;
use crate::common::ICommReferrable;
use crate::common::IdString;
use crate::common::Loadout;
use crate::common::NicknameId;
use crate::common::ObjectType;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::Universe;
use crate::content::ContentModule;
use crate::server::ControllerMessage;
use crate::server::ControllerTimer;
use crate::server::Controllers;
use crate::server::Saves;
use crate::server::ServerModule;
use crate::server::SessionSettings;
use crate::server::messages::TimerExpiredMessage;
use crate::server::players::PlayerFiles;
use crate::server::space::GameServer;
use glam::{Mat3, Vec3};
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::rc::Rc;

pub struct GameApi;

impl GameApi {
    pub const MAX_FIRED_TIMERS: u32 = 128;
    pub fn dll_load_library(file: &str) -> Option<Rc<ContentModule>> {
        let units: Vec<u16> = file.encode_utf16().collect();
        let path = if file.starts_with('\\') || (units.len() > 1 && units[1] == b':' as u16) {
            file.to_string()
        } else {
            let dll_path = ServerModule::current().dll_path.borrow().clone();
            FileSystem::full_path(&PlayerFiles::make_path(Some(&dll_path), Some(file), None))
        };

        if Controllers::is_module(Some(&path), "Content") {
            return Some(ContentModule::load());
        }
        Log::warning(&format!("failed to load mission DLL '{}'", path));
        None
    }
    pub fn translate_good_to_message_id_prefix(good: GoodId, prefix: &mut String) {
        let Some(good_info) = GoodList::find_by_id(good) else {
            return;
        };
        *prefix = good_info.get_message_id_prefix();
    }
    pub fn translate_ship_to_message_id_prefix(archetype_id: ArchetypeId, prefix: &mut String) {
        let Some(ship) = Archetype::get_ship(archetype_id) else {
            return;
        };
        *prefix = ship.get_message_id_prefix();
    }
    pub fn translate_system_to_message_id_prefix(system: SystemId, prefix: &mut String) {
        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };
        *prefix = universe_system.get_message_id_prefix();
    }
    pub fn single_player() -> bool {
        GameMode::is_single_player()
    }
    pub fn session() -> SessionSettings {
        ServerModule::current().session.get()
    }
    pub fn get_ship_name_id(archetype_id: ArchetypeId, name: &mut StringId) {
        if !archetype_id.is_valid() {
            return;
        }

        let Some(ship) = Archetype::get_ship(archetype_id) else {
            return;
        };
        *name = ship.archetype_root_base().ids_name.get();
    }
    pub fn find_hardpoint(
        name: Option<&str>,
        archetype_id: ArchetypeId,
        position: &mut Vec3,
        orientation: &mut Mat3,
    ) {
        let Some(ship) = Archetype::get_ship(archetype_id) else {
            return;
        };

        let file = ship.archetype_root_base().archetype_file.borrow().value();
        let (loaded, mut archetype) = Archetype::load(Some(&file));
        if !loaded {
            return;
        }

        Hierarchy::archetype_hardpoint_position_orientation(
            archetype.as_ref().map(|lease| lease.archetype()),
            name,
            position,
            orientation,
        );
        if let Some(lease) = archetype.as_mut() {
            lease.dispose();
        }
    }
    pub fn get_ship_id(archetype_id: &mut ArchetypeId, nickname: Option<&str>) {
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return;
        };
        *archetype_id = Archetype::get_ship_id(IdString::new_name(Some(nickname)));
    }
    pub fn get_type(archetype_id: ArchetypeId, r#type: &mut ObjectType) {
        if !archetype_id.is_valid() {
            return;
        }
        let Some(ship) = Archetype::get_ship(archetype_id) else {
            return;
        };
        *r#type = ship.archetype_root_base().r#type.get();
    }
    pub fn get_max_hit_points(archetype_id: ArchetypeId, hit_pts: &mut i32) {
        if !archetype_id.is_valid() {
            return;
        }
        let Some(solar) = Archetype::get_solar(archetype_id) else {
            return;
        };
        *hit_pts = FloatConversion::float_to_int(solar.archetype_root_base().hit_points.get());
    }
    pub fn get_good_properties(good: GoodId, volume: &mut f32) {
        if !good.is_valid() {
            return;
        }

        let Some(equipment) = Archetype::get_equipment(GoodList::get_archetype_id(good)) else {
            return;
        };
        *volume = equipment.archetype_equipment_base().volume.get();
    }
    pub fn is_commodity(good: GoodId, commodity: &mut bool) {
        let Some(good_info) = GoodList::find_by_id(good) else {
            return;
        };
        *commodity = good_info.r#type.get() == GoodType::Commodity;
    }
    pub fn get_cargo_hold_size(archetype_id: ArchetypeId, volume: &mut u32) {
        *volume = 0;
        if !archetype_id.is_valid() {
            return;
        }
        let Some(ship) = Archetype::get_ship(archetype_id) else {
            return;
        };
        *volume = FloatConversion::float_to_int(ship.hold_size.get()) as u32;
    }
    pub fn get_loadout_id(loadout: &mut u32, nickname: Option<&str>) -> bool {
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return false;
        };
        let id = Loadout::get_id(Some(nickname));
        if id == 0 {
            return false;
        }
        *loadout = id;
        true
    }
    pub fn get_loadout(equipment: &Rc<EquipmentItemVector>, loadout: u32) {
        if loadout == 0 {
            return;
        }
        let Some(map) = Loadout::get(loadout) else {
            return;
        };
        equipment.copy_from(&map.equipment);
    }
    pub fn get_equipment_id(archetype_id: &mut ArchetypeId, nickname: Option<&str>) {
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return;
        };
        *archetype_id = Archetype::get_equipment_id(IdString::new_name(Some(nickname)));
    }
    pub fn get_good_id(good: &mut GoodId, nickname: Option<&str>) -> bool {
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return false;
        };
        let Some(good_info) = GoodList::find_by_nickname(Some(nickname)) else {
            return false;
        };
        *good = good_info.good_id.get();
        good.is_valid()
    }
    pub fn translate_archetype_to_good(archetype_id: ArchetypeId, good: &mut GoodId) {
        if archetype_id == ArchetypeId::none() {
            return;
        }
        *good = GoodList::get_good_id(archetype_id);
    }
    pub fn get_voice_id(voice: &mut u32, nickname: Option<&str>) {
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return;
        };
        *voice = NicknameId::create(Some(nickname));
    }
    pub fn get_costume_id(costume_id: &mut i32, nickname: Option<&str>) -> bool {
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return false;
        };
        let found = CostumeDescriptions::required().find_costume_name(Some(nickname));
        *costume_id = match found {
            Some(found) => found.id.get() as i32,
            None => 0,
        };
        *costume_id != 0
    }
    pub fn get_game_time(seconds: &mut f64) {
        *seconds = GameServer::get_game_time();
    }
    pub fn next_system_id(system: &mut SystemId) -> bool {
        let mut universe_system = Universe::get_first_system();
        if *system != SystemId::none() {
            while let Some(current) = universe_system {
                let found = current.get_id() == *system;
                universe_system = Universe::get_next_system();
                if found {
                    break;
                }
            }
        }

        let Some(universe_system) = universe_system else {
            return false;
        };
        *system = universe_system.get_id();
        true
    }
    pub fn next_base_id(base: &mut BaseId) -> bool {
        let mut universe_base = Universe::get_first_base();
        if *base != BaseId::none() {
            while let Some(current) = universe_base {
                let found = current.get_id() == *base;
                universe_base = Universe::get_next_base();
                if found {
                    break;
                }
            }
        }

        let Some(universe_base) = universe_base else {
            return false;
        };
        *base = universe_base.get_id();
        true
    }
    pub fn get_system_id(system: &mut SystemId, nickname: Option<&str>) -> bool {
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return false;
        };
        let id = Universe::get_system_id(Some(nickname));
        if !id.is_valid() {
            return false;
        }
        *system = id;
        true
    }
    pub fn get_base_id(base: &mut BaseId, nickname: Option<&str>) -> bool {
        *base = BaseId::none();
        let Some(nickname) = nickname.filter(|nickname| !nickname.is_empty()) else {
            return false;
        };

        let id = Universe::get_base_id(Some(nickname));
        if !id.is_valid() {
            return false;
        }
        *base = id;
        true
    }
    pub fn build_system_reader(ini: &mut IniReader, system: SystemId) {
        ini.close();

        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };

        let mut path = String::new();
        Universe::get_filename(&mut path, &universe_system.get_file());
        if !ini.open(&path) {
            Log::error(&format!("missing System file '{}'", path));
        }
    }
    pub fn get_base_nickname(nickname: &mut String, size: u32, base: BaseId) {
        let Some(universe_base) = Universe::get_base(base) else {
            return;
        };
        let text = universe_base
            .get_nickname()
            .expect("The base has no nickname.");
        let needed = text.encode_utf16().count() as u32 + 1;
        if size < needed {
            return;
        }
        *nickname = text;
    }
    pub fn get_bases(system: SystemId, bases: &mut [BaseId], max_bases: u32, count: &mut u32) {
        let mut found = 0u32;
        let mut base = Universe::get_first_base();
        while let Some(current) = base {
            if current.get_system() == system && found < max_bases {
                bases[found as usize] = current.get_id();
                found += 1;
            }
            base = Universe::get_next_base();
        }
        *count = found;
    }
    pub fn get_system(system: &mut SystemId, base: BaseId) -> bool {
        *system = SystemId::none();
        let Some(universe_base) = Universe::get_base(base) else {
            return false;
        };
        *system = universe_base.get_system();
        true
    }
    pub fn set_timer(controller: u32, expired: &Rc<TimerExpiredMessage>, seconds: f32) {
        if seconds < 0.0 {
            return;
        }

        let timer = ControllerTimer::new();
        timer.controller.set(controller);
        timer.expired.copy_from(expired);
        timer.seconds_left.set(seconds);
        ServerModule::current().timers.add_last(timer);
    }
    pub fn get_nickname_id(nickname: Option<&str>) -> u32 {
        NicknameId::create(nickname)
    }
    pub fn save(client: ClientId, description: StringId) {
        let module = ServerModule::current();
        if module.session.get().saves == Saves::Slots && module.players.is_logged_in(client) {
            if description == FormattedStringIds::IDS_SPACE {
                module.players.get(client).save();
            } else {
                module.players.get(client).save_string_id(description);
            }
        }
    }
    pub fn get_nav_map_scale(system: SystemId, scale: &mut f32) {
        *scale = 0.0;
        let Some(universe_system) = Universe::get_system(system) else {
            return;
        };
        *scale = universe_system.get_nav_map_scale();
    }
    pub fn update_timers(delta: f32) {
        let mut fired: Option<Vec<Rc<LinkedListNode<Rc<ControllerTimer>>>>> = None;
        let mut count = 0u32;

        let module = ServerModule::current();
        let timers = &module.timers;
        let mut node = timers.first();
        while let Some(current) = node {
            let timer = current.value();
            timer.seconds_left.set(timer.seconds_left.get() - delta);
            if count < Self::MAX_FIRED_TIMERS && timer.seconds_left.get() < 0.0 {
                fired.get_or_insert_with(Vec::new).push(current.clone());
                count += 1;
                if count == Self::MAX_FIRED_TIMERS {
                    Log::warning(&format!(
                        "{:x} timers are trying to fire on the same frame.  Only 64 will fire now.  The next ones will fire on the next frame.",
                        timers.count() as u32
                    ));
                }
            }
            node = current.next();
        }

        let Some(fired) = fired else {
            return;
        };
        for fired_node in &fired {
            let timer = fired_node.value();
            let expired: Rc<dyn ControllerMessage> = timer.expired.clone();
            Controllers::send_message(timer.controller.get(), &expired);
            timers.remove_node(fired_node);
        }
    }
    pub fn report_free_terminal(terminal: i32) {
        ServerModule::current().free_terminal.set(terminal);
    }
}

#[derive(Default)]
pub struct GameApiCargoEnumeratorBase;

impl GameApiCargoEnumeratorBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait GameApiCargoEnumerator: Any {
    fn game_api_cargo_enumerator_base(&self) -> &GameApiCargoEnumeratorBase;
    fn game_api_cargo_enumerator_rc(&self) -> Rc<dyn GameApiCargoEnumerator>;
    fn cargo(&self, good: GoodId, id: u16);
}
