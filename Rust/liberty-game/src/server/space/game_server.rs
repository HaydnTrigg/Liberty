use crate::GameRandom;
use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::ArchetypeRoot;
use crate::common::BaseId;
use crate::common::BinaryRdlReader;
use crate::common::BinaryRdlWriter;
use crate::common::CacheString;
use crate::common::CharacterId;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::CounterMeasure;
use crate::common::DataConfig;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::EquipmentItemVector;
use crate::common::GameMode;
use crate::common::GameObjectBase;
use crate::common::GoodList;
use crate::common::Guided;
use crate::common::Hierarchy;
use crate::common::ISave;
use crate::common::IdMaker;
use crate::common::IdString;
use crate::common::LoadingProgress;
use crate::common::Mine;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectTypeSet;
use crate::common::OfferResponseType;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::PlayerTradeOffer;
use crate::common::Projectile;
use crate::common::RdlEntry;
use crate::common::RdlNode;
use crate::common::RdlReader;
use crate::common::RdlWriter;
use crate::common::ReadOnlySpaceObject;
use crate::common::RenderDisplayList;
use crate::common::RenderDisplayListBase;
use crate::common::Reputation;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::ReputationVibeNames;
use crate::common::RoomId;
use crate::common::Solar;
use crate::common::SpaceObject;
use crate::common::StringId;
use crate::common::StyleNode;
use crate::common::SubObjectIds;
use crate::common::SystemId;
use crate::common::TextAttributesNode;
use crate::common::TextNode;
use crate::common::TextRenderAttributes;
use crate::common::TextStyle;
use crate::common::Universe;
use crate::common::ai::ManeuverEvent;
use crate::server::ActivateCruiseRequest;
use crate::server::ActivateEquipmentRequest;
use crate::server::ActivateThrustersRequest;
use crate::server::BadlandsCollisionInfo;
use crate::server::BestPath;
use crate::server::CharacterListPacket;
use crate::server::CharacterSelectVerifiedPacket;
use crate::server::ChatId;
use crate::server::ChatMessage;
use crate::server::CommResult;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::Controllers;
use crate::server::DialogButton;
use crate::server::FireWeaponRequest;
use crate::server::GameApi;
use crate::server::GoTradelaneRequest;
use crate::server::GroupPosition;
use crate::server::IChatServer;
use crate::server::IServer;
use crate::server::InterfaceState;
use crate::server::InvincibilityReason;
use crate::server::JettisonCargoRequest;
use crate::server::LaunchPacket;
use crate::server::LoginRequest;
use crate::server::LoginResponseCode;
use crate::server::LoginResponsePacket;
use crate::server::MissionLogData;
use crate::server::MunitionCollisionInfo;
use crate::server::NewCharacterRequest;
use crate::server::NewShipInfo;
use crate::server::ObjectCollisionInfo;
use crate::server::ObjectUpdateInfo;
use crate::server::ReputationRelation;
use crate::server::ServerChat;
use crate::server::ServerModule;
use crate::server::ServerStartupInfo;
use crate::server::SetManeuverRequest;
use crate::server::SetReputationPacket;
use crate::server::SetTargetRequest;
use crate::server::StarSystem;
use crate::server::TractorRequest;
use crate::server::TradeResult;
use crate::server::UseItemRequest;
use crate::server::VisitEntry;
use crate::server::bases::BaseDatabase;
use crate::server::messages::AbortMissionMessage;
use crate::server::messages::BaseEnterMessage;
use crate::server::messages::BaseExitMessage;
use crate::server::messages::BestPathMessage;
use crate::server::messages::CommCompleteMessage;
use crate::server::messages::GameflowObjectSelectedMessage;
use crate::server::messages::HailMessage;
use crate::server::messages::LoadGameMessage;
use crate::server::messages::LocationEnterMessage;
use crate::server::messages::LocationExitMessage;
use crate::server::messages::LocationMessageBase;
use crate::server::messages::LoginMessage;
use crate::server::messages::ManeuverMessage;
use crate::server::messages::MissionResponseMessage;
use crate::server::messages::PlayerBaseMessageBase;
use crate::server::messages::PlayerLaunchMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::PlayerStatsMessage;
use crate::server::messages::PopUpDialogMessage;
use crate::server::messages::RtcDoneMessage;
use crate::server::messages::SaveGameMessage;
use crate::server::messages::ScanCargoMessage;
use crate::server::messages::ShipJumpedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::players::NewItem;
use crate::server::players::PlayerData;
use crate::server::players::PlayerFiles;
use crate::server::space::Invulnerability;
use crate::server::space::ServerObject;
use crate::server::space::ServerShip;
use crate::server::space::ServerSolar;
use crate::server::space::ServerSpace;
use crate::server::space::ShipRequest;
use glam::{Mat3, Vec3};
use liberty_engine::mathematics::mat3_from_quat;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::FrameClock;
use liberty_platform::Log;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GameServer {
    pub this: Weak<Self>,
}

fn send(message: Rc<dyn ControllerMessage>) {
    Controllers::send_to_all(&message);
}

impl GameServer {
    pub const GAME_NAME: &str = "Liberty";
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_game_time() -> f64 {
        let module = ServerModule::current();
        module.start_time.get() + module.elapsed_time.get()
    }
    pub fn save_game_time(save: &Rc<dyn ISave>) {
        save.write_header(Some("Time"));
        save.write_float(Some("seconds"), Self::get_game_time() as f32);
        Reputation::save(save);
        let message = SaveGameMessage::new();
        *message.file.borrow_mut() = save.file();
        send(message);
    }
    pub fn load_game_time(mut ini: IniReader) {
        let state = ini.position();
        let mut seconds = 0.0f64;
        while ini.read_header() {
            if ini.is_header("Time") {
                ini.read_value();
                seconds = ini.get_float(0) as f64;
                break;
            }
        }
        ini.set_position(state);

        let module = ServerModule::current();
        module.start_time.set(seconds);
        module.game_clock.start();

        Reputation::free_feelings();
        Reputation::load_feelings(&mut ini);

        send(LoadGameMessage::new(ini));
    }
    pub fn read_initial_world(ini_file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(ini_file) {
            return;
        }

        let mut found = false;
        while !found && ini.read_header() {
            if !ini.is_header(Self::GAME_NAME) {
                continue;
            }
            while !found && ini.read_value() {
                if ini.is_value("initial_world") {
                    *ServerModule::current().initial_world.borrow_mut() = ini.value();
                    found = true;
                }
            }
        }
    }
    pub fn load_initial_world() {
        let initial_world = ServerModule::current().initial_world.borrow().clone();
        let path = PlayerFiles::make_path(Some(&DataFolder::root()), Some(&initial_world), None);

        let mut ini = IniReader::new();
        ini.open(&path);
        Self::load_game_time(ini);
    }
    fn require_ship(object: Option<&Rc<dyn ServerObject>>) -> Rc<ServerShip> {
        let object = object.cloned().expect("A trading player has no ship.");
        (object as Rc<dyn Any>)
            .downcast::<ServerShip>()
            .expect("The object is a ship.")
    }
    pub fn live_ship(id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        let object = ServerSpace::find_game_object(id);
        object.filter(|object| !object.is_dead())
    }
    fn own_ship(client: ClientId, id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        if ServerModule::current()
            .players
            .is_logged_in_ship_owner(client, id)
        {
            ServerSpace::find_game_object(id)
        } else {
            None
        }
    }
    fn own_live_ship(client: ClientId, id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        if ServerModule::current()
            .players
            .is_logged_in_ship_owner(client, id)
        {
            Self::live_ship(id)
        } else {
            None
        }
    }
    pub fn has_offered(player: &Rc<PlayerData>, offer: &Rc<PlayerTradeOffer>) -> bool {
        let items = EquipmentItemList::duplicate(&player.equipment_description_list);
        let offered = offer.get_equipment().equip.borrow().clone();
        for item in &offered {
            let Some(cargo) = items.find_matching_cargo(
                item.get_archetype_id(),
                item.get_count(),
                item.get_status(),
            ) else {
                return false;
            };
            items.remove_equipment_item(cargo.get_id(), item.get_count());
        }
        true
    }
    pub fn hand_over(
        from: &Rc<PlayerData>,
        receiver: &Rc<PlayerData>,
        offer: &Rc<PlayerTradeOffer>,
    ) {
        let offered = offer.get_equipment().equip.borrow().clone();
        for item in &offered {
            from.remove_cargo(
                item.get_archetype_id(),
                item.get_count(),
                item.get_status(),
                true,
            );
            receiver.add_cargo(
                item.get_archetype_id(),
                item.get_count(),
                item.get_status(),
                false,
                true,
            );
        }
    }
    pub fn may_outfit(client: ClientId) -> bool {
        GameMode::is_single_player()
            || ServerModule::current()
                .players
                .get(client)
                .entered_base
                .get()
                != BaseId::none()
    }
    fn projectile_owner(object: &Rc<dyn ServerObject>) -> Option<ObjectId> {
        let common: Rc<dyn Any> = ReadOnlySpaceObject::get_common_object(object.as_ref())?;
        let common = match common.downcast::<Guided>() {
            Ok(projectile) => return Some(projectile.get_owner()),
            Err(common) => common,
        };
        let common = match common.downcast::<crate::common::Beam>() {
            Ok(projectile) => return Some(projectile.get_owner()),
            Err(common) => common,
        };
        let common = match common.downcast::<Mine>() {
            Ok(projectile) => return Some(projectile.get_owner()),
            Err(common) => common,
        };
        match common.downcast::<CounterMeasure>() {
            Ok(projectile) => Some(projectile.get_owner()),
            Err(_) => None,
        }
    }
}

