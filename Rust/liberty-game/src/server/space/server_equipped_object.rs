use crate::GameRandom;
use crate::LinkedList;
use crate::common::ActivateResult;
use crate::common::Archetype;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeFuseIgnition;
use crate::common::ArchetypeFuseIgnitionList;
use crate::common::ArchetypeMunition;
use crate::common::ArchetypeMunitionSeekerType;
use crate::common::ArmorEquip;
use crate::common::AttachedEquipBase;
use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::CacheString;
use crate::common::CargoEquip;
use crate::common::CargoPodEquip;
use crate::common::ClientId;
use crate::common::CollisionGroupInstance;
use crate::common::CollisionGroupStatus;
use crate::common::CollisionGroupTraverser;
use crate::common::DamageCause;
use crate::common::DamageEntry;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::Equip;
use crate::common::EquipManager;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemVector;
use crate::common::EquippedObject;
use crate::common::EquippedObjectBase;
use crate::common::ExplosiveImpulses;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::Fuse;
use crate::common::GameConstants;
use crate::common::GameMode;
use crate::common::GameObject;
use crate::common::GunEquip;
use crate::common::Hierarchy;
use crate::common::IdMaker;
use crate::common::IdString;
use crate::common::LauncherEquipBase;
use crate::common::Loot;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystem;
use crate::common::RandomPoints;
use crate::common::ShieldConstants;
use crate::common::ShieldEquip;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::Solar;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::TerminalType;
use crate::common::Timing;
use crate::common::TractorEquip;
use crate::common::TractorFailureCode;
use crate::common::ai::DamageEvent;
use crate::common::ai::DyingEvent;
use crate::server::BurnFusePacket;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::DestroyType;
use crate::server::GroupMessageType;
use crate::server::ServerChat;
use crate::server::ServerModule;
use crate::server::TractorRequest;
use crate::server::messages::DamageMessage;
use crate::server::messages::DeathFuseMessage;
use crate::server::messages::EquipmentLootMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::space::DamageHit;
use crate::server::space::DamageNotice;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::LootKind;
use crate::server::space::LootLaunch;
use crate::server::space::MunitionImpact;
use crate::server::space::ServerCounterMeasureDropper;
use crate::server::space::ServerEquipment;
use crate::server::space::ServerFuse;
use crate::server::space::ServerGun;
use crate::server::space::ServerLauncher;
use crate::server::space::ServerMineDropper;
use crate::server::space::ServerObject;
use crate::server::space::ServerObjectBase;
use crate::server::space::ServerRepairDroid;
use crate::server::space::ServerThruster;
use crate::server::space::ServerTractor;
use crate::server::space::report_nested_damage;
use crate::server::space::server_object_apply_damage_entry;
use crate::server::space::server_object_damage_hull;
use crate::server::space::server_object_destruct_default;
use crate::server::space::server_object_kill;
use crate::server::space::server_object_limit_damage;
use crate::server::space::server_object_process_damage_hit;
use crate::server::space::server_object_update;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerEquippedObjectBase {
    pub base: ServerObjectBase,
    pub dockings: LinkedList<Rc<ServerEquippedObjectDocking>>,
    pub decay_timer: Cell<f32>,
    pub equipment: RefCell<Vec<Rc<dyn ServerEquipment>>>,
    pub fuses: RefCell<Vec<Rc<ServerFuse>>>,
    pub dying: Cell<bool>,
    fired: RefCell<Option<Vec<u16>>>,
}

impl ServerEquippedObjectBase {
    pub const CARGO_DECAY_INTERVAL: f32 = 1.0;
    pub const LOOT_LAUNCH_SPEED: f32 = 15.0;
    pub const MAX_LOOT_PER_ITEM: i32 = 6;
    pub const RECOVERY_TIME: f64 = 60.0;
    pub fn new() -> Self {
        Self {
            base: ServerObjectBase::new(),
            dockings: LinkedList::new(),
            decay_timer: Cell::new(0.0),
            equipment: RefCell::new(Vec::new()),
            fuses: RefCell::new(Vec::new()),
            dying: Cell::new(false),
            fired: RefCell::new(None),
        }
    }
    fn require_target(target: Option<Vector>) -> Vector {
        target.expect("A shot that needs a target has none.")
    }
    pub fn loot_allowed(client: ClientId, object: &Rc<dyn GameObject>) -> bool {
        let players = ServerModule::current().players.clone();
        if !players.is_logged_in(client) {
            return true;
        }
        let solar = cast_solar(object).expect("Unable to cast the object to a solar.");
        players
            .get(client)
            .visit_allowed(solar.get_id().value, solar.visit_value.get())
    }
    pub fn note_loot_visit(object: Option<&Rc<dyn GameObject>>, client: ClientId) {
        if let Some(solar) = object.and_then(cast_solar) {
            let players = ServerModule::current().players.clone();
            if players.is_logged_in(client) {
                players
                    .get(client)
                    .add_visit(solar.get_id().value, solar.visit_value.get());
            }
        }
    }
    pub fn is_thrusting(ship: &Rc<Ship>) -> bool {
        ship.get_strafe_direction() != StrafeDirection::None || ship.any_thrusters_on()
    }
    pub fn player_scaled(object: &Rc<dyn ServerEquippedObject>, damage: f32) -> f32 {
        let client = object.common_simple_object().get_owner_player();
        let ship = object.get_id();
        let players = ServerModule::current().players.clone();
        if players.is_logged_in_ship_owner(client, ship) {
            return players.get(client).damage_scale.get() * damage;
        }
        damage
    }
    pub fn send_damage(equipped_object: &Rc<dyn EquippedObject>, message: &Rc<DamageMessage>) {
        Controllers::send_to_all(&(message.clone() as Rc<dyn ControllerMessage>));

        if let Some(behavior) = equipped_object.get_behavior_interface() {
            let notice = DamageNotice::new();
            notice.object.set(message.object.get());
            notice.cause.set(message.cause.get());
            notice.damage.set(message.damage.get());

            let event = DamageEvent::new();
            event.ship.set(notice.object.get());
            event.cause.set(notice.cause.get());
            event.amount.set(notice.damage.get());

            behavior.receive(&(event as Rc<dyn BehaviorEvent>));
        }
    }
    pub fn burn_fuses(
        fuses: &Rc<ArchetypeFuseIgnitionList>,
        hit_points: f32,
        new_hit_points: f32,
        light: &mut dyn FnMut(&Rc<ArchetypeFuseIgnition>),
        unlight: &mut dyn FnMut(&Rc<ArchetypeFuseIgnition>),
    ) {
        let ignitions = fuses.base.borrow().clone();
        for fuse in &ignitions {
            if hit_points > new_hit_points {
                if hit_points > fuse.hit_points.get() && fuse.hit_points.get() >= new_hit_points {
                    light(fuse);
                }
            } else if fuse.hit_points.get() < new_hit_points && hit_points <= fuse.hit_points.get()
            {
                unlight(fuse);
            }
        }
    }
}

