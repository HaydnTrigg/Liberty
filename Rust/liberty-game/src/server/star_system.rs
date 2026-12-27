use crate::Arrays;
use crate::common::ActivateResult;
use crate::common::Archetype;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeCommodity;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeId;
use crate::common::ArchetypeMunition;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeSolar;
use crate::common::BaseId;
use crate::common::Beam;
use crate::common::CargoEquip;
use crate::common::ClientId;
use crate::common::CommonAsteroids;
use crate::common::CounterMeasure;
use crate::common::DamageCause;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::EngineObject;
use crate::common::Equip;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::GameMode;
use crate::common::GameObject;
use crate::common::GameObjectClass;
use crate::common::GeometrySphere;
use crate::common::GoodList;
use crate::common::Guided;
use crate::common::GuidedCreateParameters;
use crate::common::GunEquip;
use crate::common::Hierarchy;
use crate::common::IdMaker;
use crate::common::LinkedSpaceObject;
use crate::common::Loadout;
use crate::common::LoadoutMap;
use crate::common::Loot;
use crate::common::LootCreateParameters;
use crate::common::Mine;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::Projectile;
use crate::common::ProjectileCreateParametersBase;
use crate::common::RandomPoints;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::ShieldEquip;
use crate::common::Ship;
use crate::common::ShipCreateParameters;
use crate::common::SimpleObject;
use crate::common::Solar;
use crate::common::SolarCreateParameters;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::SpaceObjectDatabaseBase;
use crate::common::SpaceObjectDatabaseIterator;
use crate::common::SpatialPartition;
use crate::common::SpatialPartitionBase;
use crate::common::SpatialPartitionEntry;
use crate::common::SpatialPartitionQueryResult;
use crate::common::SubObjectIds;
use crate::common::SystemId;
use crate::common::TractorEquip;
use crate::common::Universe;
use crate::common::UniverseStarSystem;
use crate::common::Watcher;
use crate::common::ai::MissileEvent;
use crate::common::ai::ObjectGoneEvent;
use crate::common::ai::TradelaneEvent;
use crate::server::ActivateCruiseRequest;
use crate::server::ActivateEquipmentRequest;
use crate::server::ActivateObjectPacket;
use crate::server::ActivateThrustersRequest;
use crate::server::BadlandsCollisionInfo;
use crate::server::BurnFusePacket;
use crate::server::CommMessage;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::Controllers;
use crate::server::CreateGuidedPacket;
use crate::server::CreateLootItem;
use crate::server::CreateLootPacket;
use crate::server::CreateMinePacket;
use crate::server::DestroyType;
use crate::server::EquippedObjectCreateInfo;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::FireWeaponRequest;
use crate::server::GoTradelaneRequest;
use crate::server::InvincibilityReason;
use crate::server::ItemTractoredPacket;
use crate::server::JettisonCargoRequest;
use crate::server::MunitionCollisionInfo;
use crate::server::NewShipInfo;
use crate::server::NewSolarInfo;
use crate::server::ObjectCollisionInfo;
use crate::server::ObjectUpdateInfo;
use crate::server::ServerModule;
use crate::server::SetReputationPacket;
use crate::server::SetTargetRequest;
use crate::server::ShipCreateInfo;
use crate::server::SimpleObjectUpdateInfo;
use crate::server::SolarCreateInfo;
use crate::server::SystemLifetime;
use crate::server::SystemSwitchInPacket;
use crate::server::TractorRequest;
use crate::server::UseItemPacket;
use crate::server::messages::DockedMessage;
use crate::server::messages::JumpOutMessage;
use crate::server::messages::LootCreatedMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::messages::SystemLoadedMessage;
use crate::server::messages::SystemUnloadedMessage;
use crate::server::messages::TractoredMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::messages::TradelaneLeaveMessage;
use crate::server::space::AsteroidFields;
use crate::server::space::AsteroidFieldsAsteroid;
use crate::server::space::AsteroidFieldsAsteroidMine;
use crate::server::space::CounterMeasureLaunch;
use crate::server::space::DamageHit;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::Invulnerability;
use crate::server::space::LootKind;
use crate::server::space::LootLaunch;
use crate::server::space::MineLaunch;
use crate::server::space::MunitionImpact;
use crate::server::space::MunitionLaunch;
use crate::server::space::ObjectCollision;
use crate::server::space::ObjectList;
use crate::server::space::Observer;
use crate::server::space::ProjectileLaunch;
use crate::server::space::ServerBullet;
use crate::server::space::ServerCounterMeasure;
use crate::server::space::ServerEquippedObject;
use crate::server::space::ServerGuided;
use crate::server::space::ServerLoot;
use crate::server::space::ServerMine;
use crate::server::space::ServerObject;
use crate::server::space::ServerShip;
use crate::server::space::ServerSolar;
use crate::server::space::ServerSpace;
use glam::{Mat3, Quat, Vec3};
use indexmap::IndexSet;
use liberty_engine::mathematics::mat3_from_quat;
use liberty_engine::scene::IInstanceHandler;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeSet;
use std::rc::Rc;
use std::rc::Weak;

pub struct StarSystem {
    pub this: Weak<Self>,
    pub base: SpaceObjectDatabaseBase,
    system: RefCell<Option<Rc<dyn UniverseStarSystem>>>,
    damaged_item: Rc<EquipmentItem>,
    pub observers: RefCell<Vec<Rc<Observer>>>,
    pub pending_docks: RefCell<Vec<Rc<StarSystemPendingDock>>>,
    pub solar_partition: RefCell<Option<Rc<dyn SpatialPartition<dyn SpaceObject>>>>,
    pub ships: RefCell<Rc<ObjectList>>,
    pub loot: RefCell<Rc<ObjectList>>,
    pub solars: RefCell<Rc<ObjectList>>,
    pub guided: RefCell<Rc<ObjectList>>,
    pub bullets: RefCell<Rc<ObjectList>>,
    pub mines: RefCell<Rc<ObjectList>>,
    pub counter_measures: RefCell<Rc<ObjectList>>,
    pub asteroids: RefCell<Rc<ObjectList>>,
    pub active: RefCell<Vec<Rc<dyn ServerObject>>>,
    pub dead: RefCell<Vec<Rc<dyn ServerObject>>>,
    pub started: Cell<bool>,
}

impl StarSystem {
    pub const JUMP_TIME: f32 = 12.0;
    pub const NO_JUMP_TIME: f32 = 0.0;
    pub const MAX_STEP: f32 = 0.2;
    pub const ACTIVE_RANGE: f32 = 10000.0;
    pub const GLOBAL_COMM_RANGE_SQUARED: f32 = 100000000.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SpaceObjectDatabaseBase::new(),
            system: RefCell::new(None),
            damaged_item: EquipmentItem::new(),
            observers: RefCell::new(Vec::new()),
            pending_docks: RefCell::new(Vec::new()),
            solar_partition: RefCell::new(None),
            ships: RefCell::new(ObjectList::new()),
            loot: RefCell::new(ObjectList::new()),
            solars: RefCell::new(ObjectList::new()),
            guided: RefCell::new(ObjectList::new()),
            bullets: RefCell::new(ObjectList::new()),
            mines: RefCell::new(ObjectList::new()),
            counter_measures: RefCell::new(ObjectList::new()),
            asteroids: RefCell::new(ObjectList::new()),
            active: RefCell::new(Vec::new()),
            dead: RefCell::new(Vec::new()),
            started: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn system(&self) -> Rc<dyn UniverseStarSystem> {
        self.system
            .borrow()
            .clone()
            .expect("The star system is linked to no universe system.")
    }
    pub fn destruct(&self) {
        let pending_docks = self.pending_docks.borrow().clone();
        for entry in &pending_docks {
            entry.delete();
        }
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            Self::destruct_observer(observer);
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn get_id(&self) -> SystemId {
        self.system().get_id()
    }
    pub fn set_system(&self, id: SystemId) {
        *self.system.borrow_mut() = Universe::get_system(id);
        if !GameMode::is_single_player() {
            PhysicsSystem::with_collision_filter(|filter| {
                *filter.borrow_mut() = Some(Rc::new(
                    |object_a: Option<&Rc<dyn GameObject>>,
                     object_b: Option<&Rc<dyn GameObject>>| {
                        Self::collision_filter(object_a, object_b)
                    },
                ))
            });
        }
    }
    pub fn startup(&self) {
        if self.started.get() {
            return;
        }

        let id = self.get_id();
        PhysicsSystem::startup(id);

        if GameMode::is_single_player() {
            self.create_solars();
            AsteroidFields::attach(id);
        } else {
            let mut file = String::new();
            Universe::get_filename(&mut file, &self.system().get_file());
            CommonAsteroids::load(id);
            AsteroidFields::load(id, Some(&file));

            let mut ini = IniReader::new();
            if ini.open(&file) {
                while ini.read_header() {
                    if ini.is_header("Object") {
                        self.read_solar(&mut ini);
                    }
                }
            }
        }

        *self.solar_partition.borrow_mut() =
            SpatialPartitionBase::<dyn SpaceObject>::create(Some("BSP"));
        let partition = self.solar_partition.borrow().clone();
        if let Some(partition) = partition {
            let mut entries: Vec<Rc<SpatialPartitionEntry<dyn SpaceObject>>> = Vec::new();
            let solars = self.solars.borrow().clone();
            let mut list_index = 0;
            while list_index < solars.count() {
                let object = solars.get(list_index);
                entries.push(SpatialPartitionEntry::new_entry_object_position_radius(
                    Some(object.clone() as Rc<dyn SpaceObject>),
                    object.get_position(),
                    object.common_simple_object().get_radius(),
                ));
                list_index += 1;
            }
            partition.build(&entries, entries.len() as u32);
        }

        self.started.set(true);

        let message = Rc::new_cyclic(|this| SystemLoadedMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            system: self.get_id(),
        });
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
    }
    pub fn shutdown(&self) {
        if !self.started.get() {
            return;
        }
        self.started.set(false);

        let message = Rc::new_cyclic(|this| SystemUnloadedMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            system: self.system().get_id(),
        });
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