impl IServer for GameServer {
    fn fire_weapon(&self, client: ClientId, request: &Rc<FireWeaponRequest>) {
        let ship = Self::own_live_ship(client, request.object.get());
        if let Some(ship) = ship {
            ServerModule::current()
                .players
                .get(client)
                .terminate_trade();
            let hardpoint_ids = request.hardpoint_ids.borrow().clone();
            ship.fire_weapons(
                &hardpoint_ids,
                hardpoint_ids.len() as u32,
                Some(request.target.get()),
                client,
            );
        }
    }
    fn activate_equipment(&self, client: ClientId, request: &Rc<ActivateEquipmentRequest>) {
        let ship = Self::own_live_ship(client, request.ship.get());
        if let Some(ship) = ship {
            ship.toggle_item(request.id.get(), request.activate.get(), client);
        }
    }
    fn activate_cruise(&self, client: ClientId, request: &Rc<ActivateCruiseRequest>) {
        let ship = Self::own_live_ship(client, request.ship.get());
        if let Some(ship) = ship {
            ship.toggle_cruise(request.activate.get(), request.disrupted.get(), client);
        }
    }
    fn activate_thrusters(&self, client: ClientId, request: &Rc<ActivateThrustersRequest>) {
        let ship = Self::own_live_ship(client, request.ship.get());
        if let Some(ship) = ship {
            ship.toggle_thrusters(request.activate.get(), client);
        }
    }
    fn set_target(&self, client: ClientId, request: &Rc<SetTargetRequest>) {
        let Some(ship) = Self::live_ship(request.ship.get()) else {
            return;
        };
        let owner = Self::projectile_owner(&ship).unwrap_or(request.ship.get());
        if !ServerModule::current()
            .players
            .is_logged_in_ship_owner(client, owner)
        {
            return;
        }

        let target = ServerSpace::find_game_object(request.target.get())
            .map(|target| target as Rc<dyn SpaceObject>);
        if request.slot.get() == SubObjectIds::NONE {
            ship.set_target(target.as_ref(), request.sub_object_id.get(), client);
        } else {
            ship.set_gun_target(
                request.slot.get(),
                target.as_ref(),
                request.sub_object_id.get(),
                client,
            );
        }
    }
    fn tractor_objects(&self, client: ClientId, request: &Rc<TractorRequest>) {
        let Some(ship) = Self::own_live_ship(client, request.ship.get()) else {
            return;
        };

        let mut objects: Vec<Rc<dyn SpaceObject>> = Vec::new();
        let ids = request.objects.borrow().clone();
        for id in ids {
            let target = ServerSpace::find_game_object(id);
            if let Some(target) = target {
                objects.push(target);
            }
        }
        ship.tractor_objects(request.tractor.get(), &objects, client);
    }
    fn go_tradelane(&self, client: ClientId, request: &Rc<GoTradelaneRequest>) {
        if request.ship.get() != ServerModule::current().players.get(client).ship.get() {
            return;
        }

        let system = ServerSpace::find_object_system(request.ship.get());
        if let Some(system) = system {
            system.go_tradelane(
                request.ship.get(),
                request.first_ring.get(),
                request.second_ring.get(),
                request.instant.get(),
            );
        }
    }
    fn stop_tradelane(
        &self,
        client: ClientId,
        ship: ObjectId,
        first_ring: ObjectId,
        second_ring: ObjectId,
    ) {
        if ship != ServerModule::current().players.get(client).ship.get() {
            return;
        }

        let system = ServerSpace::find_object_system(ship);
        if let Some(system) = system {
            system.stop_tradelane(ship, first_ring, second_ring);
        }
    }
    fn jettison_cargo(&self, client: ClientId, request: &Rc<JettisonCargoRequest>) {
        let ship = Self::own_live_ship(client, request.ship.get());
        if let Some(ship) = ship {
            ServerModule::current()
                .players
                .get(client)
                .terminate_trade();
            ship.jettison_cargo(request.slot.get(), request.count.get(), client);
        }
    }
    fn startup(&self, startup: &Rc<ServerStartupInfo>) -> bool {
        let module = ServerModule::current();
        module.start_time.set(0.0);
        module.game_clock.start();
        GameRandom::seed(liberty_platform::clock::tick_count() as i32);

        LoadingProgress::refresh();
        if NicknameId::create(Some(Self::GAME_NAME)) == 0 {
            return false;
        }
        module.players.initialize(
            startup.max_players.get() as u32,
            startup.allow_new_players.get(),
            startup.multiple_characters.get(),
        );
        module
            .max_network_quality
            .set(startup.max_network_quality.get());
        module.stream_ranges.set(startup.stream_ranges.get());

        LoadingProgress::refresh();
        *module.client.borrow_mut() = startup.client.borrow().clone();
        *module.chat_client.borrow_mut() = startup.chat_client.borrow().clone();
        if module.client.borrow().is_none() {
            Log::error("cannot load the client interface");
            return false;
        }

        LoadingProgress::refresh();

        let ini_path = startup.ini_path.borrow().clone();
        let result = DataConfig::startup(&ini_path, None, None);
        if result {
            Self::read_initial_world(&ini_path);
            Controllers::load(&ini_path);

            LoadingProgress::refresh();
            if !GameMode::is_single_player() {
                Self::load_initial_world();
            }

            LoadingProgress::refresh();
            BaseDatabase::startup_bases();

            LoadingProgress::refresh();
            ServerSpace::startup(startup.allow_pvp.get(), startup.system_lifetime.get());

            LoadingProgress::refresh();
        }

        let started = module
            .client()
            .startup(startup.max_players.get() as u32, startup.port.get() as u32);

        LoadingProgress::refresh();
        result && started
    }
    fn shutdown(&self) {
        let module = ServerModule::current();
        module.players.logout_all();

        ServerSpace::shutdown();
        GameObjectBase::release_all();
        BaseDatabase::shutdown_bases();
        Controllers::shutdown();
        DataConfig::shutdown();

        let client = module.client.borrow().clone();
        if let Some(client) = client {
            client.shutdown();
            *module.client.borrow_mut() = None;
        }

        module.players.free();
    }
    fn update(&self) {
        ServerModule::current().client().dispatch_messages();
    }
    fn elapse_time(&self, seconds: f32) {
        let module = ServerModule::current();
        let mut delta = if FrameClock::fixed_frame_seconds() > 0.0 {
            seconds as f64
        } else {
            module.game_clock.read_delta_time()
        };
        if delta < 0.0 {
            delta = 0.0;
        }
        module.elapsed_time.set(module.elapsed_time.get() + delta);

        ServerSpace::update(seconds);
        BaseDatabase::update_bases();
        Controllers::update(seconds);
        GameApi::update_timers(seconds);
        #[cfg(feature = "testing")]
        crate::TestServer::update(seconds);
    }
    fn connect(&self, _address: &str, _password: Option<&str>) {}
    fn disconnect(&self, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        if module.players.get(client).location.get().is_valid() {
            module.server.location_info_request(
                module.players.get(client).location.get(),
                client,
                false,
            );
            module
                .server
                .location_exit(module.players.get(client).location.get(), client);
        }
        if module.players.get(client).base_2.get().is_valid() {
            module
                .server
                .base_info_request(module.players.get(client).base_2.get(), client, false);
            module
                .server
                .base_exit(module.players.get(client).base_2.get(), client);
        }

        module.players.logout(client);
    }
    fn on_connect(&self, client: ClientId) {
        let module = ServerModule::current();
        module
            .client()
            .send_message_of_the_day(client, module.players.get_message_of_the_day());
    }
    fn login(&self, request: &Rc<LoginRequest>, client: ClientId) {
        let module = ServerModule::current();
        if !GameMode::is_single_player()
            && module.players.get(client).client.get() != ClientId::none()
        {
            return;
        }

        let response = LoginResponsePacket::new();
        response.result.set(module.players.login(request, client));
        if response.result.get() == LoginResponseCode::Accepted {
            module.players.get(client).network_quality.set(
                request
                    .network_quality
                    .get()
                    .min(module.max_network_quality.get()),
            );
            let message = LoginMessage::new();
            message.base.client.set(client);
            send(message);
        }

        module.client().send_login_response(client, &response);
    }
    fn request_character_info(&self, client: ClientId, no_characters: bool) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let packet = CharacterListPacket::new();
        if !no_characters {
            module.players.get(client).get_character_list(&packet);
        }
        module.client().send_character_info(client, &packet);
    }
    fn character_select(&self, id: CharacterId, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }
        if !module.players.get(client).select_character(id, client) {
            let refused = CharacterSelectVerifiedPacket::new();
            module
                .client()
                .send_character_select_verified(client, &refused);
            return;
        }

        let packet = SetReputationPacket::new();
        packet.vibe.set(module.players.get(client).get_reputation());
        *packet.relations.borrow_mut() =
            vec![ReputationRelation::default(); Reputation::group_count() as usize];

        let mut relations =
            vec![crate::common::ReputationRelation::default(); packet.relations.borrow().len()];
        let mut name: Option<String> = None;
        let mut affiliation = packet.affiliation.get();
        let mut rank = packet.rank.get();
        let mut relation_count = packet.relation_count.get();
        ReputationVibe::get(
            packet.vibe.get(),
            &mut affiliation,
            &mut rank,
            &mut relation_count,
            &mut relations,
            ReputationVibeNames {
                first: &packet.first_name,
                second: &packet.second_name,
            },
            &mut name,
        );
        packet.affiliation.set(affiliation);
        packet.rank.set(rank);
        packet.relation_count.set(relation_count);
        for relation_index in 0..relations.len() {
            let mut packet_relations = packet.relations.borrow_mut();
            packet_relations[relation_index].group = relations[relation_index].group;
            packet_relations[relation_index].feeling = relations[relation_index].feelings;
        }
        *packet.name.borrow_mut() = name.unwrap_or_default();

        let mut player = module.players.next_active_player(None);
        while let Some(current) = player {
            module
                .client()
                .send_set_reputation(current.get_client_id(), &packet);
            player = module.players.next_active_player(Some(&current));
        }

        let selected = SystemEnterMessage::new();
        selected.system.set(module.players.get(client).system.get());
        selected.client.set(client);
        send(selected);

        let verified = CharacterSelectVerifiedPacket::new();
        verified.vibe.set(packet.vibe.get() as u32);
        verified.accepted.set(true);
        module
            .client()
            .send_character_select_verified(client, &verified);

        let mut affiliation = ReputationGroupId::none();
        let vibe = module.players.get(client).get_reputation();
        ReputationVibe::get_affiliation(vibe, &mut affiliation, false);
        module.client().send_ship_affiliation(
            client,
            module.players.get(client).ship.get(),
            affiliation,
        );
    }
    fn create_new_character(&self, request: &Rc<NewCharacterRequest>, client: ClientId) {
        let created = ServerModule::current()
            .players
            .create_new_character(request, client);
        self.request_character_info(client, !created);
    }
    fn destroy_character(&self, id: CharacterId, client: ClientId) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client) {
            module.players.get(client).destroy_character(&id, client);
            self.request_character_info(client, false);
        }
    }
    fn character_skip_autosave(&self, client: ClientId) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client) {
            module.players.get(client).set_skip_autosave();
        }
    }
    fn request_ship_archetype(&self, archetype_id: ArchetypeId, client: ClientId) {
        if Self::may_outfit(client) {
            ServerModule::current()
                .players
                .get(client)
                .set_ship_archetype(archetype_id);
        }
    }
    fn request_hull_status(&self, status: f32, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) || !Self::may_outfit(client) {
            return;
        }

        let player = module.players.get(client);
        if player.base_2.get().is_valid() {
            player.set_hull_status(if status < 0.0 { 0.0 } else { status }, true);
        }
    }
    fn request_collision_groups(&self, groups: &[CollisionGroupState], client: ClientId) {
        if Self::may_outfit(client) {
            ServerModule::current()
                .players
                .get(client)
                .set_collision_groups(groups);
        }
    }
    fn request_equipment(&self, equipment: &Rc<EquipmentItemList>, client: ClientId) {
        if Self::may_outfit(client) {
            ServerModule::current()
                .players
                .get(client)
                .set_equipment(equipment);
        }
    }
    fn request_add_item(
        &self,
        archetype_id: ArchetypeId,
        hardpoint: Option<&str>,
        count: i32,
        status: f32,
        mounted: bool,
        client: ClientId,
    ) {
        if Self::may_outfit(client) {
            let hardpoint = CacheString::new_text(hardpoint);
            let new_item = NewItem {
                archetype_id,
                hardpoint: &hardpoint,
                count,
                status,
                equipped: mounted,
                mission: false,
            };
            ServerModule::current()
                .players
                .get(client)
                .add_item(new_item, true);
        }
    }
    fn request_remove_item(&self, slot_id: u16, count: i32, client: ClientId) {
        if Self::may_outfit(client) {
            ServerModule::current()
                .players
                .get(client)
                .remove_item(slot_id, count, false);
        }
    }
    fn request_modify_item(
        &self,
        slot_id: u16,
        hardpoint: Option<&str>,
        count: i32,
        status: f32,
        mounted: bool,
        client: ClientId,
    ) {
        if Self::may_outfit(client) {
            ServerModule::current().players.get(client).modify_item(
                slot_id,
                &CacheString::new_text(hardpoint),
                count,
                status,
                mounted,
            );
        }
    }
    fn request_set_cash(&self, cash: i32, client: ClientId) {
        if Self::may_outfit(client) {
            ServerModule::current().players.get(client).set_money(cash);
        }
    }
    fn request_change_cash(&self, delta: i32, client: ClientId) {
        if Self::may_outfit(client) {
            ServerModule::current()
                .players
                .get(client)
                .adjust_cash(delta, false);
        }
    }
    fn base_enter(&self, base_id: BaseId, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        if player.entered_base.get().is_valid() {
            return;
        }

        let Some(base) = Universe::get_base(base_id) else {
            return;
        };

        let last_base = player.launch_base.get();
        if last_base != BaseId::none() && base_id != BaseId::none() && last_base != base_id {
            let last_system = player.system.get();
            let system = base.get_system();

            let exit = SystemExitMessage::new();
            exit.system.set(last_system);
            exit.to_system.set(system);
            exit.client.set(client);
            send(exit);

            player.system.set(system);

            let enter = SystemEnterMessage::new();
            enter.system.set(system);
            enter.from_system.set(last_system);
            enter.client.set(client);
            send(enter);
        }

        player.base_2.set(base_id);
        player.last_base.set(base_id);
        player.entered_base.set(base_id);
        BaseDatabase::get().enter_base(base_id);
        let message = Rc::new_cyclic(|this| BaseEnterMessage {
            this: this.clone(),
            base: PlayerBaseMessageBase {
                base: crate::server::messages::ClientMessageBase::new(),
                base_2: base_id,
            },
        });
        message.base.base.client.set(client);
        send(message);

        if !GameMode::is_single_player() {
            player.update_worth();
            player.store_landing_equipment();
        }
    }
    fn base_exit(&self, base_id: BaseId, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        let base = player.entered_base.get();
        if !base.is_valid() || base_id != base {
            player.send_null_packet();
            return;
        }

        if player.location.get().is_valid() {
            module
                .server
                .location_info_request(player.location.get(), client, false);
            module.server.location_exit(player.location.get(), client);
        }

        let message = Rc::new_cyclic(|this| BaseExitMessage {
            this: this.clone(),
            base: PlayerBaseMessageBase {
                base: crate::server::messages::ClientMessageBase::new(),
                base_2: base_id,
            },
        });
        message.base.base.client.set(client);
        send(message);
        BaseDatabase::get().exit_base(base_id);
        player.save();
        player.launch_base.set(player.base_2.get());
        player.base_2.set(BaseId::none());
        player.entered_base.set(BaseId::none());
    }
    fn location_enter(&self, location_id: RoomId, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        if player.location.get().is_valid() || !player.base_2.get().is_valid() {
            return;
        }

        if BaseDatabase::get().get_room(location_id).is_some() {
            player.location.set(location_id);
            BaseDatabase::get().enter_location(client, location_id);
            let message = Rc::new_cyclic(|this| LocationEnterMessage {
                this: this.clone(),
                base: LocationMessageBase {
                    base: crate::server::messages::ClientMessageBase::new(),
                    location: location_id,
                },
            });
            message.base.base.client.set(client);
            send(message);
        }
    }
    fn location_exit(&self, location_id: RoomId, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        if !player.base_2.get().is_valid()
            || !player.location.get().is_valid()
            || player.location.get() != location_id
        {
            player.send_null_packet();
            return;
        }

        let message = Rc::new_cyclic(|this| LocationExitMessage {
            this: this.clone(),
            base: LocationMessageBase {
                base: crate::server::messages::ClientMessageBase::new(),
                location: location_id,
            },
        });
        message.base.base.client.set(client);
        send(message);
        BaseDatabase::get().exit_location(client, location_id);
        player.location.set(RoomId::none());
    }
    fn base_info_request(&self, base_id: BaseId, client: ClientId, enter: bool) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client)
            && (!enter || base_id == module.players.get(client).base_2.get())
        {
            BaseDatabase::get().base_info_request(client, base_id, enter);
        }
    }
    fn location_info_request(&self, location_id: RoomId, client: ClientId, enter: bool) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client)
            && (!enter || location_id == module.players.get(client).location.get())
        {
            BaseDatabase::get().location_info_request(client, location_id, enter);
        }
    }
    fn select_gameflow_object(&self, object: u32, client: ClientId) {
        let module = ServerModule::current();
        let base = module.players.get(client).base_2.get();
        if !base.is_valid() || Universe::get_base(base).is_none() {
            return;
        }

        let arguments = GameflowObjectSelectedMessage::new();
        arguments.object.set(object);
        arguments.base.client.set(client);
        send(arguments);
    }
    fn mission_response(
        &self,
        id: u32,
        r#type: OfferResponseType,
        accepted: bool,
        client: ClientId,
    ) {
        let response = MissionResponseMessage::new();
        response.id.set(id);
        response.r#type.set(r#type);
        response.accepted.set(accepted);
        response.client.set(client);
        send(response);
    }
    fn system_switch_out_complete(&self, ship: ObjectId, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        let mut object = None;
        let mut system = None;
        if player.base_2.get().is_valid()
            || !player.ship.get().is_valid()
            || !ServerSpace::find_object(ship, &mut object, &mut system)
        {
            return;
        }
        let object = object.expect("The object was found.");
        let Some(system) = system else {
            return;
        };
        if object.common_simple_object().get_owner_player() != client {
            return;
        }

        let jumping = (object.clone() as Rc<dyn Any>)
            .downcast::<ServerShip>()
            .expect("The object is a ship.");
        let gate = system.find_types(jumping.jump_gate.get(), ObjectTypeSet::gates());
        let Some(solar) = gate
            .and_then(|gate| ReadOnlySpaceObject::get_common_object(gate.as_ref()))
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Solar>().ok())
        else {
            return;
        };

        let to_system = solar.jump_system.get();
        let mut arrival = IdString::new();
        arrival.id = solar.jump_destination_object.get().value;

        let Some(destination) = ServerSpace::find_star_system(to_system) else {
            Log::error("FATAL: Couldn't find gate destination system!");
            return;
        };

        let jumped = ShipJumpedMessage::new();
        jumped.system.set(system.get_id());
        jumped.ship.set(ship);
        jumped.gate.set(jumping.jump_gate.get());
        send(jumped);

        let parameters = PhysicsSystemCreateParameters::new();
        system.remove_ship(&object, Some(&parameters));
        system.leave(client, to_system);
        destination.enter(client);

        let arrival_object = destination.find_solar(arrival.id);
        let mut position = Vec3::default();
        let mut orientation = Mat3::default();
        if let Some(arrival_object) = &arrival_object {
            (arrival_object.clone() as Rc<dyn Any>)
                .downcast::<ServerSolar>()
                .expect("The arrival is a solar.")
                .get_arrival_point(&mut position, &mut orientation);
        } else {
            Log::error(&format!(
                "Couldn't find arrival gate {}.",
                arrival.get_string()
            ));
            position = Vec3::new(0.0, 0.0, 0.0);
            orientation = Mat3::IDENTITY;
        }

        destination.add_ship(&object, &parameters, position, orientation);
        destination.jump_in(&object, arrival_object.as_ref(), position, orientation);
        player.system.set(to_system);

        let enter = SystemEnterMessage::new();
        enter.system.set(destination.get_id());
        enter.client.set(client);
        enter.from_system.set(system.get_id());
        enter.gate.set(match &arrival_object {
            Some(arrival_object) => arrival_object.get_id(),
            None => ObjectId::none(),
        });
        enter.position.set(position);
        send(enter);

        player.save();
    }
    fn player_launch(&self, ship: ObjectId, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        if player.ship.get().is_valid()
            || !player.created_ship.get().is_valid()
            || ship != player.created_ship.get()
        {
            return;
        }

        let Some(system) = ServerSpace::find_star_system(player.system.get()) else {
            return;
        };

        player.prepare_launch();
        system.enter(client);

        let launch_message = PlayerLaunchMessage::new();
        launch_message.client.set(client);
        send(launch_message);

        let create = NewShipInfo::new();
        create
            .info
            .base
            .archetype_id
            .set(player.get_ship_archetype());
        create
            .info
            .group_id
            .set(module.players.get_group_id(client));

        let archetype = Archetype::require_ship(create.info.base.archetype_id.get());
        archetype.load();

        let mut mount = Vec3::new(0.0, 0.0, 0.0);
        Hierarchy::archetype_hardpoint_position(
            archetype.engine_archetype().as_ref(),
            Some("HpMount"),
            &mut mount,
        );

        let mut dock_object = ObjectId::none();
        let mut dock_index = -1;
        let mut position = create.info.base.position.get();
        let mut orientation = create.info.base.orientation.get();
        ServerSpace::get_launch_position(
            client,
            &mut dock_object,
            &mut dock_index,
            &mut position,
            &mut orientation,
        );
        create.info.base.position.set(position);
        create.info.base.orientation.set(orientation);
        mount = mat3_from_quat(create.info.base.orientation.get()) * mount;
        create
            .info
            .base
            .position
            .set(create.info.base.position.get() - mount);

        let launch = LaunchPacket::new();
        launch.ship.set(ship);
        launch.dock_object.set(dock_object);
        launch.dock_index.set(dock_index as u32);
        launch.orientation.set(create.info.base.orientation.get());
        launch.position.set(create.info.base.position.get());
        module.client().send_launch(client, &launch);

        if !GameMode::is_single_player() {
            module
                .client()
                .send_ship_group(client, ship, create.info.group_id.get());

            let mut affiliation = ReputationGroupId::none();
            let reputation = player.reputation_id.get();
            ReputationVibe::get_affiliation(reputation, &mut affiliation, false);
            module
                .client()
                .send_ship_affiliation(client, ship, affiliation);
        }

        create.info.velocity.set(Vec3::new(0.0, 0.0, 0.0));
        create.info.base.id.set(ship);
        create.info.owner_player.set(client);
        create.info.angular_velocity.set(Vec3::new(0.0, 0.0, 0.0));
        create.info.base.vibe.set(player.reputation_id.get());
        *create.info.base.costume.borrow_mut() = player.comm_costume.borrow().clone();
        let voice = player.voice.borrow().clone();
        create
            .info
            .base
            .voice_id
            .set(NicknameId::create(Some(&voice)));
        create
            .info
            .base
            .hit_points
            .set(FloatConversion::float_to_int(
                player.get_relative_health() * archetype.archetype_root_base().hit_points.get(),
            ));
        create
            .info
            .base
            .equipment
            .copy_from(&EquipmentItemVector::new_list(
                &player.equipment_description_list,
            ));
        create.info.base.collision_groups.borrow_mut().clear();
        create
            .info
            .base
            .collision_groups
            .borrow_mut()
            .extend(player.get_collision_groups());

        let mut rank: u32 = 0;
        ReputationVibe::get_rank(create.info.base.vibe.get(), &mut rank);
        create.info.rank.set(rank);

        let new_ship = system.create_ship(&create);
        archetype.release();

        if dock_object != ObjectId::none() {
            new_ship.set_launch_invulnerable();
        }

        if GameMode::is_single_player() {
            crate::common::GameObject::beam_object(
                &*new_ship.common_ship(),
                create.info.base.position.get(),
                mat3_from_quat(create.info.base.orientation.get()),
                false,
            );
        }

        player.ship.set(create.info.base.id.get());
        #[cfg(feature = "testing")]
        crate::TestServer::protect();

        let launched = PlayerLaunchedMessage::new();
        launched.client.set(client);
        launched.system.set(system.get_id());
        launched.dock_object.set(dock_object);
        launched.dock_index.set(dock_index);
        send(launched);
    }
    fn launch_complete(&self, from: ObjectId, ship: ObjectId, client: ClientId) {
        let object = Self::own_ship(client, ship);
        if let Some(object) = object {
            object.report_launch_complete(from);
        }
    }
    fn jump_in_complete(&self, ship: ObjectId, client: ClientId) {
        let object = Self::own_ship(client, ship);
        if let Some(object) = object
            && let Some(system) = object.get_system()
        {
            object.report_jump_in_complete(system.get_id());
        }
    }
    fn hail(&self, ship: ObjectId, target: ObjectId, client: ClientId) {
        if let Some(system) = Self::own_ship(client, ship).and_then(|object| object.get_system()) {
            let message = HailMessage::new();
            message.ship.set(ship);
            message.target.set(target);
            message.system.set(system.get_id());
            send(message);
        }
    }
    fn update_object(&self, update: &Rc<ObjectUpdateInfo>, client: ClientId) {
        if GameMode::is_single_player() {
            return;
        }

        let system = ServerSpace::find_object_system(update.object_id.get());
        let module = ServerModule::current();
        if let Some(system) = system
            && module
                .players
                .is_logged_in_ship_owner(client, update.object_id.get())
            && module
                .players
                .get(client)
                .check_position(update.motion.get().position)
        {
            system.update_object(update, client);
        }
    }
    fn munition_collision(&self, collision: &Rc<MunitionCollisionInfo>, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        if !player.ship.get().is_valid() || player.get_relative_health() as f64 <= 0.0001 {
            return;
        }
        if !GameMode::is_single_player()
            && collision.attacker.get() != player.ship.get()
            && collision.target.get() != player.ship.get()
        {
            return;
        }

        let system = ServerSpace::find_object_system(collision.target.get());
        if let Some(system) = system {
            system.munition_collision(collision);
        }
    }
    fn badlands_collision(&self, collision: BadlandsCollisionInfo, client: ClientId) {
        if !GameMode::is_single_player()
            && !ServerModule::current()
                .players
                .is_logged_in_ship_owner(client, collision.object)
        {
            return;
        }

        let system = ServerSpace::find_object_system(collision.object);
        if let Some(system) = system {
            system.badlands_collision(collision);
        }
    }
    fn object_collision(&self, collision: ObjectCollisionInfo, client: ClientId) {
        if !GameMode::is_single_player()
            && !ServerModule::current()
                .players
                .is_logged_in_ship_owner(client, collision.target)
        {
            return;
        }

        let mut object = None;
        let mut system = None;
        if ServerSpace::find_object(collision.target, &mut object, &mut system)
            && let Some(system) = system
        {
            system.object_collision(collision, object.as_ref());
        }
    }
    fn request_use_item(&self, request: UseItemRequest, client: ClientId) {
        let ship = Self::own_live_ship(client, request.ship);
        if let Some(ship) = ship
            && ship.use_item(request.id, request.count as u32, client) == ObjectResult::Ok
        {
            ServerModule::current()
                .players
                .get(client)
                .terminate_trade();
        }
    }
    fn request_invincibility(
        &self,
        ship: ObjectId,
        enable: bool,
        reason: InvincibilityReason,
        client: ClientId,
    ) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) || module.players.get(client).ship.get() != ship {
            return;
        }

        let invulnerability = Invulnerability {
            id: reason,
            invulnerable: enable,
            player_proof: enable,
            max_hit_points_loss: if enable { 0.0 } else { 1.0 },
        };

        if enable {
            if reason == InvincibilityReason::Docking {
                let Some(system) =
                    ServerSpace::find_star_system(module.players.get(client).system.get())
                else {
                    return;
                };

                let mut docks: Vec<Rc<dyn SpaceObject>> = Vec::new();
                system.find_docking(&mut docks, BaseId::none());
                let mut docking = false;
                for dock in &docks {
                    if StarSystem::server_equipped_object_of(dock.clone())
                        .expect("The dock is an equipped object.")
                        .is_docking(ship)
                    {
                        docking = true;
                        break;
                    }
                }
                if !docking {
                    return;
                }
            } else if reason != InvincibilityReason::CutScene {
                return;
            }
        }

        let object = Self::live_ship(ship);
        if let Some(object) = object {
            object.set_invulnerability(invulnerability);
        }
    }
    fn save_game(&self, id: CharacterId, description: Option<&str>, client: ClientId) {
        let module = ServerModule::current();
        if GameMode::is_single_player()
            && module.players.is_logged_in(client)
            && !module.players.get(client).ship.get().is_valid()
        {
            module
                .players
                .get(client)
                .save_game(&id, description, StringId::None);
        }
    }
    fn mission_save_b(&self, client: ClientId, save_string_id: StringId) {
        let module = ServerModule::current();
        if GameMode::is_single_player() && module.players.is_logged_in(client) {
            module.players.get(client).save_string_id(save_string_id);
        }
    }
    fn request_event(
        &self,
        r#type: ShipRequest,
        ship: ObjectId,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        client: ClientId,
    ) {
        let object = Self::own_ship(client, ship);
        if let Some(object) = object.filter(|object| object.get_system().is_some()) {
            object.request_event(r#type, target, next_ring, no_timeout, None);
        }
    }
    fn request_cancel(
        &self,
        r#type: ShipRequest,
        ship: ObjectId,
        target: ObjectId,
        client: ClientId,
    ) {
        let object = Self::own_ship(client, ship);
        if let Some(object) = object.filter(|object| object.get_system().is_some()) {
            object.request_cancel(r#type, target);
        }
    }
    fn mine_asteroid(
        &self,
        system_id: SystemId,
        position: Vec3,
        crate_id: ArchetypeId,
        loot_id: ArchetypeId,
        count: u32,
    ) {
        let system = ServerSpace::find_star_system(system_id);
        if let Some(system) = system {
            system.spawn_loot(position, crate_id, loot_id, count);
        }
    }
    fn comm_complete(&self, sender: ObjectId, receiver: ObjectId, line: u32, result: CommResult) {
        if !GameMode::is_single_player() {
            return;
        }

        let message = CommCompleteMessage::new();
        let mut system = ServerSpace::find_object_system(receiver);
        if system.is_none() {
            system = ServerSpace::find_object_system(sender);
        }
        if let Some(system) = system {
            message.system.set(system.get_id());
        }

        message.receiver.set(receiver);
        message.sender.set(sender);
        message.line.set(line);
        message.result.set(result);
        send(message);
    }
    fn request_create_ship(&self, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        if player.created_ship.get().is_valid() {
            module.client().send_request_create_ship_response(
                client,
                true,
                player.created_ship.get(),
            );
            return;
        }

        let id_maker = IdMaker::get_instance();
        let id = id_maker.allocate_object_id();
        let valid = id.is_valid();

        player.created_ship.set(id);
        module
            .client()
            .send_request_create_ship_response(client, valid, id);
    }
    fn scan_cargo(&self, scanner: ObjectId, target: ObjectId, client: ClientId) {
        if Self::own_ship(client, scanner).is_none() {
            return;
        }

        let message = ScanCargoMessage::new();
        message.scanner.set(scanner);
        message.target.set(target);
        send(message);
    }
    fn set_maneuver(&self, client: ClientId, request: SetManeuverRequest) {
        if !ServerModule::current()
            .players
            .is_logged_in_ship_owner(client, request.target)
        {
            return;
        }

        let object = ServerSpace::find_game_object(request.ship);
        let Some(equipped_object) = StarSystem::as_equipped_object(object.as_ref()) else {
            return;
        };

        let behavior = equipped_object.get_behavior_interface();
        if let Some(behavior) = behavior {
            let event = Rc::new_cyclic(|this| ManeuverEvent {
                this: this.clone(),
                base: crate::common::BehaviorEventBase::new(),
                maneuver: request.maneuver,
            });
            behavior.receive(&(event as Rc<dyn crate::common::BehaviorEvent>));
        }

        if GameMode::is_single_player() {
            let maneuver = ManeuverMessage::new();
            maneuver.ship.set(request.ship);
            maneuver.maneuver.set(request.maneuver);
            maneuver.client.set(client);
            send(maneuver);
        }
    }
    fn abort_mission(&self, client: ClientId) {
        let message = AbortMissionMessage::new();
        message.base.client.set(client);
        send(message);
    }
    fn rtc_done(&self, scene: u32) {
        send(Rc::new_cyclic(|this| RtcDoneMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            scene,
        }));
    }
    #[cfg(feature = "testing")]
    fn test_command(&self, client: ClientId, command: crate::TestCommand) {
        crate::TestServer::run(client, command);
    }
    fn set_weapon_group(&self, client: ClientId, groups: String) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client) {
            *module.players.get(client).weapon_groups.borrow_mut() = groups;
        }
    }
    fn set_visited_state(&self, client: ClientId, visits: &[VisitEntry]) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        for visit in visits {
            module.players.get(client).set_visit(visit.id, visit.visit);
        }
    }
    fn request_best_path(&self, client: ClientId, request: &Rc<BestPath>) {
        if !ServerModule::current().players.is_logged_in(client)
            || request.waypoints.borrow().len() < 2
        {
            return;
        }

        let waypoints = request.waypoints.borrow().clone();
        let message = BestPathMessage::new();
        message.client.set(client);
        message.id.set(request.id.get());
        message.from_system.set(waypoints[0].system);
        message.to_system.set(waypoints[1].system);
        message.from.set(waypoints[0].position);
        message.to.set(waypoints[1].position);
        message.jump_holes.set(request.jump_holes.get());
        send(message);
    }
    fn request_player_stats(&self, client: ClientId) {
        if ServerModule::current().players.is_logged_in(client) {
            let message = PlayerStatsMessage::new();
            message.base.client.set(client);
            send(message);
        }
    }
    fn pop_up_dialog(&self, client: ClientId, button: DialogButton) {
        let message = PopUpDialogMessage::new();
        message.client.set(client);
        message.button.set(button);
        send(message);
    }
    fn request_group_positions(&self, client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let mut positions: Vec<GroupPosition> = Vec::new();
        let group = module.players.get(client).group.borrow().clone();
        if let Some(group) = group {
            let count = group.get_member_count() as i32;
            for member_index in 0..count {
                let member = group.get_member(member_index);
                if member == client {
                    continue;
                }

                let player = module.players.get(member);
                let mut position = GroupPosition {
                    system: player.system.get(),
                    reputation: player.reputation_id.get(),
                    ..Default::default()
                };
                if player.ship.get() != ObjectId::none() {
                    let system = ServerSpace::find_star_system(player.system.get());
                    let object = system.and_then(|system| {
                        system.find_types(player.ship.get(), ObjectTypeSet::ships())
                    });
                    if let Some(object) = object {
                        position.position = object.get_position();
                    }
                } else {
                    position.base_2 = player.base_2.get();
                }
                positions.push(position);
            }
        }

        module
            .client()
            .send_request_group_positions(client, &positions);
    }
    fn set_mission_log(&self, client: ClientId, log: &Rc<MissionLogData>) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client) {
            module.players.get(client).set_mission_log(log);
        }
    }
    fn set_interface_state(&self, client: ClientId, state: InterfaceState) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client) {
            module.players.get(client).interface_state.set(state);
        }
    }
    fn request_rank_level(&self, client: ClientId) {
        let module = ServerModule::current();
        if module.players.is_logged_in(client) {
            let level = if GameMode::is_single_player() {
                module.players.get(client).get_rank()
            } else {
                -1
            };
            module.client().send_request_rank_level(client, level);
        }
    }
    fn initiate_trade(&self, client: ClientId, target: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(target)
            || module.players.get(target).trade_partner.get() != client
            || client == target
        {
            self.terminate_trade(client, TradeResult::Refused);
            return;
        }

        if module.players.get(client).trade_offer.borrow().is_some() {
            self.terminate_trade(client, TradeResult::Ended);
        }

        if module.players.get(target).trade_offer.borrow().is_some() {
            module
                .client()
                .player_terminate_trade(client, TradeResult::Busy);
            return;
        }

        let offer = PlayerTradeOffer::new();
        let other = PlayerTradeOffer::new();
        offer.set_target_player_id(target);
        *offer.target_offer.borrow_mut() = Some(other.clone());
        other.set_target_player_id(client);
        *other.target_offer.borrow_mut() = Some(offer.clone());
        *module.players.get(client).trade_offer.borrow_mut() = Some(offer);
        *module.players.get(target).trade_offer.borrow_mut() = Some(other);

        self.stop_trade_request(target, target);
        module
            .client()
            .player_initiate_trade(client, module.players.get(target).ship.get());
        module
            .client()
            .player_initiate_trade(target, module.players.get(client).ship.get());
    }
    fn terminate_trade(&self, client: ClientId, result: TradeResult) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let offer = module.players.get(client).trade_offer.borrow().clone();
        if let Some(offer) = offer {
            *module.players.get(client).trade_offer.borrow_mut() = None;

            let partner = offer.get_target_player_id();
            let other = if partner != ClientId::none() {
                offer.target_offer.borrow().clone()
            } else {
                None
            };
            if let Some(other) = other {
                *module.players.get(partner).trade_offer.borrow_mut() = None;
                other.delete();
                module.client().player_terminate_trade(partner, result);
            }
            offer.delete();
        }
        module.client().player_terminate_trade(client, result);
    }
    fn accept_trade(&self, client: ClientId, accept: bool) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let Some(offer) = module.players.get(client).trade_offer.borrow().clone() else {
            return;
        };

        offer.accepted.set(accept);

        let player = module.players.get(client);
        let partner = module.players.get(offer.get_target_player_id());
        module.client().player_accept_trade(
            offer.get_target_player_id(),
            player.ship.get(),
            accept,
        );

        let other = partner
            .trade_offer
            .borrow()
            .clone()
            .expect("The player is not trading.");
        if !other.accepted.get() || !offer.accepted.get() {
            return;
        }

        if offer.get_money_offered() > player.get_money() as u32
            || other.get_money_offered() > partner.get_money() as u32
        {
            self.terminate_trade(client, TradeResult::Missing);
            return;
        }

        let ship = ServerSpace::find_game_object(player.ship.get());
        let partner_ship = ServerSpace::find_game_object(partner.ship.get());

        if !Self::has_offered(&player, &offer) || !Self::has_offered(&partner, &other) {
            self.terminate_trade(client, TradeResult::Missing);
            return;
        }

        let offered =
            FloatConversion::float_to_int(offer.get_equipment().get_cargo_space_occupied());
        let received =
            FloatConversion::float_to_int(other.get_equipment().get_cargo_space_occupied());
        let capacity = FloatConversion::float_to_int(
            Archetype::require_ship(player.get_ship_archetype())
                .hold_size
                .get(),
        );
        let player_space = FloatConversion::float_to_int(
            capacity as f32 - player.equipment_description_list.get_cargo_space_occupied(),
        ) - received
            + offered;
        let partner_capacity = FloatConversion::float_to_int(
            Archetype::require_ship(partner.get_ship_archetype())
                .hold_size
                .get(),
        );
        let partner_space = FloatConversion::float_to_int(
            partner_capacity as f32
                - partner
                    .equipment_description_list
                    .get_cargo_space_occupied(),
        ) - offered
            + received;
        if player_space < 0 || partner_space < 0 {
            self.terminate_trade(client, TradeResult::NoRoom);
            return;
        }

        player.adjust_cash(
            other
                .get_money_offered()
                .wrapping_sub(offer.get_money_offered()) as i32,
            true,
        );
        partner.adjust_cash(
            offer
                .get_money_offered()
                .wrapping_sub(other.get_money_offered()) as i32,
            true,
        );
        Self::hand_over(&player, &partner, &offer);
        Self::hand_over(&partner, &player, &other);

        let player_ship = Self::require_ship(ship.as_ref());
        let other_ship = Self::require_ship(partner_ship.as_ref());
        crate::common::EquippedObject::sync_cargo(
            &*player_ship.common_ship(),
            &player.equipment_description_list,
        );
        crate::common::EquippedObject::sync_cargo(
            &*other_ship.common_ship(),
            &partner.equipment_description_list,
        );

        let system = player_ship.required_system();
        system.send_cargo(&(player_ship as Rc<dyn ServerObject>));
        system.send_cargo(&(other_ship as Rc<dyn ServerObject>));
        self.terminate_trade(client, TradeResult::Done);
    }
    fn set_trade_money(&self, client: ClientId, money: u32) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let Some(offer) = module.players.get(client).trade_offer.borrow().clone() else {
            self.terminate_trade(client, TradeResult::Refused);
            return;
        };

        if let Some(target_offer) = offer.target_offer.borrow().clone() {
            target_offer.accepted.set(false);
        }
        offer.set_money_offered(money);
        offer.accepted.set(false);
        module.client().player_set_trade_money(
            client,
            module.players.get(client).ship.get(),
            money,
        );
        module.client().player_set_trade_money(
            offer.get_target_player_id(),
            module.players.get(client).ship.get(),
            money,
        );
    }
    fn add_trade_equipment(&self, client: ClientId, item: &Rc<EquipmentItem>) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let Some(offer) = module.players.get(client).trade_offer.borrow().clone() else {
            self.terminate_trade(client, TradeResult::Refused);
            return;
        };

        if let Some(target_offer) = offer.target_offer.borrow().clone() {
            target_offer.accepted.set(false);
        }
        offer
            .equipment
            .add_equipment_item(item, GoodList::is_combinable(item.get_archetype_id()));
        offer.accepted.set(false);
        module.client().player_add_trade_equipment(
            client,
            module.players.get(client).ship.get(),
            item,
        );
        module.client().player_add_trade_equipment(
            offer.get_target_player_id(),
            module.players.get(client).ship.get(),
            item,
        );
    }
    fn remove_trade_equipment(&self, client: ClientId, item: &Rc<EquipmentItem>) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let Some(offer) = module.players.get(client).trade_offer.borrow().clone() else {
            self.terminate_trade(client, TradeResult::Refused);
            return;
        };

        if let Some(target_offer) = offer.target_offer.borrow().clone() {
            target_offer.accepted.set(false);
        }

        let cargo = offer.equipment.find_matching_cargo(
            item.get_archetype_id(),
            item.get_count(),
            item.get_status(),
        );
        if let Some(cargo) = cargo {
            offer
                .equipment
                .remove_equipment_item(cargo.get_id(), item.get_count());
        }
        offer.accepted.set(false);
        module.client().player_remove_trade_equipment(
            client,
            module.players.get(client).ship.get(),
            item,
        );
        module.client().player_remove_trade_equipment(
            offer.get_target_player_id(),
            module.players.get(client).ship.get(),
            item,
        );
    }
    fn request_trade(&self, client: ClientId, target: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client)
            || !module.players.is_logged_in(target)
            || module.players.get(client).trade_offer.borrow().is_some()
        {
            return;
        }

        if module.players.get(target).trade_partner.get() == client {
            self.initiate_trade(client, target);
        } else {
            module.players.get(client).request_trade(target);
        }
    }
    fn stop_trade_request(&self, client: ClientId, requester: ClientId) {
        let module = ServerModule::current();
        if module.players.is_logged_in(requester)
            && (requester == client || module.players.get(requester).trade_partner.get() == client)
        {
            module
                .client()
                .player_terminate_trade(requester, TradeResult::Stopped);
            module.players.get(requester).stop_trade_request(true);
        }
    }
    fn request_difficulty_scale(&self, scale: f32, client: ClientId) {
        let module = ServerModule::current();
        if GameMode::is_single_player() && module.players.is_logged_in(client) {
            module.players.get(client).set_difficulty_scale(scale);
        }
    }
    fn get_server_id(&self) -> u32 {
        ServerModule::current().players.get_server_id()
    }
    fn get_server_signature(&self) -> Option<String> {
        ServerModule::current().players.get_server_signature()
    }
    fn dock(&self, base: BaseId, client: ClientId) {
        let module = ServerModule::current();
        let mut object = None;
        let mut system = None;
        if !ServerSpace::find_object(
            module.players.get(client).ship.get(),
            &mut object,
            &mut system,
        ) {
            return;
        }
        let object = object.expect("The object was found.");

        let Some(universe_base) = Universe::get_base(base) else {
            return;
        };

        let from = object.required_system();
        from.queue_dock(Some(&object), None, base, true);
        if universe_base.get_system() == module.players.get(client).system.get() {
            return;
        }

        from.update(0.2);
        module.players.get(client).flush_visits();

        let exit = SystemExitMessage::new();
        exit.system.set(from.get_id());
        exit.client.set(client);
        exit.to_system.set(universe_base.get_system());
        let to_system = exit.to_system.get();
        send(exit);

        module.players.get(client).system.set(to_system);

        let enter = SystemEnterMessage::new();
        enter.system.set(to_system);
        enter.client.set(client);
        enter.from_system.set(from.get_id());
        enter.gate.set(ObjectId::none());
        send(enter);
    }
}

