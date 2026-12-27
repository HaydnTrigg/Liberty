use crate::ClientMain;
use crate::LoginManager;
use crate::bases::LocationController;
use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientIniSound;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::MaterialHookups;
use crate::common::Sound;
use crate::flight::ClientCounterMeasure;
use crate::flight::ClientCounterMeasureDropper;
use crate::flight::ClientEquip;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientGameObject;
use crate::flight::ClientGuided;
use crate::flight::ClientGun;
use crate::flight::ClientLauncher;
use crate::flight::ClientLauncherBase;
use crate::flight::ClientLoot;
use crate::flight::ClientMine;
use crate::flight::ClientShip;
use crate::flight::ClientSimple;
use crate::flight::ClientSolar;
use crate::flight::ClientTractor;
use crate::flight::CurrentSystem;
use crate::flight::Hud;
use crate::flight::HudReceiver;
use crate::flight::HudTarget;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerTradelaneEvent;
use crate::flight::RadioInbox;
use crate::flight::RadioMessage;
use crate::flight::Space;
use crate::flight::TradeLane;
use crate::flight::WeaponGroups;
use crate::interface::Window3D;
use crate::interface::WindowManager;
use crate::screens::Chat;
use crate::screens::Messaging;
use crate::screens::MissionObjective;
use crate::screens::MissionObjectives;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetMissionMessage;
use crate::screens::NeuroNetMissionVendor;
use crate::screens::NeuroNetNavMap;
use crate::screens::NeuroNetPlayerInfo;
use crate::screens::NeuroNetStoryStar;
use crate::screens::NeuroNetTrade;
use crate::screens::Player;
use glam::{Affine3, Vec3};
use liberty_engine::mathematics::mat3_from_quat;
use liberty_game::common::AmbientScriptProperties;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::BehaviorEvent;
use liberty_game::common::CargoEquip;
use liberty_game::common::CharacterProperties;
use liberty_game::common::ClientId;
use liberty_game::common::CollisionGroupState;
use liberty_game::common::ControlExclusion;
use liberty_game::common::Costume;
use liberty_game::common::CounterMeasure;
use liberty_game::common::DamageEntrySubObjectFate;
use liberty_game::common::DamageList;
use liberty_game::common::DirectiveInfo;
use liberty_game::common::DirectiveInfoKind;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::FormationRequestResult;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::FormattedText;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::GoodId;
use liberty_game::common::Guided;
use liberty_game::common::GuidedCreateParameters;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::IdString;
use liberty_game::common::ItemRemoval;
use liberty_game::common::LinkedSpaceObject;
use liberty_game::common::Loadout;
use liberty_game::common::Loot;
use liberty_game::common::LootCreateParameters;
use liberty_game::common::Mine;
use liberty_game::common::MissionVendorAcceptance;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::Projectile;
use liberty_game::common::ProjectileCreateParameters;
use liberty_game::common::ProjectileCreateParametersBase;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::RemoteMotion;
use liberty_game::common::RemoteTiming;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationRelation;
use liberty_game::common::ReputationVibe;
use liberty_game::common::ReputationVibeNames;
use liberty_game::common::RoomId;
use liberty_game::common::ScriptBehavior;
use liberty_game::common::ServerClock;
use liberty_game::common::ShieldEquip;
use liberty_game::common::Ship;
use liberty_game::common::ShipCreateParameters;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::Solar;
use liberty_game::common::SolarCreateParameters;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::SystemId;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::ObjectGoneEvent;
use liberty_game::content::MissionKind;
use liberty_game::network::Packet;
use liberty_game::server::ActivateCruiseRequest;
use liberty_game::server::ActivateEquipmentRequest;
use liberty_game::server::ActivateObjectPacket;
use liberty_game::server::ActivateThrustersRequest;
use liberty_game::server::BestPath;
use liberty_game::server::BurnFusePacket;
use liberty_game::server::CharacterListPacket;
use liberty_game::server::CharacterSelectVerifiedPacket;
use liberty_game::server::ChatId;
use liberty_game::server::ClientAudioMusicSet;
use liberty_game::server::CommMessage;
use liberty_game::server::CreateGuidedPacket;
use liberty_game::server::CreateLootPacket;
use liberty_game::server::CreateMinePacket;
use liberty_game::server::DestroyObjectPacket;
use liberty_game::server::DestroyType;
use liberty_game::server::DialogButtons;
use liberty_game::server::DirectiveKind;
use liberty_game::server::DockHostResponse;
use liberty_game::server::EquippedObjectCreateInfo;
use liberty_game::server::ExplodeAsteroidMinePacket;
use liberty_game::server::FireWeaponRequest;
use liberty_game::server::GoTradelaneRequest;
use liberty_game::server::GroupPosition;
use liberty_game::server::IChatClient;
use liberty_game::server::IClient;
use liberty_game::server::InterfaceState;
use liberty_game::server::ItemTractoredPacket;
use liberty_game::server::JettisonCargoRequest;
use liberty_game::server::LandPacket;
use liberty_game::server::LaunchPacket;
use liberty_game::server::LoginResponsePacket;
use liberty_game::server::MissionLogData;
use liberty_game::server::MissionVendorEmptyReason;
use liberty_game::server::NewCharacterRequest;
use liberty_game::server::PlayerStats;
use liberty_game::server::RequestSpaceScriptPacket;
use liberty_game::server::SetCameraPacket;
use liberty_game::server::SetDirectivePacket;
use liberty_game::server::SetMissionMessagePacket;
use liberty_game::server::SetMissionObjectiveStatePacket;
use liberty_game::server::SetMissionObjectivesPacket;
use liberty_game::server::SetReputationPacket;
use liberty_game::server::SetTargetRequest;
use liberty_game::server::ShipAiCancelDirective;
use liberty_game::server::ShipAiDelayDirective;
use liberty_game::server::ShipAiDirectivePriority;
use liberty_game::server::ShipAiDockDirective;
use liberty_game::server::ShipAiFollowDirective;
use liberty_game::server::ShipAiGotoDirective;
use liberty_game::server::ShipAiOperation;
use liberty_game::server::ShipCreateInfo;
use liberty_game::server::SimpleObjectUpdateInfo;
use liberty_game::server::SolarCreateInfo;
use liberty_game::server::SpaceScriptKind;
use liberty_game::server::SystemSwitchInPacket;
use liberty_game::server::SystemSwitchOutPacket;
use liberty_game::server::TractorRequest;
use liberty_game::server::TradeResult;
use liberty_game::server::UseItemPacket;
use liberty_game::server::VisitEntry;
use liberty_game::server::space::LootKind;
use liberty_game::server::space::ShipRequest;
use liberty_platform::Log;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

fn require<T>(value: Option<T>) -> T {
    value.expect("Value cannot be null.")
}

thread_local! {
    static GAME_CLIENT_INSTANCE: Rc<GameClient> = GameClient::initial_instance();
}

#[derive(Default)]
pub struct GameClient {
    pub this: Weak<Self>,
}