        self.free_all();
    }
    pub fn create_solars(&self) {
        let mut count = 0;
        for object in crate::common::GameObjectBase::class_list(GameObjectClass::Solar) {
            let solar = ServerSolar::new();
            solar.attach_common_object(
                (object as Rc<dyn Any>)
                    .downcast::<Solar>()
                    .expect("The object is a solar."),
            );
            solar.connect(Some(self.rc()), None);
            solar.initialize_equipment();
            self.solars.borrow().clone().add_object(solar);
            count += 1;
        }

        if count == 0 {
            Log::warning("failed to find any solar objects");
        }
    }
    pub fn free_all(&self) {
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            Self::destruct_observer(observer);
        }
        self.observers.borrow_mut().clear();

        self.ships.borrow().clone().delete_all();
        self.loot.borrow().clone().delete_all();
        self.guided.borrow().clone().delete_all();
        self.bullets.borrow().clone().delete_all();
        self.mines.borrow().clone().delete_all();
        self.counter_measures.borrow().clone().delete_all();
        self.delete_dead();

        self.free_solars();
        self.free_asteroids();

        PhysicsSystem::shutdown(self.system().get_id());
    }
    pub fn free_solars(&self) {
        self.solars.borrow().clone().delete_all();

        let partition = self.solar_partition.borrow().clone();
        if let Some(partition) = partition {
            SpatialPartitionBase::<dyn SpaceObject>::free(Some(&partition));
            *self.solar_partition.borrow_mut() = None;
        }
    }
    pub fn free_asteroids(&self) {
        AsteroidFields::unload(self.system().get_id());
        CommonAsteroids::unload(self.system().get_id());
        self.asteroids.borrow().clone().delete_all();
    }
    pub fn enter(&self, client: ClientId) {
        if !self.started.get() {
            self.startup();
        }

        if client == ClientId::none() {
            return;
        }

        let module = ServerModule::current();
        let observer = Observer::new(client, module.players.get(client).network_quality.get());
        self.observers.borrow_mut().push(observer.clone());

        if !GameMode::is_single_player() {
            module.players.send_system_id(client, self.get_id());
            let vibe = module.players.get(client).get_reputation();

            let solars = self.solars.borrow().clone();
            let mut list_index = 0;
            while list_index < solars.count() {
                let object = solars.get(list_index);
                list_index += 1;
                let solar = Self::common_solar(&object);
                if let Some(solar) = solar.as_ref().filter(|solar| solar.dynamic.get()) {
                    let creation = SolarCreateInfo::new();
                    Self::fill_solar_info(&creation, solar);
                    creation.base.flagged.set(object.has_flag(client));
                    module.client().send_create_solar(client, &creation);
                } else {
                    let damage = DamageList::new();
                    damage.cause.set(DamageCause::State);
                    object.limit_damage(&damage, 1.0);
                    if !damage.damage_entries.borrow().is_empty() {
                        module
                            .client()
                            .send_damage_object(client, object.get_id(), &damage);
                    }
                }

                let Some(solar) = solar else {
                    continue;
                };

                let reputation = SetReputationPacket::new();
                reputation.vibe.set(solar.equipped_object_base().vibe.get());
                let mut attitude = reputation.attitude.get();
                ReputationVibe::attitude_towards(reputation.vibe.get(), vibe, &mut attitude);
                reputation.attitude.set(attitude);
                let mut affiliation = reputation.affiliation.get();
                ReputationVibe::get_affiliation(reputation.vibe.get(), &mut affiliation, false);
                reputation.affiliation.set(affiliation);
                module.client().send_set_reputation(client, &reputation);

                let mut walk = solar
                    .equipped_object_base()
                    .equip_manager
                    .equipment(EquipType::Gun, false);
                while walk.move_next() {
                    let equipment = walk.current();
                    if !equipment.is_functioning() {
                        continue;
                    }

                    let mut target: Option<Rc<dyn SimpleObject>> = None;
                    let mut sub_object = SubObjectIds::NONE;
                    (equipment.clone() as Rc<dyn Any>)
                        .downcast::<GunEquip>()
                        .expect("The equipment is a gun.")
                        .get_target(&mut target, &mut sub_object);
                    if let Some(target) = target {
                        let request = SetTargetRequest::new();
                        request.ship.set(solar.get_id());
                        request.slot.set(equipment.get_id());
                        request.target.set(target.get_id());
                        request.sub_object_id.set(sub_object);
                        module.client().send_set_target(client, &request);
                    }
                }

                let mut active: Vec<bool> = Vec::new();
                if solar.get_activate_state(&mut active) {
                    for index in 0..active.len() as u32 {
                        if active[index as usize] {
                            let packet = ActivateObjectPacket::new();
                            packet.id.set(solar.get_id());
                            packet.active.set(true);
                            packet.dock_point_or_ship.set(index);
                            module.client().send_activate_object(client, &packet);
                        }
                    }
                }
            }
        }

        let ships = self.ships.borrow().clone();
        if GameMode::is_single_player() {
            let creation = ShipCreateInfo::new();
            let mut list_index = 0;
            while list_index < ships.count() {
                let listed = ships.get(list_index);
                list_index += 1;
                creation.clear();
                Self::fill_ship_info(
                    &creation,
                    &Self::require_ship(&listed.common_simple_object()),
                );
                creation.base.flagged.set(listed.has_flag(client));
                observer.create_ship(&creation, &listed);
            }
        } else {
            let mut list_index = 0;
            while list_index < ships.count() {
                let listed = ships.get(list_index);
                list_index += 1;
                if !listed.is_dead() {
                    observer.add_object(listed);
                }
            }
        }

        let loot = self.loot.borrow().clone();
        let count = loot.count_of_type(ObjectTypeSet::all());
        if count == 0 {
            return;
        }

        if GameMode::is_single_player() {
            let items: Vec<Rc<CreateLootItem>> =
                Arrays::new_make(count as i32, &mut CreateLootItem::new);
            let mut objects: Vec<Rc<dyn ServerObject>> = Vec::new();
            let mut loot_index: u32 = 0;
            let mut list_index = 0;
            while list_index < loot.count() {
                let listed = loot.get(list_index);
                list_index += 1;
                Self::fill_loot_info(
                    &items[loot_index as usize],
                    &Self::require_loot(&listed.common_simple_object()),
                );
                items[loot_index as usize]
                    .flagged
                    .set(listed.has_flag(client));
                objects.push(listed);
                loot_index += 1;
            }

            let packet = CreateLootPacket::new();
            packet.owner_id.set(ObjectId::none());
            packet.kind.set(LootKind::Existing);
            *packet.items.borrow_mut() = items;
            packet.count.set(count as u8);
            observer.create_loot(&packet, &objects);
        } else {
            let mut list_index = 0;
            while list_index < loot.count() {
                let listed = loot.get(list_index);
                list_index += 1;
                if !listed.is_dead() {
                    observer.add_object(listed);
                }
            }
        }
    }
    pub fn remove_observer(&self, client: ClientId) {
        let mut index = 0;
        while index < self.observers.borrow().len() {
            let observer = self.observers.borrow()[index].clone();
            if observer.client == client {
                Self::destruct_observer(&observer);
                self.observers.borrow_mut().remove(index);
                break;
            }
            index += 1;
        }

        let ships = self.ships.borrow().clone();
        let mut list_index = 0;
        while list_index < ships.count() {
            let ship = ships.get(list_index);
            list_index += 1;
            if ship.common_simple_object().get_owner_player() == client && !ship.is_dead() {
                ship.object_destroyed(DestroyType::Vanish, ship.get_id());
            }
        }
    }
    pub fn leave(&self, client: ClientId, to_system: SystemId) {
        self.remove_observer(client);
        ServerModule::current().players.get(client).flush_visits();

        if to_system != SystemId::none() {
            let message = SystemExitMessage::new();
            message.client.set(client);
            message.system.set(self.get_id());
            message.to_system.set(to_system);
            Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        }

        self.shutdown_if_empty();
    }
    pub fn remove_client(&self, client: ClientId) {
        self.remove_observer(client);
        let module = ServerModule::current();
        module.players.get(client).flush_visits();

        if module.players.get(client).system.get() != SystemId::none() {
            module.players.get(client).system.set(SystemId::none());

            let message = SystemExitMessage::new();
            message.system.set(self.get_id());
            message.client.set(client);
            message.to_system.set(SystemId::none());
            Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        }

        self.shutdown_if_empty();
    }
    fn shutdown_if_empty(&self) {
        if ServerModule::current().system_lifetime.get() == SystemLifetime::UnloadWhenEmpty
            && self.observers.borrow().is_empty()
        {
            self.shutdown();
        }
    }
    pub fn get_known_players(&self, client: ClientId, players: &mut BTreeSet<ClientId>) {
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client == client {
                observer.get_known_players(players);
                return;
            }
        }
    }
    pub fn ship_group_changed(&self, ship: ObjectId) {
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.ship_group_changed(ship);
        }
    }
    pub fn remove_solar(&self, solar: &Rc<dyn ServerObject>) {
        if self.solars.borrow().clone().remove(solar) {
            let index = self.get_spatial(ObjectTypeSet::solars());
            if let Some(index) = index {
                index.remove(Some(&(solar.clone() as Rc<dyn SpaceObject>)));
            }

            self.dead.borrow_mut().push(solar.clone());
        }
    }
    pub fn create_loot(
        &self,
        owner: ObjectId,
        kind: LootKind,
        launches: &[Rc<LootLaunch>],
        count: u32,
    ) {
        let items: Vec<Rc<CreateLootItem>> =
            Arrays::new_make(count as i32, &mut CreateLootItem::new);
        let mut objects: Vec<Rc<dyn ServerObject>> = Vec::with_capacity(count as usize);

        for launch_index in 0..count {
            let launch = launches[launch_index as usize].clone();

            let object = ServerLoot::new();
            object.create_common_object(&(launch.crate_() as Rc<dyn ArchetypeRoot>));

            let cloot = Self::require_loot(&object.common_simple_object());
            let parameters = LootCreateParameters::new();
            parameters.base.id.set(launch.id.get());
            *parameters.base.object_database.borrow_mut() = Some(self.rc());
            parameters.base.hit_points.set(launch.hit_points.get());
            parameters.base.position.set(launch.position.get());
            parameters.base.owner_player.set(ClientId::none());
            parameters.base.orientation.set(launch.orientation.get());
            parameters.base.velocity.set(launch.velocity.get());
            parameters
                .base
                .angular_velocity
                .set(launch.angular_velocity.get());
            parameters.owner.set(owner);
            parameters.ids_name.set(launch.infocard.get());
            *parameters.contents.borrow_mut() = Some(launch.contents());
            parameters.units.set(launch.units.get());
            parameters
                .contents_hit_points
                .set(launch.contents_hit_points.get());
            parameters.can_ai_tractor.set(launch.can_ai_tractor.get());
            parameters.temporary.set(launch.temporary.get());
            cloot.initialize_create_parameters(&parameters);

            if launch.flagged_client.get() != ClientId::none() {
                object.set_flag(launch.flagged_client.get(), true);
            }

            object.connect(Some(self.rc()), None);
            self.loot.borrow().clone().add_object(object.clone());
            objects.push(object.clone());

            let message = LootCreatedMessage::new();
            message.id.set(parameters.base.id.get());
            message.owner.set(owner);
            message
                .good
                .set(GoodList::get_good_id(launch.contents().get_id()));
            message.units.set(launch.units.get());
            Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

            Self::fill_loot_info(&items[launch_index as usize], &cloot);
        }

        let packet = CreateLootPacket::new();
        packet.owner_id.set(owner);
        packet.kind.set(kind);
        *packet.items.borrow_mut() = items;
        packet.count.set(count as u8);
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.create_loot(&packet, &objects);
        }
    }
    pub fn launch_mine(&self, launch: &Rc<MineLaunch>) {
        let id_maker = IdMaker::get_instance();

        let mine = ServerMine::new();
        let archetype: Rc<dyn ArchetypeRoot> = launch.mine.clone();
        archetype.load();
        mine.create_common_object(&archetype);
        archetype.release();

        let parameters = ProjectileCreateParametersBase::new_rc();
        parameters.base.id.set(id_maker.allocate_object_id());
        if !parameters.base.id.get().is_valid() {
            Log::error("Failed to allocate valid ID for new mine.");
            mine.delete();
            return;
        }

        *parameters.base.object_database.borrow_mut() = Some(self.rc());
        parameters.base.owner_player.set(ClientId::none());
        parameters.base.position.set(launch.position.get());
        parameters.base.orientation.set(launch.orientation.get());
        parameters.base.velocity.set(launch.velocity.get());
        parameters
            .base
            .angular_velocity
            .set(RandomPoints::inside_sphere(launch.velocity.get().length()));
        parameters.owner.set(launch.owner_id.get());
        Self::require_common::<Mine>(&mine.common_simple_object()).initialize_create_parameters(
            &(parameters.clone() as Rc<dyn crate::common::ProjectileCreateParameters>),
        );

        mine.connect(Some(self.rc()), None);
        mine.start();
        self.mines.borrow().clone().add_object(mine.clone());

        let packet = CreateMinePacket::new();
        packet.id.set(parameters.base.id.get());
        packet.archetype_id.set(launch.mine.get_id());
        packet.position.set(parameters.base.position.get());
        packet
            .orientation
            .set(Quat::from_mat3(&parameters.base.orientation.get()));
        packet.velocity.set(parameters.base.velocity.get());
        packet
            .angular_velocity
            .set(parameters.base.angular_velocity.get());
        packet.owner_id.set(launch.owner_id.get());
        packet.launcher_id.set(launch.launcher_id.get());
        let mine: Rc<dyn ServerObject> = mine;
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.create_mine(&packet, &mine);
        }
    }
    pub fn explode_asteroid_mine(&self, explosion: &Rc<ExplodeAsteroidMinePacket>) {
        let packet = ExplodeAsteroidMinePacket::new();
        packet.asteroid_id.set(explosion.asteroid_id.get());
        packet.position.set(explosion.position.get());
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.explode_asteroid_mine(&packet);
        }
    }
    pub fn launch_countermeasure(&self, launch: &Rc<CounterMeasureLaunch>) {
        let id_maker = IdMaker::get_instance();

        let counter_measure = ServerCounterMeasure::new();
        let archetype: Rc<dyn ArchetypeRoot> = launch.counter_measure.clone();
        archetype.load();
        counter_measure.create_common_object(&archetype);
        archetype.release();

        let parameters = ProjectileCreateParametersBase::new_rc();
        parameters.base.id.set(id_maker.allocate_object_id());
        if !parameters.base.id.get().is_valid() {
            Log::error("Failed to allocate valid ID for new mine.");
            counter_measure.delete();
            return;
        }

        *parameters.base.object_database.borrow_mut() = Some(self.rc());
        parameters.base.owner_player.set(ClientId::none());
        parameters.base.position.set(launch.position.get());
        parameters.base.orientation.set(launch.orientation.get());
        parameters.base.velocity.set(launch.velocity.get());
        parameters
            .base
            .angular_velocity
            .set(RandomPoints::inside_sphere(launch.velocity.get().length()));
        parameters.owner.set(launch.owner_id.get());
        Self::require_common::<CounterMeasure>(&counter_measure.common_simple_object())
            .initialize_create_parameters(
                &(parameters.clone() as Rc<dyn crate::common::ProjectileCreateParameters>),
            );

        counter_measure.connect(Some(self.rc()), None);
        counter_measure.start();
        self.counter_measures
            .borrow()
            .clone()
            .add_object(counter_measure.clone());

        let packet = CreateMinePacket::new();
        packet.id.set(parameters.base.id.get());
        packet.archetype_id.set(launch.counter_measure.get_id());
        packet.position.set(parameters.base.position.get());
        packet
            .orientation
            .set(Quat::from_mat3(&parameters.base.orientation.get()));
        packet.velocity.set(parameters.base.velocity.get());
        packet
            .angular_velocity
            .set(parameters.base.angular_velocity.get());
        packet.owner_id.set(launch.owner_id.get());
        packet.launcher_id.set(launch.launcher_id.get());
        let counter_measure: Rc<dyn ServerObject> = counter_measure;
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.create_countermeasure(&packet, &counter_measure);
        }
    }
    pub fn launch_munition(&self, launch: &Rc<MunitionLaunch>) {
        let id_maker = IdMaker::get_instance();

        let id = id_maker.allocate_object_id();
        if id == ObjectId::none() {
            Log::error("Failed to allocate valid, dynamic ID for guided object.");
            return;
        }

        let target = self.find(launch.target_id.get());

        let guided = ServerGuided::new();
        let archetype: Rc<dyn ArchetypeRoot> = launch.munition.clone();
        archetype.load();
        guided.create_common_object(&archetype);
        archetype.release();

        let parameters = GuidedCreateParameters::new();
        parameters.base.base.id.set(id);
        *parameters.base.base.object_database.borrow_mut() = Some(self.rc());
        parameters.base.base.position.set(launch.position.get());
        parameters.base.base.owner_player.set(ClientId::none());
        parameters
            .base
            .base
            .orientation
            .set(launch.orientation.get());
        parameters.base.base.velocity.set(launch.velocity.get());
        parameters.base.owner.set(launch.owner_id.get());
        parameters.sub_target.set(launch.target_sub_object.get());
        *parameters.target.borrow_mut() =
            target.clone().map(|target| target as Rc<dyn SpaceObject>);
        Self::require_common::<Guided>(&guided.common_simple_object())
            .initialize_create_parameters_2(&parameters);

        self.guided.borrow().clone().add_object(guided.clone());
        guided.connect(Some(self.rc()), None);
        guided.start();

        let objects: Vec<Rc<dyn ServerObject>> = vec![guided];

        let packet = CreateGuidedPacket::new();
        packet.archetype_id.set(launch.munition.get_id());
        packet.id.set(parameters.base.base.id.get());
        packet.position.set(parameters.base.base.position.get());
        packet
            .orientation
            .set(Quat::from_mat3(&parameters.base.base.orientation.get()));
        packet.owner_id.set(launch.owner_id.get());
        packet.target_sub_object.set(launch.target_sub_object.get());
        packet.target_id.set(launch.target_id.get());
        packet.launcher_id.set(launch.launcher_id.get());
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.create_guided(&packet, &objects);
        }

        if let Some(target) = target.filter(|target| !target.is_dead()) {
            let eqobj = Self::as_equipped_object(Some(&target));
            let behavior = eqobj.and_then(|eqobj| eqobj.get_behavior_interface());
            if let Some(behavior) = behavior {
                let missile = MissileEvent::new();
                missile.missile.set(id);

                behavior.receive(&(missile as Rc<dyn crate::common::BehaviorEvent>));
            }
        }
    }
    pub fn launch_projectiles(&self, launch: &Rc<ProjectileLaunch>) {
        let bullet = ServerBullet::new();
        let archetype: Rc<dyn ArchetypeRoot> = launch.munition.clone();
        archetype.load();
        bullet.create_common_object(&archetype);
        archetype.release();

        let parameters = ProjectileCreateParametersBase::new_rc();
        parameters.owner.set(launch.owner_id.get());
        parameters.base.position.set(launch.position.get());
        *parameters.base.object_database.borrow_mut() = Some(self.rc());
        parameters.base.orientation.set(launch.orientation.get());
        parameters.base.velocity.set(launch.velocity.get());
        Self::require_common::<Beam>(&bullet.common_simple_object()).initialize_create_parameters(
            &(parameters as Rc<dyn crate::common::ProjectileCreateParameters>),
        );

        bullet.connect(Some(self.rc()), None);
        self.bullets.borrow().clone().add_object(bullet);
    }
    pub fn create_asteroid(&self, id: ObjectId) -> Rc<dyn ServerObject> {
        let asteroid = AsteroidFieldsAsteroid::new();
        asteroid.link_common_object(id);
        asteroid.connect(Some(self.rc()), None);
        self.asteroids.borrow().clone().add_object(asteroid.clone());

        asteroid
    }
    pub fn create_asteroid_mine(&self, id: ObjectId) -> Rc<dyn ServerObject> {
        let mine = AsteroidFieldsAsteroidMine::new();
        mine.link_common_object(id);
        mine.connect(Some(self.rc()), None);
        self.asteroids.borrow().clone().add_object(mine.clone());

        mine
    }
    pub fn read_solar(&self, ini: &mut IniReader) {
        let parameters = SolarCreateParameters::new();
        let mut archetype: Option<Rc<ArchetypeSolar>> = None;
        Solar::read_object(ini, &mut archetype, &parameters);
        *parameters.base.base.object_database.borrow_mut() = Some(self.rc());
        let Some(archetype) = archetype else {
            return;
        };

        archetype.load();
        let solar = ServerSolar::new();
        solar.create_common_object(&(archetype.clone() as Rc<dyn ArchetypeRoot>));
        Self::require_common::<Solar>(&solar.common_simple_object())
            .initialize_create_parameters_2(&parameters);
        self.solars.borrow().clone().add_object(solar.clone());
        archetype.release();
        solar.connect(Some(self.rc()), None);
        solar.initialize_equipment();
    }
    pub fn create_solar(&self, solar_info: &Rc<NewSolarInfo>) -> Rc<ServerSolar> {
        let solar = ServerSolar::new();
        let archetype: Rc<dyn ArchetypeRoot> =
            Archetype::require_solar(solar_info.info.base.archetype_id.get());
        archetype.load();
        solar.create_common_object(&archetype);
        archetype.release();

        let csolar = Self::require_common::<Solar>(&solar.common_simple_object());
        let parameters = SolarCreateParameters::new();
        let info = &solar_info.info;
        parameters.base.base.id.set(info.base.id.get());
        *parameters.base.base.object_database.borrow_mut() = Some(self.rc());
        parameters
            .base
            .base
            .hit_points
            .set(info.base.hit_points.get() as f32);
        parameters.base.base.position.set(info.base.position.get());
        parameters.base.base.owner_player.set(ClientId::none());
        parameters
            .base
            .base
            .orientation
            .set(mat3_from_quat(info.base.orientation.get()));
        parameters.visit.set(solar_info.visit.get());
        parameters.base.base_2.set(info.base.base_2.get());
        parameters.dock_base.set(info.base.base_2.get());
        parameters.base.vibe.set(info.base.vibe.get());
        parameters.base.voice_id.set(info.base.voice_id.get());
        *parameters.base.costume.borrow_mut() = info.base.costume.borrow().clone();
        if info.base.loadout.get() != 0 {
            parameters
                .base
                .equipment
                .copy_from(&Self::require_loadout(info.base.loadout.get()).equipment);
        }
        parameters.base.equipment.append(&info.base.equipment);
        parameters.base.collision_groups.borrow_mut().clear();
        parameters
            .base
            .collision_groups
            .borrow_mut()
            .extend(info.base.collision_groups.borrow().iter().cloned());
        parameters.nickname.set(solar_info.nickname.get());
        parameters.destructible.set(true);
        parameters.dynamic.set(info.dynamic.get());
        csolar.initialize_create_parameters_2(&parameters);

        if solar_info.flagged_client.get() != ClientId::none() {
            solar.set_flag(solar_info.flagged_client.get(), true);
        }

        solar.connect(Some(self.rc()), None);
        solar.initialize_equipment();
        self.solars.borrow().clone().add_object(solar.clone());

        let index = self.get_spatial(ObjectTypeSet::solars());
        if let Some(index) = index {
            index.add(&SpatialPartitionEntry::new_entry_object_position_radius(
                Some(solar.clone() as Rc<dyn SpaceObject>),
                solar.get_position(),
                csolar.engine_object_base().radius.get(),
            ));
        }

        csolar.enable_collisions(true);

        let module = ServerModule::current();
        let object: Rc<dyn ServerObject> = solar.clone();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            info.base.flagged.set(solar.has_flag(observer.client));
            info.observer_reputation
                .set(module.players.get(observer.client).reputation_id.get());
            observer.create_solar(info, Some(&object));
        }
        solar
    }
    pub fn create_ship(&self, new_ship: &Rc<NewShipInfo>) -> Rc<ServerShip> {
        let ship = ServerShip::new();
        let creation = ShipCreateInfo::duplicate(&new_ship.info);
        let cship: Rc<Ship>;

        let module = ServerModule::current();
        if creation.owner_player.get() != ClientId::none() && GameMode::is_single_player() {
            ship.link_common_object(new_ship.info.base.id.get());
            cship = ship.common_ship();
        } else {
            let archetype: Rc<dyn ArchetypeRoot> =
                Archetype::require_ship(creation.base.archetype_id.get());
            archetype.load();
            ship.create_common_object(&archetype);
            archetype.release();
            cship = ship.common_ship();

            let parameters = ShipCreateParameters::new();
            parameters.base.base.id.set(creation.base.id.get());
            *parameters.base.base.object_database.borrow_mut() = Some(self.rc());
            parameters
                .base
                .base
                .owner_player
                .set(creation.owner_player.get());
            parameters
                .base
                .base
                .hit_points
                .set(creation.base.hit_points.get() as f32);
            parameters
                .base
                .base
                .position
                .set(creation.base.position.get());
            parameters
                .base
                .base
                .orientation
                .set(mat3_from_quat(creation.base.orientation.get()));
            parameters.base.base.velocity.set(creation.velocity.get());
            parameters
                .base
                .base
                .angular_velocity
                .set(creation.angular_velocity.get());
            parameters
                .using_tradelane
                .set(creation.using_tradelane.get());
            parameters.base.vibe.set(creation.base.vibe.get());
            parameters.rank.set(creation.rank.get());
            parameters.base.voice_id.set(creation.base.voice_id.get());
            *parameters.base.costume.borrow_mut() = creation.base.costume.borrow().clone();
            if creation.base.loadout.get() != 0 {
                parameters
                    .base
                    .equipment
                    .copy_from(&Self::require_loadout(creation.base.loadout.get()).equipment);
            }
            parameters.base.equipment.append(&creation.base.equipment);
            parameters.base.collision_groups.borrow_mut().clear();
            parameters
                .base
                .collision_groups
                .borrow_mut()
                .extend(creation.base.collision_groups.borrow().iter().cloned());
            parameters.base.base_2.set(creation.base.base_2.get());
            cship.initialize_create_parameters_2(&parameters);

            if creation.owner_player.get() != ClientId::none() {
                let group = module
                    .players
                    .get(creation.owner_player.get())
                    .group
                    .borrow()
                    .clone();
                if let Some(group) = group {
                    cship.player_group_id.set(group.get_id());
                }
            }
        }

        if new_ship.flagged_client.get() != ClientId::none() {
            ship.set_flag(new_ship.flagged_client.get(), true);
        }

        ship.connect(Some(self.rc()), None);
        ship.initialize_equipment_ids(&new_ship.equipment_id_maker);
        self.ships.borrow().clone().add_object(ship.clone());

        if !GameMode::is_single_player() || creation.owner_player.get() != ClientId::none() {
            cship.enable_collisions(true);
        }

        let object: Rc<dyn ServerObject> = ship.clone();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != creation.owner_player.get() {
                creation.base.flagged.set(ship.has_flag(observer.client));
                observer.create_ship(&creation, &object);
            }
        }
        ship
    }
    pub fn object_destroyed(&self, object: &Rc<dyn ServerObject>, r#type: DestroyType) {
        let client = object.common_simple_object().get_owner_player();
        if client != ClientId::none() {
            let id = object.get_id();
            let module = ServerModule::current();
            if module.players.is_logged_in_ship_owner(client, id) {
                let player = module.players.get(client);
                player.terminate_trade();
                player.stop_trade_request(true);
                if r#type == DestroyType::Fuse {
                    player.set_hull_status(0.0, false);
                }
                player.ship.set(ObjectId::none());

                let message = ShipDestroyedMessage::new();
                message.client.set(client);
                message.system.set(player.system.get());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
            }
        }

        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.destroy_object(object, r#type);
        }
    }
    pub fn explosion(&self, event: &Rc<ExplosionDamageEvent>) {
        let attacker = self.find(event.attacker_id.get());
        let mut collisions: Vec<Option<Rc<dyn GameObject>>> = vec![None; 60];
        let count = PhysicsSystem::find_sphere_collisions(
            self.get_id(),
            event.position.get(),
            event.explosion.radius.get(),
            &mut collisions,
        );

        let mut objects: Vec<Option<Rc<dyn GameObject>>> =
            Vec::with_capacity(count.max(0) as usize);
        for collision_index in 0..count {
            let collision = collisions[collision_index as usize]
                .clone()
                .expect("The collision has an object.");
            if event.collision_group.get() == liberty_physics::world::CollisionGroup::NONE
                || event.collision_group.get() != PhysicsSystem::get_collision_group(&collision)
            {
                objects.push(Hierarchy::get_root(&collision));
            }
        }

        let module = ServerModule::current();
        if event.explosion.hull_damage.get() > 0.0 || event.explosion.energy_damage.get() > 0.0 {
            let mut damaged: IndexSet<ObjectId> = IndexSet::new();
            for collision in &objects {
                let Some(simple) = collision.as_ref().and_then(Self::as_simple_object) else {
                    continue;
                };

                let id = simple.get_id();
                if id == event.source_id.get() || !damaged.insert(id) {
                    continue;
                }

                let Some(object) = self.find(id).filter(|object| !object.is_dead()) else {
                    continue;
                };
                if !module.allow_pvp.get()
                    && attacker
                        .as_ref()
                        .is_some_and(|attacker| attacker.is_player())
                    && object.is_player()
                {
                    continue;
                }

                let damage = DamageList::new();
                damage.cause.set(event.cause.get());
                damage.inflictor_id.set(event.attacker_id.get());
                if let Some(attacker) = &attacker {
                    damage
                        .inflictor_owner_player
                        .set(attacker.common_simple_object().get_owner_player());
                }
                object.process_explosion_damage(event, &damage);
                object.apply_damage_list(&damage);
            }
        }

        if event.explosion.impulse.get() != 0.0 {
            for collision in &objects {
                let Some(simple) = collision.as_ref().and_then(Self::as_simple_object) else {
                    continue;
                };
                if simple.get_owner_player() != ClientId::none() {
                    continue;
                }

                let mut direction = simple.get_center_of_mass() - event.position.get();
                let length_squared = direction.length_squared();
                if length_squared != 0.0 {
                    direction *= 1.0 / length_squared.sqrt();
                } else {
                    direction = RandomPoints::on_unit_sphere();
                }
                direction *= event.explosion.impulse.get();

                if simple.game_object_base().physical.borrow().is_some() {
                    PhysicsSystem::add_impulse_at_point(
                        &(simple.clone() as Rc<dyn GameObject>),
                        direction,
                        event.position.get(),
                    );
                }
            }
        }
    }
    pub fn damage_applied(&self, object: &Rc<dyn ServerObject>, damage: &Rc<DamageList>) {
        if damage.damage_entries.borrow().is_empty() {
            return;
        }

        let id = object.get_id();
        let client = object.common_simple_object().get_owner_player();
        let eqobj = Self::as_equipped_object(Some(object));
        let module = ServerModule::current();
        if let Some(eqobj) = eqobj
            .as_ref()
            .filter(|_| module.players.is_logged_in_ship_owner(client, id))
        {
            let player = module.players.get(client);
            let entries = damage.damage_entries.borrow().clone();
            for entry in entries {
                if SubObjectIds::is_equipment_id(entry.sub_object_id) {
                    if entry.fate == DamageEntrySubObjectFate::Alive {
                        let equipment = eqobj
                            .equipped_object_base()
                            .equip_manager
                            .find_by_id(entry.sub_object_id);
                        if let Some(equipment) = equipment
                            && equipment.get_equipment_item(&self.damaged_item)
                        {
                            let hardpoint = self.damaged_item.hardpoint.borrow().clone();
                            player.modify_item(
                                self.damaged_item.id.get(),
                                &hardpoint,
                                self.damaged_item.count.get(),
                                self.damaged_item.status.get(),
                                self.damaged_item.equipped.get(),
                            );
                        }
                    } else {
                        player.remove_item(entry.sub_object_id, -1, false);
                    }
                } else if SubObjectIds::is_collision_group_id(entry.sub_object_id) {
                    let group = eqobj
                        .equipped_object_base()
                        .collision_group_manager
                        .find_by_id(entry.sub_object_id);
                    if let Some(group) = group {
                        player.set_group_health(entry.sub_object_id, group.get_relative_health());
                    }
                } else if entry.sub_object_id == SubObjectIds::ROOT {
                    player.set_hull_status(eqobj.get_relative_health(), false);
                }
            }
        }

        let destroyed = DamageList::new();
        if Self::common_solar(object).is_some() {
            let entries = damage.damage_entries.borrow().clone();
            for entry in entries {
                if entry.fate != DamageEntrySubObjectFate::Alive {
                    destroyed.damage_entries.borrow_mut().push(entry);
                }
            }
        }

        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.damage_object(object.get_id(), damage, &destroyed);
        }
    }
    pub fn update_object(&self, update_info: &Rc<ObjectUpdateInfo>, client: ClientId) {
        let ships = self.ships.borrow().clone();
        let mut list_index = 0;
        while list_index < ships.count() {
            let listed = ships.get(list_index);
            list_index += 1;
            let simple = listed.common_simple_object();
            if simple.get_id() != update_info.object_id.get() {
                continue;
            }

            PhysicsSystem::update_remote_control(
                &simple,
                update_info.position.get(),
                update_info.direction.get(),
                update_info.timestamp.get(),
            );

            let update = SimpleObjectUpdateInfo::new();
            update.timestamp.set(update_info.timestamp.get() as f32);
            update.state.set(update_info.state.get());
            update.object_id.set(update_info.object_id.get());
            update.direction.set(update_info.direction.get());
            update.position.set(update_info.position.get());
            update.throttle.set(update_info.throttle.get());
            let observers = self.observers.borrow().clone();
            for observer in &observers {
                if observer.client != client {
                    observer.update_object(&update);
                }
            }
            return;
        }
    }
    pub fn find_objects(
        &self,
        ids: &mut [ObjectId],
        max_ids: u32,
        position: Vec3,
        radius: f32,
        types: ObjectTypeSet,
    ) -> u32 {
        let mut count: u32 = 0;
        if types.overlaps(ObjectTypeSet::ships()) {
            count = self
                .ships
                .borrow()
                .clone()
                .find_span_u32_vector_f32_object_type_set(ids, max_ids, position, radius, types);
        }

        if !types.overlaps(ObjectTypeSet::solars()) {
            return count;
        }

        if radius <= 0.0 {
            count += self
                .solars
                .borrow()
                .clone()
                .find_span_u32_vector_f32_object_type_set(
                    &mut ids[count as usize..],
                    max_ids - count,
                    position,
                    radius,
                    types,
                );
            return count;
        }

        let index = self.get_spatial(ObjectTypeSet::solars());
        if let Some(index) = index {
            let sphere = GeometrySphere::new_sphere_center_sphere_radius(position, radius);
            let result: Rc<SpatialPartitionQueryResult<dyn SpaceObject>> =
                SpatialPartitionQueryResult::new();
            index.query(sphere, &result);
            let mut result_index: u32 = 0;
            while result_index < result.count.get() && count < max_ids {
                let object = result.require(result_index);
                let mut r#type = ObjectType::None;
                if object.query_object_type(&mut r#type) == ObjectResult::Ok
                    && types.contains(r#type)
                {
                    ids[count as usize] = object.get_id();
                    count += 1;
                }
                result_index += 1;
            }
        }
        count
    }
    pub fn update(&self, mut delta: f32) {
        let total = delta as f64;
        let mut elapsed = 0.0f64;
        if !GameMode::is_single_player() && delta > Self::MAX_STEP {
            delta = Self::MAX_STEP;
        }

        let module = ServerModule::current();
        let result: Rc<SpatialPartitionQueryResult<dyn SpaceObject>> =
            SpatialPartitionQueryResult::new();
        while elapsed < total {
            elapsed += delta as f64;

            let ships = self.ships.borrow().clone();
            self.update_list(&ships, delta);
            let guided = self.guided.borrow().clone();
            self.update_list(&guided, delta);

            let index = self.get_spatial(ObjectTypeSet::solars());
            if let Some(index) = index {
                result.count.set(0);
                let observers = self.observers.borrow().clone();
                for observer in &observers {
                    let ship = ServerSpace::find_game_object(
                        module.players.get(observer.client).ship.get(),
                    );
                    if let Some(ship) = ship {
                        index.query(
                            GeometrySphere::new_sphere_center_sphere_radius(
                                ship.get_position(),
                                Self::ACTIVE_RANGE,
                            ),
                            &result,
                        );
                    }
                }

                let active = self.active.borrow().clone();
                for object in active {
                    result.add(Some(&(object as Rc<dyn SpaceObject>)));
                }

                if result.count.get() > 1 {
                    let count = Self::remove_duplicates(
                        &mut result.objects.borrow_mut(),
                        result.count.get(),
                    );
                    result.count.set(count);
                }

                let mut result_index: u32 = 0;
                while result_index < result.count.get() {
                    Self::server_object_of(result.require(result_index))
                        .expect("The solar is a server object.")
                        .update(delta);
                    result_index += 1;
                }
            }

            let loot = self.loot.borrow().clone();
            self.update_list(&loot, delta);
            let bullets = self.bullets.borrow().clone();
            self.update_list(&bullets, delta);
            let mines = self.mines.borrow().clone();
            self.update_list(&mines, delta);
            let counter_measures = self.counter_measures.borrow().clone();
            self.update_list(&counter_measures, delta);
            CommonAsteroids::update(&(self.rc() as Rc<dyn SpaceObjectDatabase>), delta);
            AsteroidFields::update(&self.rc());
            let asteroids = self.asteroids.borrow().clone();
            self.update_list(&asteroids, delta);

            self.delete_dead();

            if !self.pending_docks.borrow().is_empty() {
                let mut leaving: Vec<ClientId> = Vec::new();
                let mut dock = 0;
                while dock < self.pending_docks.borrow().len() {
                    let docking = self.pending_docks.borrow()[dock].clone();
                    dock += 1;
                    let Some(object) = docking.object.get() else {
                        continue;
                    };
                    let host = docking.host.get();
                    let mut host_id = ObjectId::none();
                    if let Some(host) = &host
                        && Self::server_equipped_object_of(host.clone())
                            .expect("The host is an equipped object.")
                            .common_equipped_object()
                            .equipped_object_base()
                            .base_2
                            .get()
                            == BaseId::none()
                    {
                        host_id = host.get_id();
                    }

                    let message = DockedMessage::new();
                    message.ship.set(object.get_id());
                    message.target.set(docking.target.get());
                    message.host.set(host_id);
                    message.landed.set(docking.lands.get());
                    if docking.lands.get() {
                        let observers = self.observers.borrow().clone();
                        for observer in &observers {
                            observer.land(object.get_id(), host_id, docking.target.get());
                        }
                        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

                        let client = object.common_simple_object().get_owner_player();
                        if client == ClientId::none() {
                            object.object_destroyed(DestroyType::Vanish, ObjectId::none());
                        } else {
                            leaving.push(client);
                        }
                    } else {
                        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
                    }
                }

                for client in leaving {
                    self.leave(client, SystemId::none());
                }
                let pending_docks = self.pending_docks.borrow().clone();
                for docking in &pending_docks {
                    docking.delete();
                }
                self.pending_docks.borrow_mut().clear();
            }

            if !GameMode::is_single_player() && !self.observers.borrow().is_empty() {
                let bullets = self.bullets.borrow().clone();
                let mut list_index = 0;
                while list_index < bullets.count() {
                    let listed = bullets.get(list_index);
                    list_index += 1;
                    Self::require_common::<Beam>(&listed.common_simple_object()).r#move(delta);
                }

                PhysicsSystem::update(self.system().get_id(), delta);
                self.process_collisions();
            }

            if total - elapsed < delta as f64 {
                delta = (total - elapsed) as f32;
            }
        }

        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.update(total);
        }
        #[cfg(feature = "testing")]
        crate::TestServer::stream_truth(self);

        let Some(changed) = crate::common::Reputation::get_changed_affiliation_client_map() else {
            return;
        };

        for client in changed.keys().copied() {
            let ship = module.players.get(client).ship.get();
            let mut affiliation = ReputationGroupId::none();
            let vibe = module.players.get(client).reputation_id.get();
            ReputationVibe::get_affiliation(vibe, &mut affiliation, false);

            if ship != ObjectId::none() {
                let object = ServerSpace::find_game_object(ship);
                let observers = self.observers.borrow().clone();
                for observer in &observers {
                    if observer.knows_object(object.as_ref()) {
                        module
                            .client()
                            .send_ship_affiliation(observer.client, ship, affiliation);
                    }
                }
            } else {
                module
                    .client()
                    .send_ship_affiliation(client, ObjectId::none(), affiliation);
            }
        }
        crate::common::Reputation::with_changed_affiliations(|changed| {
            changed.borrow_mut().clear()
        });
    }
    pub fn add_active(&self, object: &Rc<dyn ServerObject>) {
        if object.get_object_type().is_solar() {
            self.active.borrow_mut().push(object.clone());
        }
    }
    pub fn remove_active(&self, object: &Rc<dyn ServerObject>) {
        let index = self
            .active
            .borrow()
            .iter()
            .position(|active| Rc::ptr_eq(active, object));
        if let Some(index) = index {
            self.active.borrow_mut().remove(index);
        }
    }
    pub fn find_solar(&self, nickname: u32) -> Option<Rc<dyn ServerObject>> {
        self.solars.borrow().clone().find_match(&mut |solar| {
            Self::require_common::<Solar>(&solar.common_simple_object())
                .nickname
                .get()
                == nickname
        })
    }
    pub fn find(&self, id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        if !id.is_valid() {
            return None;
        }

        if id.is_static() {
            for list in [
                self.solars.borrow().clone(),
                self.asteroids.borrow().clone(),
            ] {
                let found = list.find(id);
                if found.is_some() {
                    return found;
                }
            }
        } else {
            for list in [
                self.ships.borrow().clone(),
                self.loot.borrow().clone(),
                self.guided.borrow().clone(),
                self.mines.borrow().clone(),
                self.counter_measures.borrow().clone(),
            ] {
                let found = list.find(id);
                if found.is_some() {
                    return found;
                }
            }
        }
        None
    }
    pub fn find_types(&self, id: ObjectId, types: ObjectTypeSet) -> Option<Rc<dyn ServerObject>> {
        if !id.is_valid() {
            return None;
        }

        if types == ObjectTypeSet::all() {
            return self.find(id);
        }

        let list = if types.overlaps(ObjectTypeSet::ships()) {
            self.ships.borrow().clone()
        } else if types.contains(ObjectType::Loot) {
            self.loot.borrow().clone()
        } else if types.overlaps(ObjectTypeSet::solars()) {
            self.solars.borrow().clone()
        } else if types.contains(ObjectType::Mine) {
            self.mines.borrow().clone()
        } else if types.contains(ObjectType::Guided) {
            self.guided.borrow().clone()
        } else if types.contains(ObjectType::Countermeasure) {
            self.counter_measures.borrow().clone()
        } else if types.overlaps(ObjectTypeSet::asteroids()) {
            self.asteroids.borrow().clone()
        } else {
            return None;
        };

        list.find(id)
    }
    pub fn jump_out(&self, object: &Rc<dyn ServerObject>, gate: &Rc<dyn ServerEquippedObject>) {
        let ship = (object.clone() as Rc<dyn Any>)
            .downcast::<ServerShip>()
            .expect("The object is a ship.");
        if ship.jump_gate.get() != ObjectId::none() {
            return;
        }

        let ships = self.ships.borrow().clone();
        let mut list_index = 0;
        while list_index < ships.count() {
            let listed = ships.get(list_index);
            list_index += 1;
            if listed.common_simple_object().get_owner_player() != ClientId::none() {
                continue;
            }

            let behavior =
                Self::require_ship(&listed.common_simple_object()).get_behavior_interface();
            if let Some(behavior) = behavior {
                let gone = ObjectGoneEvent::new();
                gone.ship.set(object.get_id());
                gone.gate.set(gate.get_id());
                let mut gate_type = gone.gate_type.get();
                gate.query_object_type(&mut gate_type);
                gone.gate_type.set(gate_type);

                behavior.receive(&(gone as Rc<dyn crate::common::BehaviorEvent>));
            }
        }

        let jump_out = JumpOutMessage::new();
        jump_out.ship.set(object.get_id());
        jump_out.gate.set(gate.get_id());
        jump_out.system.set(self.system().get_id());
        Controllers::send_to_all(&(jump_out as Rc<dyn ControllerMessage>));

        let observers = self.observers.borrow().clone();
        for observer in &observers {
            observer.switch_out(object.get_id(), gate.get_id());
        }

        ship.jump_gate.set(gate.get_id());

        let gate_or_hole = matches!(
            gate.get_object_type(),
            ObjectType::JumpGate | ObjectType::JumpHole
        );
        if object.common_simple_object().get_owner_player() == ClientId::none() {
            if GameMode::is_single_player() {
                Self::require_ship(&object.common_simple_object())
                    .launch_clear
                    .set(false);
            } else {
                Self::require_ship(&object.common_simple_object()).enable_collisions(false);
                ship.jump_timer.set(if gate_or_hole {
                    Self::JUMP_TIME
                } else {
                    Self::NO_JUMP_TIME
                });
            }
        } else if gate_or_hole {
            let invulnerability = Invulnerability {
                id: InvincibilityReason::Docking,
                invulnerable: true,
                player_proof: true,
                max_hit_points_loss: 0.0,
            };
            object.set_invulnerability(invulnerability);
        }
    }
    pub fn jump_in(
        &self,
        ship: &Rc<dyn ServerObject>,
        gate: Option<&Rc<dyn ServerObject>>,
        position: Vec3,
        orientation: Mat3,
    ) {
        let mut r#type = ObjectType::None;
        if let Some(gate) = gate {
            r#type = gate.get_object_type();
        }

        if ship.common_simple_object().get_owner_player() == ClientId::none() {
            if matches!(r#type, ObjectType::JumpGate | ObjectType::JumpHole) {
                Self::require_ship(&ship.common_simple_object()).jump_in(
                    Some(&(ship.clone() as Rc<dyn SpaceObject>)),
                    position,
                    orientation,
                    0.5,
                );
            } else if r#type == ObjectType::AirlockGate {
                Self::require_ship(&ship.common_simple_object()).airlock_in(position, orientation);
            }
        }

        let packet = SystemSwitchInPacket::new();
        packet.ship.set(ship.get_id());
        packet.gate_type.set(r#type);
        packet.position.set(position);
        packet.orientation.set(Quat::from_mat3(&orientation));
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.knows_object(Some(ship)) {
                module
                    .client()
                    .send_system_switch_in(observer.client, &packet);
            }
        }
    }
    pub fn find_docking(&self, objects: &mut Vec<Rc<dyn SpaceObject>>, base: BaseId) {
        let solars = self.solars.borrow().clone();
        let mut list_index = 0;
        while list_index < solars.count() {
            let object = solars.get(list_index);
            list_index += 1;
            let solar = Self::require_common::<Solar>(&object.common_simple_object());
            let dock_target = solar.equipped_object_base().dock_target.get();
            if dock_target != BaseId::none() {
                if base == BaseId::none() || dock_target == base {
                    objects.push(object);
                }
            } else if solar.is_system_gate() && base == BaseId::none() {
                objects.push(object);
            }
        }

        let ships = self.ships.borrow().clone();
        let mut list_index = 0;
        while list_index < ships.count() {
            let object = ships.get(list_index);
            list_index += 1;
            let eqobj = Self::equipped_object_of(object.common_simple_object())
                .expect("The object is an equipped object.");
            let dock_target = eqobj.equipped_object_base().dock_target.get();
            if dock_target != BaseId::none() && (base == BaseId::none() || dock_target == base) {
                objects.push(object);
            }
        }
    }
    pub fn launch(
        &self,
        ship: &Rc<dyn ServerObject>,
        from: &Rc<dyn ServerEquippedObject>,
        dock: i32,
    ) {
        if ship.common_simple_object().get_owner_player() != ClientId::none() {
            Log::error("StarSystem.Launch called on a player!");
            return;
        }

        Self::require_ship(&ship.common_simple_object()).launch(
            Some(&(ship.clone() as Rc<dyn SpaceObject>)),
            &from.common_equipped_object(),
            dock,
        );
        (ship.clone() as Rc<dyn Any>)
            .downcast::<ServerShip>()
            .expect("The object is a ship.")
            .set_launch_invulnerable();
    }
    pub fn remove_object(&self, id: ObjectId) {
        let ships = self.ships.borrow().clone();
        let mut list_index = 0;
        while list_index < ships.count() {
            let listed = ships.get(list_index);
            list_index += 1;
            listed.notify_behavior(id);
        }

        let solars = self.solars.borrow().clone();
        let mut list_index = 0;
        while list_index < solars.count() {
            let listed = solars.get(list_index);
            list_index += 1;
            listed.notify_behavior(id);
        }
    }
    pub fn remove_ship(
        &self,
        ship: &Rc<dyn ServerObject>,
        parameters: Option<&Rc<PhysicsSystemCreateParameters>>,
    ) {
        let client = ship.common_simple_object().get_owner_player();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != client {
                observer.destroy_object(ship, DestroyType::Vanish);
            }
        }

        self.ships.borrow().clone().remove(ship);

        ship.disconnect(parameters);
    }
    pub fn add_ship(
        &self,
        ship: &Rc<dyn ServerObject>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
        position: Vec3,
        orientation: Mat3,
    ) {
        parameters.system.set(self.get_id());

        let common_object = ship.common_simple_object();
        let mut transform = common_object.engine_object_base().transform.get();
        transform.translation = position;
        common_object.engine_object_base().transform.set(transform);
        let mut transform = common_object.engine_object_base().transform.get();
        transform.matrix3 = orientation;
        common_object.engine_object_base().transform.set(transform);
        let instance = common_object.engine_object_base().instance.borrow().clone();
        if let Some(instance) = instance {
            instance.update_joints();
        }

        ship.connect(Some(self.rc()), Some(parameters));
        self.ships.borrow().clone().add_object(ship.clone());

        let creation = ShipCreateInfo::new();
        let cship = Self::common_ship(ship);
        if let Some(cship) = &cship {
            Self::fill_ship_info(&creation, cship);
        }

        let observers = self.observers.borrow().clone();
        for observer in &observers {
            creation.base.flagged.set(ship.has_flag(observer.client));
            observer.create_ship(&creation, ship);
        }
    }
    pub fn queue_dock(
        &self,
        object: Option<&Rc<dyn ServerObject>>,
        host: Option<&Rc<dyn ServerEquippedObject>>,
        target: BaseId,
        lands: bool,
    ) {
        let docking = StarSystemPendingDock::new();
        docking.object.copy_from(object);
        docking.host.copy_from(
            host.map(|host| host.clone() as Rc<dyn ServerObject>)
                .as_ref(),
        );
        docking.target.set(target);
        docking.lands.set(lands);
        self.pending_docks.borrow_mut().push(docking);
    }
    pub fn activate(
        &self,
        object: Option<&Rc<dyn ServerObject>>,
        active: bool,
        index: u32,
    ) -> bool {
        let Some(eqobj) = object.and_then(|object| Self::server_equipped_object_of(object.clone()))
        else {
            return false;
        };

        let state = eqobj.activate(active, index);
        if state == ActivateResult::NoDockingPoint {
            return false;
        }

        if state == ActivateResult::Changed {
            let solar = (eqobj.common_simple_object() as Rc<dyn Any>).is::<Solar>();

            let packet = ActivateObjectPacket::new();
            packet.id.set(eqobj.get_id());
            packet.active.set(active);
            packet.dock_point_or_ship.set(index);
            let module = ServerModule::current();
            let object: Rc<dyn ServerObject> = eqobj.clone();
            let observers = self.observers.borrow().clone();
            for observer in &observers {
                if solar || observer.knows_object(Some(&object)) {
                    module
                        .client()
                        .send_activate_object(observer.client, &packet);
                }
            }
        }
        true
    }
    pub fn munition_collision(&self, collision: &Rc<MunitionCollisionInfo>) {
        #[cfg(feature = "testing")]
        crate::TestHooks::raise_munition_hit(
            collision.attacker.get(),
            collision.target.get(),
            collision.target_sub_object.get(),
        );
        let target = self.find(collision.target.get());
        let attacker = self.find(collision.attacker.get());
        if !ServerModule::current().allow_pvp.get()
            && attacker
                .as_ref()
                .is_some_and(|attacker| attacker.is_player())
            && target.as_ref().is_none_or(|target| target.is_player())
        {
            return;
        }
        let Some(target) = target.filter(|target| !target.is_dead()) else {
            return;
        };

        let munition = Archetype::get_equipment(collision.munition.get());
        let Some(munition) =
            munition.filter(|munition| munition.get_class_type() == ArchetypeClassType::Munition)
        else {
            return;
        };

        let munition = (munition as Rc<dyn Any>)
            .downcast::<ArchetypeMunition>()
            .expect("The equipment is a munition.");
        let impact = Rc::new_cyclic(|this| MunitionImpact {
            this: this.clone(),
            attacker_id: Cell::new(ObjectId::none()),
            munition,
            sub_object: Cell::new(0),
        });
        impact.attacker_id.set(collision.attacker.get());
        impact.sub_object.set(collision.target_sub_object.get());

        let damage = DamageList::new();
        let r#type = impact.munition.archetype_root_base().r#type.get();
        if r#type == ObjectType::Bullet {
            damage.cause.set(DamageCause::Gun);
        } else {
            damage.cause.set(if r#type == ObjectType::Guided {
                DamageCause::GuidedHit
            } else {
                DamageCause::Collision
            });
        }
        damage.inflictor_id.set(collision.attacker.get());
        if let Some(attacker) = &attacker {
            damage
                .inflictor_owner_player
                .set(attacker.common_simple_object().get_owner_player());
        }

        target.process_munition_impact(&impact, &damage);
        target.apply_damage_list(&damage);
    }
    pub fn badlands_collision(&self, collision: BadlandsCollisionInfo) {
        let object = self.find(collision.object);
        if let Some(object) = object
            && !object.is_dead()
            && !object.is_invulnerable()
        {
            object.object_destroyed(DestroyType::Fuse, collision.mine);
        }
    }
    pub fn object_collision(
        &self,
        collision: ObjectCollisionInfo,
        object: Option<&Rc<dyn ServerObject>>,
    ) {
        let other = self.find(collision.attacker);
        if !ServerModule::current().allow_pvp.get()
            && other.as_ref().is_some_and(|other| other.is_player())
            && object.is_none_or(|object| object.is_player())
        {
            return;
        }
        let Some(object) = object.filter(|object| !object.is_dead()) else {
            return;
        };

        let hit = DamageHit {
            attacker_id: collision.attacker,
            sub_object: collision.target_sub_object,
            damage: collision.damage,
        };

        let damage = DamageList::new();
        damage.cause.set(DamageCause::Collision);
        damage.inflictor_id.set(hit.attacker_id);
        if let Some(other) = &other {
            damage
                .inflictor_owner_player
                .set(other.common_simple_object().get_owner_player());
        }

        object.process_damage_hit(hit, &damage);
        object.apply_damage_list(&damage);
    }
    pub fn find_collider(
        &self,
        object: &Rc<dyn GameObject>,
        part: u32,
        found: &mut Option<Rc<dyn ServerObject>>,
        sub_object: &mut u16,
    ) {
        *found = None;
        *sub_object = SubObjectIds::NONE;

        let Some(root) = Hierarchy::get_root(object)
            .as_ref()
            .and_then(Self::as_simple_object)
        else {
            return;
        };

        if !(root.clone() as Rc<dyn Any>).is::<Beam>() {
            *found = self.find(root.get_id());
        } else {
            let wrapper = object
                .game_object_base()
                .server_wrapper
                .borrow()
                .clone()
                .and_then(|wrapper| wrapper.upgrade());
            if let Some(beam) = wrapper.and_then(|wrapper| Self::server_object_of(wrapper)) {
                let list = beam.server_object_base().list.borrow().clone();
                if list.is_some_and(|list| Rc::ptr_eq(&list, &self.bullets.borrow())) {
                    *found = Some(beam);
                }
            }
        }

        let Some(found_object) = found.clone() else {
            return;
        };

        let Some(eqobj) = Self::as_equipped_object(Some(&found_object)) else {
            *sub_object = SubObjectIds::ROOT;
            return;
        };

        let mut instance = object.part_to_instance(part);
        if instance.is_none() {
            instance = object.engine_object_base().instance.borrow().clone();
        }
        *sub_object = eqobj.instance_to_sub_object_id(instance.as_ref());

        if !SubObjectIds::is_shield_id(*sub_object) {
            let shield = ShieldEquip::cast_equip_2(
                eqobj
                    .equipped_object_base()
                    .equip_manager
                    .find_first(EquipType::Shield)
                    .as_ref(),
            );
            if let Some(shield) = shield
                && shield.is_functioning()
            {
                *sub_object = shield.get_id();
            }
        }
    }
    pub fn process_collisions(&self) {
        let bullets = self.bullets.borrow().clone();
        let mut list_index = 0;
        while list_index < bullets.count() {
            let listed = bullets.get(list_index);
            list_index += 1;
            PhysicsSystem::generate_collisions(&Self::require_common::<Beam>(
                &listed.common_simple_object(),
            ));
        }

        let events = PhysicsSystem::get_collisions(self.get_id());
        for event in &events {
            let mut first: Option<Rc<dyn ServerObject>> = None;
            let mut sub_a: u16 = 0;
            let object_a = event.object_a.borrow().clone();
            self.find_collider(
                &Self::require_collider(object_a.as_ref()),
                event.part_a.get(),
                &mut first,
                &mut sub_a,
            );
            let Some(first) = first else {
                continue;
            };

            let mut second: Option<Rc<dyn ServerObject>> = None;
            let mut sub_b: u16 = 0;
            let object_b = event.object_b.borrow().clone();
            self.find_collider(
                &Self::require_collider(object_b.as_ref()),
                event.part_b.get(),
                &mut second,
                &mut sub_b,
            );
            let Some(second) = second else {
                continue;
            };

            let collision = Rc::new_cyclic(|this| ObjectCollision {
                this: this.clone(),
                other: second.clone(),
                other_sub_object: Cell::new(0),
            });
            collision.other_sub_object.set(sub_b);
            first.process_collision(&collision);

            let reverse = Rc::new_cyclic(|this| ObjectCollision {
                this: this.clone(),
                other: first.clone(),
                other_sub_object: Cell::new(0),
            });
            reverse.other_sub_object.set(sub_a);
            second.process_collision(&reverse);
        }

        PhysicsSystem::clear_collisions(self.get_id());
    }
    pub fn send_cargo(&self, object: &Rc<dyn ServerObject>) {
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if object.common_simple_object().get_owner_player() != observer.client {
                observer.send_equipment(object);
            }
        }
    }
    pub fn spawn_loot(
        &self,
        position: Vec3,
        crate_: ArchetypeId,
        contents: ArchetypeId,
        units: u32,
    ) {
        let loot = LootLaunch::new();
        loot.id.set(IdMaker::get_instance().allocate_object_id());
        let Some(item) = Archetype::get_equipment(contents) else {
            return;
        };
        loot.set_contents(item.clone());

        loot.contents_hit_points
            .set(loot.contents().archetype_root_base().hit_points.get());
        loot.units.set(units);
        let mut container: Option<Rc<dyn ArchetypeEquipment>> = None;
        if crate_ != ArchetypeId::none() {
            container = Archetype::get_equipment(crate_);
        }
        if container.is_none() {
            container = item.get_loot_appearance();
        }
        let Some(container) = container else {
            return;
        };
        loot.set_crate(container);

        loot.hit_points
            .set(loot.crate_().archetype_root_base().hit_points.get());
        loot.position.set(position);
        loot.orientation.set(Mat3::IDENTITY);
        loot.velocity.set(RandomPoints::inside_sphere(20.0));
        loot.angular_velocity.set(RandomPoints::inside_sphere(3.0));
        self.create_loot(ObjectId::none(), LootKind::Spawned, &[loot], 1);
    }
    pub fn send_comm(&self, comm: &CommMessage, global: bool) {
        let mut position = Vec3::default();
        let no_sender = !comm.sender.is_valid();
        if !no_sender {
            let Some(object) = self.find(comm.sender) else {
                return;
            };
            position = object.get_position();
        }

        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            let client = observer.client;
            if !module.players.is_logged_in(client) {
                continue;
            }

            let ship = module.players.get(client).ship.get();
            if no_sender {
                if crate::server::GameApi::single_player() || comm.receiver == ship || global {
                    observer.send_comm(comm);
                }
            } else if comm.receiver == ship {
                observer.send_comm(comm);
                if !global {
                    return;
                }
            } else if global {
                let object = self.find(ship);
                if object.is_some_and(|object| {
                    (object.get_position() - position).length_squared()
                        <= Self::GLOBAL_COMM_RANGE_SQUARED
                }) {
                    observer.send_comm(comm);
                }
            }
        }
    }
    pub fn go_tradelane(
        &self,
        ship: ObjectId,
        first_ring: ObjectId,
        second_ring: ObjectId,
        instant: bool,
    ) {
        let mut client = ClientId::none();
        let ships = self.ships.borrow().clone();
        let mut list_index = 0;
        while list_index < ships.count() {
            let object = ships.get(list_index);
            list_index += 1;
            if object.get_id() == ship {
                client = object.common_simple_object().get_owner_player();

                let message = TradelaneEnterMessage::new();
                message.base.ship.set(ship);
                message.base.first_ring.set(first_ring);
                message.base.second_ring.set(second_ring);
                message.base.system.set(self.system().get_id());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

                if let Some(cship) = Self::common_ship(&object) {
                    cship.use_tradelane(true);
                }
            } else if object.common_simple_object().get_owner_player() == ClientId::none() {
                let behavior =
                    Self::require_ship(&object.common_simple_object()).get_behavior_interface();
                if let Some(behavior) = behavior {
                    let event = TradelaneEvent::new();
                    event.enter.set(true);
                    event.exit_lane.set(false);
                    event.instant.set(instant);
                    event.ship.set(ship);
                    event.entry_ring.set(first_ring);
                    event.next_ring.set(second_ring);
                    behavior.receive(&(event as Rc<dyn crate::common::BehaviorEvent>));
                }
            }
        }

        let request = GoTradelaneRequest::new();
        request.ship.set(ship);
        request.first_ring.set(first_ring);
        request.second_ring.set(second_ring);
        request.instant.set(instant);
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != client && observer.knows(ship) {
                module.client().send_go_tradelane(observer.client, &request);
            }
        }
    }
    pub fn stop_tradelane(&self, ship: ObjectId, first_ring: ObjectId, second_ring: ObjectId) {
        let mut client = ClientId::none();
        let ships = self.ships.borrow().clone();
        let mut list_index = 0;
        while list_index < ships.count() {
            let object = ships.get(list_index);
            list_index += 1;
            if object.get_id() == ship {
                client = object.common_simple_object().get_owner_player();

                let message = TradelaneLeaveMessage::new();
                message.base.ship.set(ship);
                message.base.first_ring.set(first_ring);
                message.base.second_ring.set(second_ring);
                message.base.system.set(self.system().get_id());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

                if let Some(cship) = Self::common_ship(&object) {
                    cship.use_tradelane(false);
                }
            }

            if object.common_simple_object().get_owner_player() == ClientId::none()
                && !object.is_dead()
            {
                let behavior =
                    Self::require_ship(&object.common_simple_object()).get_behavior_interface();
                if let Some(behavior) = behavior {
                    let event = TradelaneEvent::new();
                    event.enter.set(false);
                    event.exit_lane.set(false);
                    event.instant.set(false);
                    event.ship.set(ship);
                    event.entry_ring.set(first_ring);
                    event.next_ring.set(ObjectId::none());
                    behavior.receive(&(event as Rc<dyn crate::common::BehaviorEvent>));
                }
            }
        }

        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != client && observer.knows(ship) {
                module
                    .client()
                    .send_stop_tradelane(observer.client, ship, first_ring);
            }
        }
    }
    pub fn guns_fired(&self, shooter: ObjectId, guns: &[u16], target: Vec3, client: ClientId) {
        let request = FireWeaponRequest::new();
        request.object.set(shooter);
        request.target.set(target);
        request.hardpoint_ids.borrow_mut().extend_from_slice(guns);
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != client && observer.knows(shooter) {
                module.client().send_fire_weapon(observer.client, &request);
            }
        }
    }
    pub fn activate_equipment(&self, ship: ObjectId, id: u16, activate: bool, client: ClientId) {
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != client && observer.knows(ship) {
                let request = ActivateEquipmentRequest::new();
                request.ship.set(ship);
                request.id.set(id);
                request.activate.set(activate);
                module
                    .client()
                    .send_activate_equipment(observer.client, &request);
            }
        }
    }
    pub fn toggle_cruise(&self, ship: ObjectId, activate: bool, disrupted: bool, client: ClientId) {
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != client && observer.knows(ship) {
                let request = ActivateCruiseRequest::new();
                request.ship.set(ship);
                request.activate.set(activate);
                request.disrupted.set(disrupted);
                module
                    .client()
                    .send_activate_cruise(observer.client, &request);
            }
        }
    }
    pub fn toggle_thrusters(&self, ship: ObjectId, activate: bool, client: ClientId) {
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client != client && observer.knows(ship) {
                let request = ActivateThrustersRequest::new();
                request.ship.set(ship);
                request.activate.set(activate);
                module
                    .client()
                    .send_activate_thrusters(observer.client, &request);
            }
        }
    }
    pub fn set_gun_target(
        &self,
        ship: ObjectId,
        gun: u16,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_target: u16,
        client: ClientId,
    ) {
        let Some(object) = ServerSpace::find_game_object(ship) else {
            return;
        };

        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client == client {
                continue;
            }

            let mut r#type = ObjectType::None;
            object.query_object_type(&mut r#type);
            if r#type.is_solar() || observer.knows_object(Some(&object)) {
                let request = SetTargetRequest::new();
                request.ship.set(ship);
                request.target.set(match target {
                    Some(target) => target.get_id(),
                    None => ObjectId::none(),
                });
                request.sub_object_id.set(sub_target);
                request.slot.set(gun);
                module.client().send_set_target(observer.client, &request);
            }
        }
    }
    pub fn burn_fuse(&self, packet: &Rc<BurnFusePacket>) {
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.knows(packet.object.get()) {
                module.client().send_burn_fuse(observer.client, packet);
            }
        }
    }
    pub fn tractor_objects(&self, client: ClientId, request: &Rc<TractorRequest>) {
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.client == client || !observer.knows(request.ship.get()) {
                continue;
            }

            let packet = TractorRequest::new();
            packet.ship.set(request.ship.get());
            packet.tractor.set(request.tractor.get());
            let objects = request.objects.borrow().clone();
            for object in objects {
                if observer.knows(object) {
                    packet.objects.borrow_mut().push(object);
                }
            }
            module
                .client()
                .send_tractor_objects(observer.client, &packet);
        }
    }
    pub fn add_cargo(
        &self,
        object: &Rc<dyn ServerObject>,
        archetype_id: ArchetypeId,
        count: u32,
        status: f32,
        mission: bool,
    ) -> u16 {
        let equipped_object = Self::server_equipped_object_of(object.clone())
            .expect("The object is an equipped object.");
        let client = object.common_simple_object().get_owner_player();
        let mut cargo: Option<Rc<CargoEquip>> = None;
        let module = ServerModule::current();

        let mut stack: Option<Rc<dyn crate::common::Equip>> = None;
        if GoodList::is_combinable(archetype_id) && !mission {
            let eqobj = equipped_object.common_equipped_object();
            let mut walk = eqobj
                .equipped_object_base()
                .equip_manager
                .equipment(EquipType::Cargo, false);
            while walk.move_next() {
                let equipment = walk.current();
                if equipment.get_archetype().get_id() == archetype_id {
                    stack = Some(equipment);
                    break;
                }
            }

            if stack
                .as_ref()
                .is_some_and(|stack| Self::require_cargo(stack).get_count() == 0)
            {
                eqobj.equipped_object_base().equip_manager.clean_up();
                stack = None;
            }
        }

        if let Some(stack) = &stack {
            let stacked = Self::require_cargo(stack);
            stacked.add_to_stack(count, status);
            cargo = Some(stacked);
            if module
                .players
                .is_logged_in_ship_owner(client, object.get_id())
            {
                module.players.get(client).add_cargo(
                    archetype_id,
                    count as i32,
                    status,
                    false,
                    false,
                );
            }
        } else {
            let id = if module
                .players
                .is_logged_in_ship_owner(client, object.get_id())
            {
                module.players.get(client).add_cargo(
                    archetype_id,
                    count as i32,
                    status,
                    mission,
                    false,
                )
            } else {
                (object.clone() as Rc<dyn Any>)
                    .downcast::<ServerShip>()
                    .expect("The object is a ship.")
                    .allocate_equipment_id()
            };

            let item = EquipmentItem::new();
            item.id.set(id);
            item.archetype_id.set(archetype_id);
            item.set_count(count as i32);
            item.status.set(status);
            item.equipped.set(false);
            item.temporary.set(mission);
            item.make_internal();
            if equipped_object.common_equipped_object().add_item(&item) {
                cargo = CargoEquip::cast(
                    equipped_object
                        .common_equipped_object()
                        .equipped_object_base()
                        .equip_manager
                        .find_by_id(id)
                        .as_ref(),
                );
            }
        }

        let cargo_item = EquipmentItem::new();
        if cargo
            .as_ref()
            .is_some_and(|cargo| cargo.get_equipment_item(&cargo_item))
        {
            let observers = self.observers.borrow().clone();
            for observer in &observers {
                if observer.knows_object(Some(object)) {
                    module.client().send_object_cargo_update(
                        observer.client,
                        object.get_id(),
                        &cargo_item,
                    );
                }
            }
        } else {
            Log::error("StarSystem.AddCargo: failed to get the client's cargo description.");
        }

        match cargo {
            Some(cargo) => cargo.get_id(),
            None => SubObjectIds::NONE,
        }
    }
    pub fn remove_cargo(&self, object: &Rc<dyn ServerObject>, id: u16, count: u32) {
        let equipment = Self::server_equipped_object_of(object.clone())
            .expect("The object is an equipped object.")
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(id);
        let cargo = equipment
            .as_ref()
            .and_then(|equipment| CargoEquip::cast(Some(equipment)));
        let Some(cargo) = cargo.filter(|cargo| cargo.get_count() != 0) else {
            return;
        };

        let item = EquipmentItem::new();
        cargo.get_equipment_item(&item);
        cargo.remove_from_stack(count);
        item.set_count(cargo.get_count() as i32);
        item.status.set(cargo.get_relative_health());

        let client = object.common_simple_object().get_owner_player();
        let module = ServerModule::current();
        if module
            .players
            .is_logged_in_ship_owner(client, object.get_id())
        {
            module
                .players
                .get(client)
                .remove_item(id, count as i32, false);
        }

        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.knows_object(Some(object)) {
                module
                    .client()
                    .send_object_cargo_update(observer.client, object.get_id(), &item);
            }
        }
    }
    pub fn tractor_in(
        &self,
        object: &Rc<dyn ServerObject>,
        ship: &Rc<dyn ServerEquippedObject>,
        count: i32,
        tractor: u16,
    ) {
        let cloot = Self::require_loot(&object.common_simple_object());
        let contents = cloot.required_contents();
        let archetype_id = contents.get_id();
        let units = cloot.units.get();
        let mut taken = count as u32;
        if taken > units {
            taken = units;
        }

        let mut status = 1.0f32;
        if !GoodList::is_combinable(archetype_id) {
            status =
                cloot.contents_hit_points.get() / contents.archetype_root_base().hit_points.get();
        } else if contents.get_class_type() == ArchetypeClassType::Commodity
            && (contents.clone() as Rc<dyn Any>)
                .downcast::<ArchetypeCommodity>()
                .expect("The equipment is a commodity.")
                .get_decay_per_second()
                > 0.0
            && taken == units
        {
            let hit_pts = cloot.contents_hit_points.get()
                - (object.clone() as Rc<dyn Any>)
                    .downcast::<ServerLoot>()
                    .expect("The object is loot.")
                    .decayed_hit_points
                    .get();
            status = (if hit_pts < 0.0 { 0.0 } else { hit_pts })
                / contents.archetype_root_base().hit_points.get();
        }

        let ship_object: Rc<dyn ServerObject> = ship.clone();
        let id = self.add_cargo(
            &ship_object,
            archetype_id,
            taken,
            status,
            cloot.temporary.get(),
        );

        let message = TractoredMessage::new();
        message.loot.set(object.get_id());
        message.ship.set(ship.get_id());
        message.good.set(GoodList::get_good_id(archetype_id));
        message.cargo_id.set(id);
        message.count.set(taken);
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

        let packet = ItemTractoredPacket::new();
        packet.loot.set(object.get_id());
        packet.ship.set(ship.get_id());
        packet.tractor.set(tractor);
        packet.count.set(taken as u16);
        let module = ServerModule::current();
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.knows(packet.ship.get()) {
                module
                    .client()
                    .send_item_tractored(observer.client, &packet);
            }
        }

        if taken != units {
            cloot.units.set(units - taken);
            return;
        }

        if ship.common_simple_object().get_owner_player() == ClientId::none()
            || !GameMode::is_single_player()
        {
            let beam = TractorEquip::cast(
                Self::require_ship(&ship.common_simple_object())
                    .equipped_object_base()
                    .equip_manager
                    .find_by_id(tractor)
                    .as_ref(),
            );
            if let Some(beam) = beam {
                beam.remove_target(object.get_id());
            }
        }
        object.object_destroyed(DestroyType::Tractored, ship.get_id());
        cloot.units.set(0);
    }
    pub fn use_item(&self, ship: &Rc<dyn ServerObject>, id: u16, count: u32) {
        let client = ship.common_simple_object().get_owner_player();
        let module = ServerModule::current();
        if module
            .players
            .is_logged_in_ship_owner(client, ship.get_id())
        {
            module
                .players
                .get(client)
                .remove_item(id, count as i32, false);
        }

        let packet = UseItemPacket::new();
        packet.ship.set(ship.get_id());
        packet.id.set(id);
        packet.count.set(count as u16);
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.knows(packet.ship.get()) {
                module.client().send_use_item(observer.client, &packet);
            }
        }
    }
    pub fn jettison_cargo(&self, ship: &Rc<dyn ServerObject>, id: u16, count: u32) {
        let client = ship.common_simple_object().get_owner_player();
        let ship_id = ship.get_id();
        let module = ServerModule::current();
        if module.players.is_logged_in_ship_owner(client, ship_id) {
            module
                .players
                .get(client)
                .remove_item(id, count as i32, false);
        }

        let request = JettisonCargoRequest::new();
        request.ship.set(ship_id);
        request.slot.set(id);
        request.count.set(count);
        let observers = self.observers.borrow().clone();
        for observer in &observers {
            if observer.knows(request.ship.get()) {
                module
                    .client()
                    .send_jettison_cargo(observer.client, &request);
            }
        }
    }
    pub fn fill_ship_info(creation: &Rc<ShipCreateInfo>, ship: &Rc<Ship>) {
        creation.using_tradelane.set(ship.is_using_tradelane());
        creation
            .base
            .archetype_id
            .set(ship.get_archetype().get_id());
        creation.base.position.set(ship.get_position());
        creation
            .base
            .orientation
            .set(Quat::from_mat3(&ship.get_orientation()));
        creation.velocity.set(ship.get_velocity());
        creation.angular_velocity.set(ship.get_angular_velocity());
        creation.base.id.set(ship.get_id());
        creation.base.loadout.set(0);
        ship.get_equipment_items(&creation.base.equipment);
        ship.get_collision_group_states(&mut creation.base.collision_groups.borrow_mut());
        creation
            .base
            .vibe
            .set(ship.equipped_object_base().vibe.get());
        *creation.base.costume.borrow_mut() =
            ship.equipped_object_base().comm_costume.borrow().clone();
        creation
            .base
            .voice_id
            .set(ship.equipped_object_base().voice_id.get());
        creation.owner_player.set(ship.get_owner_player());
        creation
            .base
            .base_2
            .set(ship.equipped_object_base().base_2.get());
        creation.group_id.set(ship.player_group_id.get());
        creation
            .base
            .hit_points
            .set(FloatConversion::float_to_int(ship.get_hit_points()));
        creation.base.shield.set(
            ShieldEquip::cast_equip_2(
                ship.equipped_object_base()
                    .equip_manager
                    .find_first(EquipType::Shield)
                    .as_ref(),
            )
            .map(|shield| shield.state()),
        );

        let mut rank: u32 = 0;
        ReputationVibe::get_rank(ship.equipped_object_base().vibe.get(), &mut rank);
        creation.rank.set(rank);
    }
    pub fn fill_solar_info(creation: &Rc<SolarCreateInfo>, solar: &Rc<Solar>) {
        creation
            .base
            .archetype_id
            .set(solar.get_archetype().get_id());
        creation.base.position.set(solar.get_position());
        creation
            .base
            .orientation
            .set(Quat::from_mat3(&solar.get_orientation()));
        creation.base.id.set(solar.get_id());
        creation.base.loadout.set(0);
        solar.get_equipment_items(&creation.base.equipment);
        solar.get_collision_group_states(&mut creation.base.collision_groups.borrow_mut());
        creation
            .base
            .vibe
            .set(solar.equipped_object_base().vibe.get());
        *creation.base.costume.borrow_mut() =
            solar.equipped_object_base().comm_costume.borrow().clone();
        creation
            .base
            .voice_id
            .set(solar.equipped_object_base().voice_id.get());
        creation
            .base
            .base_2
            .set(solar.equipped_object_base().base_2.get());
        creation.dynamic.set(solar.dynamic.get());
        creation
            .base
            .hit_points
            .set(FloatConversion::float_to_int(solar.get_hit_points()));
        creation.base.shield.set(
            ShieldEquip::cast_equip_2(
                solar
                    .equipped_object_base()
                    .equip_manager
                    .find_first(EquipType::Shield)
                    .as_ref(),
            )
            .map(|shield| shield.state()),
        );
    }
    pub fn fill_loot_info(item: &Rc<CreateLootItem>, loot: &Rc<Loot>) {
        item.id.set(loot.get_id());
        item.contents_archetype_id
            .set(loot.required_contents().get_id());
        item.contents_hit_points.set(loot.contents_hit_points.get());
        item.units.set(loot.units.get());
        item.archetype_id.set(loot.get_archetype().get_id());
        item.hit_points.set(loot.get_hit_points());

        let name = loot.get_name();
        if name
            != loot
                .required_contents()
                .archetype_root_base()
                .ids_name
                .get()
        {
            item.name.set(name);
        }

        item.position.set(loot.get_position());
        item.orientation
            .set(Quat::from_mat3(&loot.get_orientation()));
        item.velocity.set(loot.get_velocity());
        item.temporary.set(loot.temporary.get());
    }
    pub fn fill_projectile_info(packet: &Rc<CreateMinePacket>, projectile: &Rc<dyn Projectile>) {
        packet.id.set(projectile.get_id());
        packet.archetype_id.set(projectile.get_archetype().get_id());
        packet.launcher_id.set(SubObjectIds::NONE);
        packet
            .orientation
            .set(Quat::from_mat3(&projectile.get_orientation()));
        packet.owner_id.set(projectile.get_owner());
        packet.position.set(projectile.get_position());
        packet.velocity.set(projectile.get_velocity());
    }
    pub fn fill_guided_info(packet: &Rc<CreateGuidedPacket>, guided: &Rc<Guided>) {
        packet.archetype_id.set(guided.get_archetype().get_id());
        packet.id.set(guided.get_id());
        packet.position.set(guided.get_position());
        packet
            .orientation
            .set(Quat::from_mat3(&guided.get_orientation()));
        packet.owner_id.set(guided.get_owner());
        packet.target_id.set(match guided.get_target() {
            Some(target) => target.get_id(),
            None => ObjectId::none(),
        });
        packet.target_sub_object.set(guided.sub_target.get());
        packet.launcher_id.set(SubObjectIds::NONE);
    }
    pub fn destruct_observer(observer: &Rc<Observer>) {
        let remotes = observer.remotes.borrow().clone();
        for remote in &remotes {
            remote.delete();
        }
    }
    pub fn collision_filter(
        object_a: Option<&Rc<dyn GameObject>>,
        object_b: Option<&Rc<dyn GameObject>>,
    ) -> bool {
        if GameMode::is_single_player() {
            return true;
        }

        let (Some(object_a), Some(object_b)) = (object_a, object_b) else {
            return true;
        };

        Self::is_munition(object_a) || Self::is_munition(object_b)
    }
    pub fn traverse_list(
        types: ObjectTypeSet,
        objects: Rc<ObjectList>,
        iterator: &Rc<SpaceObjectDatabaseIterator>,
        filtered: bool,
    ) -> Option<Rc<dyn SpaceObject>> {
        let list = iterator.list.borrow().clone();
        if let Some(list) = &list
            && !std::ptr::addr_eq(Rc::as_ptr(list), Rc::as_ptr(&objects))
        {
            return None;
        }

        let mut index = if list.is_none() {
            0
        } else {
            iterator.index.get()
        };
        while index < objects.count() {
            let object = objects.get(index);
            let mut r#type = ObjectType::None;
            if !filtered
                || (object.query_object_type(&mut r#type) == ObjectResult::Ok
                    && types.contains(r#type))
            {
                iterator.index.set(index + 1);
                *iterator.list.borrow_mut() = Some(objects.clone() as Rc<dyn Any>);
                return Some(object);
            }
            index += 1;
        }

        *iterator.list.borrow_mut() = None;
        None
    }
    pub fn remove_duplicates(objects: &mut [Option<Rc<dyn SpaceObject>>], count: u32) -> u32 {
        let mut kept: u32 = 0;
        for object_index in 0..count {
            let Some(object) = objects[object_index as usize].clone() else {
                continue;
            };

            for other_index in object_index + 1..count {
                if objects[other_index as usize]
                    .as_ref()
                    .is_some_and(|other| Rc::ptr_eq(&object, other))
                {
                    objects[other_index as usize] = None;
                    break;
                }
            }
            objects[kept as usize] = objects[object_index as usize].clone();
            kept += 1;
        }
        kept
    }
    pub fn delete_objects(objects: &mut Vec<Rc<dyn ServerObject>>) {
        let module = ServerModule::current();
        let mut index = 0;
        while index < objects.len() {
            let object = objects[index].clone();
            index += 1;
            let id = object.get_id();
            if id != ObjectId::none() {
                if id.is_static() {
                    module.global_solar_map.borrow_mut().shift_remove(&id);
                } else {
                    module.global_non_solar_map.borrow_mut().shift_remove(&id);
                }
            }

            object.delete();
        }
        objects.clear();
    }
    fn require_collider(object: Option<&Rc<dyn GameObject>>) -> Rc<dyn GameObject> {
        object.cloned().expect("The collision has no object.")
    }
    fn require_loadout(id: u32) -> Rc<LoadoutMap> {
        Loadout::get(id).unwrap_or_else(|| panic!("There is no loadout {id}."))
    }
    pub fn as_equipped_object(
        object: Option<&Rc<dyn ServerObject>>,
    ) -> Option<Rc<dyn EquippedObject>> {
        ReadOnlySpaceObject::get_common_object(object?.as_ref())
            .and_then(|common| Self::equipped_object_of(common))
    }
    pub fn as_simple_object(object: &Rc<dyn GameObject>) -> Option<Rc<dyn SimpleObject>> {
        object.as_simple_object()
    }
    pub fn equipped_object_of(object: Rc<dyn Any>) -> Option<Rc<dyn EquippedObject>> {
        let object = match object.downcast::<Ship>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        match object.downcast::<Solar>() {
            Ok(value) => Some(value),
            Err(_) => None,
        }
    }
    pub fn server_equipped_object_of(object: Rc<dyn Any>) -> Option<Rc<dyn ServerEquippedObject>> {
        let object = match object.downcast::<ServerShip>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        match object.downcast::<ServerSolar>() {
            Ok(value) => Some(value),
            Err(_) => None,
        }
    }
    pub fn server_object_of(object: Rc<dyn Any>) -> Option<Rc<dyn ServerObject>> {
        let object = match object.downcast::<ServerShip>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        let object = match object.downcast::<ServerSolar>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        let object = match object.downcast::<ServerLoot>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        let object = match object.downcast::<ServerGuided>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        let object = match object.downcast::<ServerBullet>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        let object = match object.downcast::<ServerMine>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        let object = match object.downcast::<ServerCounterMeasure>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        let object = match object.downcast::<AsteroidFieldsAsteroid>() {
            Ok(value) => return Some(value),
            Err(object) => object,
        };
        match object.downcast::<AsteroidFieldsAsteroidMine>() {
            Ok(value) => Some(value),
            Err(_) => None,
        }
    }
    fn is_munition(object: &Rc<dyn GameObject>) -> bool {
        let object: &dyn Any = object.as_ref();
        object.is::<Guided>() || object.is::<Beam>()
    }
    fn common_solar(object: &Rc<dyn ServerObject>) -> Option<Rc<Solar>> {
        ReadOnlySpaceObject::get_common_object(object.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Solar>().ok())
    }
    fn common_ship(object: &Rc<dyn ServerObject>) -> Option<Rc<Ship>> {
        ReadOnlySpaceObject::get_common_object(object.as_ref())
            .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok())
    }
    fn require_common<T: Any>(object: &Rc<dyn SimpleObject>) -> Rc<T> {
        (object.clone() as Rc<dyn Any>)
            .downcast::<T>()
            .expect("The common object has another type.")
    }
    fn require_ship(object: &Rc<dyn SimpleObject>) -> Rc<Ship> {
        Self::require_common::<Ship>(object)
    }
    fn require_loot(object: &Rc<dyn SimpleObject>) -> Rc<Loot> {
        Self::require_common::<Loot>(object)
    }
    fn require_cargo(equipment: &Rc<dyn crate::common::Equip>) -> Rc<CargoEquip> {
        (equipment.clone() as Rc<dyn Any>)
            .downcast::<CargoEquip>()
            .expect("The equipment is cargo.")
    }
    fn update_list(&self, list: &Rc<ObjectList>, delta: f32) {
        list.update(delta, &self.dead);
    }
    fn delete_dead(&self) {
        loop {
            let mut dead = std::mem::take(&mut *self.dead.borrow_mut());
            if dead.is_empty() {
                break;
            }
            Self::delete_objects(&mut dead);
        }
    }
}

impl SpaceObjectDatabase for StarSystem {
    fn space_object_database_base(&self) -> &SpaceObjectDatabaseBase {
        &self.base
    }
    fn space_object_database_rc(&self) -> Rc<dyn SpaceObjectDatabase> {
        self.rc()
    }
    fn traverse(&self, iterator: &Rc<SpaceObjectDatabaseIterator>) -> Option<Rc<dyn SpaceObject>> {
        let types = iterator.types.get();
        let mut object: Option<Rc<dyn SpaceObject>> = None;
        if types.overlaps(ObjectTypeSet::ships()) {
            object = Self::traverse_list(
                types,
                self.ships.borrow().clone(),
                iterator,
                !types.is_superset_of(ObjectTypeSet::ships()),
            );
            if object.is_some() {
                return object;
            }
        }
        if types.overlaps(ObjectTypeSet::solars()) {
            object = Self::traverse_list(
                types,
                self.solars.borrow().clone(),
                iterator,
                !types.is_superset_of(ObjectTypeSet::solars()),
            );
            if object.is_some() {
                return object;
            }
        }
        if types.contains(ObjectType::Loot) {
            object = Self::traverse_list(types, self.loot.borrow().clone(), iterator, false);
            if object.is_some() {
                return object;
            }
        }
        if types.contains(ObjectType::Guided) {
            object = Self::traverse_list(types, self.guided.borrow().clone(), iterator, false);
            if object.is_some() {
                return object;
            }
        }
        if types.contains(ObjectType::Bullet) {
            object = Self::traverse_list(types, self.bullets.borrow().clone(), iterator, false);
            if object.is_some() {
                return object;
            }
        }
        if types.contains(ObjectType::Mine) {
            object = Self::traverse_list(types, self.mines.borrow().clone(), iterator, false);
            if object.is_some() {
                return object;
            }
        }
        if types.contains(ObjectType::Countermeasure) {
            object = Self::traverse_list(
                types,
                self.counter_measures.borrow().clone(),
                iterator,
                false,
            );
            if object.is_some() {
                return object;
            }
        }
        if types.contains(ObjectType::Asteroid) {
            object = Self::traverse_list(types, self.asteroids.borrow().clone(), iterator, false);
        }
        object
    }
    fn find_object(&self, id: ObjectId) -> Option<Rc<dyn SpaceObject>> {
        self.find(id).map(|object| object as Rc<dyn SpaceObject>)
    }
    fn get_system(&self) -> Option<Rc<dyn UniverseStarSystem>> {
        self.system.borrow().clone()
    }
    fn get_spatial(
        &self,
        _types: ObjectTypeSet,
    ) -> Option<Rc<dyn SpatialPartition<dyn SpaceObject>>> {
        self.solar_partition.borrow().clone()
    }
}

pub struct StarSystemPendingDock {
    pub this: Weak<Self>,
    pub object: Rc<Watcher<Rc<dyn ServerObject>>>,
    pub host: Rc<Watcher<Rc<dyn ServerObject>>>,
    pub target: Cell<BaseId>,
    pub lands: Cell<bool>,
}

impl StarSystemPendingDock {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Watcher::new(None),
            host: Watcher::new(None),
            target: Cell::new(BaseId::none()),
            lands: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        crate::common::BaseWatcher::delete(&*self.host);
        crate::common::BaseWatcher::delete(&*self.object);
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
