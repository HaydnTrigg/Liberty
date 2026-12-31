use crate::GameRandom;
use crate::common::Archetype;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeEquippedObject;
use crate::common::ArchetypeGun;
use crate::common::ArchetypeId;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeShip;
use crate::common::BaseData;
use crate::common::BaseId;
use crate::common::BinaryRdlWriter;
use crate::common::CacheString;
use crate::common::CharacterId;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::Commerce;
use crate::common::Costume;
use crate::common::CostumeDescriptions;
use crate::common::CostumePart;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::EquipmentItemVector;
use crate::common::FormattedArgumentType;
use crate::common::FormattedText;
use crate::common::FormattedTextArgument;
use crate::common::FormattedTextNavigationMarker;
use crate::common::GameObject;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::GoodType;
use crate::common::HardpointType;
use crate::common::ISave;
use crate::common::IdString;
use crate::common::LoadingProgress;
use crate::common::Loadout;
use crate::common::MarketGoodInfo;
use crate::common::NetworkQuality;
use crate::common::NewCharacterOptions;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::OrientationMatrices;
use crate::common::PlayerTradeOffer;
use crate::common::RdlEntry;
use crate::common::RdlNode;
use crate::common::RdlWriter;
use crate::common::ReadOnlySpaceObject;
use crate::common::RemotePhysicsController;
use crate::common::RenderDisplayList;
use crate::common::RenderDisplayListBase;
use crate::common::Reputation;
use crate::common::ReputationGroupCallback;
use crate::common::ReputationGroupId;
use crate::common::ReputationRelation;
use crate::common::ReputationVibe;
use crate::common::ReputationVibeNames;
use crate::common::RoomId;
use crate::common::Ship;
use crate::common::StringId;
use crate::common::StyleNode;
use crate::common::SubObjectIds;
use crate::common::SubObjectIdsEquipmentIdMaker;
use crate::common::SystemId;
use crate::common::TextNode;
use crate::common::TextStyle;
use crate::common::Universe;
use crate::common::VisitState;
use crate::server::CharacterData;
use crate::server::CharacterListPacket;
use crate::server::CharacterSetCharacterInfo;
use crate::server::ChatId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::Controllers;
use crate::server::Death;
use crate::server::DestroyType;
use crate::server::IChatServer;
use crate::server::IServer;
use crate::server::InterfaceState;
use crate::server::LoginRequest;
use crate::server::LoginResponseCode;
use crate::server::MissionLogChange;
use crate::server::MissionLogData;
use crate::server::NewCharacterRequest;
use crate::server::PlayerGroup;
use crate::server::RankSource;
use crate::server::Reputations;
use crate::server::Saves;
use crate::server::ServerModule;
use crate::server::ServerReport;
use crate::server::SessionSettings;
use crate::server::StarSystem;
use crate::server::TradeResult;
use crate::server::VisitEntry;
use crate::server::bases::BaseDatabase;
use crate::server::bases::ServerBaseInfo;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::LoginMessage;
use crate::server::messages::LogoutMessage;
use crate::server::messages::PlayerChangedMessage;
use crate::server::messages::ShipChangedMessage;
use crate::server::messages::WriteSaveMessage;
use crate::server::players::Account;
use crate::server::players::BodyPartKey;
use crate::server::players::CharacterRelationCopier;
use crate::server::players::CheatReason;
use crate::server::players::CostumeReader;
use crate::server::players::ListKind;
use crate::server::players::PlayerFiles;
use crate::server::players::SaveGameWriter;
use crate::server::players::directory_name;
use crate::server::players::exe_folder;
use crate::server::space::GameServer;
use crate::server::space::ServerObject;
use crate::server::space::ServerSpace;
use glam::{EulerRot, Mat3, Vec3};
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use liberty_platform::eq_ignore_case;
use liberty_platform::latin1_bytes;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::collections::BTreeSet;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PLAYER_DATA_BODY_PARTS: RefCell<Vec<Rc<BodyPartKey>>> = RefCell::new(Default::default());
    static PLAYER_DATA_CHEAT_REASONS: RefCell<Vec<Option<String>>> = RefCell::new(Default::default());
}

#[derive(Clone, Copy)]
pub struct NewItem<'a> {
    pub archetype_id: ArchetypeId,
    pub hardpoint: &'a CacheString,
    pub count: i32,
    pub status: f32,
    pub equipped: bool,
    pub mission: bool,
}

pub struct PlayerData {
    pub this: Weak<Self>,
    pub account_name: RefCell<String>,
    pub characters: RefCell<BTreeMap<CharacterId, Rc<CharacterData>>>,
    pub character_file: RefCell<CharacterId>,
    pub ship_archetype: Cell<ArchetypeId>,
    pub relative_health: Cell<f32>,
    pub collision_groups: RefCell<Vec<CollisionGroupState>>,
    pub equipment_description_list: Rc<EquipmentItemList>,
    pub rank: Cell<i32>,
    pub money_needed_to_next_rank: Cell<i32>,
    pub comm_costume: RefCell<Costume>,
    pub voice: RefCell<String>,
    pub base_costume: RefCell<Costume>,
    pub reputation_id: Cell<i32>,
    pub money: Cell<i32>,
    pub worth: Cell<i32>,
    pub ship_archetype_when_landing: Cell<ArchetypeId>,
    pub equipment_when_landing: Rc<EquipmentItemList>,
    pub skip_autosave: Cell<bool>,
    pub failed_save_count: Cell<u32>,
    pub client: Cell<ClientId>,
    pub cheat_reported: Cell<bool>,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Mat3>,
    pub weapon_groups: RefCell<String>,
    pub mission_log: RefCell<Vec<Rc<FormattedText>>>,
    pub interface_state: Cell<InterfaceState>,
    pub network_quality: Cell<NetworkQuality>,
    pub paused: Cell<bool>,
    pub visits: RefCell<BTreeMap<u32, VisitState>>,
    pub new_visits: RefCell<Vec<VisitEntry>>,
    pub damage_scale: Cell<f32>,
    pub equipment_id_maker: Rc<SubObjectIdsEquipmentIdMaker>,
    pub trade_offer: RefCell<Option<Rc<PlayerTradeOffer>>>,
    pub trade_partner: Cell<ClientId>,
    pub trade_requests: RefCell<Vec<ClientId>>,
    pub system: Cell<SystemId>,
    pub ship: Cell<ObjectId>,
    pub created_ship: Cell<ObjectId>,
    pub base_2: Cell<BaseId>,
    pub last_base: Cell<BaseId>,
    pub entered_base: Cell<BaseId>,
    pub location: Cell<RoomId>,
    pub account: RefCell<Option<Rc<Account>>>,
    pub group: RefCell<Option<Rc<PlayerGroup>>>,
    pub mission_id: Cell<u32>,
    pub mission_set_by: Cell<ClientId>,
    pub launch_base: Cell<BaseId>,
    pub starting_ring: Cell<IdString>,
    pub sold_goods: RefCell<BTreeMap<GoodId, i32>>,
    pub bought_items: RefCell<BTreeSet<u16>>,
}