impl Default for ServerEquippedObjectBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait ServerEquippedObject: ServerObject {
    fn server_equipped_object_base(&self) -> &ServerEquippedObjectBase;
    fn server_equipped_object_rc(&self) -> Rc<dyn ServerEquippedObject>;
    fn common_equipped_object(&self) -> Rc<dyn EquippedObject> {
        EquippedObjectBase::cast_game_object(
            self.linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        )
        .expect("The server object is linked to no equipped object.")
    }
    fn get_owner_player(&self) -> ClientId {
        self.common_simple_object().get_owner_player()
    }
    fn use_repair_kits(&self, kit: &Rc<dyn ArchetypeEquipment>, count: i32) -> i32 {
        if self.common_equipped_object().get_relative_health() >= 1.0 {
            return 0;
        }

        let repair = DamageList::new();
        repair.cause.set(DamageCause::RepairKit);
        repair.inflictor_id.set(self.get_id());
        repair
            .inflictor_owner_player
            .set(self.common_simple_object().get_owner_player());

        let hit_points = self.common_equipped_object().get_hit_points();
        let max_hit_points = self.common_equipped_object().get_max_hit_points();

        let kit_hit_points = kit.archetype_root_base().hit_points.get();
        let needed = (max_hit_points - hit_points) / kit_hit_points;
        let mut used = FloatConversion::float_to_int(needed);
        if needed - used as f32 > 0.05 {
            used += 1;
        }
        if count < used {
            used = count;
        }

        if used > 0 {
            let repaired = used as f32 * kit_hit_points + hit_points;
            repair.add_damage_entry(
                SubObjectIds::ROOT,
                if max_hit_points < repaired {
                    max_hit_points
                } else {
                    repaired
                },
                DamageEntrySubObjectFate::Alive,
            );
            self.apply_damage_list(&repair);
        }
        used
    }
    fn use_shield_batteries(&self, battery: &Rc<dyn ArchetypeEquipment>, count: i32) -> i32 {
        let mut lowest = 1.0;
        let mut shield: Option<Rc<dyn Equip>> = None;

        for equipment in equipment_list(
            &self
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager,
            EquipType::Shield,
            false,
        ) {
            let health = equipment.get_relative_health();
            if health < lowest && equipment.get_max_hit_points() > 0.0 {
                lowest = health;
                shield = Some(equipment);
            }
        }

        let Some(shield) = shield else {
            return 0;
        };

        let damage = DamageList::new();
        damage.cause.set(DamageCause::ShieldBattery);
        damage.inflictor_id.set(self.get_id());
        damage.inflictor_owner_player.set(self.get_owner_player());

        let hit_points = shield.get_hit_points();
        let max_hit_points = shield.get_max_hit_points();
        let battery_hit_points = battery.archetype_root_base().hit_points.get();
        let needed = (max_hit_points - hit_points) / battery_hit_points;
        let mut used = FloatConversion::float_to_int(needed);
        if needed - used as f32 > 0.05 {
            used += 1;
        }
        if count < used {
            used = count;
        }

        if used > 0 {
            let charged = used as f32 * battery_hit_points + hit_points;
            damage.add_damage_entry(
                shield.get_id(),
                if max_hit_points < charged {
                    max_hit_points
                } else {
                    charged
                },
                DamageEntrySubObjectFate::Alive,
            );
            self.apply_damage_list(&damage);
        }
        used
    }
    fn activate(&self, active: bool, index: u32) -> ActivateResult {
        self.common_equipped_object().activate(active, index)
    }
    fn add_docking(&self, dock: i32, ship: ObjectId) {
        let docking = ServerEquippedObjectDocking::new();
        docking.dock_index.set(dock);
        docking.ship_id.set(ship);
        self.server_equipped_object_base()
            .dockings
            .add_last(docking);
        self.required_system().add_active(&self.server_object_rc());
    }
    fn remove_docking(&self, dock: i32, ship: ObjectId) {
        let dockings = &self.server_equipped_object_base().dockings;
        let mut node = dockings.first();
        while let Some(current) = node {
            let value = current.value();
            if value.ship_id.get() == ship && (dock < 0 || value.dock_index.get() == dock) {
                dockings.remove_node(&current);
                self.required_system()
                    .remove_active(&self.server_object_rc());
                return;
            }
            node = current.next();
        }
    }
    fn update_docking(&self) {
        let equipped_object = self.common_equipped_object();
        let dockings = &self.server_equipped_object_base().dockings;
        let mut node = dockings.first();
        while let Some(current) = node {
            let mut next = current.next();
            let value = current.value();
            let Some(ship) = self
                .required_system()
                .find_types(value.ship_id.get(), ObjectTypeSet::ships())
            else {
                dockings.remove_node(&current);
                node = next;
                self.required_system()
                    .remove_active(&self.server_object_rc());
                continue;
            };

            let dock = equipped_object
                .equipped_archetype()
                .archetype_equipped_object_base()
                .dock_info
                .borrow()[value.dock_index.get() as usize]
                .clone();

            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            equipped_object.get_launch_point(
                &mut position,
                &mut orientation,
                value.dock_index.get(),
            );

            let mut hardpoint: Option<Rc<EngineInstance>> = None;
            let mut mount_info = HardpointInfo::default();
            Hierarchy::find_hardpoint_in_object_space(
                ship.get_instance().as_ref(),
                Some("hpmount"),
                &mut hardpoint,
                &mut mount_info,
            );
            let mount = Transform::new(mount_info.orientation, mount_info.point);
            let world = ship
                .get_instance()
                .map(|instance| instance.transform())
                .unwrap_or(Transform::identity())
                * mount;

            let offset = world.translation - position;
            if offset.magnitude_squared() >= dock.radius.get() * dock.radius.get() {
                node = current.next();
                continue;
            }

            let r#type = self.get_object_type();
            if r#type == ObjectType::None
                || r#type == ObjectType::JumpGate
                || r#type == ObjectType::AirlockGate
                || r#type == ObjectType::JumpHole
            {
                self.required_system()
                    .jump_out(&ship, &self.server_equipped_object_rc());
            } else {
                let dock_type = dock.r#type.get();
                let lands = !(dock_type == TerminalType::MoorSmall
                    || dock_type == TerminalType::MoorMedium
                    || dock_type == TerminalType::MoorLarge);
                self.required_system().queue_dock(
                    Some(&ship),
                    Some(&self.server_equipped_object_rc()),
                    self.common_equipped_object().get_dock_target(),
                    lands,
                );
            }

            next = current.next();
            dockings.remove_node(&current);
            node = next;
            self.required_system()
                .remove_active(&self.server_object_rc());
        }
    }
    fn is_docking(&self, ship: ObjectId) -> bool {
        for docking in self.server_equipped_object_base().dockings.values() {
            if docking.ship_id.get() == ship {
                return true;
            }
        }
        false
    }
    fn initialize_equipment(&self) {
        self.connect_equipment();

        let equipped_object = self.common_equipped_object();
        let ignitions = equipped_object
            .equipped_archetype()
            .archetype_equipped_object_base()
            .fuse_ignitions
            .base
            .borrow()
            .clone();
        for fuse in ignitions {
            if equipped_object.get_hit_points() <= fuse.hit_points.get() {
                self.light_fuse(
                    ObjectId::none(),
                    fuse.fuse.get(),
                    SubObjectIds::ROOT,
                    fuse.start_time.get(),
                    -1.0,
                );
            }
        }

        let traverser = CollisionGroupTraverser::new();
        let manager = equipped_object
            .equipped_object_base()
            .collision_group_manager
            .clone();
        let mut group = manager.traverse(&traverser);
        while let Some(current) = group {
            let ignitions = current.fuse_ignitions().base.borrow().clone();
            for fuse in ignitions {
                if current.get_hit_points() <= fuse.hit_points.get() {
                    self.light_fuse(
                        ObjectId::none(),
                        fuse.fuse.get(),
                        current.get_id(),
                        fuse.start_time.get(),
                        -1.0,
                    );
                }
            }
            group = manager.traverse(&traverser);
        }
    }
    fn explode(&self) {
        let archetype = self.common_equipped_object().equipped_archetype();
        let explosion_archetype = archetype.archetype_root_base().explosion_archetype.get();
        if explosion_archetype.is_empty() {
            return;
        }

        let explosion = Archetype::get_explosion(explosion_archetype);
        if ServerObjectBase::is_damaging_explosion(explosion.as_ref()) {
            let event = ExplosionDamageEvent::new_explosion(
                explosion.expect("A damaging explosion exists."),
            );
            event.source_id.set(self.get_id());
            event.attacker_id.set(self.get_id());
            event.cause.set(DamageCause::Explosion);
            event.position.set(self.get_position());
            let simple: Rc<dyn GameObject> = self.common_simple_object();
            event
                .collision_group
                .set(PhysicsSystem::get_collision_group(&simple));
            self.required_system().explosion(&event);
        }
    }
    fn get_loot(&self, loot: &Rc<EquipmentItemVector>) {
        server_equipped_object_get_loot(self, loot)
    }
    fn drop_loot(&self, loot: &Rc<EquipmentItemVector>) {
        let items = loot.equip.borrow().clone();
        let mut launches: Vec<Rc<LootLaunch>> = Vec::with_capacity(items.len());

        let mut count = 0;
        for item in &items {
            if count >= ServerEquippedObjectBase::MAX_LOOT_PER_ITEM {
                break;
            }
            count += self.make_loot(item, &mut launches);
        }

        if !launches.is_empty() {
            self.required_system().create_loot(
                self.get_id(),
                LootKind::Dropped,
                &launches,
                launches.len() as u32,
            );
        }
    }
    fn connect_equipment(&self) {
        self.disconnect_equipment();

        for equipment in equipment_list(
            &self
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager,
            EquipType::All,
            false,
        ) {
            self.create_server_equipment(equipment.get_id());
        }
    }
    fn disconnect_equipment(&self) {
        let equipment = self
            .server_equipped_object_base()
            .equipment
            .borrow()
            .clone();
        for server in equipment {
            server.delete();
        }
        self.server_equipped_object_base()
            .equipment
            .borrow_mut()
            .clear();
    }
    fn create_server_equipment(&self, id: u16) {
        let equipment = self
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .require_by_id(id);
        let owner = self.server_equipped_object_rc();
        let server: Option<Rc<dyn ServerEquipment>> = match equipment.get_type() {
            EquipType::Tractor => Some(ServerTractor::new(&equipment, &owner)),
            EquipType::Thruster => Some(ServerThruster::new(&equipment, &owner)),
            EquipType::RepairDroid => Some(ServerRepairDroid::new(&equipment, &owner)),
            EquipType::Gun => Some(ServerGun::new(&equipment, &owner)),
            EquipType::MineDropper => Some(ServerMineDropper::new(&equipment, &owner)),
            EquipType::CountermeasureDropper => {
                Some(ServerCounterMeasureDropper::new(&equipment, &owner))
            }
            _ => None,
        };
        if let Some(server) = server {
            self.server_equipped_object_base()
                .equipment
                .borrow_mut()
                .push(server);
        }
    }
    fn find_server_equipment(&self, id: u16) -> Option<Rc<dyn ServerEquipment>> {
        let equipment = self
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(id);
        let servers = self
            .server_equipped_object_base()
            .equipment
            .borrow()
            .clone();
        for server in servers {
            let current = server.server_equipment_base().equipment.borrow().clone();
            if same_equip(current.as_ref(), equipment.as_ref()) {
                return Some(server);
            }
        }
        None
    }
    fn damage_root(&self, hit_points: f32, relative: bool, damage: &Rc<DamageList>) {
        if relative {
            if hit_points >= 0.0 {
                self.damage_hull(hit_points, damage);
            }
        } else if self.common_equipped_object().get_hit_points() - hit_points > 0.0 {
            self.damage_hull(hit_points, damage);
        }
    }
    fn destroy_group(
        &self,
        group: Option<&str>,
        fate: DamageEntrySubObjectFate,
        damage: &Rc<DamageList>,
    ) {
        let Some(archetype_group) = self
            .common_equipped_object()
            .equipped_object_base()
            .collision_group_manager
            .find_by_name(&CacheString::new_text(group))
        else {
            return;
        };
        self.destroy_collision_group(&archetype_group, fate, damage, true);
    }
    fn damage_group(
        &self,
        group: Option<&str>,
        hit_points: f32,
        relative: bool,
        damage: &Rc<DamageList>,
    ) {
        let Some(archetype_group) = self
            .common_equipped_object()
            .equipped_object_base()
            .collision_group_manager
            .find_by_name(&CacheString::new_text(group))
        else {
            return;
        };

        if relative {
            if hit_points >= 0.0 {
                self.damage_collision_group(&archetype_group, hit_points, damage);
            }
        } else {
            let loss = archetype_group.get_hit_points() - hit_points;
            if loss > 0.0 {
                self.damage_collision_group(&archetype_group, loss, damage);
            }
        }
    }
    fn destroy_hardpoint_attachment(
        &self,
        hardpoint: Option<&str>,
        fate: DamageEntrySubObjectFate,
        damage: &Rc<DamageList>,
    ) {
        let Some(equipment) = self
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_hardpoint(&CacheString::new_text(hardpoint))
        else {
            return;
        };
        self.destroy_equipment(&(equipment as Rc<dyn Equip>), fate, damage);
    }
    fn damage_hardpoint_attachment(
        &self,
        hardpoint: Option<&str>,
        hit_points: f32,
        relative: bool,
        damage: &Rc<DamageList>,
    ) {
        let Some(equipment) = self
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_hardpoint(&CacheString::new_text(hardpoint))
        else {
            return;
        };
        let equipment: Rc<dyn Equip> = equipment;

        if relative {
            self.damage_equipment(&equipment, hit_points, damage);
        } else {
            let loss = equipment.get_hit_points() - hit_points;
            if loss > 0.0 {
                self.damage_equipment(&equipment, loss, damage);
            }
        }
    }
    fn dump_cargo(&self, hardpoint: Option<&str>, damage: &Rc<DamageList>) {
        for equipment in equipment_list(
            &self
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager,
            EquipType::Cargo,
            false,
        ) {
            let cargo = cast_cargo(&equipment);
            if cargo.container.borrow().is_some() {
                continue;
            }

            let item = EquipmentItem::new();
            if !cargo.get_equipment_item(&item) {
                continue;
            }

            let inflictor = damage.inflictor_owner_player.get();
            let common = self.linked_space_object_base().link.common_object();
            if is_solar(common.as_ref())
                && !ServerEquippedObjectBase::loot_allowed(
                    inflictor,
                    common.as_ref().expect("The object has no common object."),
                )
            {
                continue;
            }

            if let Some(hardpoint) = hardpoint {
                item.set_hardpoint(&CacheString::new_text(Some(hardpoint)));
            }

            let mut loot: Vec<Rc<LootLaunch>> = Vec::new();
            if self.make_loot(&item, &mut loot) != 0 {
                self.required_system().create_loot(
                    self.get_id(),
                    LootKind::Dropped,
                    &loot,
                    loot.len() as u32,
                );
            }

            damage.add_damage_entry(cargo.get_id(), 0.0, DamageEntrySubObjectFate::Destroyed);
            ServerEquippedObjectBase::note_loot_visit(
                self.linked_space_object_base()
                    .link
                    .common_object()
                    .as_ref(),
                damage.inflictor_owner_player.get(),
            );
        }
    }
    fn destroy_shields(&self, damage: &Rc<DamageList>) {
        for shield in equipment_list(
            &self
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager,
            EquipType::Shield,
            false,
        ) {
            self.damage_shield(&shield, -1.0, damage);
        }
    }
    fn munition_hit_shield(
        &self,
        shield: &Rc<ShieldEquip>,
        munition: &Rc<ArchetypeMunition>,
        damage: &Rc<DamageList>,
    ) {
        let total = munition.hull_damage.get() * ShieldConstants::hull_damage_factor()
            + munition.energy_damage.get();
        self.damage_shield(
            &(shield.clone() as Rc<dyn Equip>),
            shield.get_weapon_modifier(munition.weapon_type.get()) * total,
            damage,
        );
    }
    fn process_explosion_damage_hull(
        &self,
        explosion: &Rc<ExplosionDamageEvent>,
        damage: &Rc<DamageList>,
    ) {
        server_equipped_object_process_explosion_damage_hull(self, explosion, damage)
    }
    fn process_explosion_damage_external(
        &self,
        explosion: &Rc<ExplosionDamageEvent>,
        damage: &Rc<DamageList>,
    ) {
        let equipped_object = self.common_equipped_object();

        let types = EquipType(EquipType::Attached.0 & !EquipType::Shield.0);
        for equipment in equipment_list(
            &equipped_object.equipped_object_base().equip_manager,
            types,
            false,
        ) {
            let attached = AttachedEquipBase::cast_equip(Some(&equipment))
                .expect("Unable to cast the equipment to attached equipment.");
            let mut radius = 0.0;
            let mut center = Vector::default();
            attached.get_radius(&mut radius);
            attached.get_center_of_mass(&mut center);
            let thirds = ServerObjectBase::explosion_thirds(
                &explosion.explosion,
                explosion.position.get(),
                center,
                radius,
            );
            if thirds != 0 {
                let hull = (thirds as f32 / 3.0) * explosion.explosion.hull_damage.get();
                let resistance = attached
                    .attached_equipment_archetype()
                    .archetype_root_base()
                    .explosion_resistance
                    .get();
                self.damage_equipment(&(attached as Rc<dyn Equip>), resistance * hull, damage);
            }
        }

        let groups = CollisionGroupTraverser::new();
        let manager = equipped_object
            .equipped_object_base()
            .collision_group_manager
            .clone();
        let mut group = manager.traverse(&groups);
        while let Some(current) = group {
            let mut radius = 0.0;
            let mut center = Vector::default();
            current.get_radius(&mut radius);
            current.get_center_of_mass(&mut center);
            let thirds = ServerObjectBase::explosion_thirds(
                &explosion.explosion,
                explosion.position.get(),
                center,
                radius,
            );
            if thirds != 0 {
                let hull = (thirds as f32 / 3.0) * explosion.explosion.hull_damage.get();
                self.damage_collision_group(
                    &current,
                    current.explosion_resistance() * hull,
                    damage,
                );
            }
            group = manager.traverse(&groups);
        }
    }
    fn process_explosion_damage_energy(
        &self,
        explosion: &Rc<ExplosionDamageEvent>,
        damage: &Rc<DamageList>,
    ) {
        let equipped_object = self.common_equipped_object();
        if equipped_object.equipped_object_base().max_power.get() < 0.0
            || explosion.explosion.energy_damage.get() == 0.0
        {
            return;
        }

        let mut center = Vector::default();
        let radius = equipped_object.get_physical_radius(&mut center);
        let thirds = ServerObjectBase::explosion_thirds(
            &explosion.explosion,
            explosion.position.get(),
            center,
            radius,
        );
        if thirds != 0 {
            let resistance = equipped_object
                .get_archetype()
                .archetype_root_base()
                .explosion_resistance
                .get();
            self.damage_energy(
                (thirds as f32 / 3.0) * explosion.explosion.energy_damage.get() * resistance,
                damage,
            );
        }
    }
    fn process_explosion_damage_shield(
        &self,
        explosion: &Rc<ExplosionDamageEvent>,
        damage: &Rc<DamageList>,
    ) -> bool {
        let mut shielded = false;
        let equipped_object = self.common_equipped_object();

        for equipment in equipment_list(
            &equipped_object.equipped_object_base().equip_manager,
            EquipType::Shield,
            false,
        ) {
            if !equipment.is_functioning() {
                continue;
            }
            shielded = true;

            let shield = AttachedEquipBase::cast_equip(Some(&equipment))
                .expect("Unable to cast the equipment to attached equipment.");
            let mut radius = 0.0;
            let mut center = Vector::default();
            shield.get_radius(&mut radius);
            shield.get_center_of_mass(&mut center);
            let thirds = ServerObjectBase::explosion_thirds(
                &explosion.explosion,
                explosion.position.get(),
                center,
                radius,
            );
            if thirds != 0 {
                let total = (explosion.explosion.hull_damage.get()
                    * ShieldConstants::hull_damage_factor()
                    + explosion.explosion.energy_damage.get())
                    * (thirds as f32 / 3.0);
                let resistance = shield
                    .attached_equipment_archetype()
                    .archetype_root_base()
                    .explosion_resistance
                    .get();
                self.damage_shield(&(shield as Rc<dyn Equip>), resistance * total, damage);
            }
        }
        shielded
    }
    fn destroy_cargo_pod(
        &self,
        pod: &Rc<dyn Equip>,
        fate: DamageEntrySubObjectFate,
        damage: &Rc<DamageList>,
    ) {
        let mut fate = fate;
        let cargo_pod = cast_cargo_pod(pod);
        if let Some(cargo) = cargo_pod.get_contents() {
            if fate == DamageEntrySubObjectFate::Loot
                || fate == DamageEntrySubObjectFate::LootSilent
            {
                let inflictor = damage.inflictor_owner_player.get();
                let common = self.linked_space_object_base().link.common_object();
                if !is_solar(common.as_ref())
                    || ServerEquippedObjectBase::loot_allowed(
                        inflictor,
                        common.as_ref().expect("The object has no common object."),
                    )
                {
                    let item = EquipmentItem::new();
                    if fate == DamageEntrySubObjectFate::Loot {
                        let message = EquipmentLootMessage::new();
                        message.system.set(self.required_system().get_id());
                        message.object.set(self.get_id());
                        message.inflictor.set(damage.inflictor_id.get());
                        cargo.get_equipment_item(&message.item);
                        Controllers::send_to_all(&(message.clone() as Rc<dyn ControllerMessage>));
                        item.copy_from(&message.item);
                    } else {
                        cargo.get_equipment_item(&item);
                    }

                    if item.get_count() > 0 && item.get_status() > 0.0 {
                        let loot = LootLaunch::new();
                        if self.make_equipment_loot(pod, &loot) {
                            loot.contents_hit_points.set(
                                item.get_status()
                                    * loot.contents().archetype_root_base().hit_points.get(),
                            );
                            loot.units.set(item.get_count() as u32);
                            let kind = if damage.cause.get() == DamageCause::Tractor {
                                LootKind::Jettisoned
                            } else {
                                LootKind::Dropped
                            };
                            self.required_system()
                                .create_loot(self.get_id(), kind, &[loot], 1);
                            ServerEquippedObjectBase::note_loot_visit(
                                self.linked_space_object_base()
                                    .link
                                    .common_object()
                                    .as_ref(),
                                damage.inflictor_owner_player.get(),
                            );
                        }
                    } else {
                        fate = DamageEntrySubObjectFate::Debris;
                    }
                }
                damage.add_damage_entry(cargo.get_id(), 0.0, DamageEntrySubObjectFate::Destroyed);
            } else if fate == DamageEntrySubObjectFate::Debris {
                self.destroy_equipment(
                    &(cargo as Rc<dyn Equip>),
                    DamageEntrySubObjectFate::Loot,
                    damage,
                );
            } else {
                damage.add_damage_entry(cargo.get_id(), 0.0, DamageEntrySubObjectFate::Destroyed);
            }
        }
        damage.add_damage_entry(pod.get_id(), 0.0, fate);
    }
    fn destroy_equipment(
        &self,
        equipment: &Rc<dyn Equip>,
        fate: DamageEntrySubObjectFate,
        damage: &Rc<DamageList>,
    ) {
        if equipment.is_destroyed() {
            return;
        }

        if equipment.get_type() == EquipType::CargoPod {
            self.destroy_cargo_pod(equipment, fate, damage);
            return;
        }

        let mut fate = fate;
        if fate == DamageEntrySubObjectFate::Loot || fate == DamageEntrySubObjectFate::LootSilent {
            let inflictor = damage.inflictor_owner_player.get();
            let common = self.linked_space_object_base().link.common_object();
            if !equipment.is_lootable()
                || equipment.is_disabled()
                || (is_solar(common.as_ref())
                    && !ServerEquippedObjectBase::loot_allowed(
                        inflictor,
                        common.as_ref().expect("The object has no common object."),
                    ))
            {
                fate = DamageEntrySubObjectFate::Debris;
            } else {
                let item = EquipmentItem::new();
                if fate == DamageEntrySubObjectFate::Loot {
                    let message = EquipmentLootMessage::new();
                    message.system.set(self.required_system().get_id());
                    message.object.set(self.get_id());
                    message.inflictor.set(damage.inflictor_id.get());
                    equipment.get_equipment_item(&message.item);
                    Controllers::send_to_all(&(message.clone() as Rc<dyn ControllerMessage>));
                    item.copy_from(&message.item);
                } else {
                    equipment.get_equipment_item(&item);
                }

                if item.get_count() > 0 && item.get_status() > 0.0 {
                    if AttachedEquipBase::cast_equip(Some(equipment)).is_some() {
                        let loot = LootLaunch::new();
                        if self.make_equipment_loot(equipment, &loot) {
                            let hit_points = item.get_status()
                                * loot.contents().archetype_root_base().hit_points.get();
                            loot.contents_hit_points.set(hit_points);
                            loot.hit_points.set(hit_points);
                            let kind = if damage.cause.get() == DamageCause::Tractor {
                                LootKind::Jettisoned
                            } else {
                                LootKind::Dropped
                            };
                            self.required_system()
                                .create_loot(self.get_id(), kind, &[loot], 1);
                        }
                    } else {
                        let mut loot: Vec<Rc<LootLaunch>> = Vec::new();
                        if self.make_loot(&item, &mut loot) != 0 {
                            self.required_system().create_loot(
                                self.get_id(),
                                LootKind::Dropped,
                                &loot,
                                loot.len() as u32,
                            );
                        }
                    }
                    ServerEquippedObjectBase::note_loot_visit(
                        self.linked_space_object_base()
                            .link
                            .common_object()
                            .as_ref(),
                        damage.inflictor_owner_player.get(),
                    );
                } else {
                    fate = DamageEntrySubObjectFate::Debris;
                }
            }
        }
        damage.add_damage_entry(equipment.get_id(), 0.0, fate);
    }
    fn damage_equipment(
        &self,
        equipment: &Rc<dyn Equip>,
        damage: f32,
        damage_list: &Rc<DamageList>,
    ) {
        if damage == 0.0 || equipment.is_destroyed() {
            return;
        }

        let mut damage = damage;
        let mut hit_points = damage_list.get_hit_points_left(equipment.get_id());
        if hit_points < 0.0 {
            hit_points = equipment.get_hit_points();
        }

        let mut new_hit_points = hit_points;
        if damage > 0.0 {
            if AttachedEquipBase::cast_equip(Some(equipment)).is_some()
                && self.common_simple_object().get_owner_player() != ClientId::none()
            {
                damage = ServerEquippedObjectBase::player_scaled(
                    &self.server_equipped_object_rc(),
                    damage / GameConstants::player_attached_equipment_hit_points_scale(),
                );
            }
            new_hit_points = if hit_points - damage > 0.0 {
                hit_points - damage
            } else {
                0.0
            };
        } else if damage < 0.0 {
            new_hit_points = 0.0;
        }

        if self.ignores_damage(damage_list) {
            let min_relative = 1.0 - self.get_max_hit_points_loss();
            let max_hit_points = equipment.get_max_hit_points();
            if (if max_hit_points != 0.0 {
                hit_points / max_hit_points
            } else {
                0.0
            }) < min_relative
            {
                new_hit_points = hit_points;
            } else if new_hit_points / max_hit_points < min_relative {
                new_hit_points = max_hit_points * min_relative;
            }
        }

        if new_hit_points == hit_points {
            return;
        }

        if new_hit_points > 0.0 {
            damage_list.add_damage_entry(
                equipment.get_id(),
                new_hit_points,
                DamageEntrySubObjectFate::Alive,
            );
            return;
        }

        let mut fate = DamageEntrySubObjectFate::Debris;
        if !GameMode::is_single_player()
            && self
                .common_equipped_object()
                .equipped_object_base()
                .recovers
                .get()
            && LauncherEquipBase::cast_equip_2(Some(equipment)).is_some()
        {
            fate = DamageEntrySubObjectFate::Alive;
        }
        self.destroy_equipment(equipment, fate, damage_list);
    }
    fn damage_shield(&self, shield: &Rc<dyn Equip>, damage: f32, damage_list: &Rc<DamageList>) {
        if damage == 0.0 || shield.is_destroyed() {
            return;
        }

        let mut damage = damage;
        let mut hit_points = damage_list.get_hit_points_left(shield.get_id());
        if hit_points < 0.0 {
            hit_points = shield.get_hit_points();
        }

        let mut new_hit_points = hit_points;
        if damage > 0.0 {
            damage =
                ServerEquippedObjectBase::player_scaled(&self.server_equipped_object_rc(), damage);
            new_hit_points = if hit_points - damage > 0.0 {
                hit_points - damage
            } else {
                0.0
            };
        } else if damage < 0.0 {
            new_hit_points = 0.0;
        }

        if self.ignores_damage(damage_list) {
            let max_loss = self.get_max_hit_points_loss();
            if max_loss > 0.0 {
                let max_hit_points = shield.get_max_hit_points();
                let new_relative = if max_hit_points != 0.0 {
                    new_hit_points / max_hit_points
                } else {
                    0.0
                };
                let relative = if max_hit_points != 0.0 {
                    hit_points / max_hit_points
                } else {
                    0.0
                };
                let min_relative = 1.0 - max_loss;
                if new_relative < min_relative {
                    new_hit_points = if relative < min_relative {
                        hit_points
                    } else {
                        shield.get_max_hit_points() * min_relative
                    };
                }
            } else {
                new_hit_points = hit_points;
            }
        }

        if new_hit_points != hit_points {
            damage_list.add_damage_entry(
                shield.get_id(),
                new_hit_points,
                DamageEntrySubObjectFate::Alive,
            );
        }
    }
    fn destroy_collision_group(
        &self,
        group: &Rc<CollisionGroupInstance>,
        fate: DamageEntrySubObjectFate,
        damage: &Rc<DamageList>,
        contents: bool,
    ) {
        if group.state.get() == CollisionGroupStatus::Dead
            || group.state.get() == CollisionGroupStatus::Destroyed
            || (group.get_hit_points() <= 0.0 && group.fate.get() == fate)
        {
            return;
        }

        if group.destroys_parent() {
            damage.destroyed.set(true);
            return;
        }

        self.damage_linked_equipment(group, damage);
        if contents {
            self.destroy_group_contents(group, damage);
        }
        damage.add_damage_entry(group.get_id(), 0.0, fate);
    }
    fn damage_collision_group(
        &self,
        group: &Rc<CollisionGroupInstance>,
        damage: f32,
        damage_list: &Rc<DamageList>,
    ) -> bool {
        if damage == 0.0
            || group.state.get() == CollisionGroupStatus::Dead
            || group.state.get() == CollisionGroupStatus::Destroyed
            || group.get_hit_points() <= 0.0
        {
            return false;
        }

        let mut hit_points = damage_list.get_hit_points_left(group.get_id());
        if hit_points < 0.0 {
            hit_points = group.get_hit_points();
        }

        let mut new_hit_points = hit_points;
        if damage > 0.0 {
            let mut scaled = damage;
            if let Some(armor) = self
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager
                .find_first(EquipType::Armor)
            {
                scaled = damage / cast_armor(&armor).armor_archetype().hit_points_scale.get();
            }

            if self.common_simple_object().get_owner_player() != ClientId::none() {
                scaled = ServerEquippedObjectBase::player_scaled(
                    &self.server_equipped_object_rc(),
                    scaled / GameConstants::player_collision_group_hit_points_scale(),
                );
            }
            new_hit_points = if hit_points - scaled > 0.0 {
                hit_points - scaled
            } else {
                0.0
            };
        } else if damage < 0.0 {
            new_hit_points = 0.0;
        }

        if self.ignores_damage(damage_list) {
            let min_relative = 1.0 - self.get_max_hit_points_loss();
            let max_hit_points = group.get_max_hit_points();
            if (if max_hit_points != 0.0 {
                hit_points / max_hit_points
            } else {
                0.0
            }) < min_relative
            {
                new_hit_points = hit_points;
            } else if (if max_hit_points != 0.0 {
                new_hit_points / max_hit_points
            } else {
                0.0
            }) < min_relative
            {
                new_hit_points = max_hit_points * min_relative;
            }
        }

        let mut destroyed = false;
        if new_hit_points != hit_points {
            let burning =
                self.is_fuse_burning() && damage_list.cause.get() < DamageCause::NonCombat;
            if new_hit_points <= 0.0 && !burning {
                self.destroy_collision_group(
                    group,
                    DamageEntrySubObjectFate::Debris,
                    damage_list,
                    true,
                );
                destroyed = true;
            } else {
                damage_list.add_damage_entry(
                    group.get_id(),
                    new_hit_points,
                    DamageEntrySubObjectFate::Alive,
                );
                destroyed = new_hit_points <= 0.0;
            }
        }

        (group.is_root_health_proxy() && self.damage_hull(damage, damage_list)) || destroyed
    }
    fn damage_linked_equipment(&self, group: &Rc<CollisionGroupInstance>, damage: &Rc<DamageList>) {
        let r#type = group.linked_equipment_type();
        if r#type == EquipType::None {
            return;
        }