impl IChatServer for GameServer {
    fn submit_chat(
        &self,
        from: ChatId,
        size: u32,
        rdl: Option<Vec<u8>>,
        recipient: ChatId,
        system: Option<SystemId>,
    ) {
        let mut from = from;
        let mut size = size;
        let mut rdl = rdl;
        let mut recipient = recipient;
        if recipient == ChatId::group_control() {
            ServerChat::handle_group_message(from, size, rdl.as_deref());
            return;
        }

        let mut text = String::new();
        BinaryRdlReader::new().extract_text_from_buffer(
            &mut text,
            ServerChat::MAXIMUM_TEXT_LENGTH,
            rdl.as_deref().unwrap_or(&[]),
            size,
        );
        if let Some(command) = text.strip_prefix('/') {
            let message = Rc::new_cyclic(|this| ChatMessage {
                this: this.clone(),
                sender: from,
                recipient: std::cell::Cell::new(recipient),
                rdl: std::cell::RefCell::new(rdl.clone()),
                size: std::cell::Cell::new(size),
                changed: std::cell::Cell::new(false),
            });
            if ServerChat::run_commands(&message, command) {
                if !message.changed.get() {
                    return;
                }
                from = message.sender;
                recipient = message.recipient.get();
                rdl = message.rdl.borrow().clone();
                size = message.size.get();
            }
        }

        let module = ServerModule::current();
        let client = from.client();
        let mut player: Option<Rc<PlayerData>> = None;
        let list = RenderDisplayListBase::new_rc();
        if module.players.is_logged_in(client) {
            let current = module.players.get(client);
            list.nodes.borrow_mut().push(RdlEntry::new(
                &(StyleNode::new_new_style_id(TextStyle::PlayerName) as Rc<dyn RdlNode>),
            ));
            let name = if current.has_character() {
                current.get_character_name()
            } else {
                "<unnamed>".to_string()
            };
            list.nodes.borrow_mut().push(RdlEntry::new(
                &(TextNode::new_new_text_length(&name, -1) as Rc<dyn RdlNode>),
            ));
            player = Some(current);
        } else {
            list.nodes.borrow_mut().push(RdlEntry::new(
                &(StyleNode::new_new_style_id(TextStyle::ConsoleSender) as Rc<dyn RdlNode>),
            ));
            list.nodes.borrow_mut().push(RdlEntry::new(
                &(TextNode::new_new_text_length("CONSOLE", -1) as Rc<dyn RdlNode>),
            ));
        }
        list.nodes.borrow_mut().push(RdlEntry::new(
            &(TextNode::new_new_text_length(": ", -1) as Rc<dyn RdlNode>),
        ));

        let mut chat_buffer = module.chat_buffer.borrow().clone();
        let writer = BinaryRdlWriter::new();
        let mut total: u32 = 0;
        let list: Rc<dyn RenderDisplayList> = list;
        let length = chat_buffer.len() as u32;
        if !writer.write_buffer(&list, &mut chat_buffer, length, &mut total) {
            Log::notice("Failed to encode chat sender name.");
            return;
        }

        if size > length - total {
            let attributes = TextRenderAttributes::new();
            attributes.set_flags(0x11);
            attributes.set_color(0x1D1DBF);
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(
                    &(TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                        &attributes,
                        0xFFFFFFFF,
                        0,
                    ) as Rc<dyn RdlNode>),
                ));
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(
                    &(TextNode::new_new_text_length("<message too big>", -1) as Rc<dyn RdlNode>),
                ));
            if !writer.write_buffer(&list, &mut chat_buffer, length, &mut total) {
                Log::notice("Failed to encode \"too big chat\" error message.");
                return;
            }
        } else {
            let source = rdl.as_deref().unwrap_or(&[]);
            chat_buffer[total as usize..(total + size) as usize]
                .copy_from_slice(&source[..size as usize]);
            total += size;
        }
        *module.chat_buffer.borrow_mut() = chat_buffer;

        if !recipient.is_channel {
            ServerChat::chat_to_player(from, recipient, total);
        } else if recipient == ChatId::universe() {
            ServerChat::chat_to_universe(player.as_ref(), recipient, total);
        } else if recipient == ChatId::system() {
            ServerChat::chat_to_system(player.as_ref(), system, recipient, total);
        } else if recipient == ChatId::local() {
            ServerChat::chat_to_local(player.as_ref(), client, from, recipient, total);
        } else if recipient == ChatId::group() {
            ServerChat::chat_to_group(player.as_ref(), total);
        } else {
            Log::notice("Received message to unknown chat list. Ignoring.");
        }
    }
}