impl PlayerData {
    const UNCOUNTED_STACK_SIZE: i32 = 1000000;
    const MAXIMUM_ACCOUNT_NAME_LENGTH: i32 = 39;
    const MAXIMUM_DAMAGE_SCALE: f32 = 2.0;
    pub fn with_body_parts<R>(f: impl FnOnce(&RefCell<Vec<Rc<BodyPartKey>>>) -> R) -> R {
        PLAYER_DATA_BODY_PARTS.with(f)
    }
    pub const MAX_DISTANCE_FROM_SYSTEM_CENTER: f32 = 750000.0;
    pub fn with_cheat_reasons<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        PLAYER_DATA_CHEAT_REASONS.with(f)
    }
    const GET_CHARACTER_NAME_BAD_NAME: &str = ">>>BAD   NAME<<<";
    pub const MAX_MONEY: i32 = 999999999;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            account_name: RefCell::new(String::new()),
            characters: RefCell::new(BTreeMap::new()),
            character_file: RefCell::new(CharacterId::new()),
            ship_archetype: Cell::new(Default::default()),
            relative_health: Cell::new(0.0),
            collision_groups: RefCell::new(Vec::new()),
            equipment_description_list: EquipmentItemList::new(),
            rank: Cell::new(0),
            money_needed_to_next_rank: Cell::new(0),
            comm_costume: RefCell::new(Costume::new()),
            voice: RefCell::new(String::new()),
            base_costume: RefCell::new(Costume::new()),
            reputation_id: Cell::new(-1),
            money: Cell::new(0),
            worth: Cell::new(0),
            ship_archetype_when_landing: Cell::new(Default::default()),
            equipment_when_landing: EquipmentItemList::new(),
            skip_autosave: Cell::new(false),
            failed_save_count: Cell::new(0),
            client: Cell::new(Default::default()),
            cheat_reported: Cell::new(false),
            position: Cell::new(Vec3::ZERO),
            orientation: Cell::new(Mat3::IDENTITY),
            weapon_groups: RefCell::new(String::new()),
            mission_log: RefCell::new(Vec::new()),
            interface_state: Cell::new(Default::default()),
            network_quality: Cell::new(Default::default()),
            paused: Cell::new(false),
            visits: RefCell::new(BTreeMap::new()),
            new_visits: RefCell::new(Vec::new()),
            damage_scale: Cell::new(1.0),
            equipment_id_maker: SubObjectIdsEquipmentIdMaker::new(),
            trade_offer: RefCell::new(None),
            trade_partner: Cell::new(Default::default()),
            trade_requests: RefCell::new(Vec::new()),
            system: Cell::new(Default::default()),
            ship: Cell::new(Default::default()),
            created_ship: Cell::new(Default::default()),
            base_2: Cell::new(Default::default()),
            last_base: Cell::new(Default::default()),
            entered_base: Cell::new(Default::default()),
            location: Cell::new(Default::default()),
            account: RefCell::new(None),
            group: RefCell::new(None),
            mission_id: Cell::new(0),
            mission_set_by: Cell::new(Default::default()),
            launch_base: Cell::new(Default::default()),
            starting_ring: Cell::new(IdString::new()),
            sold_goods: RefCell::new(BTreeMap::new()),
            bought_items: RefCell::new(BTreeSet::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.clear();
        self.equipment_when_landing.delete();
        self.equipment_description_list.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn get_client_id(&self) -> ClientId {
        self.client.get()
    }
    pub fn get_reputation(&self) -> i32 {
        self.reputation_id.get()
    }
    pub fn get_costume(&self) -> Costume {
        self.base_costume.borrow().clone()
    }
    pub fn read_character(&self, path: &str, data: &Rc<CharacterData>) -> bool {
        let Some(text) = PlayerFiles::read_save_game(path) else {
            return false;
        };
        let mut found = false;
        let mut ini = IniReader::new();
        ini.open_text(&text);
        while ini.read_header() {
            LoadingProgress::refresh();
            if !ini.is_header("Player") {
                continue;
            }
            found = true;
            data.position.set(Vec3::ZERO);
            data.orientation.set(Mat3::IDENTITY);
            data.system.set(SystemId::none());
            data.base_2.set(BaseId::none());
            data.room.set(RoomId::none());
            *data.description.borrow_mut() = String::new();
            data.description_string_id.set(StringId::None);
            data.money.set(1968);
            data.interface_state.set(InterfaceState::Default);
            data.story.set(true);
            *data.weapon_groups.borrow_mut() = String::new();
            data.visits.borrow_mut().clear();
            let mut comm_target = data.comm_costume.borrow_mut();
            let mut base_target = data.base_costume.borrow_mut();
            let mut comm_costume = CostumeReader::new(&mut comm_target);
            let mut base_costume = CostumeReader::new(&mut base_target);
            let mut comment_depth = 0;
            while ini.read_value() {
                if ini.is_value("/*") {
                    comment_depth += 1;
                } else if ini.is_value("*/") {
                    comment_depth -= 1;
                }
                if comment_depth > 0 {
                    continue;
                }
                if ini.is_value("name") {
                    *data.name.borrow_mut() = PlayerFiles::hex_to_text(&ini.value());
                } else if ini.is_value("description") {
                    *data.description.borrow_mut() = PlayerFiles::hex_to_text(&ini.value());
                } else if ini.is_value("descrip_strid") {
                    data.description_string_id
                        .set(StringId(ini.get_int(0) as u32));
                } else if ini.is_value("tstamp") {
                    let stamp = if ini.is_empty(0) || ini.is_empty(1) {
                        0
                    } else {
                        ((ini.get_int(0) as u32 as u64) << 32) | ini.get_int(1) as u32 as u64
                    };
                    data.time_stamp.set(stamp);
                } else if ini.is_value("ship_archetype") {
                    data.ship_archetype
                        .set(ArchetypeId::new(Numbers::parse_clamped_unsigned(
                            &ini.value(),
                        )));
                    if data.ship_archetype.get() == ArchetypeId::none() {
                        data.ship_archetype
                            .set(Archetype::get_ship_id(IdString::new_name(Some(
                                &ini.value(),
                            ))));
                    }
                    let ship = Archetype::get_ship(data.ship_archetype.get());
                    if let Some(ship) = ship {
                        ship.get_undamaged_collision_group_list(
                            &mut data.collision_groups.borrow_mut(),
                        );
                        ship.get_undamaged_collision_group_list(
                            &mut data.base_collision_groups.borrow_mut(),
                        );
                    }
                } else if ini.is_value("system") {
                    data.system.set(Universe::get_system_id(Some(&ini.value())));
                    if data.system.get() == SystemId::none() {
                        Log::error(&format!(
                            "game ({}) has invalid system name ({}) in player file ({})",
                            ini.file_name(),
                            ini.value(),
                            path
                        ));
                    }
                } else if ini.is_value("base") {
                    data.base_2.set(Universe::get_base_id(Some(&ini.value())));
                    if data.base_2.get() == BaseId::none() {
                        Log::error(&format!(
                            "game ({}) has invalid base name ({}) in player file ({})",
                            ini.file_name(),
                            ini.value(),
                            path
                        ));
                    }
                } else if ini.is_value("last_base") {
                    data.last_base
                        .set(Universe::get_base_id(Some(&ini.value())));
                    if data.last_base.get() == BaseId::none() {
                        Log::error(&format!(
                            "game ({}) has invalid last_base name ({}) in player file ({})",
                            ini.file_name(),
                            ini.value(),
                            path
                        ));
                    }
                } else if ini.is_value("location") {
                    data.room.set(RoomId::new(ini.get_int(0) as u32));
                } else if ini.is_value("rank") {
                    data.rank.set(ini.get_int(0));
                } else if ini.is_value("story") {
                    data.story.set(ini.get_bool(0));
                } else if ini.is_value("group") || ini.is_value("initial_rep") {
                    let copier = CharacterRelationCopier::new(
                        data.clone(),
                        Reputation::get_id(&ini.value()),
                    );
                    data.relations.borrow_mut().clear();
                    Reputation::enumerate(&(copier as Rc<dyn ReputationGroupCallback>));
                } else if ini.is_value("rep_group") {
                    let nickname = if ini.is_empty(0) {
                        String::new()
                    } else {
                        ini.get_string(0)
                    };
                    data.affiliation.set(Reputation::get_id(&nickname));
                } else if ini.is_value("house") {
                    let relation = ReputationRelation {
                        feelings: ini.get_float(0),
                        group: Reputation::get_id(&ini.get_string(1)),
                    };
                    data.relations.borrow_mut().push(relation);
                } else if ini.is_value("voice") {
                    *data.voice.borrow_mut() = ini.value();
                } else if comm_costume.read(&mut ini, Some("com_"))
                    || base_costume.read(&mut ini, None)
                {
                } else if ini.is_value("money") {
                    data.money
                        .set(FloatConversion::float_to_int(ini.get_float(0)));
                } else if ini.is_value("pos") {
                    data.position.set(Vec3::new(
                        ini.get_float(0),
                        ini.get_float(1),
                        ini.get_float(2),
                    ));
                } else if ini.is_value("rotate") {
                    let angles = Vec3::new(ini.get_float(0), ini.get_float(1), ini.get_float(2));
                    data.orientation
                        .set(OrientationMatrices::from_euler_angles(angles));
                } else if ini.is_value("starting_ring") {
                    data.starting_ring
                        .set(IdString::new_name(Some(&ini.value())));
                } else if ini.is_value("equip")
                    || ini.is_value("base_equip")
                    || ini.is_value("cargo")
                    || ini.is_value("base_cargo")
                {
                    let at_base = ini.is_value("base_equip") || ini.is_value("base_cargo");
                    let cargo = ini.is_value("cargo") || ini.is_value("base_cargo");
                    let list = if at_base {
                        data.base_equipment.clone()
                    } else {
                        data.equipment.clone()
                    };
                    let item = EquipmentItem::new();
                    list.equip.borrow_mut().push(item.clone());
                    if cargo {
                        Loadout::read_cargo_line(&mut ini, &item);
                    } else {
                        Loadout::read_equip_line(&mut ini, &item);
                    }
                    item.id.set(data.equipment_id_maker.create_equipment_id());
                } else if ini.is_value("collision_group") {
                    Self::read_collision_group(
                        &mut ini,
                        data.ship_archetype.get(),
                        &mut data.collision_groups.borrow_mut(),
                    );
                } else if ini.is_value("base_collision_group") {
                    Self::read_collision_group(
                        &mut ini,
                        data.ship_archetype.get(),
                        &mut data.base_collision_groups.borrow_mut(),
                    );
                } else if ini.is_value("wg") {
                    let line = ini.line();
                    let mut weapon_groups = data.weapon_groups.borrow_mut();
                    weapon_groups.push_str(&line);
                    weapon_groups.push('\n');
                } else if ini.is_value("hull_status") {
                    data.hull_status.set(ini.get_float(0));
                } else if ini.is_value("base_hull_status") {
                    data.base_hull_status.set(ini.get_float(0));
                } else if ini.is_value("visit") {
                    let id = ini.get_int(0) as u32;
                    data.visits
                        .borrow_mut()
                        .insert(id, VisitState(ini.get_int(1) as u8));
                } else if ini.is_value("interface") {
                    data.interface_state.set(InterfaceState(ini.get_int(0)));
                } else if ini.is_value("log") {
                    let mut index = 0;
                    let text = self.read_formatted_text(&mut ini, &mut index, 0);
                    data.mission_log.borrow_mut().push(text);
                }
            }
        }
        if BaseData::make_location_id(data.base_2.get(), Some("Deck2")) == data.room.get() {
            data.room
                .set(BaseData::make_location_id(data.base_2.get(), Some("Deck")));
        }
        found
    }
    pub fn read_formatted_text(
        &self,
        ini: &mut IniReader,
        index: &mut i32,
        depth: i32,
    ) -> Rc<FormattedText> {
        let value_count = ini.parameter_count() as i32;
        let string_id = StringId(ini.get_int(*index as u32) as u32);
        *index += 1;
        let count = ini.get_int(*index as u32);
        *index += 1;
        let text = FormattedText::new();
        text.begin_mad_lib(string_id);
        let mut remaining = count;
        while remaining > 0 && *index + 3 <= value_count {
            let number = ini.get_int(*index as u32) as u32;
            *index += 1;
            let r#type = FormattedArgumentType(ini.get_int(*index as u32) as u16);
            *index += 1;
            let flags = ini.get_int(*index as u32) as u8;
            *index += 1;
            let argument = if r#type == FormattedArgumentType::Text {
                if depth == FormattedText::MAX_NESTING {
                    *index = value_count;
                    break;
                }
                FormattedTextArgument::new(self.read_formatted_text(ini, index, depth + 1), flags)
            } else if r#type == FormattedArgumentType::NavigationMarker {
                FormattedTextArgument::new_marker(FormattedTextNavigationMarker::new(), flags)
            } else {
                FormattedTextArgument::new_type_number(r#type, number, flags)
            };
            text.append(Some(argument));
            remaining -= 1;
        }
        text
    }
    pub fn write_costume(save: &Rc<dyn ISave>, prefix: Option<&str>, costume: &Costume) {
        let mut parts = costume.clone();
        for body_part in body_part_keys() {
            let id = parts.part(body_part.part);
            if id == 0 {
                continue;
            }
            let part = CostumeDescriptions::required().find_bodypart(body_part.part, id);
            let name = part.map(|part| part.get_name());
            if let Some(name) = name {
                save.write_string(
                    Some(&format!(
                        "{}{}",
                        prefix.unwrap_or(""),
                        body_part.key.as_deref().unwrap_or("")
                    )),
                    Some(&name),
                );
            }
        }
    }
    pub fn read_collision_group(
        ini: &mut IniReader,
        ship_archetype: ArchetypeId,
        groups: &mut [CollisionGroupState],
    ) {
        let name = CacheString::new_text(Some(&ini.get_string(0)));
        if ship_archetype == ArchetypeId::none() {
            Log::warning(&format!(
                "collision_group {} specified BEFORE ship. Skipping.",
                name.value()
            ));
            return;
        }
        let ship = Archetype::get_ship(ship_archetype);
        let group = match &ship {
            Some(ship) => ship.get_group_by_name(&name),
            None => None,
        };
        let Some(group) = group else {
            let nickname = match &ship {
                Some(ship) => ship.archetype_root_base().nickname.get().get_string(),
                None => String::new(),
            };
            Log::warning(&format!(
                "collision_group({}) not found on ship({}). Skipping.",
                name.value(),
                nickname
            ));
            return;
        };
        for group_description in groups.iter_mut() {
            if group_description.id == group.id.get() {
                group_description.health = ini.get_float(1);
                break;
            }
        }
    }
    pub fn write_equipment(
        writer: &Rc<SaveGameWriter>,
        list: &Rc<EquipmentItemList>,
        cargo_key: Option<&str>,
        equipment_key: Option<&str>,
        all: bool,
    ) {
        let items = list.equip.borrow().clone();
        for item in items {
            if !all && item.temporary.get() {
                continue;
            }
            let Some(equipment) = Archetype::get_equipment(item.get_archetype_id()) else {
                continue;
            };
            if !item.is_equipped() {
                let status = if item.get_status() == 1.0 {
                    String::new()
                } else {
                    PlayerFiles::save_number(item.get_status() as f64)
                };
                let line = format!(
                    "{}, {}, , {}, {}",
                    equipment.get_id(),
                    item.get_count(),
                    status,
                    if item.temporary.get() { 1 } else { 0 }
                );
                writer.write_string(cargo_key, Some(&line));
            } else {
                let line = if item.is_internal() {
                    format!(
                        "{}, , {}",
                        equipment.get_id(),
                        PlayerFiles::save_number(item.get_status() as f64)
                    )
                } else {
                    format!(
                        "{}, {}, {}",
                        equipment.get_id(),
                        item.get_hardpoint().value(),
                        PlayerFiles::save_number(item.get_status() as f64)
                    )
                };
                writer.write_string(equipment_key, Some(&line));
            }
        }
    }
    pub fn write_collision_groups(
        writer: &Rc<SaveGameWriter>,
        ship: Option<&Rc<ArchetypeShip>>,
        groups: &mut [CollisionGroupState],
        key: Option<&str>,
        damaged: bool,
    ) {
        for group_description in groups.iter() {
            if damaged && group_description.health >= 1.0 {
                continue;
            }
            let group = match ship {
                Some(ship) => ship.get_group_by_id(group_description.id),
                None => None,
            };
            if let Some(group) = group {
                writer.write_string(
                    key,
                    Some(&format!(
                        "{}, {}",
                        group.part.borrow().value(),
                        PlayerFiles::save_number(group_description.health as f64)
                    )),
                );
            }
        }
    }
    pub fn write_formatted_text(&self, line: &mut String, text: &Rc<FormattedText>) {
        let mut count = 0u32;
        let mut value = text.arguments.borrow().clone();
        while let Some(current) = value {
            count += 1;
            value = current.next.borrow().clone();
        }
        line.push_str(&format!("{}, {}", text.string_id.get().0, count));
        let mut value = text.arguments.borrow().clone();
        while let Some(current) = value {
            line.push_str(&format!(
                ", {}, {}, {}",
                current.number.get(),
                current.r#type.get().0 as u32,
                current.index.get() as u32
            ));
            if current.r#type.get() == FormattedArgumentType::Text {
                line.push(',');
                self.write_formatted_text(line, &current.required_text());
            }
            value = current.next.borrow().clone();
        }
    }
    pub fn write_save(
        &self,
        file: Option<&str>,
        description: Option<&str>,
        string_id: StringId,
    ) -> bool {
        if SessionSettings::current().saves == Saves::Accounts {
            if self.cheat_reported.get() {
                return false;
            }
            let reason = Self::find_cheat(&self.rc());
            if reason != CheatReason::None {
                self.report_cheat(reason);
                self.cheat_reported.set(true);
                self.send_null_packet();
                return false;
            }
        }
        if SessionSettings::current().death == Death::RespawnAtBase
            && self.relative_health.get() <= 0.0
        {
            self.reload_ship_data();
        }
        self.flush_visits();
        let temporary_path = format!("{}\\temp.fl", PlayerFiles::get_accounts_path());
        let account_name = self.account_name.borrow().clone();
        let path = PlayerFiles::make_path(
            Some(&PlayerFiles::get_account_path(&account_name)),
            file,
            if SessionSettings::current().saves == Saves::Accounts {
                None
            } else {
                Some(PlayerFiles::FILE_EXTENSION)
            },
        );
        let target = if SessionSettings::current().saves == Saves::Slots {
            path.clone()
        } else {
            temporary_path.clone()
        };
        let Some(writer) = SaveGameWriter::open(&target) else {
            Log::warning(&format!("Failed to open {} for writing", target));
            return false;
        };
        *ServerModule::current().last_save_file.borrow_mut() = target.clone();
        writer.write_header(Some("Player"));
        if let Some(description) = description {
            writer.write_string(
                Some("description"),
                Some(&PlayerFiles::text_to_hex(description)),
            );
        }
        if string_id != StringId::None {
            writer.write_uint(Some("descrip_strid"), string_id.0);
        }
        writer.write_line(None);
        let file_time = local_now().file_time();
        writer.write_string(
            Some("tstamp"),
            Some(&format!(
                "{},{}",
                (file_time >> 32) as u32,
                file_time as u32
            )),
        );
        let mut relations =
            vec![ReputationRelation::default(); Reputation::group_count() as usize + 1];
        let first_name = FormattedText::new();
        let last_name = FormattedText::new();
        let mut name: Option<String> = None;
        let mut affiliation = ReputationGroupId::none();
        let mut vibe_rank = 0u32;
        let mut relation_count = 0u8;
        ReputationVibe::get(
            self.reputation_id.get(),
            &mut affiliation,
            &mut vibe_rank,
            &mut relation_count,
            &mut relations,
            ReputationVibeNames {
                first: &first_name,
                second: &last_name,
            },
            &mut name,
        );
        writer.write_string(
            Some("name"),
            Some(&PlayerFiles::text_to_hex(name.as_deref().unwrap_or(""))),
        );
        if SessionSettings::current().rank_source == RankSource::Story {
            vibe_rank = self.rank.get() as u32;
        }
        writer.write_uint(Some("rank"), vibe_rank);
        if SessionSettings::current().saves == Saves::Slots && !SessionSettings::current().story {
            writer.write_string(Some("story"), Some("false"));
        }
        for relation in &relations[..relation_count as usize] {
            let mut nickname = String::new();
            Reputation::get_nickname(&mut nickname, relation.group);
            writer.write_string(
                Some("house"),
                Some(&format!(
                    "{}, {}",
                    PlayerFiles::save_number(relation.feelings as f64),
                    nickname
                )),
            );
        }
        if affiliation != ReputationGroupId::none() {
            let mut nickname = String::new();
            Reputation::get_nickname(&mut nickname, affiliation);
            writer.write_string(Some("rep_group"), Some(&nickname));
        }
        writer.write_int(Some("money"), self.money.get());
        writer.write_line(None);
        let save: Rc<dyn ISave> = writer.clone();
        writer.write_string(Some("voice"), Some(&self.voice.borrow().clone()));
        let comm_costume = self.comm_costume.borrow().clone();
        Self::write_costume(&save, Some("com_"), &comm_costume);
        let base_costume = self.base_costume.borrow().clone();
        Self::write_costume(&save, Some(""), &base_costume);
        writer.write_line(None);
        if let Some(system_info) = Universe::get_system(self.system.get()) {
            writer.write_string(Some("system"), system_info.get_nickname().as_deref());
        }
        if self.ship.get() == ObjectId::none() && !self.base_2.get().is_valid() {
            self.base_2.set(self.last_base.get());
        }
        let mut ship_position = Vec3::ZERO;
        let mut ship_orientation = Mat3::IDENTITY;
        let base_info = Universe::get_base(self.base_2.get());
        let mut live_object: Option<Rc<dyn ServerObject>> = None;
        if let Some(base_info) = base_info {
            writer.write_string(Some("base"), base_info.get_nickname().as_deref());
            writer.write_line(None);
            if SessionSettings::current().death == Death::RespawnAtBase {
                let character_file = self.character_file.borrow().clone();
                let data = self.get_or_add_character(&character_file);
                data.base_hull_status.set(self.relative_health.get());
                let groups = self.collision_groups.borrow().clone();
                let mut base_groups = data.base_collision_groups.borrow_mut();
                base_groups.clear();
                base_groups.extend(groups);
                drop(base_groups);
                data.base_equipment
                    .copy_from(&self.equipment_description_list);
            }
        } else if ServerSpace::find_live_object(self.ship.get(), &mut live_object, &mut None) {
            let object = live_object.clone().expect("The object was not found.");
            let ship_object = ReadOnlySpaceObject::get_common_object(&*object)
                .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok());
            ship_position = ship_object
                .and_then(|ship_object| ship_object.game_object_base().controller.borrow().clone())
                .and_then(|controller| {
                    (controller as Rc<dyn Any>)
                        .downcast::<RemotePhysicsController>()
                        .ok()
                })
                .filter(|controller| controller.get_sample_count() != 0)
                .map_or_else(
                    || object.get_position(),
                    |controller| controller.get_latest_update(),
                );
            writer.write_string(
                Some("pos"),
                Some(&format!(
                    "{},{},{}",
                    PlayerFiles::save_number(ship_position.x as f64),
                    PlayerFiles::save_number(ship_position.y as f64),
                    PlayerFiles::save_number(ship_position.z as f64)
                )),
            );
            ship_orientation = object.get_orientation();
            let (x, y, z) = ship_orientation.to_euler(EulerRot::XYZEx);
            writer.write_string(
                Some("rotate"),
                Some(&format!(
                    "{},{},{}",
                    PlayerFiles::save_number(x.to_degrees() as f64),
                    PlayerFiles::save_number(y.to_degrees() as f64),
                    PlayerFiles::save_number(z.to_degrees() as f64)
                )),
            );
            writer.write_line(None);
        }
        if self.location.get() != RoomId::none() {
            writer.write_uint(Some("location"), self.location.get().value);
        }
        let ship_archetype = if self.ship_archetype.get() != ArchetypeId::none() {
            Archetype::get_ship(self.ship_archetype.get())
        } else {
            None
        };
        if let Some(ship_archetype) = &ship_archetype {
            writer.write_string(
                Some("ship_archetype"),
                Some(&format!("{}", ship_archetype.get_id())),
            );
            if self.relative_health.get() < 1.0 {
                writer.write_float(Some("hull_status"), self.relative_health.get());
            }
            let mut groups = self.collision_groups.borrow().clone();
            Self::write_collision_groups(
                &writer,
                Some(ship_archetype),
                &mut groups,
                Some("collision_group"),
                true,
            );
            writer.write_line(None);
        }
        Self::write_equipment(
            &writer,
            &self.equipment_description_list,
            Some("cargo"),
            Some("equip"),
            SessionSettings::current().saves == Saves::Slots,
        );
        writer.write_line(None);
        let last_base_object = Universe::get_base(self.last_base.get());
        if SessionSettings::current().death == Death::RespawnAtBase
            && let Some(last_base_object) = last_base_object
        {
            let character_file = self.character_file.borrow().clone();
            let data = self.get_or_add_character(&character_file);
            writer.write_string(
                Some("last_base"),
                last_base_object.get_nickname().as_deref(),
            );
            writer.write_line(None);
            writer.write_float(Some("base_hull_status"), data.base_hull_status.get());
            let mut base_groups = data.base_collision_groups.borrow().clone();
            Self::write_collision_groups(
                &writer,
                Archetype::get_ship(self.ship_archetype.get()).as_ref(),
                &mut base_groups,
                Some("base_collision_group"),
                false,
            );
            writer.write_line(None);
            Self::write_equipment(
                &writer,
                &data.base_equipment,
                Some("base_cargo"),
                Some("base_equip"),
                false,
            );
            writer.write_line(None);
        }
        writer.write_line(Some(&self.weapon_groups.borrow().clone()));
        writer.write_line(None);
        let visits = self.visits.borrow().clone();
        for (id, visit) in visits {
            writer.write_string(Some("visit"), Some(&format!("{}, {}", id, visit.0)));
        }
        writer.write_line(None);
        let mission_log = self.mission_log.borrow().clone();
        for text in mission_log {
            let mut line = String::new();
            self.write_formatted_text(&mut line, &text);
            writer.write_string(Some("log"), Some(&line));
        }
        writer.write_line(None);
        writer.write_uint(Some("interface"), self.interface_state.get().0 as u32);
        writer.write_line(None);
        let message = Rc::new_cyclic(|this| WriteSaveMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            client: self.client.get(),
            file: RefCell::new(String::new()),
        });
        Controllers::send_to_all(&(message.clone() as Rc<dyn ControllerMessage>));
        writer.write_text(&message.file.borrow());
        if SessionSettings::current().saves == Saves::Slots {
            GameServer::save_game_time(&save);
        }
        if writer.failed() {
            Log::warning(&format!("Error writing {}", target));
            writer.close();
            PlayerFiles::delete_file(&target);
            return false;
        }
        writer.close();
        if SessionSettings::current().saves == Saves::Accounts {
            PlayerFiles::delete_file(&path);
            let _ = FileSystem::move_file(&temporary_path, &path);
            let character_file = self.character_file.borrow().clone();
            let data = self.get_or_add_character(&character_file);
            data.hull_status.set(self.relative_health.get());
            data.equipment.copy_from(&self.equipment_description_list);
            data.equipment_id_maker.copy_from(&self.equipment_id_maker);
            let groups = self.collision_groups.borrow().clone();
            {
                let mut data_groups = data.collision_groups.borrow_mut();
                data_groups.clear();
                data_groups.extend(groups);
            }
            data.money.set(self.money.get());
            data.rank.set(vibe_rank as i32);
            CharacterData::copy_visits(
                &mut data.visits.borrow_mut(),
                &mut self.visits.borrow_mut(),
            );
            *data.weapon_groups.borrow_mut() = self.weapon_groups.borrow().clone();
            data.base_2.set(self.base_2.get());
            data.last_base.set(self.last_base.get());
            data.position.set(ship_position);
            data.orientation.set(ship_orientation);
            data.ship_archetype.set(self.ship_archetype.get());
            data.room.set(self.location.get());
            data.system.set(self.system.get());
            CharacterData::copy_formatted_text_list(
                &mut data.mission_log.borrow_mut(),
                &mut self.mission_log.borrow_mut(),
            );
            data.starting_ring.set(self.starting_ring.get());
            *data.comm_costume.borrow_mut() = self.comm_costume.borrow().clone();
            *data.voice.borrow_mut() = self.voice.borrow().clone();
            *data.base_costume.borrow_mut() = self.base_costume.borrow().clone();
            data.interface_state.set(self.interface_state.get());
            {
                let mut data_relations = data.relations.borrow_mut();
                data_relations.clear();
                for &relation in &relations[..relation_count as usize] {
                    data_relations.push(relation);
                }
            }
            let account = self.account.borrow().clone();
            if let Some(account) = account {
                let clients = account.clients.borrow().clone();
                for other in clients {
                    if other != self.client.get() {
                        let copy = ServerModule::current()
                            .players
                            .get(other)
                            .characters
                            .borrow()
                            .get(&character_file)
                            .cloned();
                        if let Some(copy) = copy {
                            copy.copy_from(&data);
                        }
                    }
                }
            }
        }
        true
    }
    pub fn save(&self) {
        if SessionSettings::current().saves == Saves::Accounts {
            if !self.has_character() || self.system.get() == SystemId::none() {
                return;
            }
            let character_file = self.character_file.borrow().clone();
            let current = self.characters.borrow().get(&character_file).cloned();
            let Some(current) = current else {
                return;
            };
            let now = local_now();
            let text = format!(
                "{:02}/{:02}/{:02} {:02}:{:02}:{:02}",
                now.month,
                now.day,
                now.year % 100,
                now.hour,
                now.minute,
                now.second
            );
            let file_name = current.file_name.borrow().clone();
            self.write_save(Some(&file_name), Some(&text), StringId::None);
            return;
        }
        let mut allowed = true;
        if self.base_2.get().is_valid()
            && let Some(base_info) = Universe::get_base(self.base_2.get())
            && base_info.is_autosave_forbidden()
        {
            allowed = false;
        }
        if !self.skip_autosave.get() && allowed {
            let name = CharacterId::new_name(Some(PlayerFiles::AUTOSAVE_NAME));
            self.save_game(&name, None, PlayerFiles::AUTOSAVE_STRING_ID);
            return;
        }
        self.skip_autosave.set(false);
    }
    pub fn save_string_id(&self, string_id: StringId) {
        let name = CharacterId::new();
        if self.save_game(&name, None, string_id) {
            let last_save_file = ServerModule::current().last_save_file.borrow().clone();
            let account_name = self.account_name.borrow().clone();
            let target = PlayerFiles::make_path(
                Some(&PlayerFiles::get_account_path(&account_name)),
                Some(PlayerFiles::AUTOSAVE_NAME),
                Some(PlayerFiles::FILE_EXTENSION),
            );
            let _ = FileSystem::copy_file(&last_save_file, &target, true);
        }
    }
    pub fn save_game(
        &self,
        name: &CharacterId,
        description: Option<&str>,
        string_id: StringId,
    ) -> bool {
        let mut file = String::new();
        if name.is_valid() {
            file = name.file_name();
            if let Some(dot) = file.find('.') {
                file = file[..dot].to_string();
            }
        } else {
            let account_name = self.account_name.borrow().clone();
            let directory = PlayerFiles::get_account_path(&account_name);
            let mut number = GameRandom::next(0x8000) as i16;
            for _ in 1..=200 {
                let candidate = format!("Save{:04x}", number as i32);
                let path = PlayerFiles::make_path(
                    Some(&directory),
                    Some(&candidate),
                    Some(PlayerFiles::FILE_EXTENSION),
                );
                if !FileSystem::exists(&path)
                    && directory_name(&path)
                        .is_some_and(|folder| FileSystem::directory_exists(&folder))
                {
                    file = candidate;
                    break;
                }
                number = number.wrapping_add(1);
            }
        }
        if !self.write_save(Some(&file), description, string_id) {
            self.failed_save_count
                .set(self.failed_save_count.get().wrapping_add(1));
            return false;
        }
        self.reload_character(Some(&file));
        true
    }
    pub fn set_skip_autosave(&self) {
        self.skip_autosave.set(true);
    }
    pub fn send_null_packet(&self) {
        ServerModule::current()
            .client()
            .send_packet(self.client.get(), None);
    }
    pub fn check_position(&self, position: Vec3) -> bool {
        let mut object: Option<Rc<dyn ServerObject>> = None;
        let mut system: Option<Rc<StarSystem>> = None;
        ServerSpace::find_live_object(self.ship.get(), &mut object, &mut system);
        let Some(object) = object else {
            return true;
        };
        if position.length() > Self::MAX_DISTANCE_FROM_SYSTEM_CENTER {
            object.object_destroyed(DestroyType::Fuse, self.ship.get());
            return false;
        }
        true
    }
    pub fn update_worth(&self) {
        self.worth.set(self.get_asset_value());
    }
    pub fn get_asset_value(&self) -> i32 {
        let Some(base_info) = Self::get_player_base(self.base_2.get()) else {
            return 0;
        };
        let mut total = self.money.get();
        let items = self.equipment_description_list.equip.borrow().clone();
        for item in items {
            let archetype_id = item.get_archetype_id();
            let good = GoodList::get_good_id(archetype_id);
            if good == GoodId::none() {
                continue;
            }
            let price = base_info.get_price(good);
            let each = if GoodList::is_combinable(archetype_id) {
                FloatConversion::float_to_long(price)
            } else {
                FloatConversion::double_to_long(
                    Commerce::USED_PRICE_FACTOR as f64 * price as f64 + 0.499999f32 as f64,
                )
            };
            let amount = each.wrapping_mul(item.get_count() as i64) as i32;
            if amount > Self::MAX_MONEY || total > Self::MAX_MONEY {
                total = Self::MAX_MONEY;
            } else {
                total = total.wrapping_add(amount);
            }
        }
        let mut ship_price = 0;
        if self.ship_archetype.get().is_valid()
            && let Some(ship_good) =
                GoodList::get().find_by_ship_archetype(self.ship_archetype.get())
        {
            ship_price = FloatConversion::double_to_int(
                Commerce::SHIP_RESALE_FACTOR as f64
                    * base_info.get_price(ship_good.good_id.get()) as f64,
            );
        }
        if ship_price > Self::MAX_MONEY || total > Self::MAX_MONEY {
            return Self::MAX_MONEY;
        }
        total.wrapping_add(ship_price)
    }
    pub fn is_overloaded(&self) -> bool {
        let Some(archetype) = Archetype::get_ship(self.ship_archetype.get()) else {
            return false;
        };
        self.equipment_description_list.get_cargo_space_occupied() > archetype.hold_size.get()
    }
    pub fn store_landing_equipment(&self) {
        self.ship_archetype_when_landing
            .set(self.ship_archetype.get());
        self.equipment_when_landing
            .copy_from(&self.equipment_description_list);
    }
    pub fn not_sold_on_base(&self) -> bool {
        let Some(base_info) = Self::get_player_base(self.base_2.get()) else {
            return false;
        };
        let ship_equipment = EquipmentItemList::new();
        if self.ship_archetype_when_landing.get() != self.ship_archetype.get() {
            let mut ship_good = None;
            let market: Vec<Rc<MarketGoodInfo>> =
                base_info.data.market.borrow().values().cloned().collect();
            for entry in market {
                if !MarketGoodInfo::is_sold_by_base(&entry) {
                    continue;
                }
                let good = GoodList::find_by_id(entry.good_id.get());
                let Some(good) = good.filter(|good| good.r#type.get() == GoodType::Ship) else {
                    continue;
                };
                let hull = GoodList::find_by_id(good.hull_good_id.get());
                if hull
                    .is_some_and(|hull| hull.ship_archetype_id.get() == self.ship_archetype.get())
                {
                    ship_good = Some(good);
                    break;
                }
            }
            let Some(ship_good) = ship_good else {
                return true;
            };
            ship_equipment.copy_from(&ship_good.loadout);
        }
        let equipment = EquipmentItemList::duplicate(&self.equipment_description_list);
        if self.ship_archetype_when_landing.get() == self.ship_archetype.get() {
            let items = self.equipment_description_list.equip.borrow().clone();
            for item in items {
                if self
                    .equipment_when_landing
                    .find_equipment_item_id(item.get_id())
                    .is_some()
                {
                    equipment.remove_equipment_item(item.get_id(), -1);
                }
            }
        }
        let items = equipment.equip.borrow().clone();
        for item in items {
            let archetype_id = item.get_archetype_id();
            if Archetype::get_equipment(archetype_id).is_none() {
                return true;
            }
            let good = GoodList::get_good_id(archetype_id);
            let market = if good != GoodId::none() {
                base_info.get_market_good(good)
            } else {
                None
            };
            if market.is_some_and(|market| MarketGoodInfo::is_sold_by_base(&market)) {
                continue;
            }
            if Self::count_items(&self.equipment_description_list, archetype_id)
                > Self::count_items(&self.equipment_when_landing, archetype_id)
                && (self.ship_archetype_when_landing.get() == self.ship_archetype.get()
                    || Self::count_items(&ship_equipment, archetype_id) <= 0)
            {
                return true;
            }
        }
        false
    }
    pub fn equipment_exceeds_class(&self) -> bool {
        let Some(ship) = Archetype::get_ship(self.ship_archetype.get()) else {
            return false;
        };
        let shield_classes = Self::shield_classes();
        let gun_classes = Self::gun_classes();
        let shield_index = Self::get_hardpoint_type_index(
            &shield_classes,
            Self::get_best_hardpoint_type(&ship, &shield_classes),
        );
        let gun_index = Self::get_hardpoint_type_index(
            &gun_classes,
            Self::get_best_hardpoint_type(&ship, &gun_classes),
        );
        let cargo_bay = EquipmentItem::with_cargo_bay_hardpoint_name(|cell| cell.borrow().value());
        let items = self.equipment_description_list.equip.borrow().clone();
        for item in items {
            if item.get_hardpoint().value() == cargo_bay {
                continue;
            }
            let Some(equipment) = Archetype::get_equipment(item.get_archetype_id()) else {
                continue;
            };
            let r#type = equipment.get_class_type();
            if r#type == ArchetypeClassType::ShieldGenerator
                && Self::get_hardpoint_type_index(&shield_classes, equipment.get_hardpoint_type())
                    < shield_index
            {
                return true;
            }
            if r#type == ArchetypeClassType::Gun {
                let gun = (equipment.clone() as Rc<dyn Any>)
                    .downcast::<ArchetypeGun>()
                    .expect("Unable to cast the equipment to Archetype.Gun.");
                let mut best = HardpointType::None;
                let count = gun.get_hardpoint_type_count();
                for type_index in 0..count {
                    if gun.get_hardpoint_type_by_index(type_index) > best {
                        best = gun.get_hardpoint_type_by_index(type_index);
                    }
                }
                if Self::get_hardpoint_type_index(&gun_classes, best) < gun_index {
                    return true;
                }
            }
        }
        false
    }
    pub fn report_cheat(&self, reason: CheatReason) {
        let name = Self::narrow(Some(&self.get_character_name()));
        let account_text = Self::narrow(Some(&self.account_name.borrow().clone()));
        let reason_text = cheat_reason_texts()[reason as usize].clone();
        let reason_shown = reason_text.as_deref().unwrap_or("");
        Log::write(
            LogSeverity::Error,
            &format!(
                "LOG: Possible cheating detected ({}) by {} ({})!",
                reason_shown, name, account_text
            ),
        );
        let display_list = RenderDisplayListBase::new_rc();
        let cheat_message = ServerModule::current().cheat_message.borrow().clone();
        display_list.nodes.borrow_mut().push(RdlEntry::new(
            &(StyleNode::new_new_style_id(TextStyle::Universe) as Rc<dyn RdlNode>),
        ));
        display_list.nodes.borrow_mut().push(RdlEntry::new(
            &(TextNode::new_new_text_length(&cheat_message, -1) as Rc<dyn RdlNode>),
        ));
        display_list.nodes.borrow_mut().push(RdlEntry::new(
            &(TextNode::new_new_text_length(&self.get_character_name(), -1) as Rc<dyn RdlNode>),
        ));
        let writer = BinaryRdlWriter::new();
        let mut size = 0u32;
        let mut cheat_chat = ServerModule::current().cheat_chat.borrow().clone();
        let length = cheat_chat.len() as u32;
        if writer.write_buffer(
            &(display_list as Rc<dyn RenderDisplayList>),
            &mut cheat_chat,
            length,
            &mut size,
        ) {
            ServerModule::current().server.submit_chat(
                ChatId::default(),
                size,
                Some(cheat_chat),
                ChatId::universe(),
                None,
            );
        }
        let time = local_now();
        let line = format!(
            "{}/{}/{} {:02}:{:02}:{:02} Possible cheating detected ({}) by {}({})\r\n",
            time.month,
            time.day,
            time.year,
            time.hour,
            time.minute,
            time.second,
            reason_shown,
            name,
            account_text
        );
        let bytes: Vec<u8> = latin1_bytes(&line);
        let _ = FileSystem::append_all_bytes(
            &PlayerFiles::make_path(
                Some(&PlayerFiles::get_accounts_path()),
                Some("cheaters.log"),
                None,
            ),
            &bytes,
        );
    }
    pub fn find_cheat(player: &Rc<PlayerData>) -> CheatReason {
        if player.base_2.get() == BaseId::none() {
            return CheatReason::None;
        }
        #[cfg(feature = "testing")]
        if crate::TestServer::trusted(player.client.get()) {
            return CheatReason::None;
        }
        if player.equipment_exceeds_class() {
            return CheatReason::Class;
        }
        if player.not_sold_on_base() {
            return CheatReason::NotSold;
        }
        if player.get_asset_value() > player.worth.get() {
            return CheatReason::Assets;
        }
        if player.is_overloaded() {
            return CheatReason::Overloaded;
        }
        CheatReason::None
    }
    pub fn shield_classes() -> Vec<HardpointType> {
        vec![
            HardpointType::FighterShieldSpecial10,
            HardpointType::EliteShieldSpecial10,
            HardpointType::FreighterShieldSpecial10,
            HardpointType::FighterShieldSpecial9,
            HardpointType::EliteShieldSpecial9,
            HardpointType::FreighterShieldSpecial9,
            HardpointType::FighterShieldSpecial8,
            HardpointType::EliteShieldSpecial8,
            HardpointType::FreighterShieldSpecial8,
            HardpointType::FighterShieldSpecial7,
            HardpointType::EliteShieldSpecial7,
            HardpointType::FreighterShieldSpecial7,
            HardpointType::FighterShieldSpecial6,
            HardpointType::EliteShieldSpecial6,
            HardpointType::FreighterShieldSpecial6,
            HardpointType::FighterShieldSpecial5,
            HardpointType::EliteShieldSpecial5,
            HardpointType::FreighterShieldSpecial5,
            HardpointType::FighterShieldSpecial4,
            HardpointType::EliteShieldSpecial4,
            HardpointType::FreighterShieldSpecial4,
            HardpointType::FighterShieldSpecial3,
            HardpointType::EliteShieldSpecial3,
            HardpointType::FreighterShieldSpecial3,
            HardpointType::FighterShieldSpecial2,
            HardpointType::EliteShieldSpecial2,
            HardpointType::FreighterShieldSpecial2,
            HardpointType::FighterShieldSpecial1,
            HardpointType::EliteShieldSpecial1,
            HardpointType::FreighterShieldSpecial1,
            HardpointType::None,
        ]
    }
    pub fn gun_classes() -> Vec<HardpointType> {
        vec![
            HardpointType::GunSpecial10,
            HardpointType::TurretSpecial10,
            HardpointType::GunSpecial9,
            HardpointType::TurretSpecial9,
            HardpointType::GunSpecial8,
            HardpointType::TurretSpecial8,
            HardpointType::GunSpecial7,
            HardpointType::TurretSpecial7,
            HardpointType::GunSpecial6,
            HardpointType::TurretSpecial6,
            HardpointType::GunSpecial5,
            HardpointType::TurretSpecial5,
            HardpointType::GunSpecial4,
            HardpointType::TurretSpecial4,
            HardpointType::GunSpecial3,
            HardpointType::TurretSpecial3,
            HardpointType::GunSpecial2,
            HardpointType::TurretSpecial2,
            HardpointType::GunSpecial1,
            HardpointType::TurretSpecial1,
            HardpointType::None,
        ]
    }
    pub fn get_best_hardpoint_type(
        ship: &Rc<ArchetypeShip>,
        types: &[HardpointType],
    ) -> HardpointType {
        let mut type_index = 0;
        while types[type_index] != HardpointType::None {
            if ship.get_legal_hardpoints(types[type_index]).is_some() {
                return types[type_index];
            }
            type_index += 1;
        }
        HardpointType::None
    }
    pub fn get_hardpoint_type_index(types: &[HardpointType], r#type: HardpointType) -> i32 {
        let mut type_index = 0;
        while types[type_index] != r#type && types[type_index] != HardpointType::None {
            type_index += 1;
        }
        type_index as i32
    }
    pub fn count_items(list: &Rc<EquipmentItemList>, archetype_id: ArchetypeId) -> i32 {
        let mut count = 0i32;
        let items = list.equip.borrow().clone();
        for item in items {
            if item.get_archetype_id() == archetype_id
                && item.get_count() > 0
                && item.get_count() < Self::UNCOUNTED_STACK_SIZE
            {
                count = count.wrapping_add(item.get_count());
            }
        }
        count
    }
    pub fn narrow(text: Option<&str>) -> String {
        let mut narrow = String::new();
        for character in text.unwrap_or("").encode_utf16() {
            if character == 0 {
                break;
            }
            narrow.push(character as u8 as char);
        }
        narrow
    }
    pub fn get_player_base(base: BaseId) -> Option<Rc<ServerBaseInfo>> {
        if base == BaseId::none() {
            return None;
        }
        BaseDatabase::get().get_base(base)
    }
    pub fn has_character(&self) -> bool {
        if SessionSettings::current().saves == Saves::Accounts {
            return self.character_file.borrow().is_valid();
        }
        true
    }
    pub fn clear(&self) {
        self.stop_trade_request(true);
        let trade_requests = self.trade_requests.borrow().clone();
        for requester in trade_requests {
            let other = ServerModule::current().players.get(requester);
            if other.trade_partner.get() != ClientId::none() {
                let ship = ServerModule::current()
                    .players
                    .get(other.client.get())
                    .ship
                    .get();
                ServerModule::current()
                    .client()
                    .player_stop_trade_request(other.trade_partner.get(), ship);
                other.trade_partner.set(ClientId::none());
            }
        }
        self.trade_requests.borrow_mut().clear();
        if self.reputation_id.get() != -1 {
            Reputations::free(self.reputation_id.get());
            self.reputation_id.set(-1);
        }
        *self.account_name.borrow_mut() = String::new();
        self.characters.borrow_mut().clear();
        self.ship_archetype.set(ArchetypeId::none());
        self.relative_health.set(0.0);
        self.equipment_description_list.equip.borrow_mut().clear();
        self.collision_groups.borrow_mut().clear();
        *self.comm_costume.borrow_mut() = Costume::new();
        *self.voice.borrow_mut() = String::new();
        *self.base_costume.borrow_mut() = Costume::new();
        self.position.set(Vec3::ZERO);
        self.orientation.set(Mat3::IDENTITY);
        self.money.set(666);
        self.skip_autosave.set(false);
        self.failed_save_count.set(0);
        let account = self.account.borrow().clone();
        if let Some(account) = account {
            let client = self.client.get();
            account
                .clients
                .borrow_mut()
                .retain(|&other| other != client);
        }
        self.client.set(ClientId::none());
        self.cheat_reported.set(false);
        self.equipment_id_maker.reset();
        self.system.set(SystemId::none());
        self.ship.set(ObjectId::none());
        self.created_ship.set(ObjectId::none());
        self.base_2.set(BaseId::none());
        self.entered_base.set(BaseId::none());
        self.last_base.set(BaseId::none());
        self.location.set(RoomId::none());
        self.launch_base.set(BaseId::none());
        self.starting_ring.set(IdString::new_name(Some("NO WHERE")));
        self.character_file.borrow_mut().invalidate();
        *self.group.borrow_mut() = None;
        self.mission_set_by.set(ClientId::none());
        self.visits.borrow_mut().clear();
    }
    pub fn load(
        &self,
        account_path: Option<String>,
        request: &Rc<LoginRequest>,
        client_id: ClientId,
    ) -> LoginResponseCode {
        let mut account_id = request.account.borrow().clone();
        let account = ServerModule::current()
            .players
            .find_account_from_name(&mut account_id);
        *self.account.borrow_mut() = account.clone();
        if let Some(account) = &account {
            if account.locked {
                return LoginResponseCode::Locked;
            }
            if !account.enabled.get() {
                return LoginResponseCode::Banned;
            }
        }
        self.client.set(client_id);
        if let Some(account) = &account {
            account.clients.borrow_mut().push(client_id);
        }
        *self.account_name.borrow_mut() =
            utf16_prefix(&account_id, Self::MAXIMUM_ACCOUNT_NAME_LENGTH as usize);
        let mut result = LoginResponseCode::NoFolder;
        if account_path.as_deref().is_some_and(FileSystem::exists) {
            let account_path = account_path.clone().unwrap_or_default();
            let restart_file = Self::save_file_name(Some(PlayerFiles::RESTART_NAME));
            let mut restart = false;
            for file in PlayerFiles::list_folder(
                Some(&account_path),
                Some("*"),
                Some(PlayerFiles::FILE_EXTENSION),
                ListKind::All,
            ) {
                if self.load_character(Some(&account_path), file.clone()) {
                    result = LoginResponseCode::Accepted;
                    if !restart && AsciiLowerCaseComparer::equals(&file, &restart_file) {
                        restart = true;
                    }
                }
            }
            if SessionSettings::current().saves == Saves::Slots {
                if !restart
                    && ServerModule::current()
                        .players
                        .create_restart_file(Some(&account_path))
                    && self.load_character(Some(&account_path), restart_file)
                {
                    result = LoginResponseCode::Accepted;
                }
            } else {
                result = LoginResponseCode::Accepted;
                ServerReport::log(&format!(
                    "Login on account {} (\"{}\")\n",
                    account_id, account_path
                ));
                let account = self.account.borrow().clone();
                if let Some(account) = account {
                    *account.id.borrow_mut() = account_path.clone();
                }
            }
        }
        self.system.set(SystemId::none());
        self.ship.set(ObjectId::none());
        self.created_ship.set(ObjectId::none());
        self.base_2.set(BaseId::none());
        self.entered_base.set(BaseId::none());
        self.last_base.set(BaseId::none());
        self.location.set(RoomId::none());
        *self.account.borrow_mut() = ServerModule::current()
            .players
            .find_account_from_name(&mut account_id);
        self.launch_base.set(BaseId::none());
        result
    }
    pub fn load_character(&self, directory: Option<&str>, file: String) -> bool {
        let id = CharacterId::new_name(Some(&file));
        let data = self.get_or_add_character(&id);
        let path = PlayerFiles::make_path(directory, Some(&file), None);
        if self.read_character(&path, &data) {
            *data.file_name.borrow_mut() = file;
            return true;
        }
        Log::warning(&format!("Failed to load saved game {}", path));
        self.characters.borrow_mut().remove(&id);
        false
    }
    pub fn reload_character(&self, file: Option<&str>) {
        let name = PlayerFiles::make_path(
            None,
            file,
            if SessionSettings::current().saves == Saves::Accounts {
                None
            } else {
                Some(PlayerFiles::FILE_EXTENSION)
            },
        );
        let account_name = self.account_name.borrow().clone();
        let path = PlayerFiles::make_path(
            Some(&PlayerFiles::get_account_path(&account_name)),
            Some(&name),
            None,
        );
        let id = CharacterId::new_name(Some(&name));
        let data = self.get_or_add_character(&id);
        if self.read_character(&path, &data) {
            *data.file_name.borrow_mut() = name;
            return;
        }
        self.characters.borrow_mut().remove(&id);
    }
    pub fn get_character_list(&self, packet: &Rc<CharacterListPacket>) {
        if SessionSettings::current().saves == Saves::Accounts && self.has_character() {
            self.save();
            ServerModule::current().players.cleanup(self.client.get());
        }
        let characters: Vec<(CharacterId, Rc<CharacterData>)> = self
            .characters
            .borrow()
            .iter()
            .map(|(id, data)| (id.clone(), data.clone()))
            .collect();
        for (id, data) in characters {
            let character = CharacterSetCharacterInfo::new();
            *character.id.borrow_mut() = id.clone();
            let file_name = data.file_name.borrow().clone();
            character.is_restart.set(Self::is_save_file(
                Some(&file_name),
                Some(PlayerFiles::RESTART_NAME),
            ));
            character.is_auto_save.set(Self::is_save_file(
                Some(&file_name),
                Some(PlayerFiles::AUTOSAVE_NAME),
            ));
            character.in_use.set(self.played_by_other_client(&id));
            *character.name.borrow_mut() = data.name.borrow().clone();
            *character.description.borrow_mut() = data.description.borrow().clone();
            character
                .description_ids
                .set(data.description_string_id.get());
            character.file_time_low.set(data.time_stamp.get() as u32);
            character
                .file_time_high
                .set((data.time_stamp.get() >> 32) as u32);
            if character.is_auto_save.get() {
                *character.description.borrow_mut() = String::new();
                character
                    .description_ids
                    .set(PlayerFiles::AUTOSAVE_STRING_ID);
            }
            character.ship_archetype.set(data.ship_archetype.get());
            character.money.set(data.money.get() as u32);
            character.hull_status.set(data.hull_status.get());
            character.equipment.copy_from(&data.equipment);
            let groups = data.collision_groups.borrow().clone();
            {
                let mut character_groups = character.collision_groups.borrow_mut();
                character_groups.clear();
                character_groups.extend(groups);
            }
            character.system.set(data.system.get());
            character.base_2.set(data.base_2.get());
            character.room.set(data.room.get());
            character
                .voice
                .set(NicknameId::create(Some(&data.voice.borrow().clone())));
            character.rank.set(data.rank.get() as u32);
            character.story.set(data.story.get());
            *character.comm_costume.borrow_mut() = data.comm_costume.borrow().clone();
            *character.base_costume.borrow_mut() = data.base_costume.borrow().clone();
            let before = packet
                .characters
                .borrow()
                .iter()
                .position(|listed| Self::is_listed_before(&character, listed));
            let count = packet.characters.borrow().len();
            packet
                .characters
                .borrow_mut()
                .insert(before.unwrap_or(count), character);
        }
        packet.failed_saves.set(self.failed_save_count.get());
        self.failed_save_count.set(0);
    }
    pub fn played_by_other_client(&self, id: &CharacterId) -> bool {
        let account = self.account.borrow().clone();
        let Some(account) = account else {
            return false;
        };
        let clients = account.clients.borrow().clone();
        for other in clients {
            if other != self.client.get()
                && *ServerModule::current()
                    .players
                    .get(other)
                    .character_file
                    .borrow()
                    == *id
            {
                return true;
            }
        }
        false
    }
    pub fn destroy_character(&self, id: &CharacterId, client_id: ClientId) {
        if self.played_by_other_client(id) {
            return;
        }
        if *self.character_file.borrow() == *id {
            self.deselect_character(client_id);
        }
        let found = self.characters.borrow().get(id).cloned();
        let Some(found) = found else {
            return;
        };
        let mut file = found.file_name.borrow().clone();
        if Self::is_save_file(Some(&file), Some(PlayerFiles::RESTART_NAME)) {
            return;
        }
        let account_name = self.account_name.borrow().clone();
        let path = PlayerFiles::make_path(
            Some(&PlayerFiles::get_account_path(&account_name)),
            Some(&file),
            None,
        );
        file = PlayerFiles::ascii_lower(&file);
        *found.file_name.borrow_mut() = file.clone();
        let mut file_name = file;
        ServerModule::current()
            .players
            .delete_character_from_id(&mut file_name);
        PlayerFiles::delete_file(&path);
        self.characters.borrow_mut().remove(id);
        if SessionSettings::current().saves == Saves::Accounts {
            ServerReport::log(&format!(
                "Delete character on account {} (\"{}\")\n",
                self.account_name.borrow(),
                path
            ));
        }
    }
    pub fn deselect_character(&self, client_id: ClientId) {
        if SessionSettings::current().saves == Saves::Slots
            || !self.character_file.borrow().is_valid()
        {
            return;
        }
        let player = ServerModule::current().players.get(client_id);
        ServerModule::current().players.cleanup(client_id);
        let logout = LogoutMessage::new();
        logout.base.client.set(client_id);
        Controllers::send_to_all(&(logout as Rc<dyn ControllerMessage>));
        let group = player.group.borrow().clone();
        if let Some(group) = group {
            group.handle_client_logout(client_id);
        }
        for client in ServerModule::current().players.client_ids() {
            if ServerModule::current().players.is_logged_in(client) && client != client_id {
                ServerModule::current()
                    .client()
                    .player_is_leaving_server(client, client_id);
            }
        }
        let login = LoginMessage::new();
        login.base.client.set(client_id);
        Controllers::send_to_all(&(login as Rc<dyn ControllerMessage>));
        self.character_file.borrow_mut().invalidate();
    }
    pub fn select_character(&self, id: CharacterId, client_id: ClientId) -> bool {
        let players = ServerModule::current().players.clone();
        let player = players.get(client_id);
        let data = self.characters.borrow().get(&id).cloned();
        let Some(data) = data else {
            return false;
        };
        if self.played_by_other_client(&id) {
            return false;
        }
        if SessionSettings::current().saves == Saves::Accounts {
            let mut group_id = players.get_group_id(client_id);
            if self.character_file.borrow().is_valid() {
                players.cleanup(client_id);
                if id != *self.character_file.borrow() {
                    let logout = LogoutMessage::new();
                    logout.base.client.set(client_id);
                    Controllers::send_to_all(&(logout as Rc<dyn ControllerMessage>));
                    let group = player.group.borrow().clone();
                    if let Some(group) = group {
                        group.handle_client_logout(client_id);
                        group_id = 0;
                    }
                    for client in players.client_ids() {
                        if players.is_logged_in(client) && client != client_id {
                            ServerModule::current()
                                .client()
                                .player_is_leaving_server(client, client_id);
                        }
                    }
                    let login = LoginMessage::new();
                    login.base.client.set(client_id);
                    Controllers::send_to_all(&(login as Rc<dyn ControllerMessage>));
                }
            }
            *self.character_file.borrow_mut() = id.clone();
            let name = data.name.borrow().clone();
            for client in players.client_ids() {
                if !players.is_logged_in(client) {
                    continue;
                }
                let other = players.get(client);
                if !other.has_character() {
                    continue;
                }
                let mut other_rank = 0u32;
                ReputationVibe::get_rank(other.get_reputation(), &mut other_rank);
                let other_group_id = players.get_group_id(client);
                if client != client_id {
                    ServerModule::current().client().send_player_list(
                        client_id,
                        Some(&other.get_character_name()),
                        client,
                        true,
                    );
                    ServerModule::current().client().send_player_group(
                        client_id,
                        client,
                        other_group_id,
                    );
                    ServerModule::current()
                        .client()
                        .send_player_rank(client_id, client, other_rank);
                    ServerModule::current().client().send_player_system(
                        client_id,
                        client,
                        other.system.get(),
                    );
                }
                ServerModule::current().client().send_player_list(
                    client,
                    Some(&name),
                    client_id,
                    false,
                );
                ServerModule::current()
                    .client()
                    .send_player_group(client, client_id, group_id);
                ServerModule::current().client().send_player_rank(
                    client,
                    client_id,
                    data.rank.get() as u32,
                );
                ServerModule::current().client().send_player_system(
                    client,
                    client_id,
                    data.system.get(),
                );
            }
        }
        let account_name = self.account_name.borrow().clone();
        let file_name = data.file_name.borrow().clone();
        let text = PlayerFiles::read_save_game(&PlayerFiles::make_path(
            Some(&PlayerFiles::get_account_path(&account_name)),
            Some(&file_name),
            None,
        ))
        .unwrap_or_default();
        let mut ini = IniReader::new();
        ini.open_text(&text);
        if SessionSettings::current().saves == Saves::Slots {
            let mut game_ini = IniReader::new();
            game_ini.open_text(&text);
            GameServer::load_game_time(game_ini);
        }
        self.base_2.set(data.base_2.get());
        self.last_base.set(data.last_base.get());
        self.location.set(data.room.get());
        if self.base_2.get().is_valid() {
            self.last_base.set(self.base_2.get());
            let base_info = Universe::get_base(self.base_2.get());
            self.system.set(match base_info {
                Some(base_info) => base_info.get_system(),
                None => data.system.get(),
            });
        } else {
            self.system.set(data.system.get());
        }
        if self.reputation_id.get() != -1 {
            Reputations::free(self.reputation_id.get());
            self.reputation_id.set(-1);
        }
        let mut reputation_id = self.reputation_id.get();
        Reputations::allocate_id(&mut reputation_id);
        self.reputation_id.set(reputation_id);
        ReputationVibe::alloc(self.reputation_id.get());
        ReputationVibe::set_client_id(self.reputation_id.get(), client_id);
        let empty = FormattedText::new();
        let relations = data.relations.borrow().clone();
        let data_name = data.name.borrow().clone();
        ReputationVibe::set(
            self.reputation_id.get(),
            data.affiliation.get(),
            data.rank.get() as u32,
            relations.len() as u8,
            &relations,
            ReputationVibeNames {
                first: &empty,
                second: &empty,
            },
            &data_name,
        );
        ReputationVibe::update_affiliation(self.reputation_id.get());
        *self.comm_costume.borrow_mut() = data.comm_costume.borrow().clone();
        *self.voice.borrow_mut() = data.voice.borrow().clone();
        *self.base_costume.borrow_mut() = data.base_costume.borrow().clone();
        self.position.set(data.position.get());
        self.orientation.set(data.orientation.get());
        self.ship_archetype.set(data.ship_archetype.get());
        self.relative_health.set(data.hull_status.get());
        self.equipment_description_list.copy_from(&data.equipment);
        let groups = data.collision_groups.borrow().clone();
        {
            let mut collision_groups = self.collision_groups.borrow_mut();
            collision_groups.clear();
            collision_groups.extend(groups);
        }
        self.money.set(data.money.get());
        self.equipment_id_maker.copy_from(&data.equipment_id_maker);
        self.failed_save_count.set(0);
        self.location.set(RoomId::none());
        self.ship.set(ObjectId::none());
        self.created_ship.set(ObjectId::none());
        self.launch_base.set(BaseId::none());
        self.skip_autosave.set(false);
        self.starting_ring.set(data.starting_ring.get());
        self.rank.set(data.rank.get());
        *self.weapon_groups.borrow_mut() = data.weapon_groups.borrow().clone();
        CharacterData::copy_visits(&mut self.visits.borrow_mut(), &mut data.visits.borrow_mut());
        CharacterData::copy_formatted_text_list(
            &mut self.mission_log.borrow_mut(),
            &mut data.mission_log.borrow_mut(),
        );
        self.interface_state.set(data.interface_state.get());
        self.send_visits(client_id);
        let weapon_groups = self.weapon_groups.borrow().clone();
        ServerModule::current()
            .client()
            .send_set_weapon_group(client_id, weapon_groups);
        self.send_mission_log(client_id);
        ServerModule::current()
            .client()
            .send_set_interface_state(client_id, self.interface_state.get());
        let message = CharacterLoadedMessage::new(client_id, ini);
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        true
    }
    pub fn create_character(&self, request: &Rc<NewCharacterRequest>) -> bool {
        let name = request.name.borrow().clone();
        let encoded = PlayerFiles::encode_name(&name);
        let file_name = format!("{}.{}", encoded, PlayerFiles::FILE_EXTENSION);
        let account_name = self.account_name.borrow().clone();
        let path = PlayerFiles::make_path(
            Some(&PlayerFiles::get_account_path(&account_name)),
            Some(&encoded),
            Some(PlayerFiles::FILE_EXTENSION),
        );
        let database = NewCharacterOptions::with_the_database(|cell| cell.borrow().clone());
        let faction = database.find_faction(request.nickname.get());
        let package = database.find_package(request.package.get());
        let base = database.find_base(request.base_2.get());
        let pilot = database.find_pilot(request.pilot.get());
        if faction.is_none() && package.is_none() && base.is_none() && pilot.is_none() {
            return false;
        }
        let mut created = false;
        if let Some(writer) = SaveGameWriter::open(&path) {
            let template_path = FileSystem::join(
                &exe_folder(),
                if SessionSettings::current().saves == Saves::Slots {
                    "NewCharacter.fl"
                } else {
                    "MPNewCharacter.fl"
                },
            );
            let template_text = PlayerFiles::read_save_game(&template_path);
            let mut ini = IniReader::new();
            if let Some(template_text) = template_text {
                ini.open_text(&template_text);
                if let (Some(faction), Some(package), Some(base), Some(pilot)) =
                    (&faction, &package, &base, &pilot)
                {
                    while ini.read_header() {
                        writer.write_header(Some(ini.header()));
                        while ini.read_value() {
                            let key = ini.name().to_string();
                            if eq_ignore_case(&key, "%%Package%%") {
                                writer.write_string(
                                    Some("ship_archetype"),
                                    Some(&package.ship.borrow().clone()),
                                );
                                let loadout_name = package.loadout.borrow().clone();
                                let Some(loadout) =
                                    Loadout::get(Loadout::get_id(Some(&loadout_name)))
                                else {
                                    continue;
                                };
                                let items = loadout.equipment.equip.borrow().clone();
                                for item in items {
                                    let Some(equipment) =
                                        Archetype::get_equipment(item.get_archetype_id())
                                    else {
                                        continue;
                                    };
                                    if item.is_equipped() {
                                        writer.write_string(
                                            Some("equip"),
                                            Some(&format!(
                                                "{}, {}",
                                                equipment.get_id(),
                                                item.get_hardpoint().value()
                                            )),
                                        );
                                    } else {
                                        writer.write_string(
                                            Some("cargo"),
                                            Some(&format!(
                                                "{}, {}",
                                                equipment.get_id(),
                                                item.get_count()
                                            )),
                                        );
                                    }
                                }
                                continue;
                            }
                            let mut values = String::new();
                            let count = ini.parameter_count();
                            for parameter_index in 0..count {
                                if parameter_index != 0 {
                                    values.push_str(", ");
                                }
                                let mut value: Option<String> =
                                    Some(ini.get_string(parameter_index));
                                if value.as_deref().is_some_and(|value| value.starts_with('%')) {
                                    let current = value.clone().unwrap_or_default();
                                    if eq_ignore_case(&current, "%%Name%%") {
                                        value = Some(PlayerFiles::text_to_hex(&name));
                                    } else if eq_ignore_case(&current, "%%Faction%%") {
                                        value = Some(faction.reputation_group.borrow().clone());
                                    } else if eq_ignore_case(&current, "%%Money%%") {
                                        value = Some(package.money.get().to_string());
                                    } else if eq_ignore_case(&current, "%%Base_Costume%%") {
                                        value = Some(pilot.base_costume.borrow().clone());
                                    } else if eq_ignore_case(&current, "%%Comm_Costume%%") {
                                        value = Some(pilot.comm_costume.borrow().clone());
                                    } else if eq_ignore_case(&current, "%%Voice%%") {
                                        value = Some(pilot.voice.borrow().clone());
                                    } else if eq_ignore_case(&current, "%%Home_System%%") {
                                        if let Some(home) = Universe::get_base(base.id.get())
                                            && let Some(home_system) =
                                                Universe::get_system(home.get_system())
                                        {
                                            value = home_system.get_nickname();
                                        }
                                    } else if eq_ignore_case(&current, "%%Home_Base%%") {
                                        value = Some(base.nickname.borrow().clone());
                                    }
                                }
                                values.push_str(value.as_deref().unwrap_or(""));
                            }
                            writer.write_string(Some(&key), Some(&values));
                        }
                        writer.write_line(None);
                    }
                    created = true;
                }
                ini.close();
            }
            writer.close();
        }
        if created {
            self.reload_character(Some(&file_name));
            if SessionSettings::current().saves == Saves::Accounts {
                ServerReport::log(&format!(
                    "Create character on account {} (\"{}\")\n",
                    self.account_name.borrow(),
                    path
                ));
            }
        }
        created
    }
    pub fn reload_ship_data(&self) {
        if SessionSettings::current().saves == Saves::Slots {
            Log::error("ReloadShipData is not valid in single player");
        }
        self.base_2.set(self.last_base.get());
        let character_file = self.character_file.borrow().clone();
        let data = self.get_or_add_character(&character_file);
        self.relative_health.set(data.base_hull_status.get());
        let groups = data.base_collision_groups.borrow().clone();
        {
            let mut collision_groups = self.collision_groups.borrow_mut();
            collision_groups.clear();
            collision_groups.extend(groups);
        }
        let equipment = EquipmentItemList::new();
        let base_items = data.base_equipment.equip.borrow().clone();
        for item in base_items {
            if item.is_equipped() {
                equipment
                    .equip
                    .borrow_mut()
                    .push(EquipmentItem::duplicate(&item));
            }
        }
        let items = self.equipment_description_list.equip.borrow().clone();
        for item in items {
            if item.is_equipped() {
                continue;
            }
            let Some(archetype) = Archetype::get_equipment(item.get_archetype_id()) else {
                continue;
            };
            let r#type = archetype.get_class_type();
            if r#type == ArchetypeClassType::ShieldBattery
                || r#type == ArchetypeClassType::RepairKit
                || r#type == ArchetypeClassType::Munition
                || r#type == ArchetypeClassType::Mine
                || r#type == ArchetypeClassType::CounterMeasure
            {
                equipment
                    .equip
                    .borrow_mut()
                    .push(EquipmentItem::duplicate(&item));
            }
        }
        self.equipment_description_list.copy_from(&equipment);
        data.base_equipment
            .copy_from(&self.equipment_description_list);
        data.equipment.copy_from(&self.equipment_description_list);
    }
    pub fn set_difficulty_scale(&self, scale: f32) {
        self.damage_scale.set(if scale > 0.0 { scale } else { 0.0 });
        self.damage_scale
            .set(if self.damage_scale.get() < Self::MAXIMUM_DAMAGE_SCALE {
                self.damage_scale.get()
            } else {
                Self::MAXIMUM_DAMAGE_SCALE
            });
    }
    pub fn get_ship_archetype(&self) -> ArchetypeId {
        self.ship_archetype.get()
    }
    pub fn set_ship_archetype(&self, archetype_id: ArchetypeId) {
        if archetype_id != ArchetypeId::none() && Archetype::get_ship(archetype_id).is_none() {
            return;
        }
        if self.ship_archetype.get() != archetype_id {
            self.collision_groups.borrow_mut().clear();
            if archetype_id.is_valid() {
                if let Some(archetype) = Archetype::get_ship(archetype_id) {
                    archetype.get_undamaged_collision_group_list(
                        &mut self.collision_groups.borrow_mut(),
                    );
                } else {
                    Log::error(&format!("Error retrieving ship type {}", archetype_id));
                }
            }
        }
        self.ship_archetype.set(archetype_id);
        ServerModule::current()
            .client()
            .send_set_ship_archetype(self.client.get(), archetype_id);
        let message = ShipChangedMessage::new();
        message.base.client.set(self.client.get());
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
    }
    pub fn get_relative_health(&self) -> f32 {
        self.relative_health.get()
    }
    pub fn set_hull_status(&self, status: f32, notify: bool) {
        self.relative_health.set(status);
        if notify {
            ServerModule::current()
                .client()
                .send_set_hull_status(self.client.get(), status);
        }
    }
    pub fn get_position(&self) -> Vec3 {
        self.position.get()
    }
    pub fn get_orientation(&self) -> Mat3 {
        self.orientation.get()
    }
    pub fn set_equipment(&self, list: &Rc<EquipmentItemList>) {
        if !self.has_character() {
            return;
        }
        self.equipment_description_list.copy_from(list);
        let items = self.equipment_description_list.equip.borrow().clone();
        for item in items {
            if item.get_id() == SubObjectIds::NONE {
                item.id.set(self.equipment_id_maker.create_equipment_id());
            }
        }
        self.send_equipment();
    }
    pub fn send_equipment(&self) {
        let equipment = EquipmentItemVector::new_list(&self.equipment_description_list);
        ServerModule::current()
            .client()
            .send_set_equipment(self.client.get(), &equipment);
        self.send_player_changed();
    }
    pub fn get_collision_groups(&self) -> Vec<CollisionGroupState> {
        self.collision_groups.borrow().clone()
    }
    pub fn set_collision_groups(&self, groups: &[CollisionGroupState]) {
        {
            let mut collision_groups = self.collision_groups.borrow_mut();
            collision_groups.clear();
            collision_groups.extend_from_slice(groups);
        }
        let collision_groups = self.collision_groups.borrow().clone();
        ServerModule::current()
            .client()
            .send_set_collision_groups(self.client.get(), &collision_groups);
    }
    pub fn set_group_health(&self, id: u16, health: f32) {
        for group in self.collision_groups.borrow_mut().iter_mut() {
            if group.id == id {
                group.health = health;
                return;
            }
        }
    }
    pub fn add_item(&self, new_item: NewItem, notify: bool) -> u16 {
        let NewItem {
            archetype_id,
            hardpoint,
            count,
            status,
            equipped,
            mission,
        } = new_item;
        if !self.has_character() {
            return SubObjectIds::NONE;
        }
        let combine = GoodList::is_combinable(archetype_id) && !mission;
        let stack = if combine {
            self.equipment_description_list
                .find_matching_cargo(archetype_id, 0, 1.0)
        } else {
            None
        };
        let id = match stack {
            Some(stack) => stack.get_id(),
            None => self.equipment_id_maker.create_equipment_id(),
        };
        let item = EquipmentItem::new();
        item.archetype_id.set(archetype_id);
        item.id.set(id);
        item.set_hardpoint(hardpoint);
        item.set_count(count);
        item.status.set(status);
        item.equipped.set(equipped);
        item.temporary.set(mission);
        let combined = self
            .equipment_description_list
            .add_equipment_item(&item, combine);
        if notify {
            ServerModule::current()
                .client()
                .send_add_item(self.client.get(), combined, &item);
        }
        self.send_player_changed();
        id
    }
    pub fn modify_item(
        &self,
        id: u16,
        hardpoint: &CacheString,
        count: i32,
        status: f32,
        equipped: bool,
    ) {
        if !self.has_character() {
            return;
        }
        let Some(item) = self.equipment_description_list.find_equipment_item_id(id) else {
            Log::error(&format!(
                "PlayerData.ModifyItem: CLI({}) ID(0x{:X}) NEW_STATUS({:.6}). Couldn't find item, expect strange inventory behavior",
                self.client.get(),
                id,
                status
            ));
            return;
        };
        item.set_hardpoint(hardpoint);
        item.set_count(count);
        item.status.set(status);
        item.equipped.set(equipped);
        self.send_player_changed();
    }
    pub fn remove_item(&self, id: u16, count: i32, notify: bool) {
        if !self.has_character() {
            return;
        }
        let result = self
            .equipment_description_list
            .remove_equipment_item(id, count);
        if notify {
            ServerModule::current().client().send_remove_item(
                self.client.get(),
                result,
                id,
                count as u32,
            );
        }
        self.send_player_changed();
    }
    pub fn add_cargo(
        &self,
        archetype_id: ArchetypeId,
        count: i32,
        status: f32,
        mission: bool,
        notify: bool,
    ) -> u16 {
        let hardpoint = EquipmentItem::with_cargo_bay_hardpoint_name(|cell| cell.borrow().clone());
        let new_item = NewItem {
            archetype_id,
            hardpoint: &hardpoint,
            count,
            status,
            equipped: false,
            mission,
        };
        self.add_item(new_item, notify)
    }
    pub fn remove_cargo(&self, good: ArchetypeId, count: i32, health: f32, notify: bool) {
        let cargo = self
            .equipment_description_list
            .find_matching_cargo(good, count, health);
        match cargo {
            Some(cargo) => self.remove_item(cargo.get_id(), count, notify),
            None => Log::warning("Tried to remove cargo player doesn't have!"),
        }
    }
    pub fn prepare_launch(&self) {}
    pub fn get_money(&self) -> i32 {
        if self.money.get() < 0 {
            return 0;
        }
        if self.money.get() > Self::MAX_MONEY {
            Self::MAX_MONEY
        } else {
            self.money.get()
        }
    }
    pub fn set_money(&self, amount: i32) {
        if !self.has_character() {
            return;
        }
        let mut amount = amount;
        amount = amount.clamp(0, Self::MAX_MONEY);
        self.money.set(amount);
        ServerModule::current()
            .client()
            .send_set_cash(self.client.get(), amount as u32);
        self.send_player_changed();
    }
    pub fn adjust_cash(&self, amount: i32, earned: bool) {
        if earned {
            self.worth.set(self.worth.get().wrapping_add(amount));
        }
        let mut cash = self.money.get().wrapping_add(amount);
        if !self.has_character() {
            return;
        }
        cash = cash.clamp(0, Self::MAX_MONEY);
        self.money.set(cash);
        ServerModule::current()
            .client()
            .send_set_cash(self.client.get(), cash as u32);
        self.send_player_changed();
    }
    pub fn get_rank(&self) -> i32 {
        self.rank.get()
    }
    pub fn get_character_name(&self) -> String {
        let first = FormattedText::new();
        let second = FormattedText::new();
        let mut name = Some(Self::GET_CHARACTER_NAME_BAD_NAME.to_string());
        if !ReputationVibe::get_name(self.reputation_id.get(), &first, &second, &mut name) {
            name = Some(Self::GET_CHARACTER_NAME_BAD_NAME.to_string());
        }
        name.unwrap_or_default()
    }
    pub fn add_visit(&self, id: u32, visit: VisitState) {
        self.new_visits.borrow_mut().push(VisitEntry { id, visit });
    }
    pub fn get_or_add_character(&self, id: &CharacterId) -> Rc<CharacterData> {
        let found = self.characters.borrow().get(id).cloned();
        match found {
            Some(data) => data,
            None => {
                let data = CharacterData::new();
                self.characters
                    .borrow_mut()
                    .insert(id.clone(), data.clone());
                data
            }
        }
    }
    pub fn set_visit(&self, id: u32, visit: VisitState) {
        let current = self.visits.borrow().get(&id).copied().unwrap_or_default();
        self.visits.borrow_mut().insert(id, visit | current);
    }
    pub fn visit_allowed(&self, id: u32, visit: VisitState) -> bool {
        let state = visit | self.visits.borrow().get(&id).copied().unwrap_or_default();
        !state.contains(VisitState::Wreck | VisitState::WreckLooted)
    }
    pub fn flush_visits(&self) {
        let new_visits = self.new_visits.borrow().clone();
        for visit in new_visits {
            self.set_visit(visit.id, visit.visit | VisitState::WreckLooted);
        }
        self.new_visits.borrow_mut().clear();
    }
    pub fn send_visits(&self, recipient: ClientId) {
        let visits: Vec<VisitEntry> = self
            .visits
            .borrow()
            .iter()
            .map(|(&id, &visit)| VisitEntry { id, visit })
            .collect();
        ServerModule::current()
            .client()
            .send_set_visited_state(recipient, &visits);
    }
    pub fn set_mission_log(&self, log: &Rc<MissionLogData>) {
        if log.change.get() == MissionLogChange::Clear {
            self.mission_log.borrow_mut().clear();
        } else if log.change.get() == MissionLogChange::Prepend {
            let entries = log.entries.borrow().clone();
            for text in entries {
                self.mission_log
                    .borrow_mut()
                    .insert(0, FormattedText::duplicate(&text));
            }
        }
    }
    pub fn send_mission_log(&self, recipient: ClientId) {
        let log = MissionLogData::new();
        log.change.set(MissionLogChange::Prepend);
        CharacterData::copy_formatted_text_list(
            &mut log.entries.borrow_mut(),
            &mut self.mission_log.borrow_mut(),
        );
        ServerModule::current()
            .client()
            .send_set_mission_log(recipient, &log);
    }
    pub fn request_trade(&self, other: ClientId) {
        self.stop_trade_request(true);
        let partner = ServerModule::current().players.get(other);
        if partner.client.get() != ClientId::none() {
            partner.trade_requests.borrow_mut().push(self.client.get());
            self.trade_partner.set(other);
            ServerModule::current()
                .client()
                .player_request_trade(other, self.ship.get());
        }
    }
    pub fn stop_trade_request(&self, remove: bool) {
        if self.trade_partner.get() == ClientId::none() {
            return;
        }
        let ship = ServerModule::current()
            .players
            .get(self.client.get())
            .ship
            .get();
        ServerModule::current()
            .client()
            .player_stop_trade_request(self.trade_partner.get(), ship);
        if remove {
            let client = self.client.get();
            ServerModule::current()
                .players
                .get(self.trade_partner.get())
                .trade_requests
                .borrow_mut()
                .retain(|&requester| requester != client);
        }
        self.trade_partner.set(ClientId::none());
    }
    pub fn terminate_trade(&self) {
        if self.trade_offer.borrow().is_some() {
            ServerModule::current()
                .server
                .terminate_trade(self.client.get(), TradeResult::Stopped);
        }
    }
    pub fn is_listed_before(
        first: &Rc<CharacterSetCharacterInfo>,
        second: &Rc<CharacterSetCharacterInfo>,
    ) -> bool {
        if first.is_restart.get() != second.is_restart.get() {
            return first.is_restart.get();
        }
        if first.is_auto_save.get() != second.is_auto_save.get() {
            return first.is_auto_save.get();
        }
        (((first.file_time_high.get() as u64) << 32) | first.file_time_low.get() as u64)
            > (((second.file_time_high.get() as u64) << 32) | second.file_time_low.get() as u64)
    }
    pub fn save_file_name(name: Option<&str>) -> String {
        format!("{}.{}", name.unwrap_or(""), PlayerFiles::FILE_EXTENSION)
    }
    pub fn send_bought_items(&self) {
        let items: Vec<u16> = self.bought_items.borrow().iter().copied().collect();
        ServerModule::current()
            .client()
            .send_bought_items(self.client.get(), &items);
    }
    pub fn send_outfit(&self) {
        let client = ServerModule::current().client();
        let id = self.client.get();
        client.send_set_cash(id, self.get_money() as u32);
        client.send_set_equipment(
            id,
            &EquipmentItemVector::new_list(&self.equipment_description_list),
        );
        client.send_set_ship_archetype(id, self.ship_archetype.get());
        client.send_set_hull_status(id, self.relative_health.get());
        client.send_set_collision_groups(id, &self.collision_groups.borrow());
    }
    fn send_player_changed(&self) {
        let message = PlayerChangedMessage::new();
        message.base.client.set(self.client.get());
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
    }
    pub fn is_save_file(file: Option<&str>, name: Option<&str>) -> bool {
        file.is_some_and(|file| AsciiLowerCaseComparer::equals(&Self::save_file_name(name), file))
    }
}