        if r#type == EquipType::Shield {
            Log::error("Implement me!  Linked shield damage!");
            return;
        }

        let equipped_object = self.common_equipped_object();
        for equipment in equipment_list(
            &equipped_object.equipped_object_base().equip_manager,
            r#type,
            false,
        ) {
            self.damage_equipment(
                &equipment,
                group.linked_equipment_damage() * equipment.get_max_hit_points(),
                damage,
            );
        }
    }
    fn destroy_group_contents(&self, group: &Rc<CollisionGroupInstance>, damage: &Rc<DamageList>) {
        let equipped_object = self.common_equipped_object();

        for equipment in equipment_list(
            &equipped_object.equipped_object_base().equip_manager,
            EquipType::External,
            false,
        ) {
            let external = ExternalEquipBase::cast(Some(&equipment))
                .expect("Unable to cast the equipment to external equipment.");
            if group.is_instance_in_group(external.get_parent_connector(false).as_ref()) {
                let r#type = equipment.get_type();
                if r#type != EquipType::Light && r#type != EquipType::AttachedFx {
                    self.destroy_equipment(&equipment, DamageEntrySubObjectFate::Destroyed, damage);
                }
            }
        }

        let groups = CollisionGroupTraverser::new();
        let manager = equipped_object
            .equipped_object_base()
            .collision_group_manager
            .clone();
        let mut other = manager.traverse(&groups);
        while let Some(current) = other {
            if group.get_id() != current.get_id()
                && group.is_instance_in_group(current.get_root_instance().as_ref())
            {
                self.destroy_collision_group(
                    &current,
                    DamageEntrySubObjectFate::Destroyed,
                    damage,
                    false,
                );
            }
            other = manager.traverse(&groups);
        }
    }
    fn damage_energy(&self, damage: f32, damage_list: &Rc<DamageList>) {
        if damage == 0.0 {
            return;
        }

        let equipped_object = self.common_equipped_object();
        if equipped_object.equipped_object_base().max_power.get() <= 0.0 {
            return;
        }

        let mut damage = damage;
        let mut power = damage_list.get_hit_points_left(SubObjectIds::POWER);
        if power < 0.0 {
            power = equipped_object.equipped_object_base().power.get();
        }

        let mut new_power = power;
        if damage > 0.0 {
            damage =
                ServerEquippedObjectBase::player_scaled(&self.server_equipped_object_rc(), damage);
            new_power = if power - damage > 0.0 {
                power - damage
            } else {
                0.0
            };
        } else if damage < 0.0 {
            new_power = 0.0;
        }

        if self.ignores_damage(damage_list) {
            let max_power = equipped_object.equipped_object_base().max_power.get();
            let min_relative = 1.0 - self.get_max_hit_points_loss();
            let scale = 1.0 / max_power;
            if power * scale < min_relative {
                new_power = power;
            } else if new_power * scale < min_relative {
                new_power = min_relative * max_power;
            }
        }

        if new_power == power {
            return;
        }
        damage_list.add_damage_entry(
            SubObjectIds::POWER,
            new_power,
            DamageEntrySubObjectFate::Alive,
        );
    }
    fn apply_hull_damage(&self, damage: &Rc<DamageList>, entry: DamageEntry) {
        let equipped_object = self.common_equipped_object();
        let archetype_hit_points = equipped_object
            .equipped_archetype()
            .archetype_root_base()
            .hit_points
            .get();

        let message = DamageMessage::new();
        message.system.set(self.required_system().get_id());
        message.inflictor.set(damage.inflictor_id.get());
        message.object.set(self.get_id());
        message.cause.set(damage.cause.get());
        message
            .damage
            .set(equipped_object.get_hit_points() - entry.health);
        message
            .relative_damage
            .set(message.damage.get() / archetype_hit_points);
        message
            .relative_health
            .set(entry.health / archetype_hit_points);
        ServerEquippedObjectBase::send_damage(&equipped_object, &message);

        if equipped_object.get_hit_points() != entry.health {
            let inflictor = damage.inflictor_id.get();
            let hit_points = equipped_object.get_hit_points();
            let fuse_ignitions = equipped_object
                .equipped_archetype()
                .archetype_equipped_object_base()
                .fuse_ignitions
                .clone();
            ServerEquippedObjectBase::burn_fuses(
                &fuse_ignitions,
                hit_points,
                entry.health,
                &mut |fuse| {
                    self.light_fuse(
                        inflictor,
                        fuse.fuse.get(),
                        SubObjectIds::ROOT,
                        fuse.start_time.get(),
                        -1.0,
                    );
                },
                &mut |fuse| {
                    self.unlight_fuse(fuse.fuse.get(), SubObjectIds::ROOT, fuse.start_time.get());
                },
            );
        }

        server_object_apply_damage_entry(self, entry);
    }
    fn apply_equipment_damage(&self, damage: &Rc<DamageList>, entry: DamageEntry) {
        let equipped_object = self.common_equipped_object();
        let Some(equipment) = equipped_object
            .equipped_object_base()
            .equip_manager
            .find_by_id(entry.sub_object_id)
        else {
            return;
        };
        if equipment.is_destroyed() {
            return;
        }

        if f64::from(equipment.get_relative_health()) > 0.0
            && LauncherEquipBase::cast_equip_2(Some(&equipment)).is_some()
        {
            let launcher = self
                .find_server_equipment(entry.sub_object_id)
                .map(|server| {
                    cast_server_launcher(&server)
                        .expect("Unable to cast the server equipment to a launcher.")
                });
            if let Some(launcher) = launcher {
                launcher
                    .server_launcher_base()
                    .last_damage_time
                    .set(Timing::read());
            }
        }

        let message = DamageMessage::new();
        message.system.set(self.required_system().get_id());
        message.inflictor.set(damage.inflictor_id.get());
        message.object.set(self.get_id());
        message.cause.set(damage.cause.get());
        message.equipment_type.set(equipment.get_type());
        message
            .damage
            .set(equipment.get_hit_points() - entry.health);
        let max_hit_points = equipment.get_max_hit_points();
        message.relative_damage.set(if max_hit_points != 0.0 {
            message.damage.get() / max_hit_points
        } else {
            0.0
        });
        message.relative_health.set(if max_hit_points != 0.0 {
            entry.health / max_hit_points
        } else {
            0.0
        });
        ServerEquippedObjectBase::send_damage(&equipped_object, &message);

        if damage.cause.get() == DamageCause::ShieldBattery {
            cast_shield(&equipment).shield_battery_boost(entry.health);
        } else if equipment.get_type() == EquipType::Cargo
            && cast_cargo(&equipment).get_count() > 1
            && entry.health == 0.0
        {
            cast_cargo(&equipment).remove_from_stack(1);
        } else {
            equipment.set_hit_points(entry.health);
        }
    }
    fn apply_group_damage(&self, damage: &Rc<DamageList>, entry: &mut DamageEntry) {
        let equipped_object = self.common_equipped_object();
        let group = equipped_object
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(entry.sub_object_id)
            .unwrap_or_else(|| {
                panic!("The object has no collision group {}.", entry.sub_object_id)
            });
        if entry.fate != DamageEntrySubObjectFate::Alive {
            self.server_equipped_object_base().dockings.clear();
            if entry.fate == DamageEntrySubObjectFate::Loot {
                Log::warning("Persistent collision groups not supported.");
            }
        }

        let message = DamageMessage::new();
        message.system.set(self.required_system().get_id());
        message.inflictor.set(damage.inflictor_id.get());
        message.object.set(self.get_id());
        message.group_type.set(group.get_collision_group_type());
        message.cause.set(damage.cause.get());
        message.damage.set(group.get_hit_points() - entry.health);
        let max_hit_points = group.get_max_hit_points();
        message.relative_damage.set(if max_hit_points != 0.0 {
            message.damage.get() / max_hit_points
        } else {
            0.0
        });
        message.relative_health.set(if max_hit_points != 0.0 {
            entry.health / max_hit_points
        } else {
            0.0
        });
        ServerEquippedObjectBase::send_damage(&equipped_object, &message);

        if group.get_hit_points() != entry.health {
            let inflictor = damage.inflictor_id.get();
            let id = group.get_id();
            let hit_points = group.get_hit_points();
            let fuse_ignitions = group.fuse_ignitions();
            ServerEquippedObjectBase::burn_fuses(
                &fuse_ignitions,
                hit_points,
                entry.health,
                &mut |fuse| {
                    self.light_fuse(inflictor, fuse.fuse.get(), id, fuse.start_time.get(), -1.0);
                },
                &mut |fuse| {
                    self.unlight_fuse(fuse.fuse.get(), id, fuse.start_time.get());
                },
            );
        }

        if self.is_fuse_burning() && damage.cause.get() < DamageCause::NonCombat {
            entry.fate = DamageEntrySubObjectFate::Alive;
        }

        group.set_hit_points(entry.health);
    }
    fn apply_energy_damage(&self, damage: &Rc<DamageList>, entry: DamageEntry) {
        let equipped_object = self.common_equipped_object();
        let base = equipped_object.equipped_object_base();

        let message = DamageMessage::new();
        message.system.set(self.required_system().get_id());
        message.inflictor.set(damage.inflictor_id.get());
        message.object.set(self.get_id());
        message.equipment_type.set(EquipType::Power);
        message.cause.set(damage.cause.get());
        message.damage.set(base.power.get() - entry.health);
        message
            .relative_damage
            .set(message.damage.get() / base.max_power.get());
        message
            .relative_health
            .set(entry.health / base.max_power.get());
        ServerEquippedObjectBase::send_damage(&equipped_object, &message);

        base.power.set(entry.health);
    }
    fn make_loot(&self, item: &Rc<EquipmentItem>, loot: &mut Vec<Rc<LootLaunch>>) -> i32 {
        let Some(equipment) = Archetype::get_equipment(item.get_archetype_id()) else {
            return 0;
        };

        let launch = LootLaunch::new();
        launch.set_contents(equipment.clone());
        launch
            .contents_hit_points
            .set(item.get_status() * launch.contents().archetype_root_base().hit_points.get());
        launch.set_crate(
            equipment
                .get_loot_appearance()
                .expect("The loot launch has no crate."),
        );
        launch
            .hit_points
            .set(launch.crate_().archetype_root_base().hit_points.get());
        launch.temporary.set(item.temporary.get());
        launch.orientation.set(self.get_orientation());
        launch.position.set(self.get_position());

        if !item.is_internal() {
            let equipped = self
                .common_equipped_object()
                .equipped_object_base()
                .equip_manager
                .find_by_id(item.get_id());
            let mut external: Option<Rc<dyn ExternalEquip>> = None;
            if let Some(equipped) = equipped {
                external = if equipped.get_type() == EquipType::Cargo {
                    cast_cargo(&equipped)
                        .container
                        .borrow()
                        .clone()
                        .map(|container| container as Rc<dyn ExternalEquip>)
                } else {
                    ExternalEquipBase::cast(Some(&equipped))
                };
            }

            let mut position = launch.position.get();
            if let Some(external) = external {
                external.get_center_of_mass(&mut position);
            } else {
                Hierarchy::hardpoint_position(
                    self.get_instance().as_ref(),
                    Some(&item.get_hardpoint().value()),
                    &mut position,
                );
            }
            launch.position.set(position);
        }

        let id_maker = IdMaker::get_instance();
        let mut count = 0;
        let mut units = item.get_count();
        let per_loot = equipment
            .archetype_equipment_base()
            .units_per_container
            .get();
        while units > 0 {
            if !item.temporary.get() && count >= ServerEquippedObjectBase::MAX_LOOT_PER_ITEM {
                break;
            }

            launch.id.set(id_maker.allocate_object_id());
            launch.units.set(if (units as u32) <= per_loot {
                units as u32
            } else {
                per_loot
            });

            let mut velocity = self.get_velocity();
            let speed = f64::from(GameRandom::next_single());
            velocity += RandomPoints::on_unit_sphere()
                * ((speed + speed) as f32)
                * ServerEquippedObjectBase::LOOT_LAUNCH_SPEED;
            launch.velocity.set(velocity);

            let orientation = launch.orientation.get();
            let spin =
                orientation.get_i() * ((f64::from(GameRandom::next_single()) * 0.8 - 0.4) as f32);
            launch.angular_velocity.set(
                orientation.get_k() * ((f64::from(GameRandom::next_single()) * 0.8 - 0.4) as f32)
                    + spin,
            );

            loot.push(LootLaunch::duplicate(&launch));
            count += 1;
            units -= launch.units.get() as i32;
        }
        count
    }
    fn make_equipment_loot(&self, equipment: &Rc<dyn Equip>, loot: &Rc<LootLaunch>) -> bool {
        let attached = AttachedEquipBase::cast_equip(Some(equipment))
            .expect("Unable to cast the equipment to attached equipment.");

        loot.id.set(IdMaker::get_instance().allocate_object_id());
        loot.set_crate(equipment.get_archetype());
        loot.hit_points.set(equipment.get_hit_points());
        if equipment.get_type() == EquipType::CargoPod {
            let cargo = cast_cargo_pod(equipment)
                .get_contents()
                .expect("The cargo pod is empty.");
            loot.set_contents(cargo.get_archetype());
            loot.contents_hit_points.set(cargo.get_hit_points());
            loot.units.set(cargo.get_count());
        } else {
            loot.contents_hit_points.set(loot.hit_points.get());
            loot.set_contents(loot.crate_());
            loot.units.set(1);
        }

        let mut position = loot.position.get();
        attached.get_center_of_mass(&mut position);
        loot.position.set(position);
        let index = attached.get_root_instance();
        loot.position.set(
            index
                .as_ref()
                .map(|instance| instance.position())
                .unwrap_or_default(),
        );
        loot.orientation.set(
            index
                .as_ref()
                .map(|instance| instance.orientation())
                .unwrap_or(Matrix3::identity()),
        );

        let mut linear = Vector::default();
        let mut impulse = Vector::default();
        let mut angular = Vector::default();
        ExplosiveImpulses::compute(index.as_ref(), &mut linear, &mut impulse, &mut angular);
        let archetype = attached.attached_equipment_archetype();
        impulse *= archetype
            .archetype_attached_equipment_base()
            .child_impulse
            .get()
            / archetype.archetype_root_base().mass.get();
        impulse *= (f64::from(GameRandom::next_single()) * 0.5 + 0.75) as f32;

        let mut velocity = loot.velocity.get();
        attached.get_velocity(&mut velocity);
        velocity += impulse;
        loot.velocity.set(velocity);

        let spin_z = GameRandom::next_single();
        let spin_y = GameRandom::next_single();
        let spin_x = GameRandom::next_single();
        let mut angular_velocity = Vector::new(spin_x, spin_y, spin_z);
        angular_velocity *= ((f64::from(GameRandom::next_single()) * 3.0 + 2.0)
            / f64::from(angular_velocity.magnitude())) as f32;
        loot.angular_velocity.set(angular_velocity);
        loot.temporary.set(equipment.is_temporary());
        true
    }
    fn light_fuse(
        &self,
        inflictor: ObjectId,
        fuse: IdString,
        sub_object: u16,
        start_time: f32,
        lifetime: f32,
    ) -> bool {
        server_equipped_object_light_fuse(self, inflictor, fuse, sub_object, start_time, lifetime)
    }
    fn unlight_fuse(&self, fuse: IdString, sub_object: u16, start_time: f32) {
        let fuses = self.server_equipped_object_base().fuses.borrow().clone();
        for lighted in fuses {
            if lighted.get_name().id == fuse.id {
                if lighted.un_burn(sub_object, start_time)
                    && let Some(system) = self.get_system()
                {
                    let packet = BurnFusePacket::new();
                    packet.object.set(self.get_id());
                    packet.fuse_id.set(fuse.id);
                    packet.sub_object.set(sub_object);
                    packet.time.set(start_time);
                    packet.ignite.set(false);
                    system.burn_fuse(&packet);
                }
                return;
            }
        }
    }
    fn is_fuse_burning(&self) -> bool {
        let fuses = self.server_equipped_object_base().fuses.borrow().clone();
        for fuse in fuses {
            if fuse.is_death_fuse() && !fuse.is_spent() {
                return true;
            }
        }
        false
    }
    fn decay_cargo(&self, delta: f32) {
        let equipped_object = self.common_equipped_object();

        let common: Rc<dyn GameObject> = equipped_object.clone();
        if is_solar(Some(&common))
            || !equipped_object
                .equipped_object_base()
                .equip_manager
                .has_decaying_cargo()
        {
            return;
        }
        let owner = self.common_simple_object().get_owner_player();
        let players = ServerModule::current().players.clone();
        if players.is_logged_in(owner) && players.get(owner).trade_offer.borrow().is_some() {
            return;
        }

        let damage = DamageList::new();
        damage.cause.set(DamageCause::Decay);

        for equipment in equipment_list(
            &equipped_object.equipped_object_base().equip_manager,
            EquipType::Cargo,
            false,
        ) {
            let cargo = cast_cargo(&equipment);
            if cargo.get_count() == 0 {
                continue;
            }

            let loss = cargo.get_decay_damage_per_second() * delta;
            if loss > 0.0 {
                let hit_points = if cargo.get_hit_points() - loss > 0.0 {
                    cargo.get_hit_points() - loss
                } else {
                    0.0
                };
                let fate = if hit_points == 0.0 && cargo.get_count() == 1 {
                    DamageEntrySubObjectFate::Destroyed
                } else {
                    DamageEntrySubObjectFate::Alive
                };
                damage.add_damage_entry(cargo.get_id(), hit_points, fate);
            }
        }

        if !damage.damage_entries.borrow().is_empty() {
            self.apply_damage_list(&damage);
        }
    }
}