impl GameClient {
    pub const LAUNCH_AIM_DISTANCE: f32 = 1.0e10;
    fn initial_instance() -> Rc<GameClient> {
        GameClient::new()
    }
    pub fn instance() -> Rc<GameClient> {
        GAME_CLIENT_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn link_of(object: &Rc<dyn ClientGameObject>) -> Rc<dyn ICommonObjectLink> {
        object.clone()
    }
    fn simple_of(object: &Rc<dyn ClientGameObject>) -> Option<Rc<dyn SimpleObject>> {
        SimpleObjectBase::cast_base(Some(&Self::link_of(object)))
    }
    fn equipped_of(object: &Rc<dyn ClientGameObject>) -> Option<Rc<dyn EquippedObject>> {
        EquippedObjectBase::cast_i_common_object_link(Some(&Self::link_of(object)))
    }
    fn ship_of(object: &Rc<dyn ClientGameObject>) -> Option<Rc<Ship>> {
        Ship::cast_i_common_object_link_2(Some(&Self::link_of(object)))
    }
    fn client_ship(object: &Rc<dyn ClientGameObject>) -> Rc<ClientShip> {
        (object.clone() as Rc<dyn Any>)
            .downcast::<ClientShip>()
            .expect("Specified cast is not valid.")
    }
    fn client_equipped_object(object: &Rc<dyn ClientGameObject>) -> Rc<dyn ClientEquippedObject> {
        let object: Rc<dyn Any> = object.clone();
        match object.downcast::<ClientShip>() {
            Ok(ship) => ship,
            Err(object) => object
                .downcast::<ClientSolar>()
                .expect("Specified cast is not valid."),
        }
    }
    fn client_launcher(equip: &Rc<dyn ClientEquip>) -> Option<Rc<dyn ClientLauncher>> {
        let equip: Rc<dyn Any> = equip.clone();
        let equip = match equip.downcast::<ClientGun>() {
            Ok(gun) => return Some(gun),
            Err(equip) => equip,
        };
        let equip = match equip.downcast::<ClientCounterMeasureDropper>() {
            Ok(dropper) => return Some(dropper),
            Err(equip) => equip,
        };
        equip
            .downcast::<ClientLauncherBase>()
            .ok()
            .map(|launcher| launcher as Rc<dyn ClientLauncher>)
    }
    fn set_object_listed(object: Rc<dyn ClientGameObject>, listed: bool) {
        let object: Rc<dyn Any> = object;
        if let Some(ship) = object.downcast_ref::<ClientShip>() {
            ship.set_listed(listed);
        } else if let Some(solar) = object.downcast_ref::<ClientSolar>() {
            solar.set_listed(listed);
        } else {
            object
                .downcast_ref::<ClientLoot>()
                .expect("Specified cast is not valid.")
                .set_listed(listed);
        }
    }
    fn is_player(object: &Rc<dyn ClientGameObject>) -> bool {
        Space::get_player().is_some_and(|player| Rc::ptr_eq(&player, object))
    }
    fn make_equipment_object(object: &Rc<dyn ClientGameObject>, archetype_id: ArchetypeId) {
        let archetype = require(Archetype::get_equipment(archetype_id));
        archetype.load();
        object.make_common_object(&(archetype.clone() as Rc<dyn ArchetypeRoot>));
        archetype.release();
    }
    pub fn equipment_of(packet: &Rc<dyn EquippedObjectCreateInfo>) -> Rc<EquipmentItemVector> {
        let equipment = EquipmentItemVector::new();
        let info = packet.equipped_object_create_info_base();
        if info.loadout.get() != 0 {
            equipment.copy_from(&require(Loadout::get(info.loadout.get())).equipment);
        }
        for item in info.equipment.equip.borrow().iter() {
            equipment
                .equip
                .borrow_mut()
                .push(EquipmentItem::duplicate(item));
        }
        equipment
    }
    pub fn show_launch(owner: ObjectId, launcher_id: u16, position: Vec3, direction: Vec3) {
        if owner == ObjectId::none() || Space::is_player_ship(owner) {
            return;
        }

        let Some(object) = ObjectDatabase::find_by_id(owner, ObjectKind::Any) else {
            return;
        };
        if Self::equipped_of(&object).is_none() {
            return;
        }

        let launcher = Self::client_equipped_object(&object)
            .get_client_equip(launcher_id)
            .and_then(|equip| Self::client_launcher(&equip));
        if let Some(launcher) = launcher
            && launcher.client_equip_base().equipment.borrow().is_some()
        {
            launcher.fired(direction * Self::LAUNCH_AIM_DISTANCE + position);
        }
    }
    pub fn tell_player_behavior(behavior_event: &Rc<dyn BehaviorEvent>) {
        let Some(player) = Space::get_player() else {
            return;
        };

        if let Some(behavior_manager) = require(Self::equipped_of(&player)).get_behavior_interface()
        {
            behavior_manager.receive(behavior_event);
        }
    }
}

impl IClient for GameClient {
    fn send_fire_weapon(&self, _client: ClientId, request: &Rc<FireWeaponRequest>) {
        if let Some(object) = ObjectDatabase::find_by_id(request.object.get(), ObjectKind::Any) {
            let hardpoint_ids = request.hardpoint_ids.borrow().clone();
            object.fire_weapons(
                &hardpoint_ids,
                hardpoint_ids.len() as u32,
                Some(request.target.get()),
                ClientId::none(),
            );
        }
    }
    fn send_activate_equipment(&self, _client: ClientId, request: &Rc<ActivateEquipmentRequest>) {
        if let Some(object) = ObjectDatabase::find_by_id(request.ship.get(), ObjectKind::Any) {
            object.toggle_item(request.id.get(), request.activate.get(), ClientId::none());
        }
    }
    fn send_activate_cruise(&self, _client: ClientId, request: &Rc<ActivateCruiseRequest>) {
        if let Some(object) = ObjectDatabase::find_by_id(request.ship.get(), ObjectKind::Ship) {
            object.toggle_cruise(
                request.activate.get(),
                request.disrupted.get(),
                ClientId::none(),
            );
        }
    }
    fn send_activate_thrusters(&self, _client: ClientId, request: &Rc<ActivateThrustersRequest>) {
        if let Some(object) = ObjectDatabase::find_by_id(request.ship.get(), ObjectKind::Ship) {
            object.toggle_thrusters(request.activate.get(), ClientId::none());
        }
    }
    fn send_set_target(&self, _client: ClientId, request: &Rc<SetTargetRequest>) {
        let Some(object) = ObjectDatabase::find_by_id(request.ship.get(), ObjectKind::Any) else {
            return;
        };

        if !GameMode::is_single_player() {
            object.set_remote_gun_target(
                request.slot.get(),
                request.target.get(),
                request.sub_object_id.get(),
            );
        }

        let target = ObjectDatabase::find_by_id(request.target.get(), ObjectKind::Any)
            .map(|target| target as Rc<dyn SpaceObject>);
        if request.slot.get() == SubObjectIds::NONE {
            object.set_target(
                target.as_ref(),
                request.sub_object_id.get(),
                ClientId::none(),
            );
        } else {
            object.set_gun_target(
                request.slot.get(),
                target.as_ref(),
                request.sub_object_id.get(),
                ClientId::none(),
            );
        }
    }
    fn send_tractor_objects(&self, _client: ClientId, request: &Rc<TractorRequest>) {
        let Some(ship) = ObjectDatabase::find_by_id(request.ship.get(), ObjectKind::Any) else {
            return;
        };

        let ids = request.objects.borrow().clone();
        let objects: Vec<Rc<dyn SpaceObject>> = ids
            .into_iter()
            .filter_map(|id| ObjectDatabase::find_by_id(id, ObjectKind::Any))
            .map(|object| object as Rc<dyn SpaceObject>)
            .collect();

        if !objects.is_empty() {
            ship.tractor_objects(request.tractor.get(), &objects, ClientId::none());
        }
    }
    fn send_go_tradelane(&self, _client: ClientId, request: &Rc<GoTradelaneRequest>) {
        let lane_event = PlayerTradelaneEvent::new();
        lane_event.entry_ring.set(request.first_ring.get());
        lane_event.next_ring.set(request.second_ring.get());
        lane_event.ship.set(request.ship.get());
        lane_event.instant.set(request.instant.get());
        lane_event.enter.set(true);
        Self::tell_player_behavior(&(lane_event as Rc<dyn BehaviorEvent>));

        let object = ObjectDatabase::find_by_id(request.ship.get(), ObjectKind::Ship);
        if let Some(ship) = object.as_ref().and_then(Self::ship_of) {
            ship.use_tradelane(true);
        }

        let entrance_ring = ObjectDatabase::find_by_id(request.first_ring.get(), ObjectKind::Solar);
        let exit_ring = ObjectDatabase::find_by_id(request.second_ring.get(), ObjectKind::Solar);
        if let Some(object) = object
            && entrance_ring.is_some()
            && exit_ring.is_some()
        {
            TradeLane::start_travel(
                entrance_ring.as_ref(),
                exit_ring.as_ref(),
                &object,
                request.instant.get(),
            );
        }
    }
    fn send_stop_tradelane(&self, _client: ClientId, ship: ObjectId, first_ring: ObjectId) {
        let lane_event = PlayerTradelaneEvent::new();
        lane_event.ship.set(ship);
        lane_event.entry_ring.set(first_ring);
        Self::tell_player_behavior(&(lane_event as Rc<dyn BehaviorEvent>));

        let Some(object) = ObjectDatabase::find_by_id(ship, ObjectKind::Ship) else {
            return;
        };

        if let Some(common_ship) = Self::ship_of(&object) {
            common_ship.use_tradelane(false);
        }
        TradeLane::stop_travel(&object);
    }
    fn send_jettison_cargo(&self, _client: ClientId, request: &Rc<JettisonCargoRequest>) {
        if let Some(object) = ObjectDatabase::find_by_id(request.ship.get(), ObjectKind::Any) {
            object.jettison_cargo(request.slot.get(), request.count.get(), ClientId::none());
        }

        if Space::is_player_ship(request.ship.get()) {
            Player::remove_item(request.slot.get(), request.count.get() as i32);
        }
    }
    fn send_packet(&self, _client: ClientId, _packet: Option<&Rc<dyn Packet>>) {}
    fn startup(&self, _max_players: u32, _port: u32) -> bool {
        true
    }
    fn connect_response(&self, client: ClientId) {
        ClientMain::set_server_connected(true);
        LoginManager::instance().on_connected(client);
    }
    fn send_login_response(&self, _client: ClientId, packet: &Rc<LoginResponsePacket>) {
        LoginManager::instance().on_login_response(packet);
    }
    fn send_character_info(&self, _client: ClientId, packet: &Rc<CharacterListPacket>) {
        LoginManager::instance().on_character_info(packet);
    }
    fn send_character_select_verified(
        &self,
        _client: ClientId,
        packet: &Rc<CharacterSelectVerifiedPacket>,
    ) {
        LoginManager::instance().on_character_select_verified(packet);
    }
    fn shutdown(&self) {}
    fn dispatch_messages(&self) {}
    fn drop_client(&self, _client: ClientId) {
        if GameMode::is_single_player() {
            return;
        }

        let was_connected = ClientMain::server_connected();
        Player::set_client_id(ClientId::none());
        if was_connected {
            ClientMain::set_server_connection_lost(true);
        }
    }
    fn get_link_saturation(&self, _client: ClientId) -> f64 {
        0.0
    }
    fn send_set_ship_archetype(&self, _client: ClientId, archetype_id: ArchetypeId) {
        Player::set_ship_archetype_archetype_id(archetype_id);
    }
    fn send_set_hull_status(&self, _client: ClientId, status: f32) {
        Player::set_hull_status(status);
    }
    fn send_set_collision_groups(&self, _client: ClientId, groups: &[CollisionGroupState]) {
        Player::set_collision_groups_list(groups);
    }
    fn send_set_equipment(&self, _client: ClientId, equipment: &Rc<EquipmentItemVector>) {
        Player::set_equipment_equipment_item_list(&EquipmentItemList::new_source(equipment));
    }
    fn send_add_item(&self, _client: ClientId, _combined: bool, item: &Rc<EquipmentItem>) {
        Player::add_item(item);
    }
    fn send_remove_item(&self, _client: ClientId, _result: ItemRemoval, id: u16, count: u32) {
        Player::remove_item(id, count as i32);
    }
    fn send_set_start_room(&self, _client: ClientId, base: BaseId, room: RoomId) {
        LocationController::instance().set_start_room(base, room);
    }
    fn send_destroy_character(&self, _client: ClientId, _room: RoomId, _id: u32) {}
    fn send_update_character(&self, _client: ClientId, character: &Rc<CharacterProperties>) {
        LocationController::instance().update_character(character);
    }
    fn send_complete_character_list(&self, _client: ClientId, room: RoomId) {
        LocationController::instance().complete_character_list(room);
    }
    fn send_script_behavior(&self, _client: ClientId, behavior: &Rc<ScriptBehavior>) {
        let patched = ScriptBehavior::duplicate(behavior);
        patched.skippable.set(true);
        LocationController::instance().update_script_behavior(&patched);
    }
    fn send_destroy_script_behavior(&self, _client: ClientId, room: RoomId, id: u32) {
        LocationController::instance().destroy_script_behavior(room, id);
    }
    fn send_complete_script_behavior_list(&self, _client: ClientId, room: RoomId) {
        LocationController::instance().complete_script_behavior_list(room);
    }
    fn send_update_ambient_script(&self, _client: ClientId, script: &Rc<AmbientScriptProperties>) {
        LocationController::instance().update_ambient_script(script);
    }
    fn send_destroy_ambient_script(&self, _client: ClientId, room: RoomId, id: u32) {
        LocationController::instance().destroy_ambient_script(room, id);
    }
    fn send_complete_ambient_script_list(&self, _client: ClientId, room: RoomId) {
        LocationController::instance().complete_ambient_script_list(room);
    }
    fn send_destroy_mission_computer(&self, _client: ClientId, base: BaseId, id: u32) {
        LocationController::instance().destroy_mission_computer(base, id);
    }
    fn send_update_mission_computer(
        &self,
        _client: ClientId,
        mission: &Rc<MissionVendorProperties>,
    ) {
        LocationController::instance().update_mission_computer(mission);
    }
    fn send_complete_mission_computer_list(&self, _client: ClientId, base: BaseId) {
        LocationController::instance().complete_mission_computer_list(base);
    }
    fn send_mission_vendor_acceptance(
        &self,
        _client: ClientId,
        acceptance: &Rc<MissionVendorAcceptance>,
    ) {
        NeuroNetMissionVendor::acceptance(acceptance);
    }
    fn send_mission_vendor_why_empty(&self, _client: ClientId, reason: MissionVendorEmptyReason) {
        NeuroNetMissionVendor::set_empty_reason(reason);
    }
    fn send_destroy_news_broadcast(&self, _client: ClientId, base: BaseId, id: u32) {
        LocationController::instance().destroy_news_broadcast(base, id);
    }
    fn send_update_news_broadcast(&self, _client: ClientId, news: &Rc<NewsBroadcastProperties>) {
        LocationController::instance().update_news_broadcast(news);
    }
    fn send_complete_news_broadcast_list(&self, _client: ClientId, base: BaseId) {
        LocationController::instance().complete_news_broadcast_list(base);
    }
    fn send_create_solar(&self, _client: ClientId, creation: &Rc<SolarCreateInfo>) {
        if !PhysicsSystem::any_active() {
            return;
        }

        let info = &creation.base;
        let solar = ClientSolar::new();
        let object: Rc<dyn ClientGameObject> = solar.clone();
        let equipment = Self::equipment_of(&(creation.clone() as Rc<dyn EquippedObjectCreateInfo>));

        if GameMode::is_single_player() {
            if !solar.find_common_object(info.id.get()) {
                Log::warning(&format!(
                    "SendCreateSolar: object {} not found.",
                    info.id.get()
                ));
                solar.delete();
                return;
            }
        } else {
            let archetype = require(Archetype::get_solar(info.archetype_id.get()));
            archetype.load();
            solar.make_common_object(&(archetype.clone() as Rc<dyn ArchetypeRoot>));
            archetype.release();

            let parameters = SolarCreateParameters::new();
            let equipped = &parameters.base;
            let simple = &equipped.base;
            simple.id.set(info.id.get());
            *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
            simple.hit_points.set(info.hit_points.get() as f32);
            simple.position.set(info.position.get());
            simple
                .orientation
                .set(mat3_from_quat(info.orientation.get()));
            equipped.base_2.set(info.base_2.get());
            equipped.vibe.set(info.vibe.get());
            equipped.voice_id.set(info.voice_id.get());
            *equipped.costume.borrow_mut() = info.costume.borrow().clone();
            equipped.equipment.copy_from(&equipment);
            *equipped.collision_groups.borrow_mut() = info.collision_groups.borrow().clone();
            simple.owner_player.set(ClientId::none());
            parameters.dock_base.set(info.base_2.get());
            parameters.dynamic.set(true);
            let mut nickname = parameters.nickname.get();
            nickname.id = info.id.get().value;
            parameters.nickname.set(nickname);
            solar
                .common_solar()
                .initialize_create_parameters_2(&parameters);
            if let Some(state) = info.shield.get()
                && let Some(shield) = ShieldEquip::cast_equip_2(
                    solar
                        .common_solar()
                        .equipped_object_base()
                        .equip_manager
                        .find_first(EquipType::Shield)
                        .as_ref(),
                )
            {
                shield.set_state(state);
            }
        }

        let common_solar = solar.common_solar();
        common_solar.get_archetype().required_client_object().load();
        ArchetypeClient::load_equipment(&equipment);
        MaterialHookups::hook_up_instance(
            common_solar
                .game_object_base()
                .base
                .instance
                .borrow()
                .clone()
                .as_ref(),
        );
        solar.on_created();
        solar.set_listed(info.flagged.get());
        ObjectDatabase::add(&object);
        common_solar.enable_collisions(true);

        let player = Space::get_player();
        if GameMode::is_single_player() {
            return;
        }
        let Some(player) = player else {
            return;
        };

        let mut solar_center = solar.get_position();
        let mut solar_radius = 0.0f32;
        solar.get_physical_radius(&mut solar_radius, &mut solar_center);
        let mut player_center = player.get_position();
        let mut player_radius = 0.0f32;
        player.get_physical_radius(&mut player_radius, &mut player_center);

        let distance = player_radius + solar_radius;
        if (solar_center - player_center).length_squared() < distance * distance {
            let mut position = solar_center;
            if solar_center.y < player_center.y {
                position.y = solar_center.y + player_radius + solar_radius;
            } else {
                position.y = solar_center.y - distance;
            }

            if let Some(ship) = Self::ship_of(&player) {
                ship.beam_object(position, player.get_orientation(), false);
            }
        }
    }
    fn send_create_ship(&self, _client: ClientId, creation: &Rc<ShipCreateInfo>) {
        let info = &creation.base;
        #[cfg(feature = "testing")]
        crate::test::MeetRoute::on_ship_created(creation.owner_player.get(), info.id.get());
        if !PhysicsSystem::any_active() {
            return;
        }

        let ship = ClientShip::new();
        let object: Rc<dyn ClientGameObject> = ship.clone();
        let equipment = Self::equipment_of(&(creation.clone() as Rc<dyn EquippedObjectCreateInfo>));

        if GameMode::is_single_player() {
            if !ship.find_common_object(info.id.get()) {
                Log::warning(&format!(
                    "SendCreateShip: object {} not found.",
                    info.id.get()
                ));
                ship.delete();
                return;
            }

            if info.flagged.get() {
                ship.set_listed(true);
            }
        } else {
            let archetype = require(Archetype::get_ship(info.archetype_id.get()));
            archetype.load();
            ship.make_common_object(&(archetype.clone() as Rc<dyn ArchetypeRoot>));
            archetype.release();

            let parameters = ShipCreateParameters::new();
            let equipped = &parameters.base;
            let simple = &equipped.base;
            simple.id.set(info.id.get());
            *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
            simple.hit_points.set(info.hit_points.get() as f32);
            simple.position.set(info.position.get());
            simple
                .orientation
                .set(mat3_from_quat(info.orientation.get()));
            equipped.base_2.set(info.base_2.get());
            equipped.vibe.set(info.vibe.get());
            equipped.voice_id.set(info.voice_id.get());
            *equipped.costume.borrow_mut() = info.costume.borrow().clone();
            equipped.equipment.copy_from(&equipment);
            *equipped.collision_groups.borrow_mut() = info.collision_groups.borrow().clone();
            simple.owner_player.set(creation.owner_player.get());
            simple.velocity.set(creation.velocity.get());
            simple.angular_velocity.set(creation.angular_velocity.get());
            parameters.rank.set(creation.rank.get());
            parameters
                .using_tradelane
                .set(creation.using_tradelane.get());

            let created_ship = ship.common_ship();
            created_ship.initialize_create_parameters_2(&parameters);
            if let Some(state) = info.shield.get()
                && let Some(shield) = ShieldEquip::cast_equip_2(
                    created_ship
                        .equipped_object_base()
                        .equip_manager
                        .find_first(EquipType::Shield)
                        .as_ref(),
                )
            {
                shield.set_state(state);
            }
            created_ship.player_group_id.set(creation.group_id.get());
            PhysicsSystem::begin_remote_control(
                &(created_ship as Rc<dyn SimpleObject>),
                RemoteMotion {
                    position: info.position.get(),
                    orientation: info.orientation.get(),
                    velocity: creation.velocity.get(),
                    angular_velocity: Vec3::ZERO,
                },
                RemoteTiming::Delayed,
            );
        }

        let common_ship = ship.common_ship();
        common_ship.get_archetype().required_client_object().load();
        ArchetypeClient::load_equipment(&equipment);
        MaterialHookups::hook_up_instance(
            common_ship
                .game_object_base()
                .base
                .instance
                .borrow()
                .clone()
                .as_ref(),
        );
        ship.on_created();
        ship.set_listed(info.flagged.get());
        ObjectDatabase::add(&object);

        if !GameMode::is_single_player() {
            let first_name = FormattedText::new();
            let second_name = FormattedText::new();
            let mut name: Option<String> = None;
            ReputationVibe::get_name(info.vibe.get(), &first_name, &second_name, &mut name);
            if second_name.string_id.get() != StringId::None {
                let mut buffer = String::new();
                second_name.format(&mut buffer, NewCharacterRequest::MAX_NAME_LENGTH + 1);
                ReputationVibe::set_name(info.vibe.get(), &first_name, &second_name, Some(&buffer));
            }
        }
    }
    fn send_create_loot(&self, _client: ClientId, packet: &Rc<CreateLootPacket>) {
        if !PhysicsSystem::any_active() {
            return;
        }

        let items = packet.items.borrow().clone();
        for item in &items[..packet.count.get() as usize] {
            let loot = ClientLoot::new();
            let object: Rc<dyn ClientGameObject> = loot.clone();
            if GameMode::is_single_player() {
                if !loot.find_common_object(item.id.get()) {
                    Log::warning("SendCreateLoot: object not found.");
                    loot.delete();
                    continue;
                }
            } else {
                Self::make_equipment_object(&object, item.archetype_id.get());

                let parameters = LootCreateParameters::new();
                let simple = &parameters.base;
                simple.id.set(item.id.get());
                *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
                simple.owner_player.set(ClientId::none());
                simple.hit_points.set(item.hit_points.get());
                simple.position.set(item.position.get());
                simple
                    .orientation
                    .set(mat3_from_quat(item.orientation.get()));
                simple.velocity.set(item.velocity.get());
                parameters.owner.set(packet.owner_id.get());
                parameters.ids_name.set(item.name.get());
                *parameters.contents.borrow_mut() =
                    Archetype::get_equipment(item.contents_archetype_id.get());
                parameters.units.set(item.units.get());
                parameters
                    .contents_hit_points
                    .set(item.contents_hit_points.get());
                parameters.can_ai_tractor.set(true);
                parameters.temporary.set(item.temporary.get());

                let common_loot = require(Loot::cast_i_common_object_link(Some(&Self::link_of(
                    &object,
                ))));
                common_loot.initialize_create_parameters(&parameters);
                PhysicsSystem::begin_remote_control(
                    &(common_loot as Rc<dyn SimpleObject>),
                    RemoteMotion {
                        position: item.position.get(),
                        orientation: item.orientation.get(),
                        velocity: item.velocity.get(),
                        angular_velocity: Vec3::ZERO,
                    },
                    RemoteTiming::Delayed,
                );
            }

            require(Loot::cast_i_common_object_link(Some(&Self::link_of(
                &object,
            ))))
            .get_archetype()
            .required_client_object()
            .load();
            MaterialHookups::hook_up_instance(loot.get_instance().as_ref());
            loot.on_created();
            loot.set_listed(item.flagged.get());
            ObjectDatabase::add(&object);
        }

        if packet.kind.get() == LootKind::Jettisoned
            && let Some(object) =
                ObjectDatabase::find_by_id(packet.owner_id.get(), ObjectKind::Ship)
        {
            Self::client_ship(&object).play_jettison_sound();
        }
    }
    fn send_create_mine(&self, _client: ClientId, packet: &Rc<CreateMinePacket>) {
        if !PhysicsSystem::any_active() {
            return;
        }

        let mine = ClientMine::new();
        let object: Rc<dyn ClientGameObject> = mine.clone();
        let mut found = true;
        if GameMode::is_single_player() {
            if !mine.find_common_object(packet.id.get()) {
                mine.delete();
                found = false;
            }
        } else {
            Self::make_equipment_object(&object, packet.archetype_id.get());

            let parameters = ProjectileCreateParametersBase::new_rc();
            let simple = &parameters.base;
            simple.id.set(packet.id.get());
            *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
            simple.position.set(packet.position.get());
            simple
                .orientation
                .set(mat3_from_quat(packet.orientation.get()));
            simple.velocity.set(packet.velocity.get());
            simple.angular_velocity.set(packet.angular_velocity.get());
            parameters.owner.set(packet.owner_id.get());

            let created = require(Mine::cast_i_common_object_link_2(Some(&Self::link_of(
                &object,
            ))));
            created
                .initialize_create_parameters(&(parameters as Rc<dyn ProjectileCreateParameters>));
            let simple: Rc<dyn SimpleObject> = created;
            PhysicsSystem::begin_remote_control(
                &simple,
                RemoteMotion {
                    position: packet.position.get(),
                    orientation: packet.orientation.get(),
                    velocity: packet.velocity.get(),
                    angular_velocity: Vec3::ZERO,
                },
                RemoteTiming::Delayed,
            );
        }

        if found {
            let common = require(Mine::cast_i_common_object_link_2(Some(&Self::link_of(
                &object,
            ))));
            common.get_archetype().required_client_object().load();
            MaterialHookups::hook_up_instance(
                common
                    .game_object_base()
                    .base
                    .instance
                    .borrow()
                    .clone()
                    .as_ref(),
            );
            mine.on_created();
            ObjectDatabase::add(&object);
        }

        Self::show_launch(
            packet.owner_id.get(),
            packet.launcher_id.get(),
            packet.position.get(),
            packet.velocity.get(),
        );
    }
    fn send_create_guided(&self, _client: ClientId, packet: &Rc<CreateGuidedPacket>) {
        if !PhysicsSystem::any_active() {
            return;
        }

        let guided = ClientGuided::new();
        let object: Rc<dyn ClientGameObject> = guided.clone();
        let mut found = true;
        if GameMode::is_single_player() {
            if !guided.find_common_object(packet.id.get()) {
                guided.delete();
                found = false;
            }
        } else {
            Self::make_equipment_object(&object, packet.archetype_id.get());

            let parameters = GuidedCreateParameters::new();
            let simple = &parameters.base.base;
            simple.id.set(packet.id.get());
            *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
            simple.position.set(packet.position.get());
            simple
                .orientation
                .set(mat3_from_quat(packet.orientation.get()));
            simple.velocity.set(Vec3::new(0.0, 0.0, 0.0));
            simple.angular_velocity.set(Vec3::new(0.0, 0.0, 0.0));
            parameters.base.owner.set(packet.owner_id.get());
            *parameters.target.borrow_mut() =
                ObjectDatabase::find_by_id(packet.target_id.get(), ObjectKind::Any)
                    .map(|target| target as Rc<dyn SpaceObject>);
            parameters.sub_target.set(packet.target_sub_object.get());

            let created = require(Guided::cast_i_common_object_link_3(Some(&Self::link_of(
                &object,
            ))));
            created.initialize_create_parameters_2(&parameters);
            let simple: Rc<dyn SimpleObject> = created;
            PhysicsSystem::begin_remote_control(
                &simple,
                RemoteMotion {
                    position: packet.position.get(),
                    orientation: packet.orientation.get(),
                    velocity: Vec3::ZERO,
                    angular_velocity: Vec3::ZERO,
                },
                RemoteTiming::Delayed,
            );
        }

        if found {
            let common = require(Guided::cast_i_common_object_link_3(Some(&Self::link_of(
                &object,
            ))));
            common.get_archetype().required_client_object().load();
            MaterialHookups::hook_up_instance(
                common
                    .game_object_base()
                    .base
                    .instance
                    .borrow()
                    .clone()
                    .as_ref(),
            );
            guided.on_created();
            ObjectDatabase::add(&object);
        }

        Self::show_launch(
            packet.owner_id.get(),
            packet.launcher_id.get(),
            packet.position.get(),
            -mat3_from_quat(packet.orientation.get()).z_axis,
        );
    }
    fn send_create_counter_measure(&self, _client: ClientId, packet: &Rc<CreateMinePacket>) {
        if !PhysicsSystem::any_active() {
            return;
        }

        let counter_measure = ClientCounterMeasure::new();
        let object: Rc<dyn ClientGameObject> = counter_measure.clone();
        let mut found = true;
        if GameMode::is_single_player() {
            if !counter_measure.find_common_object(packet.id.get()) {
                counter_measure.delete();
                found = false;
            }
        } else {
            Self::make_equipment_object(&object, packet.archetype_id.get());

            let parameters = ProjectileCreateParametersBase::new_rc();
            let simple = &parameters.base;
            simple.id.set(packet.id.get());
            *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
            simple.position.set(packet.position.get());
            simple
                .orientation
                .set(mat3_from_quat(packet.orientation.get()));
            simple.velocity.set(packet.velocity.get());
            simple.angular_velocity.set(packet.angular_velocity.get());
            parameters.owner.set(packet.owner_id.get());

            let created = require(CounterMeasure::cast_i_common_object_link_2(Some(
                &Self::link_of(&object),
            )));
            created
                .initialize_create_parameters(&(parameters as Rc<dyn ProjectileCreateParameters>));
            let simple: Rc<dyn SimpleObject> = created;
            PhysicsSystem::begin_remote_control(
                &simple,
                RemoteMotion {
                    position: packet.position.get(),
                    orientation: packet.orientation.get(),
                    velocity: packet.velocity.get(),
                    angular_velocity: Vec3::ZERO,
                },
                RemoteTiming::Delayed,
            );
        }

        if found {
            let common = require(CounterMeasure::cast_i_common_object_link_2(Some(
                &Self::link_of(&object),
            )));
            common.get_archetype().required_client_object().load();
            MaterialHookups::hook_up_instance(
                common
                    .game_object_base()
                    .base
                    .instance
                    .borrow()
                    .clone()
                    .as_ref(),
            );
            counter_measure.on_created();
            ObjectDatabase::add(&object);
        }

        Self::show_launch(
            packet.owner_id.get(),
            packet.launcher_id.get(),
            packet.position.get(),
            packet.velocity.get(),
        );
    }
    fn send_explode_asteroid_mine(
        &self,
        _client: ClientId,
        packet: &Rc<ExplodeAsteroidMinePacket>,
    ) {
        if let Some(object) =
            ObjectDatabase::find_by_id(packet.asteroid_id.get(), ObjectKind::Asteroid)
        {
            let position = require(object.common_object()).get_position() + packet.position.get();
            object.explode(Some(position));
        }
    }
    fn send_server_time(&self, _client: ClientId, time: f64) {
        ServerClock::receive(time);
    }
    fn send_update_object(&self, _client: ClientId, update: &Rc<SimpleObjectUpdateInfo>) {
        let Some(object) = ObjectDatabase::find_by_id(update.object_id.get(), ObjectKind::Any)
        else {
            return;
        };

        PhysicsSystem::update_remote_control(
            &require(Self::simple_of(&object)),
            update.motion.get(),
        );
        #[cfg(feature = "testing")]
        crate::test::StreamCheck::received();
        if let Some(ship) = Self::ship_of(&object) {
            ship.set_throttle(update.throttle.get());
            ship.base.own_behavior.set(update.state.get());
        }
    }
    fn send_destroy_object(&self, _client: ClientId, packet: &Rc<DestroyObjectPacket>) {
        let Some(object) = ObjectDatabase::find_by_id(packet.id.get(), ObjectKind::Any) else {
            return;
        };

        if Space::is_player_ship(packet.id.get()) {
            if packet.destruction.get() == DestroyType::Fuse {
                Player::request_hull_status(0.0);
            }
            Space::start_death_view();
            #[cfg(feature = "testing")]
            crate::test::TestDriver::set_died(true);
        } else {
            object.set_owner_player(Space::get_client_id());
            require(Self::simple_of(&object)).connect(Some(ObjectDatabase::instance()));
        }

        object.destroy(packet.destruction.get());
        if !GameMode::is_single_player() && packet.destruction.get() == DestroyType::Vanish {
            ObjectDatabase::remove(&object);
            object.delete();
        }
    }
    fn send_activate_object(&self, _client: ClientId, packet: &Rc<ActivateObjectPacket>) {
        let Some(object) = ObjectDatabase::find_by_id(packet.id.get(), ObjectKind::Any) else {
            Log::warning(
                "SendActivateObject: object not found, probably a jump gate closing in the system just left.",
            );
            return;
        };

        let kind = object.client_game_object_base().kind;
        if kind == ObjectKind::Solar {
            let solar = (object as Rc<dyn Any>)
                .downcast::<ClientSolar>()
                .expect("Specified cast is not valid.");
            solar.activate_object(packet.active.get(), packet.dock_point_or_ship.get());
        } else if kind == ObjectKind::Ship {
            Log::error("Combat mode no longer supported! (Ignorable)");
        }
    }
    fn send_system_switch_out(&self, _client: ClientId, packet: &Rc<SystemSwitchOutPacket>) {
        let Some(ship) = ObjectDatabase::find_by_id(packet.ship.get(), ObjectKind::Ship) else {
            return;
        };

        let Some(gate) = ObjectDatabase::find_by_id(packet.gate.get(), ObjectKind::Solar) else {
            Log::error("SendSystemSwitchOut: the gate was not found");
            return;
        };
        if gate.client_game_object_base().kind != ObjectKind::Solar {
            Log::warning("SendSystemSwitchOut: the gate is not a solar");
        }

        let mut gate_type = ObjectType::None;
        gate.query_object_type(&mut gate_type);

        let switch_out = GameClientSwitchOutEvent::new();
        switch_out.ship.set(packet.ship.get());
        switch_out.gate.set(packet.gate.get());
        switch_out.gate_type.set(gate_type);
        Self::tell_player_behavior(&(switch_out as Rc<dyn BehaviorEvent>));

        if !Self::is_player(&ship) {
            ship.set_owner_player(Space::get_client_id());
            require(Self::equipped_of(&ship))
                .equipped_object_base()
                .control_exclusion
                .set(ControlExclusion::new(true, false, false));
        }

        if gate_type == ObjectType::JumpGate || gate_type == ObjectType::JumpHole {
            Self::client_ship(&ship).jump_out(Some(&gate));
        } else {
            Self::client_ship(&ship).leave_through(&gate);
        }
    }
    fn send_system_switch_in(&self, _client: ClientId, packet: &Rc<SystemSwitchInPacket>) {
        let Some(object) = ObjectDatabase::find_by_id(packet.ship.get(), ObjectKind::Ship) else {
            return;
        };

        let ship = Self::client_ship(&object);
        let gate_type = packet.gate_type.get();
        if gate_type == ObjectType::JumpGate || gate_type == ObjectType::JumpHole {
            ship.arrive_through_gate(
                packet.position.get(),
                mat3_from_quat(packet.orientation.get()),
            );
        } else {
            ship.arrive_from_airlock(
                packet.position.get(),
                mat3_from_quat(packet.orientation.get()),
            );
        }
    }
    fn send_land(&self, _client: ClientId, packet: &Rc<LandPacket>) {
        let Some(object) = ObjectDatabase::find_by_id(packet.ship.get(), ObjectKind::Ship) else {
            return;
        };

        let target = ObjectDatabase::find_by_id(packet.dock_object.get(), ObjectKind::Any);
        if let Some(target) = &target {
            if Self::is_player(&object) {
                let solar = require(Solar::cast_i_common_object_link_2(Some(&Self::link_of(
                    target,
                ))));
                Space::landed(EquippedObject::get_dock_target(&*solar));
            } else {
                object.set_owner_player(Space::get_client_id());
            }
        }

        if !GameMode::is_single_player() {
            PhysicsSystem::end_remote_control(&require(Self::simple_of(&object)));
        }
        Self::client_ship(&object).land(target.as_ref(), packet.base_2.get());
    }
    fn send_launch(&self, _client: ClientId, packet: &Rc<LaunchPacket>) {
        let Some(ship) = ObjectDatabase::find_by_id(packet.ship.get(), ObjectKind::Ship) else {
            Log::warning(&format!(
                "SendLaunch: launching object {} not found.",
                packet.ship.get()
            ));
            return;
        };

        if packet.dock_object.get() == ObjectId::none() || !GameMode::is_single_player() {
            require(ship.common_object()).beam_object(
                packet.position.get(),
                mat3_from_quat(packet.orientation.get()),
                false,
            );
        }
        if packet.dock_object.get() != ObjectId::none() {
            let from = ObjectDatabase::find_by_id(packet.dock_object.get(), ObjectKind::Any);
            Self::client_ship(&ship).launch(from.as_ref(), packet.dock_index.get());
        }
        Space::set_ship_launched(true);
    }
    fn send_request_create_ship_response(
        &self,
        _client: ClientId,
        _response: bool,
        ship: ObjectId,
    ) {
        Space::set_create_ship_answered(true);
        Player::set_ship_id(ship);
    }
    fn send_request_space_script(&self, _client: ClientId, packet: &Rc<RequestSpaceScriptPacket>) {
        let Some(object) = ObjectDatabase::find_by_id(packet.object.get(), ObjectKind::Any) else {
            return;
        };

        let object: Rc<dyn SpaceObject> = object;
        let script = packet.script.borrow().clone();
        if packet.kind.get() == SpaceScriptKind::AtObject {
            Space::set_script_camera(Some(&object), None, Some(&script));
        } else if packet.kind.get() == SpaceScriptKind::Offset {
            Space::set_script_camera(
                Some(&object),
                Some(Affine3::from_translation(packet.position.get())),
                Some(&script),
            );
        }
    }
    fn send_damage_object(&self, _client: ClientId, object: ObjectId, damage: &Rc<DamageList>) {
        let Some(target) = ObjectDatabase::find_by_id(object, ObjectKind::Any) else {
            return;
        };

        target.apply_damage(damage);
        if !Space::is_player_ship(object) {
            return;
        }

        let equipped_object = Self::equipped_of(&target);
        let entries = damage.damage_entries.borrow().clone();
        for entry in entries {
            if SubObjectIds::is_equipment_id(entry.sub_object_id) {
                let equipment = if entry.fate == DamageEntrySubObjectFate::Alive {
                    require(equipped_object.clone())
                        .equipped_object_base()
                        .equip_manager
                        .find_by_id(entry.sub_object_id)
                } else {
                    None
                };
                let description = EquipmentItem::new();
                match equipment {
                    None => {
                        Player::remove_item(entry.sub_object_id, -1);
                    }
                    Some(equipment) => {
                        if equipment.get_equipment_item(&description) {
                            Player::modify_item(
                                description.get_id(),
                                &description.get_hardpoint(),
                                description.get_count(),
                                description.get_status(),
                                description.is_equipped(),
                            );
                        }
                    }
                }
            } else if SubObjectIds::is_collision_group_id(entry.sub_object_id) {
                let group = require(equipped_object.clone())
                    .equipped_object_base()
                    .collision_group_manager
                    .find_by_id(entry.sub_object_id);
                if let Some(group) = group {
                    Player::set_collision_group_health(
                        entry.sub_object_id,
                        group.get_relative_health(),
                    );
                }
            } else if entry.sub_object_id == SubObjectIds::ROOT {
                Player::set_hull_status(require(equipped_object.clone()).get_relative_health());
            }
        }
    }
    fn send_item_tractored(&self, _client: ClientId, packet: &Rc<ItemTractoredPacket>) {
        if let Some(ship) = ObjectDatabase::find_by_id(packet.ship.get(), ObjectKind::Ship) {
            let equip = Self::client_equipped_object(&ship).get_client_equip(packet.tractor.get());
            if let Some(tractor) =
                equip.and_then(|equip| (equip as Rc<dyn Any>).downcast::<ClientTractor>().ok())
            {
                tractor.item_tractored(packet.loot.get(), packet.count.get() as u32);
            }
        }

        if !GameMode::is_single_player() {
            let loot = ObjectDatabase::find_by_id(packet.loot.get(), ObjectKind::Loot);
            if let Some(loot) =
                loot.and_then(|loot| Loot::cast_i_common_object_link(Some(&Self::link_of(&loot))))
            {
                loot.units
                    .set(loot.units.get().wrapping_sub(packet.count.get() as u32));
            }
        }
    }
    fn send_use_item(&self, _client: ClientId, packet: &Rc<UseItemPacket>) {
        if !GameMode::is_single_player() {
            let equipped_object = ObjectDatabase::find_by_id(packet.ship.get(), ObjectKind::Any)
                .and_then(|object| Self::equipped_of(&object));
            if let Some(equipped_object) = equipped_object {
                let equip = equipped_object
                    .equipped_object_base()
                    .equip_manager
                    .find_by_id(packet.id.get());
                if let Some(cargo) = CargoEquip::cast(equip.as_ref()) {
                    cargo.remove_from_stack(packet.count.get() as u32);
                }
            }
        }

        if Space::is_player_ship(packet.ship.get())
            && let Some(description) = Player::find_equipment(packet.id.get())
        {
            Player::remove_item(description.id.get(), packet.count.get() as i32);
        }
    }
    fn send_set_reputation(&self, _client: ClientId, packet: &Rc<SetReputationPacket>) {
        if !GameMode::is_single_player() {
            ReputationVibe::ensure_exists(packet.vibe.get());
            ReputationVibe::set_attitude_towards_player(packet.vibe.get(), packet.attitude.get());
            ReputationVibe::set_affiliation(packet.vibe.get(), packet.affiliation.get(), false);
            return;
        }

        let mut name = packet.name.borrow().clone();
        if packet.second_name.string_id.get() != StringId::None {
            let mut buffer = String::new();
            packet
                .second_name
                .format(&mut buffer, NewCharacterRequest::MAX_NAME_LENGTH + 1);
            name = buffer;
        }

        let mut rank = 0;
        ReputationVibe::get_rank(packet.vibe.get(), &mut rank);
        let relations: Vec<ReputationRelation> = packet
            .relations
            .borrow()
            .iter()
            .map(|relation| ReputationRelation {
                group: relation.group,
                feelings: relation.feeling,
            })
            .collect();
        ReputationVibe::set(
            packet.vibe.get(),
            packet.affiliation.get(),
            rank,
            packet.relation_count.get(),
            &relations,
            ReputationVibeNames {
                first: &packet.first_name,
                second: &packet.second_name,
            },
            &name,
        );
    }
    fn send_comm(&self, _client: ClientId, comm: &CommMessage, _to_player_ship: bool) {
        let message = RadioMessage::new();
        let line_count = comm.line_count.min(RadioMessage::MAX_LINES);
        message.sender.set(comm.sender);
        message.receiver.set(comm.receiver);
        message.voice.set(comm.voice);
        *message.costume.borrow_mut() = comm.costume.clone();
        message.name.set(comm.name);
        for line_index in 0..line_count {
            message.lines.borrow_mut()[line_index as usize] = comm.lines[line_index as usize];
        }
        message.line_count.set(line_count);
        message.r#type.set(comm.r#type);
        message.radio_silence.set(comm.radio_silence);

        let player_involved = Space::get_player().is_some_and(|player| {
            player.get_id() == comm.sender || player.get_id() == comm.receiver
        });
        if player_involved {
            RadioInbox::player().push(&message);
        } else {
            RadioInbox::others().push(&message);
        }
    }
    fn send_neural_net_message(&self, _client: ClientId, message: u32) {
        Messaging::say(message);
    }
    fn send_set_mission_message(&self, _client: ClientId, packet: &Rc<SetMissionMessagePacket>) {
        NeuroNetStoryStar::set_mission_message(&packet.text, packet.kind.get());
    }
    fn send_set_mission_objectives(
        &self,
        _client: ClientId,
        packet: &Rc<SetMissionObjectivesPacket>,
    ) {
        Player::clear_objectives();
        let title = packet.title.string_id.get();
        if (title == StringId::None || title == FormattedStringIds::IDS_SPACE)
            && Player::waypoint_count() > 0
            && packet.mission_type.get() == MissionKind::Story
        {
            return;
        }

        if packet.objective_count.get() != 0 {
            let entry = MissionObjectives::new();
            Player::with_mission_objectives_by_id(|cell| {
                cell.borrow_mut()
                    .insert(packet.mission_id.get(), entry.clone())
            });
            let objectives = packet.objectives.borrow().clone();
            for source in &objectives[..packet.objective_count.get() as usize] {
                let objective = MissionObjective::new();
                objective.text.copy_from(&source.text);
                objective.state.set(source.state.get());
                entry.objectives.borrow_mut().push(objective);
            }
            entry.title.copy_from(&packet.title);
            entry.mission_type.set(packet.mission_type.get());
            entry.text.copy_from(&packet.text);
        }
        NeuroNetStoryStar::show_changed_objectives();
    }
    fn send_set_mission_objective_state(
        &self,
        _client: ClientId,
        packet: &Rc<SetMissionObjectiveStatePacket>,
    ) {
        let objectives = Player::with_mission_objectives_by_id(|cell| {
            cell.borrow().get(&packet.mission_id.get()).cloned()
        });
        if let Some(objectives) = objectives
            && let Some(objective) = objectives
                .objectives
                .borrow()
                .get(packet.objective.get() as usize)
        {
            objective.state.set(packet.state.get());
        }
    }
    fn send_mission_save_a(&self, client: ClientId, save_string_id: StringId) {
        ClientMain::server().mission_save_b(client, save_string_id);
    }
    fn send_mark_object(&self, _client: ClientId, object: ObjectId, marked: bool) {
        let target = ObjectDatabase::find_by_id(object, ObjectKind::Ship)
            .or_else(|| ObjectDatabase::find_by_id(object, ObjectKind::Solar))
            .or_else(|| ObjectDatabase::find_by_id(object, ObjectKind::Loot));
        if let Some(target) = target {
            Self::set_object_listed(target, marked);
        }
    }
    fn send_set_cash(&self, _client: ClientId, cash: u32) {
        Player::set_cash_i32_bool(cash as i32, false);
    }
    fn send_load_hint(&self, _client: ClientId, costume: Costume) {
        HudReceiver::preload_head(&costume);
    }
    fn send_dock_response(
        &self,
        _client: ClientId,
        ship: ObjectId,
        r#type: ShipRequest,
        response: DockHostResponse,
        port: i32,
    ) {
        if let Some(object) = ObjectDatabase::find_by_id(ship, ObjectKind::Ship) {
            Self::client_ship(&object).dock_returned(r#type, response, port);
        }
    }
    fn send_formation_response(
        &self,
        _client: ClientId,
        ship: ObjectId,
        response: FormationRequestResult,
    ) {
        if let Some(object) = ObjectDatabase::find_by_id(ship, ObjectKind::Ship) {
            Self::client_ship(&object).formation_returned(response);
        }
    }
    fn send_remote_object_cargo_update(
        &self,
        _client: ClientId,
        ship_id: ObjectId,
        cargo: &Rc<EquipmentItemVector>,
    ) {
        let ship = ObjectDatabase::find_by_id(ship_id, ObjectKind::Any)
            .and_then(|object| Self::ship_of(&object));
        if let Some(ship) = ship {
            ship.sync_cargo(&EquipmentItemList::new_source(cargo));
        }
    }
    fn send_object_cargo_update(
        &self,
        _client: ClientId,
        object: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        if !GameMode::is_single_player() {
            let equipped_object = ObjectDatabase::find_by_id(object, ObjectKind::Any)
                .and_then(|object| Self::equipped_of(&object));
            if let Some(equipped_object) = equipped_object {
                let equipment = equipped_object
                    .equipped_object_base()
                    .equip_manager
                    .find_by_id(item.get_id());
                if equipment.is_none() {
                    equipped_object.add_item(item);
                } else if let Some(cargo) = CargoEquip::cast(equipment.as_ref()) {
                    cargo.set_count(item.get_count() as u32);
                    cargo.set_hit_points(
                        item.get_status()
                            * cargo.get_archetype().archetype_root_base().hit_points.get(),
                    );
                }
            }
        }

        if !Space::is_player_ship(object) {
            return;
        }

        if Player::find_equipment(item.get_id()).is_none() {
            Player::add_item(item);
        } else if item.get_count() > 0 {
            Player::modify_item(
                item.get_id(),
                &item.get_hardpoint(),
                item.get_count(),
                item.get_status(),
                false,
            );
        } else {
            Player::remove_item(item.get_id(), -1);
        }
    }
    fn send_burn_fuse(&self, _client: ClientId, packet: &Rc<BurnFusePacket>) {
        let Some(object) = ObjectDatabase::find_by_id(packet.object.get(), ObjectKind::Any) else {
            return;
        };
        if Self::equipped_of(&object).is_none() {
            return;
        }

        let mut fuse = IdString::new();
        fuse.id = packet.fuse_id.get();
        let equipped_object = Self::client_equipped_object(&object);
        if packet.ignite.get() {
            equipped_object.light_fuse(
                packet.inflictor.get(),
                fuse,
                packet.sub_object.get(),
                packet.time.get(),
                packet.lifetime.get(),
            );
        } else {
            equipped_object.unlight_fuse(fuse, packet.sub_object.get(), packet.time.get());
        }
    }
    fn send_set_camera(&self, _client: ClientId, packet: &Rc<SetCameraPacket>) {
        Space::set_static_camera(Affine3::from_mat3_translation(
            mat3_from_quat(packet.orientation.get()),
            packet.position.get(),
        ));
    }
    fn send_revert_camera(&self, _client: ClientId) {
        Space::set_view("player");
    }
    fn send_set_weapon_group(&self, _client: ClientId, groups: String) {
        WeaponGroups::instance().set_from_server_text(&groups);
    }
    fn send_set_visited_state(&self, _client: ClientId, visits: &[VisitEntry]) {
        for visit in visits {
            Player::set_visited_state(visit.id, visit.visit, false);
        }
    }
    fn send_request_best_path(&self, _client: ClientId, path: &Rc<BestPath>) {
        NeuroNetNavMap::set_best_path_failed(path.failed.get());
        Player::clear_waypoints();
        let waypoints = path.waypoints.borrow().clone();
        let waypoint_count = waypoints.len();
        for (waypoint_index, waypoint) in waypoints.into_iter().enumerate() {
            let object = if waypoint_index == waypoint_count - 1 {
                Player::best_path_object()
            } else {
                waypoint.object
            };
            Player::add_waypoint(waypoint.position, waypoint.system, object);
        }
    }
    fn send_request_player_stats(&self, _client: ClientId, stats: &Rc<PlayerStats>) {
        NeuroNetPlayerInfo::receive_statistics(stats);
    }
    fn send_pop_up_dialog(
        &self,
        _client: ClientId,
        title: &Rc<FormattedText>,
        text: &Rc<FormattedText>,
        buttons: DialogButtons,
    ) {
        NeuroNetMissionMessage::show_pop_up(title, text, buttons);
    }
    fn send_request_group_positions(&self, _client: ClientId, positions: &[GroupPosition]) {
        NeuroNetNavMap::set_group_positions(positions);
    }
    fn send_set_mission_log(&self, _client: ClientId, log: &Rc<MissionLogData>) {
        NeuroNetStoryStar::set_mission_log(log);
    }
    fn send_set_interface_state(&self, _client: ClientId, state: InterfaceState) {
        Hud::set_interface_state(state);
    }
    fn send_request_rank_level(&self, _client: ClientId, level: i32) {
        Player::set_rank_level(level as u32);
    }
    fn send_set_directive(&self, _client: ClientId, packet: &Rc<SetDirectivePacket>) {
        let ship = Space::get_player().and_then(|player| Self::ship_of(&player));
        let Some(behavior_manager) = ship.and_then(|ship| ship.get_behavior_interface()) else {
            return;
        };

        let directive = DirectiveInfo::new();
        directive.kind.set(DirectiveInfoKind::Behavior);
        directive
            .fire_weapons
            .set(ShipAiDirectivePriority::HoldFire);
        let operation: Rc<dyn ShipAiOperation> = match packet.kind.get() {
            DirectiveKind::Idle => {
                directive.behavior.set(BehaviorType::Idle);
                behavior_manager.set_current_directive(&directive, None);
                behavior_manager.update_current_behavior_throttle(0.0);
                behavior_manager.update_current_behavior_cruise(false);
                return;
            }
            DirectiveKind::Delay => {
                directive.behavior.set(BehaviorType::Delay);
                let operation = ShipAiDelayDirective::new();
                operation.time.set(packet.delay_time.get());
                operation
            }
            DirectiveKind::Dock => {
                directive.behavior.set(BehaviorType::Dock);
                let operation = ShipAiDockDirective::new();
                operation.target.set(packet.dock_target.get());
                operation
                    .direction_ring
                    .set(packet.dock_direction_ring.get());
                operation.use_index.set(packet.dock_use_index.get());
                operation.index.set(packet.dock_index.get());
                operation.pace_object.set(packet.pace_object.get());
                operation
                    .pace_near_distance
                    .set(packet.pace_near_distance.get());
                operation
                    .pace_far_distance
                    .set(packet.pace_far_distance.get());
                operation
            }
            DirectiveKind::Goto => {
                directive.behavior.set(BehaviorType::Goto);
                let operation = ShipAiGotoDirective::new();
                operation.goto_type.set(packet.goto_type.get());
                operation.position.set(packet.goto_position.get());
                operation.target.set(packet.goto_target.get());
                *operation.spline.points.borrow_mut() = vec![
                    packet.goto_spline0.get(),
                    packet.goto_spline1.get(),
                    packet.goto_spline2.get(),
                    packet.goto_spline3.get(),
                ];
                operation.range.set(packet.goto_range.get());
                operation.thrust.set(packet.goto_thrust.get());
                operation.keep_moving.set(packet.goto_keep_moving.get());
                operation.force_cruise.set(packet.goto_force_cruise.get());
                operation.no_cruise.set(packet.goto_no_cruise.get());
                operation.pace_object.set(packet.pace_object.get());
                operation
                    .pace_near_distance
                    .set(packet.pace_near_distance.get());
                operation
                    .pace_far_distance
                    .set(packet.pace_far_distance.get());
                operation.no_avoidance.set(packet.goto_no_avoidance.get());
                operation
            }
            DirectiveKind::Cancel => {
                directive.kind.set(DirectiveInfoKind::None);
                directive.behavior.set(BehaviorType::None);
                ShipAiCancelDirective::new()
            }
            DirectiveKind::Follow => {
                directive.behavior.set(BehaviorType::Follow);
                let operation = ShipAiFollowDirective::new();
                operation.target.set(packet.follow_target.get());
                operation.distance.set(packet.follow_distance.get());
                operation.offset.set(packet.follow_offset.get());
                operation.max_range.set(packet.follow_max_range.get());
                operation
            }
        };
        behavior_manager.set_current_directive(&directive, Some(&operation));
    }
    fn player_initiate_trade(&self, _client: ClientId, target: ObjectId) {
        NeuroNet::close_window();
        WindowManager::create_window(
            Some("NN_Trade".to_string()),
            Some("NN_Trade".to_string()),
            None,
            None,
        );
        let trade = require(NeuroNetTrade::with_open_window(|cell| {
            cell.borrow().clone()
        }));
        trade.move_to(Vec3::new(0.0, 0.35, -1.4));
        trade.show();
        trade.set_other_ship(target);
        Chat::remove_trade_request(target);
    }
    fn player_terminate_trade(&self, _client: ClientId, result: TradeResult) {
        let trade = NeuroNetTrade::with_open_window(|cell| cell.borrow().clone());
        if let Some(trade) = trade {
            if result == TradeResult::Done
                && let Some(object) =
                    ObjectDatabase::find_by_id(Player::ship_id(), ObjectKind::Ship)
            {
                require(Self::ship_of(&object)).sync_cargo(&Player::equipment());
            }
            trade.close_trade();
        }
        HudTarget::set_trade_request_sent(false);
    }
    fn player_accept_trade(&self, _client: ClientId, target: ObjectId, accept: bool) {
        let Some(trade) = NeuroNetTrade::with_open_window(|cell| cell.borrow().clone()) else {
            return;
        };
        if target != Player::ship_id() {
            trade.show_other_acceptance(accept);
        } else {
            trade.show_own_acceptance(accept);
        }
    }
    fn player_set_trade_money(&self, _client: ClientId, target: ObjectId, money: u32) {
        let Some(trade) = NeuroNetTrade::with_open_window(|cell| cell.borrow().clone()) else {
            return;
        };
        if target != Player::ship_id() {
            trade.set_other_money(money);
        }
        trade.show_other_acceptance(false);
        trade.show_own_acceptance(false);
    }
    fn player_add_trade_equipment(
        &self,
        _client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        let Some(trade) = NeuroNetTrade::with_open_window(|cell| cell.borrow().clone()) else {
            return;
        };
        if target != Player::ship_id() {
            trade.add_other_item(item);
        }
        trade.show_other_acceptance(false);
        trade.show_own_acceptance(false);
    }
    fn player_remove_trade_equipment(
        &self,
        _client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        let Some(trade) = NeuroNetTrade::with_open_window(|cell| cell.borrow().clone()) else {
            return;
        };
        if target != Player::ship_id() {
            trade.remove_other_item(item);
        }
        trade.show_other_acceptance(false);
        trade.show_own_acceptance(false);
    }
    fn player_request_trade(&self, _client: ClientId, target: ObjectId) {
        let Some(object) = ObjectDatabase::find_by_id(target, ObjectKind::Ship) else {
            return;
        };
        if object.client_game_object_base().kind == ObjectKind::Ship {
            Self::client_ship(&object).trade_requested.set(true);
            Chat::add_trade_request(target);
        }
    }
    fn player_stop_trade_request(&self, _client: ClientId, target: ObjectId) {
        if let Some(object) = ObjectDatabase::find_by_id(target, ObjectKind::Ship)
            && object.client_game_object_base().kind == ObjectKind::Ship
        {
            Self::client_ship(&object).trade_requested.set(false);
            Chat::remove_trade_request(target);
        }
        HudTarget::set_trade_request_sent(false);
    }
    fn send_scan_notify(&self, _client: ClientId, scanner: ObjectId, good: GoodId) {
        if Space::get_player().is_some() {
            NeuroNetMissionMessage::scan_notify(scanner, good);
        }
    }
    fn send_player_list(
        &self,
        _client: ClientId,
        name: Option<&str>,
        player: ClientId,
        quiet: bool,
    ) {
        Chat::add_member(name, player, !quiet);
        #[cfg(feature = "testing")]
        crate::test::MeetRoute::on_player_listed(name, player);
    }
    fn player_is_leaving_server(&self, _client: ClientId, player: ClientId) {
        Chat::remove_member(player, true);
    }
    fn send_ship_group(&self, _client: ClientId, ship_id: ObjectId, group_id: u32) {
        let ship = ObjectDatabase::find_by_id(ship_id, ObjectKind::Any)
            .and_then(|object| Self::ship_of(&object));
        if let Some(ship) = ship {
            ship.player_group_id.set(group_id);
        }
    }
    fn send_group_mission(&self, _client: ClientId, mission: u32, set_by: ClientId) {
        Player::set_group_mission_offer(mission);
        Player::set_group_mission_leader(set_by);
        let sequence = Player::with_group_mission_sequence(|cell| cell.borrow().clone());
        if let Some(sequence) = sequence {
            sequence.close_offer();
        }
    }
    fn send_message_of_the_day(&self, _client: ClientId, motd: String) {
        Chat::set_message_of_the_day(&motd);
    }
    fn send_ship_affiliation(
        &self,
        _client: ClientId,
        ship_id: ObjectId,
        affiliation: ReputationGroupId,
    ) {
        if let Some(object) = ObjectDatabase::find_by_id(ship_id, ObjectKind::Any) {
            if let Some(equipped_object) = Self::equipped_of(&object) {
                ReputationVibe::set_affiliation(
                    equipped_object.equipped_object_base().vibe.get(),
                    affiliation,
                    true,
                );
            }
        } else if Player::ship_id() == ship_id {
            ReputationVibe::set_affiliation(Player::reputation(), affiliation, true);
        }
    }
    fn send_player_rank(&self, client: ClientId, player: ClientId, rank: u32) {
        Chat::set_member_rank(player, rank);
        if client == player {
            ReputationVibe::set_rank(Player::reputation(), rank);
        }
        if GameMode::is_single_player() {
            NeuroNetStoryStar::set_new_rank(rank);
        }
    }
    fn send_player_group(&self, _client: ClientId, player: ClientId, group_id: u32) {
        Chat::set_member_group_id(player, group_id);
    }
    fn send_player_system(&self, _client: ClientId, player: ClientId, system: SystemId) {
        Chat::set_member_system(player, system);
    }
    fn send_formation_members(&self, _client: ClientId, members: &mut Vec<ObjectId>) {
        if GameMode::is_single_player() {
            return;
        }

        Player::clear_formation();
        for ship in members.iter() {
            Player::add_formation_ship(*ship);
        }
    }
    fn send_formation_update(&self, _client: ClientId, ship: ObjectId, offset: &mut Vec3) {
        if let Some(player) = Space::get_player() {
            let leader = ObjectDatabase::find_by_id(ship, ObjectKind::Any)
                .map(|leader| leader as Rc<dyn SpaceObject>);
            player.set_formation_leader(leader.as_ref());
            player.set_formation_offset(*offset);
        }
    }
    fn send_set_music(&self, _client: ClientId, music: ClientAudioMusicSet) {
        CurrentSystem::set_music_override(
            music.space_music,
            music.danger_music,
            music.battle_music,
            music.override_music,
            music.cross_fade_duration,
            music.play_once,
        );
    }
    fn send_cancel_music(&self, _client: ClientId) {
        CurrentSystem::clear_music_override();
    }
    fn send_play_sound_effect(&self, _client: ClientId, sound: u32) {
        let mut id = IdString::new();
        id.id = sound;
        Sound::play(ArchetypeClientIniSound::find(id).as_ref(), None, false);
    }
}

impl IChatClient for GameClient {
    fn dispatch_chat(&self, _recipient: ChatId, from: ChatId, size: u32, rdl: Option<&mut [u8]>) {
        let rdl: &[u8] = rdl.as_deref().unwrap_or(&[]);
        #[cfg(feature = "testing")]
        if crate::test::TestDriver::is_running() {
            let mut text = String::new();
            liberty_game::common::RdlReader::extract_text_from_buffer(
                &*liberty_game::common::BinaryRdlReader::new(),
                &mut text,
                256,
                rdl,
                size,
            );
            crate::test::MeetRoute::on_chat(from, Some(&text));
        }
        Chat::receive(from, rdl, size);
    }
}

pub type GameClientSwitchOutEvent = ObjectGoneEvent;