pub(crate) fn body_part_keys() -> Vec<Rc<BodyPartKey>> {
    PlayerData::with_body_parts(|cell| {
        if cell.borrow().is_empty() {
            let key = |key: &str, part: CostumePart| {
                Rc::new_cyclic(|this| BodyPartKey {
                    this: this.clone(),
                    key: Some(key.to_string()),
                    part,
                })
            };
            *cell.borrow_mut() = vec![
                key("body", CostumePart::Body),
                key("head", CostumePart::Head),
                key("lefthand", CostumePart::LeftHand),
                key("righthand", CostumePart::RightHand),
            ];
        }
        cell.borrow().clone()
    })
}

fn cheat_reason_texts() -> Vec<Option<String>> {
    PlayerData::with_cheat_reasons(|cell| {
        if cell.borrow().is_empty() {
            *cell.borrow_mut() = [
                "None",
                "Ship Related",
                "Ship or Equipment not sold on base",
                "Equipment exceeds ship specs",
                "Ship capacity exceeded",
            ]
            .iter()
            .map(|text| Some(text.to_string()))
            .collect();
        }
        cell.borrow().clone()
    })
}

fn utf16_prefix(text: &str, length: usize) -> String {
    let units: Vec<u16> = text.encode_utf16().collect();
    if units.len() > length {
        String::from_utf16_lossy(&units[..length])
    } else {
        text.to_string()
    }
}