pub fn server_equipped_object_destruct_default<This: ServerEquippedObject + ?Sized>(this: &This) {
    let base = this.server_equipped_object_base();
    base.dockings.clear();
    this.disconnect_equipment();
    let fuses = base.fuses.borrow().clone();
    for fuse in fuses {
        fuse.delete();
    }
    server_object_destruct_default(this);
}

pub fn server_equipped_object_is_dying<This: ServerEquippedObject + ?Sized>(this: &This) -> bool {
    this.is_fuse_burning()
}

pub fn server_equipped_object_fire_weapons<This: ServerEquippedObject + ?Sized>(
    this: &This,
    guns: &[u16],
    count: u32,
    target: Option<Vector>,
    client: ClientId,
) {
    if this.get_system().is_none() || this.is_dead() {
        return;
    }

    let base = this.server_equipped_object_base();
    let mut fired = base.fired.borrow_mut().take().unwrap_or_default();
    fired.clear();
    let mut gun_target: Option<Rc<dyn SimpleObject>> = None;
    let mut gun_sub_target = SubObjectIds::NONE;

    for gun_index in 0..count {
        let Some(server) = this.find_server_equipment(guns[gun_index as usize]) else {
            continue;
        };

        let equipment = server.server_equipment_base().equipment.borrow().clone();
        let Some(equipment) = equipment else {
            continue;
        };
        let Some(launcher_equipment) = LauncherEquipBase::cast_equip_2(Some(&equipment)) else {
            continue;
        };
        let launcher = cast_server_launcher(&server)
            .expect("Unable to cast the server equipment to a launcher.");

        let launched = if client == ClientId::local() || client == ClientId::none() {
            if target.is_none()
                || launcher_equipment
                    .required_projectile()
                    .archetype_projectile_base()
                    .force_gun_orientation
                    .get()
            {
                launcher.fire_forward(client);
                continue;
            }
            launcher.fire(ServerEquippedObjectBase::require_target(target))
        } else {
            launcher.fire_remote(ServerEquippedObjectBase::require_target(target))
        };

        let gun = if launched {
            GunEquip::cast_equip_3(Some(&equipment))
        } else {
            None
        };
        if let Some(gun) = gun
            && gun.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::None
        {
            fired.push(gun.get_id());
            if gun_target.is_none() {
                gun.get_target(&mut gun_target, &mut gun_sub_target);
            }
        }
    }

    if !fired.is_empty() {
        let mut position = ServerEquippedObjectBase::require_target(target);
        if !GameMode::is_single_player()
            && let Some(gun_target) = &gun_target
        {
            let transform = gun_target.get_transform();
            position = transform
                .inverse_rotate_translate(ServerEquippedObjectBase::require_target(target));
        }
        this.required_system()
            .guns_fired(this.get_id(), &fired, position, client);
    }
    *base.fired.borrow_mut() = Some(fired);
}

pub fn server_equipped_object_tractor_single<This: ServerEquippedObject + ?Sized>(
    this: &This,
    tractor: u16,
    object: Option<&Rc<dyn SpaceObject>>,
    client: ClientId,
) -> ObjectResult {
    let Some(system) = this.get_system() else {
        return ObjectResult::Failed;
    };
    if this.is_dead() {
        return ObjectResult::Failed;
    }
    let Some(object) = object else {
        return ObjectResult::Invalid;
    };

    let mut result = ObjectResult::Ok;
    let mut client = client;
    if client == ClientId::local() {
        client = ClientId::none();
    }

    if !GameMode::is_single_player() || client == ClientId::none() {
        let beam = TractorEquip::cast(
            this.common_equipped_object()
                .equipped_object_base()
                .equip_manager
                .find_by_id(tractor)
                .as_ref(),
        );
        match beam {
            None => result = ObjectResult::NotFound,
            Some(beam) => {
                if beam.add_target(
                    Loot::cast_game_object(object.get_common_object().as_ref()).as_ref(),
                ) != TractorFailureCode::Ok
                {
                    result = ObjectResult::Failed;
                }
            }
        }
    }

    if client != ClientId::none() || result == ObjectResult::Ok {
        let request = TractorRequest::new();
        request.ship.set(this.get_id());
        request.tractor.set(tractor);
        request.objects.borrow_mut().push(object.get_id());
        system.tractor_objects(client, &request);
    }
    result
}