struct LocalTime {
    year: i32,
    month: u32,
    day: u32,
    hour: u32,
    minute: u32,
    second: u32,
    millisecond: u32,
}

impl LocalTime {
    fn file_time(&self) -> u64 {
        let days = days_from_civil(self.year as i64, self.month as i64, self.day as i64)
            - days_from_civil(1601, 1, 1);
        let seconds =
            days * 86400 + self.hour as i64 * 3600 + self.minute as i64 * 60 + self.second as i64;
        (seconds * 10_000_000 + self.millisecond as i64 * 10_000) as u64
    }
}

#[cfg(feature = "testing")]
pub fn save_stamp_file_time(
    year: i32,
    month: u32,
    day: u32,
    hour: u32,
    minute: u32,
    second: u32,
    millisecond: u32,
) -> u64 {
    LocalTime {
        year,
        month,
        day,
        hour,
        minute,
        second,
        millisecond,
    }
    .file_time()
}

fn days_from_civil(year: i64, month: i64, day: i64) -> i64 {
    let year = if month <= 2 { year - 1 } else { year };
    let era = if year >= 0 { year } else { year - 399 } / 400;
    let year_of_era = year - era * 400;
    let day_of_year = (153 * (if month > 2 { month - 3 } else { month + 9 }) + 2) / 5 + day - 1;
    let day_of_era = year_of_era * 365 + year_of_era / 4 - year_of_era / 100 + day_of_year;
    era * 146097 + day_of_era - 719468
}

#[cfg(not(target_arch = "wasm32"))]
fn local_now() -> LocalTime {
    use chrono::Datelike;
    use chrono::Timelike;
    let now = chrono::Local::now().naive_local();
    LocalTime {
        year: now.year(),
        month: now.month(),
        day: now.day(),
        hour: now.hour(),
        minute: now.minute(),
        second: now.second(),
        millisecond: (now.nanosecond() / 1_000_000).min(999),
    }
}

#[cfg(target_arch = "wasm32")]
fn local_now() -> LocalTime {
    let now = js_sys::Date::new_0();
    LocalTime {
        year: now.get_full_year() as i32,
        month: now.get_month() + 1,
        day: now.get_date(),
        hour: now.get_hours(),
        minute: now.get_minutes(),
        second: now.get_seconds(),
        millisecond: now.get_milliseconds(),
    }
}

impl PartialOrd for CharacterId {
    fn partial_cmp(&self, other: &Self) -> Option<std::cmp::Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for CharacterId {
    fn cmp(&self, other: &Self) -> std::cmp::Ordering {
        self.compare_to(other).cmp(&0)
    }
}