pub fn server_equipped_object_tractor_objects<This: ServerEquippedObject + ?Sized>(
    this: &This,
    tractor: u16,
    objects: &[Rc<dyn SpaceObject>],
    client: ClientId,
) {
    let Some(system) = this.get_system() else {
        return;
    };
    if this.is_dead() {
        return;
    }

    let mut result = ObjectResult::Ok;
    let mut client = client;
    if client == ClientId::local() {
        client = ClientId::none();
    }

    if !GameMode::is_single_player() || client == ClientId::none() {
        let beam = TractorEquip::cast(
            this.common_equipped_object()
                .equipped_object_base()
                .equip_manager
                .find_by_id(tractor)
                .as_ref(),
        );
        match beam {
            None => result = ObjectResult::NotFound,
            Some(beam) => {
                let mut count = 0;
                for object in objects {
                    if beam.add_target(
                        Loot::cast_game_object(object.get_common_object().as_ref()).as_ref(),
                    ) == TractorFailureCode::Ok
                    {
                        count += 1;
                    }
                }
                if count == 0 {
                    result = ObjectResult::Invalid;
                }
            }
        }
    }

    if client != ClientId::none() || result == ObjectResult::Ok {
        let request = TractorRequest::new();
        request.ship.set(this.get_id());
        request.tractor.set(tractor);
        for object in objects {
            request.objects.borrow_mut().push(object.get_id());
        }
        system.tractor_objects(client, &request);
    }
}

pub fn server_equipped_object_set_gun_target<This: ServerEquippedObject + ?Sized>(
    this: &This,
    gun: u16,
    target: Option<&Rc<dyn SpaceObject>>,
    sub_object_id: u16,
    client: ClientId,
) {
    let Some(system) = this.get_system() else {
        return;
    };
    if this.is_dead() {
        return;
    }

    let mut result = ObjectResult::Ok;
    let mut client = client;
    if client == ClientId::local() {
        client = ClientId::none();
    }

    let mut set = false;
    if !GameMode::is_single_player() || client == ClientId::none() {
        let equipment = this
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(gun);
        match equipment {
            Some(equipment) if !equipment.is_destroyed() => {
                match GunEquip::cast_equip_3(Some(&equipment)) {
                    None => result = ObjectResult::Invalid,
                    Some(gun_equipment) => {
                        let simple = target.and_then(|target| {
                            SimpleObjectBase::cast(target.get_common_object().as_ref())
                        });
                        set = gun_equipment.set_target(simple.as_ref(), sub_object_id);
                    }
                }
            }
            _ => result = ObjectResult::NotFound,
        }
    }

    if client != ClientId::none() || (set && result == ObjectResult::Ok) {
        system.set_gun_target(this.get_id(), gun, target, sub_object_id, client);
    }
}

pub fn server_equipped_object_toggle_item<This: ServerEquippedObject + ?Sized>(
    this: &This,
    id: u16,
    activate: bool,
    client: ClientId,
) {
    let Some(system) = this.get_system() else {
        return;
    };
    if this.is_dead() {
        return;
    }

    let mut result = ObjectResult::Ok;
    let mut client = client;
    if client == ClientId::local() {
        client = ClientId::none();
    }

    let mut changed = false;
    if !GameMode::is_single_player() || client == ClientId::none() {
        let equipment = this
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(id);
        match equipment {
            Some(equipment) if !equipment.is_destroyed() => {
                if !activate
                    && equipment.get_type() == EquipType::Engine
                    && ServerEquippedObjectBase::is_thrusting(&cast_ship(
                        this.common_simple_object(),
                    ))
                {
                    result = ObjectResult::Failed;
                } else if equipment.is_active() != activate {
                    equipment.activate(activate);
                    changed = true;
                }
            }
            _ => result = ObjectResult::NotFound,
        }
    }

    if client != ClientId::none() || (changed && result == ObjectResult::Ok) {
        system.activate_equipment(this.get_id(), id, activate, client);
    }
}

pub fn server_equipped_object_use_item<This: ServerEquippedObject + ?Sized>(
    this: &This,
    id: u16,
    count: u32,
    _client: ClientId,
) -> ObjectResult {
    let Some(system) = this.get_system() else {
        return ObjectResult::Failed;
    };
    if this.is_dead() {
        return ObjectResult::Failed;
    }

    let Some(cargo) = CargoEquip::cast(
        this.common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(id)
            .as_ref(),
    ) else {
        Log::warning("UseItem: the target item of the client's request was not found.");
        return ObjectResult::NotFound;
    };

    let mut count = count;
    if cargo.get_count() < count {
        count = cargo.get_count();
    }

    let used = match cargo.get_archetype().get_class_type() {
        ArchetypeClassType::RepairKit => this.use_repair_kits(&cargo.get_archetype(), count as i32),
        ArchetypeClassType::ShieldBattery => {
            this.use_shield_batteries(&cargo.get_archetype(), count as i32)
        }
        _ => return ObjectResult::Failed,
    };

    if used <= 0 {
        return ObjectResult::Failed;
    }

    cargo.remove_from_stack(used as u32);
    system.use_item(&this.server_object_rc(), id, used as u32);
    ObjectResult::Ok
}

pub fn server_equipped_object_kill<This: ServerEquippedObject + ?Sized>(this: &This) {
    let mut docking_index = 0;
    while docking_index < this.server_equipped_object_base().dockings.count() {
        this.required_system()
            .remove_active(&this.server_object_rc());
        docking_index += 1;
    }

    if !GameMode::is_single_player()
        || this.common_simple_object().get_owner_player() == ClientId::none()
    {
        this.common_equipped_object()
            .disconnect_object(Some(&this.space_object_rc()));
    }

    server_object_kill(this);
}

pub fn server_equipped_object_update<This: ServerEquippedObject + ?Sized>(
    this: &This,
    delta: f32,
) -> bool {
    if !server_object_update(this, delta) {
        return false;
    }

    let base = this.server_equipped_object_base();
    if this
        .common_equipped_object()
        .equipped_object_base()
        .recovers
        .get()
    {
        let now = Timing::read();

        let damage = DamageList::new();
        damage.cause.set(DamageCause::Recovery);
        if f64::from(this.common_equipped_object().get_relative_health()) <= 0.0
            && now - base.base.last_damage_time.get() > ServerEquippedObjectBase::RECOVERY_TIME
        {
            damage.add_damage_entry(
                SubObjectIds::ROOT,
                this.common_equipped_object().get_max_hit_points(),
                DamageEntrySubObjectFate::Alive,
            );
        }

        let equipment = base.equipment.borrow().clone();
        for server in equipment {
            let current = server.server_equipment_base().equipment.borrow().clone();
            if let Some(launcher) = LauncherEquipBase::cast_equip_2(current.as_ref())
                && launcher.is_disabled()
            {
                let server_launcher = cast_server_launcher(&server)
                    .expect("Unable to cast the server equipment to a launcher.");
                if now
                    - server_launcher
                        .server_launcher_base()
                        .last_damage_time
                        .get()
                    > ServerEquippedObjectBase::RECOVERY_TIME
                {
                    damage.add_damage_entry(
                        launcher.get_id(),
                        launcher.get_max_hit_points(),
                        DamageEntrySubObjectFate::Alive,
                    );
                }
            }
        }

        if !damage.damage_entries.borrow().is_empty() {
            this.apply_damage_list(&damage);
        }
    }

    this.update_docking();

    let equipment = base.equipment.borrow().clone();
    for server in equipment {
        server.update(delta);
    }

    base.decay_timer.set(base.decay_timer.get() + delta);
    if base.decay_timer.get() > ServerEquippedObjectBase::CARGO_DECAY_INTERVAL {
        this.decay_cargo(base.decay_timer.get());
        base.decay_timer.set(0.0);
    }

    let mut index = 0;
    loop {
        let fuse = base.fuses.borrow().get(index).cloned();
        let Some(fuse) = fuse else {
            break;
        };
        fuse.burn(delta);
        index += 1;
    }

    !this.is_dead()
}

pub fn server_equipped_object_object_destroyed<This: ServerEquippedObject + ?Sized>(
    this: &This,
    r#type: DestroyType,
    killer: ObjectId,
) -> bool {
    let base = this.server_equipped_object_base();
    if !base.dying.get() {
        base.dying.set(true);
        if this.common_simple_object().get_owner_player() == ClientId::none() {
            if r#type == DestroyType::Fuse {
                let fuse = DeathFuseMessage::new();
                fuse.system.set(this.required_system().get_id());
                fuse.object.set(this.get_id());
                fuse.time.set(0.0);
                Controllers::send_to_all(&(fuse.clone() as Rc<dyn ControllerMessage>));

                if fuse.time.get() > 0.0
                    && this.light_fuse(
                        killer,
                        GameConstants::death_comm_fuse(),
                        SubObjectIds::NONE,
                        0.0,
                        fuse.time.get(),
                    )
                {
                    if let Some(behavior) = this.common_equipped_object().get_behavior_interface() {
                        let ship = this.get_id();
                        let dying = Rc::new_cyclic(|weak| DyingEvent {
                            this: weak.clone(),
                            base: BehaviorEventBase::new(),
                            ship,
                        });
                        behavior.receive(&(dying as Rc<dyn BehaviorEvent>));
                    }

                    let mut docking_index = 0;
                    while docking_index < base.dockings.count() {
                        this.required_system()
                            .remove_active(&this.server_object_rc());
                        docking_index += 1;
                    }

                    this.common_equipped_object()
                        .disconnect_object(Some(&this.space_object_rc()));
                    return false;
                }
            }
        } else if !GameMode::is_single_player() && r#type == DestroyType::Fuse && this.is_player() {
            ServerChat::send_group_message_to_all(
                GroupMessageType::MemberDied,
                this.get_owner_player(),
            );
        }
    }

    this.common_simple_object().set_hit_points(0.0);

    let destroyed = ObjectDestroyedMessage::new();
    destroyed.object.set(this.get_id());
    destroyed.killer.set(killer);
    destroyed.system.set(this.required_system().get_id());
    destroyed.r#type.set(r#type);
    destroyed
        .owner_player
        .set(this.common_simple_object().get_owner_player());
    destroyed.position.set(this.get_position());
    if r#type == DestroyType::Fuse {
        this.get_loot(&destroyed.loot);
    }
    Controllers::send_to_all(&(destroyed.clone() as Rc<dyn ControllerMessage>));

    this.required_system()
        .object_destroyed(&this.server_object_rc(), r#type);
    this.kill();

    if r#type == DestroyType::Fuse {
        this.explode();
        if GameMode::is_single_player()
            || this.common_simple_object().get_owner_player() == ClientId::none()
        {
            this.drop_loot(&destroyed.loot);
        }
    }
    true
}

pub fn server_equipped_object_get_loot<This: ServerEquippedObject + ?Sized>(
    this: &This,
    loot: &Rc<EquipmentItemVector>,
) {
    let item = EquipmentItem::new();
    for equipment in equipment_list(
        &this
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager,
        EquipType::All,
        false,
    ) {
        if !equipment.is_destroyed()
            && equipment.get_type() != EquipType::CargoPod
            && equipment.is_lootable()
            && equipment.get_equipment_item(&item)
        {
            loot.equip
                .borrow_mut()
                .push(EquipmentItem::duplicate(&item));
        }
    }
}

pub fn server_equipped_object_process_damage_hit<This: ServerEquippedObject + ?Sized>(
    this: &This,
    hit: DamageHit,
    damage: &Rc<DamageList>,
) {
    server_object_process_damage_hit(this, hit, damage);
    if hit.sub_object == SubObjectIds::ROOT {
        return;
    }

    if SubObjectIds::is_collision_group_id(hit.sub_object) {
        if let Some(group) = this
            .common_equipped_object()
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(hit.sub_object)
        {
            this.damage_collision_group(&group, hit.damage, damage);
        }
    } else if SubObjectIds::is_equipment_id(hit.sub_object)
        && let Some(equipment) = this
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_by_id(hit.sub_object)
    {
        if equipment.get_type() != EquipType::Shield {
            this.damage_equipment(&equipment, hit.damage, damage);
        } else {
            this.damage_shield(&equipment, hit.damage, damage);
        }
    }
}

pub fn server_equipped_object_process_munition_impact<This: ServerEquippedObject + ?Sized>(
    this: &This,
    impact: &Rc<MunitionImpact>,
    damage: &Rc<DamageList>,
) {
    let equipped_object = this.common_equipped_object();
    let sub_object = impact.sub_object.get();

    if sub_object == SubObjectIds::ROOT || sub_object == SubObjectIds::NONE {
        this.damage_hull(impact.munition.hull_damage.get(), damage);
        this.damage_energy(impact.munition.energy_damage.get(), damage);
    } else if SubObjectIds::is_collision_group_id(sub_object) {
        if let Some(group) = equipped_object
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object)
        {
            this.damage_collision_group(&group, impact.munition.hull_damage.get(), damage);
            this.damage_energy(impact.munition.energy_damage.get(), damage);
        }
    } else if SubObjectIds::is_equipment_id(sub_object)
        && let Some(equipment) = equipped_object
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object)
    {
        if equipment.get_type() != EquipType::Shield {
            this.damage_equipment(&equipment, impact.munition.hull_damage.get(), damage);
            this.damage_energy(impact.munition.energy_damage.get(), damage);
        } else {
            this.munition_hit_shield(&cast_shield(&equipment), &impact.munition, damage);
        }
    }
}

pub fn server_equipped_object_process_explosion_damage<This: ServerEquippedObject + ?Sized>(
    this: &This,
    explosion: &Rc<ExplosionDamageEvent>,
    damage: &Rc<DamageList>,
) {
    if !this.process_explosion_damage_shield(explosion, damage) {
        this.process_explosion_damage_hull(explosion, damage);
        this.process_explosion_damage_external(explosion, damage);
        this.process_explosion_damage_energy(explosion, damage);
    }
}

pub fn server_equipped_object_process_explosion_damage_hull<This: ServerEquippedObject + ?Sized>(
    this: &This,
    explosion: &Rc<ExplosionDamageEvent>,
    damage: &Rc<DamageList>,
) {
    let equipped_object = this.common_equipped_object();

    let mut radius = 0.0;
    let mut center = Vector::default();
    equipped_object.get_explosion_damage_bounding_sphere(&mut radius, &mut center);
    let thirds = ServerObjectBase::explosion_thirds(
        &explosion.explosion,
        explosion.position.get(),
        center,
        radius,
    );
    if thirds != 0 {
        let hull = (thirds as f32 / 3.0) * explosion.explosion.hull_damage.get();
        this.damage_hull(
            equipped_object
                .get_archetype()
                .archetype_root_base()
                .explosion_resistance
                .get()
                * hull,
            damage,
        );
    }
}

pub fn server_equipped_object_damage_hull<This: ServerEquippedObject + ?Sized>(
    this: &This,
    damage: f32,
    damage_list: &Rc<DamageList>,
) -> bool {
    let mut damage = damage;
    if damage > 0.0 {
        damage = ServerEquippedObjectBase::player_scaled(&this.server_equipped_object_rc(), damage);

        if let Some(armor) = this
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Armor)
        {
            damage /= cast_armor(&armor).armor_archetype().hit_points_scale.get();
        }
    }
    server_object_damage_hull(this, damage, damage_list)
}

pub fn server_equipped_object_limit_damage<This: ServerEquippedObject + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
    relative_health: f32,
) {
    server_object_limit_damage(this, damage, relative_health);

    for equipment in equipment_list(
        &this
            .common_equipped_object()
            .equipped_object_base()
            .equip_manager,
        EquipType::All,
        true,
    ) {
        if equipment.is_destroyed() {
            damage.add_damage_entry(equipment.get_id(), 0.0, DamageEntrySubObjectFate::Disappear);
        } else if equipment.get_relative_health() < relative_health {
            damage.add_damage_entry(
                equipment.get_id(),
                equipment.get_hit_points(),
                DamageEntrySubObjectFate::Alive,
            );
        }
    }

    let groups = CollisionGroupTraverser::new();
    let mut group = this
        .common_equipped_object()
        .equipped_object_base()
        .collision_group_manager
        .traverse(&groups);
    while let Some(current) = group {
        if current.get_relative_health() < relative_health {
            damage.add_damage_entry(
                current.get_id(),
                current.get_hit_points(),
                DamageEntrySubObjectFate::Alive,
            );
        }
        group = this
            .common_equipped_object()
            .equipped_object_base()
            .collision_group_manager
            .traverse(&groups);
    }
}

pub fn server_equipped_object_apply_damage_list<This: ServerEquippedObject + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
) {
    if this.is_applying_damage() {
        report_nested_damage(this);
    }

    this.set_applying_damage(true);

    if f64::from(this.common_equipped_object().get_relative_health()) > 0.0 {
        this.server_object_base()
            .last_damage_time
            .set(Timing::read());
    }

    if !damage.damage_entries.borrow().is_empty() {
        let count = damage.damage_entries.borrow().len();
        for index in 0..count {
            let entry = damage.damage_entries.borrow().get(index).copied();
            let Some(mut entry) = entry else {
                break;
            };
            if entry.sub_object_id == SubObjectIds::ROOT {
                this.apply_hull_damage(damage, entry);
            } else if entry.sub_object_id == SubObjectIds::POWER {
                this.apply_energy_damage(damage, entry);
            } else if SubObjectIds::is_collision_group_id(entry.sub_object_id) {
                this.apply_group_damage(damage, &mut entry);
                if let Some(slot) = damage.damage_entries.borrow_mut().get_mut(index) {
                    *slot = entry;
                }
            } else if SubObjectIds::is_equipment_id(entry.sub_object_id) {
                this.apply_equipment_damage(damage, entry);
            }
        }

        if !GameMode::is_single_player() {
            let equipped_object = this.common_equipped_object();
            equipped_object.destroy_sub_objects(damage, false);
            equipped_object
                .equipped_object_base()
                .equip_manager
                .clean_up();
        }

        this.required_system()
            .damage_applied(&this.server_object_rc(), damage);
    }

    if damage.is_destroyed()
        && !this.ignores_damage(damage)
        && (!this.is_fuse_burning() || damage.cause.get() >= DamageCause::NonCombat)
        && !this.is_dead()
        && !this
            .common_equipped_object()
            .equipped_object_base()
            .recovers
            .get()
    {
        this.object_destroyed(DestroyType::Fuse, damage.inflictor_id.get());
    }

    this.set_applying_damage(false);
}

pub fn server_equipped_object_light_fuse<This: ServerEquippedObject + ?Sized>(
    this: &This,
    inflictor: ObjectId,
    fuse: IdString,
    sub_object: u16,
    start_time: f32,
    lifetime: f32,
) -> bool {
    let base = this.server_equipped_object_base();
    let mut lifetime = lifetime;
    let mut lit = false;
    let mut burning = false;

    let fuses = base.fuses.borrow().clone();
    for lighted in fuses {
        if lighted.get_name().id == fuse.id {
            lit = true;
            burning = lighted.ignite_at(inflictor, sub_object, start_time);
            lifetime = -1.0;
            break;
        }
    }

    if !lit {
        let original = ServerModule::current()
            .fuse_database
            .fuses
            .borrow()
            .get(&fuse.id)
            .cloned();
        match original {
            None => Log::warning(&format!(
                "Fuse({}) not found in FuseDatabase. Aborting.",
                fuse.get_string()
            )),
            Some(original) => {
                lit = true;
                burning = true;
                let added = ServerFuse::duplicate(&original);
                base.fuses.borrow_mut().push(added.clone());
                added.set_owner(Some(this.server_equipped_object_rc()));
                added.randomize_actions();
                if !base.dying.get() && added.destroys_root() {
                    base.dying.set(true);

                    let message = DeathFuseMessage::new();
                    message.system.set(this.required_system().get_id());
                    message.object.set(this.get_id());
                    message.time.set(0.0);
                    Controllers::send_to_all(&(message.clone() as Rc<dyn ControllerMessage>));

                    if added.fuse_base().lifetime.get() < message.time.get() {
                        lifetime = message.time.get();
                        added.override_lifetime(message.time.get());
                    }
                } else if lifetime != -1.0 {
                    added.override_lifetime(lifetime);
                }

                added.ignite_at(inflictor, sub_object, start_time);
            }
        }
    }

    if burning && let Some(system) = this.get_system() {
        let packet = BurnFusePacket::new();
        packet.inflictor.set(inflictor);
        packet.object.set(this.get_id());
        packet.fuse_id.set(fuse.id);
        packet.sub_object.set(sub_object);
        packet.time.set(start_time);
        packet.lifetime.set(lifetime);
        packet.ignite.set(true);
        system.burn_fuse(&packet);
    }
    lit
}

pub(crate) fn equipment_list(
    manager: &Rc<EquipManager>,
    types: EquipType,
    include_destroyed: bool,
) -> Vec<Rc<dyn Equip>> {
    let mut walk = manager.equipment(types, include_destroyed).get_enumerator();
    let mut list = Vec::new();
    while walk.move_next() {
        list.push(walk.current());
    }
    list
}

pub(crate) fn cast_server_launcher(
    server: &Rc<dyn ServerEquipment>,
) -> Option<Rc<dyn ServerLauncher>> {
    let any = server.clone() as Rc<dyn Any>;
    let any = match any.downcast::<ServerGun>() {
        Ok(gun) => return Some(gun),
        Err(any) => any,
    };
    let any = match any.downcast::<ServerMineDropper>() {
        Ok(dropper) => return Some(dropper),
        Err(any) => any,
    };
    any.downcast::<ServerCounterMeasureDropper>()
        .ok()
        .map(|dropper| dropper as Rc<dyn ServerLauncher>)
}

fn same_equip(left: Option<&Rc<dyn Equip>>, right: Option<&Rc<dyn Equip>>) -> bool {
    match (left, right) {
        (None, None) => true,
        (Some(left), Some(right)) => std::ptr::addr_eq(Rc::as_ptr(left), Rc::as_ptr(right)),
        _ => false,
    }
}

fn cast_solar(object: &Rc<dyn GameObject>) -> Option<Rc<Solar>> {
    (object.clone() as Rc<dyn Any>).downcast::<Solar>().ok()
}

fn is_solar(object: Option<&Rc<dyn GameObject>>) -> bool {
    object.and_then(cast_solar).is_some()
}

fn cast_cargo(equipment: &Rc<dyn Equip>) -> Rc<CargoEquip> {
    (equipment.clone() as Rc<dyn Any>)
        .downcast::<CargoEquip>()
        .expect("Unable to cast the equipment to cargo.")
}

fn cast_cargo_pod(equipment: &Rc<dyn Equip>) -> Rc<CargoPodEquip> {
    (equipment.clone() as Rc<dyn Any>)
        .downcast::<CargoPodEquip>()
        .expect("Unable to cast the equipment to a cargo pod.")
}

fn cast_armor(equipment: &Rc<dyn Equip>) -> Rc<ArmorEquip> {
    (equipment.clone() as Rc<dyn Any>)
        .downcast::<ArmorEquip>()
        .expect("Unable to cast the equipment to armor.")
}

fn cast_shield(equipment: &Rc<dyn Equip>) -> Rc<ShieldEquip> {
    (equipment.clone() as Rc<dyn Any>)
        .downcast::<ShieldEquip>()
        .expect("Unable to cast the equipment to a shield.")
}

fn cast_ship(object: Rc<dyn SimpleObject>) -> Rc<Ship> {
    (object as Rc<dyn Any>)
        .downcast::<Ship>()
        .expect("Unable to cast the object to a ship.")
}

#[derive(Default)]
pub struct ServerEquippedObjectDocking {
    pub this: Weak<Self>,
    pub dock_index: Cell<i32>,
    pub ship_id: Cell<ObjectId>,
}

impl ServerEquippedObjectDocking {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            dock_index: Cell::new(Default::default()),
            ship_id: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
