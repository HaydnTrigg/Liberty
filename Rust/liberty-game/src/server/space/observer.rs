use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::CounterMeasure;
use crate::common::DamageCause;
use crate::common::DamageList;
use crate::common::Equip;
use crate::common::EquipType;
use crate::common::EquipmentItemVector;
use crate::common::EquippedObject;
use crate::common::GameObject;
use crate::common::Guided;
use crate::common::GunEquip;
use crate::common::Loot;
use crate::common::Mine;
use crate::common::ObjectId;
use crate::common::PhysicsSystem;
use crate::common::Projectile;
use crate::common::ReadOnlySpaceObject;
use crate::common::RemoteMotion;
use crate::common::Reputation;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::Solar;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::Timing;
use crate::common::ai::BehaviorType;
use crate::server::CommMessage;
use crate::server::CreateGuidedPacket;
use crate::server::CreateLootItem;
use crate::server::CreateLootPacket;
use crate::server::CreateMinePacket;
use crate::server::DestroyObjectPacket;
use crate::server::DestroyType;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::LandPacket;
use crate::server::Reputations;
use crate::server::Saves;
use crate::server::ServerModule;
use crate::server::SessionSettings;
use crate::server::SetTargetRequest;
use crate::server::ShipCreateInfo;
use crate::server::SimpleObjectUpdateInfo;
use crate::server::SolarCreateInfo;
use crate::server::StarSystem;
use crate::server::SystemSwitchOutPacket;
use crate::server::space::LootKind;
use crate::server::space::RemoteObject;
use crate::server::space::ServerObject;
use crate::server::space::ServerSpace;
use glam::{Quat, Vec3};
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::collections::BTreeSet;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy, PartialEq)]
pub struct ToldReputation {
    pub attitude: f32,
    pub affiliation: ReputationGroupId,
}

#[derive(Default)]
pub struct Observer {
    pub this: Weak<Self>,
    pub remotes: RefCell<Vec<Rc<RemoteObject>>>,
    pub damaged: RefCell<BTreeSet<ObjectId>>,
    pub leaving: Cell<bool>,
    pub sent_time: Cell<f64>,
    pub client: ClientId,
    pub position: Cell<Vec3>,
    pub told: RefCell<BTreeMap<i32, ToldReputation>>,
    pub told_revision: Cell<u64>,
}

fn common_as<T: GameObject>(object: &Rc<dyn ServerObject>) -> Option<Rc<T>> {
    let common = ReadOnlySpaceObject::get_common_object(object.as_ref())?;
    (common as Rc<dyn Any>).downcast::<T>().ok()
}

impl Observer {
    pub const LINK_SATURATED: f64 = 0.9;
    pub fn new(client: ClientId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            remotes: RefCell::new(Default::default()),
            damaged: RefCell::new(Default::default()),
            leaving: Cell::new(Default::default()),
            sent_time: Cell::new(f64::NEG_INFINITY),
            client,
            position: Cell::new(Default::default()),
            told: RefCell::new(Default::default()),
            told_revision: Cell::new(Reputation::revision()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn update(&self, delta: f64) {
        let module = ServerModule::current();
        let ship = ServerSpace::find_game_object(module.players.get(self.client).ship.get());
        if let Some(ship) = ship {
            self.position.set(ship.get_position());
        }

        self.refresh_reputations();

        let mut known: Vec<Rc<RemoteObject>> = Vec::new();
        let mut uncreated: Vec<Rc<RemoteObject>> = Vec::new();
        let remotes = self.remotes.borrow().clone();
        for remote in remotes {
            if remote.created.get() {
                remote.simulation.advance(delta);
                known.push(remote);
            } else {
                uncreated.push(remote);
            }
        }

        let client = self.client;
        let saturated =
            || ServerModule::current().client().get_link_saturation(client) >= Self::LINK_SATURATED;
        if saturated() {
            return;
        }

        for remote in &uncreated {
            let object = remote.object.clone();
            if !self.in_range(Some(&object)) {
                continue;
            }
            if saturated() {
                return;
            }

            self.create_remote(remote);
            known.push(remote.clone());
        }

        let quality = module.players.get(client).network_quality.get();
        let every_tick = module.client().is_local(client);
        let mut sync: Vec<Rc<RemoteObject>> = Vec::new();
        for remote in &known {
            if saturated() {
                return;
            }

            let object = remote.object.clone();
            if !self.within_range(Some(&object), 1.0 + module.stream_ranges.get().margin) {
                let packet = DestroyObjectPacket::new();
                packet.id.set(object.get_id());
                packet.destruction.set(DestroyType::Vanish);
                module.client().send_destroy_object(self.client, &packet);
                remote.created.set(false);
                continue;
            }

            if object.common_simple_object().get_owner_player() != ClientId::none() {
                continue;
            }

            let orientation = Quat::from_mat3(&object.get_orientation());
            if every_tick
                || self.position.get().distance(object.get_position()) < quality.every_tick_range()
                || remote.simulation.check_for_sync(
                    self.position.get(),
                    object.get_position(),
                    orientation,
                    quality,
                )
            {
                let simulation_time = remote.simulation.get_simulation_time();
                let mut position = 0;
                while position < sync.len()
                    && simulation_time < sync[position].simulation.get_simulation_time()
                {
                    position += 1;
                }
                sync.insert(position, remote.clone());
            }
        }

        for remote in &sync {
            if saturated() {
                return;
            }

            let object = remote.object.clone();
            let motion = Self::motion(&object);

            let update = SimpleObjectUpdateInfo::new();
            update.object_id.set(object.get_id());
            update.motion.set(motion);
            update.state.set(BehaviorType::None);

            let common_ship = common_as::<Ship>(&object);
            if let Some(common_ship) = common_ship {
                update.throttle.set(common_ship.throttle.get());
                update.state.set(object.get_behavior_id());
            } else {
                update.throttle.set(0.0);
            }

            self.send_update(&update);
            remote.simulation.remote_update(motion);
        }

        if saturated() {
            return;
        }

        let mut objects: Vec<Rc<dyn ServerObject>> = Vec::new();
        let damaged = self.damaged.borrow().clone();
        for id in damaged {
            let object = ServerSpace::find_game_object(id);
            if let Some(object) = object
                && self.in_range(Some(&object))
            {
                objects.push(object);
            }
        }

        for object in &objects {
            if saturated() {
                return;
            }

            let damage = DamageList::new();
            damage.cause.set(DamageCause::State);
            object.limit_damage(&damage, 2.0);
            if !damage.damage_entries.borrow().is_empty() {
                module
                    .client()
                    .send_damage_object(self.client, object.get_id(), &damage);
            }
            self.damaged.borrow_mut().remove(&object.get_id());
        }
    }
    fn create_remote(&self, remote: &Rc<RemoteObject>) {
        let module = ServerModule::current();
        let object = remote.object.clone();
        self.send_time();
        if let Some(loot) = common_as::<Loot>(&object) {
            let item = CreateLootItem::new();
            StarSystem::fill_loot_info(&item, &loot);
            item.flagged.set(object.has_flag(self.client));

            let packet = CreateLootPacket::new();
            packet.owner_id.set(loot.owner.get());
            packet.kind.set(LootKind::Existing);
            *packet.items.borrow_mut() = vec![item];
            packet.count.set(1);
            module.client().send_create_loot(self.client, &packet);
        } else if let Some(common_ship) = common_as::<Ship>(&object) {
            let creation = ShipCreateInfo::new();
            StarSystem::fill_ship_info(&creation, &common_ship);
            creation
                .player_vibe
                .set(module.players.get(self.client).get_reputation());
            creation.base.flagged.set(object.has_flag(self.client));
            module.client().send_create_ship(self.client, &creation);
            self.tell(creation.base.vibe.get());

            let target = common_ship.get_target();
            if let Some(target) = target {
                Self::send_target(
                    self.client,
                    common_ship.get_id(),
                    &target,
                    common_ship.sub_target.get(),
                );
            }

            let mut walk = common_ship
                .equipped_object_base()
                .equip_manager
                .equipment(EquipType::Gun, false);
            while walk.move_next() {
                let gun = (walk.current() as Rc<dyn Any>)
                    .downcast::<GunEquip>()
                    .expect("The equipment is a gun.");
                let mut gun_target: Option<Rc<dyn SimpleObject>> = None;
                let mut gun_sub_target = SubObjectIds::NONE;
                gun.get_target(&mut gun_target, &mut gun_sub_target);
                if let Some(gun_target) = gun_target {
                    Self::send_target_slot_target(
                        self.client,
                        creation.base.id.get(),
                        gun.get_id(),
                        &gun_target,
                        gun_sub_target,
                    );
                }
            }
        } else if let Some(counter_measure) = common_as::<CounterMeasure>(&object) {
            let packet = CreateMinePacket::new();
            StarSystem::fill_projectile_info(&packet, &(counter_measure as Rc<dyn Projectile>));
            module
                .client()
                .send_create_counter_measure(self.client, &packet);
        } else if let Some(mine) = common_as::<Mine>(&object) {
            let packet = CreateMinePacket::new();
            StarSystem::fill_projectile_info(&packet, &(mine as Rc<dyn Projectile>));
            module.client().send_create_mine(self.client, &packet);
        } else if let Some(guided) = common_as::<Guided>(&object) {
            let packet = CreateGuidedPacket::new();
            StarSystem::fill_guided_info(&packet, &guided);
            module.client().send_create_guided(self.client, &packet);

            let target = guided.get_target();
            if let Some(target) = target {
                Self::send_target(
                    self.client,
                    guided.get_id(),
                    &target,
                    guided.sub_target.get(),
                );
            }
        }

        remote.created.set(true);
        remote.simulation.reset(Self::motion(&object));
    }
    pub fn update_object(&self, update: &Rc<SimpleObjectUpdateInfo>, time: f64) {
        let remotes = self.remotes.borrow().clone();
        for remote in &remotes {
            if remote.object.get_id() == update.object_id.get() {
                if remote.created.get() {
                    self.send_time_at(time);
                    ServerModule::current()
                        .client()
                        .send_update_object(self.client, update);
                }
                remote.simulation.remote_update(update.motion.get());
                return;
            }
        }
    }
    pub fn create_ship(&self, object: &Rc<dyn ServerObject>) {
        if object.common_simple_object().get_owner_player() == self.client || self.leaving.get() {
            return;
        }

        if object.is_dead() {
            Log::warning(&format!(
                "Ship({}) 'dead' before creation packet sent.",
                object.get_id()
            ));
            return;
        }

        let remote = self.add_object(object.clone());
        if self.in_range(Some(object)) {
            self.create_remote(&remote);
        }
    }
    pub fn create_solar(
        &self,
        creation: &Rc<SolarCreateInfo>,
        object: Option<&Rc<dyn ServerObject>>,
    ) {
        if !self.leaving.get() && (self.in_range(object) || creation.dynamic.get()) {
            ServerModule::current()
                .client()
                .send_create_solar(self.client, creation);
            self.tell(creation.base.vibe.get());
        }
    }
    fn reputation_of(&self, vibe: i32) -> Option<ToldReputation> {
        let player = ServerModule::current()
            .players
            .get(self.client)
            .get_reputation();
        let mut attitude = 0.0;
        if !ReputationVibe::attitude_towards(vibe, player, &mut attitude) {
            return None;
        }
        let mut affiliation = ReputationGroupId::none();
        ReputationVibe::get_affiliation(vibe, &mut affiliation, false);
        Some(ToldReputation {
            attitude,
            affiliation,
        })
    }
    fn tell(&self, vibe: i32) {
        match self.reputation_of(vibe) {
            Some(told) => self.told.borrow_mut().insert(vibe, told),
            None => self.told.borrow_mut().remove(&vibe),
        };
    }
    pub fn send_reputation(&self, vibe: i32) {
        self.tell(vibe);
        Reputations::send_reputation(vibe, self.client);
    }
    fn refresh_reputations(&self) {
        let revision = Reputation::revision();
        if self.told_revision.replace(revision) == revision {
            return;
        }
        let told = self.told.borrow().clone();
        for (vibe, before) in told {
            match self.reputation_of(vibe) {
                Some(now) if now != before => self.send_reputation(vibe),
                Some(_) => {}
                None => {
                    self.told.borrow_mut().remove(&vibe);
                }
            }
        }
    }
    pub fn send_equipment(&self, object: &Rc<dyn ServerObject>) {
        let remotes = self.remotes.borrow().clone();
        for remote in &remotes {
            if !Rc::ptr_eq(&remote.object, object) {
                continue;
            }

            if remote.created.get() {
                let equipment = EquipmentItemVector::new();
                let ship = (object.common_simple_object() as Rc<dyn Any>)
                    .downcast::<Ship>()
                    .expect("The object is a ship.");
                ship.get_equipment_items(&equipment);
                ServerModule::current()
                    .client()
                    .send_remote_object_cargo_update(self.client, ship.get_id(), &equipment);
            }
            return;
        }
    }
    pub fn destroy_object(&self, object: &Rc<dyn ServerObject>, r#type: DestroyType) {
        let packet = DestroyObjectPacket::new();
        packet.id.set(object.get_id());
        packet.destruction.set(r#type);

        let found = self
            .remotes
            .borrow()
            .iter()
            .find(|remote| remote.object.get_id() == packet.id.get())
            .cloned();
        if let Some(remote) = found {
            if remote.created.get() {
                ServerModule::current()
                    .client()
                    .send_destroy_object(self.client, &packet);
            }
            let index = self
                .remotes
                .borrow()
                .iter()
                .position(|listed| Rc::ptr_eq(listed, &remote));
            if let Some(index) = index {
                self.remotes.borrow_mut().remove(index);
            }
            return;
        }

        if object.common_simple_object().get_owner_player() == self.client
            || object.get_object_type().is_solar()
        {
            ServerModule::current()
                .client()
                .send_destroy_object(self.client, &packet);
        }
    }
    pub fn damage_object(&self, id: ObjectId, damage: &Rc<DamageList>, state: &Rc<DamageList>) {
        let Some(object) = ServerSpace::find_game_object(id) else {
            return;
        };

        let solar = common_as::<Solar>(&object);
        if self.knows_object(Some(&object))
            || solar.as_ref().is_some_and(|solar| solar.is_lane_ring())
        {
            ServerModule::current()
                .client()
                .send_damage_object(self.client, id, damage);
        } else if solar.is_some() {
            if !state.damage_entries.borrow().is_empty() {
                ServerModule::current()
                    .client()
                    .send_damage_object(self.client, id, state);
            } else {
                self.damaged.borrow_mut().insert(id);
            }
        }
    }
    pub fn send_comm(&self, comm: &CommMessage) {
        if self.knows(comm.sender) && self.knows(comm.receiver) {
            let module = ServerModule::current();
            let to_player_ship = comm.receiver == module.players.get(self.client).ship.get();
            module.client().send_comm(self.client, comm, to_player_ship);
        }
    }
    pub fn create_countermeasure(
        &self,
        packet: &Rc<CreateMinePacket>,
        object: &Rc<dyn ServerObject>,
    ) {
        if self.leaving.get() {
            return;
        }

        if object.is_dead() {
            Log::warning(&format!(
                "CounterMeasure({}) 'dead' before creation packet sent.",
                object.get_id()
            ));
            return;
        }

        let remote = self.add_object(object.clone());
        if self.in_range(Some(object)) {
            remote.created.set(true);
            self.send_time();
            ServerModule::current()
                .client()
                .send_create_counter_measure(self.client, packet);
        }
    }
    pub fn create_loot(&self, packet: &Rc<CreateLootPacket>, objects: &[Rc<dyn ServerObject>]) {
        if self.leaving.get() {
            return;
        }

        if let Some(object) = objects.iter().find(|object| object.is_dead()) {
            Log::error(&format!(
                "Loot({}) 'dead' before creation packet sent.",
                object.get_id()
            ));
            return;
        }

        let in_range = self.in_range(objects.first());
        for object in objects {
            self.add_object(object.clone()).created.set(in_range);
        }
        if in_range {
            self.send_time();
            ServerModule::current()
                .client()
                .send_create_loot(self.client, packet);
        }
    }
    pub fn create_guided(&self, packet: &Rc<CreateGuidedPacket>, objects: &[Rc<dyn ServerObject>]) {
        if self.leaving.get() || objects.is_empty() {
            return;
        }

        let remote = self.add_object(objects[0].clone());
        if self.in_range(Some(&objects[0])) {
            remote.created.set(true);
            self.send_time();
            ServerModule::current()
                .client()
                .send_create_guided(self.client, packet);
        }
    }
    pub fn create_mine(&self, packet: &Rc<CreateMinePacket>, object: &Rc<dyn ServerObject>) {
        if self.leaving.get() {
            return;
        }

        if object.is_dead() {
            Log::warning(&format!(
                "Mine({}) 'dead' before creation packet sent.",
                object.get_id()
            ));
            return;
        }

        let remote = self.add_object(object.clone());
        if self.in_range(Some(object)) {
            remote.created.set(true);
            self.send_time();
            ServerModule::current()
                .client()
                .send_create_mine(self.client, packet);
        }
    }
    pub fn explode_asteroid_mine(&self, explosion: &Rc<ExplodeAsteroidMinePacket>) {
        if self.knows(explosion.asteroid_id.get()) {
            ServerModule::current()
                .client()
                .send_explode_asteroid_mine(self.client, explosion);
        }
    }
    pub fn switch_out(&self, object: ObjectId, gate: ObjectId) {
        let mut created = false;
        let index = self
            .remotes
            .borrow()
            .iter()
            .position(|remote| remote.object.get_id() == object);
        if let Some(index) = index {
            created = self.remotes.borrow()[index].created.get();
            self.remotes.borrow_mut().remove(index);
        }

        self.damaged.borrow_mut().clear();

        let module = ServerModule::current();
        if object == module.players.get(self.client).ship.get() {
            self.leaving.set(true);
        }

        if created || self.leaving.get() {
            let packet = SystemSwitchOutPacket::new();
            packet.ship.set(object);
            packet.gate.set(gate);
            module.client().send_system_switch_out(self.client, &packet);
        }
    }
    pub fn land(&self, ship: ObjectId, host: ObjectId, target: BaseId) {
        let mut created = false;
        let index = self
            .remotes
            .borrow()
            .iter()
            .position(|remote| remote.object.get_id() == ship);
        if let Some(index) = index {
            created = self.remotes.borrow()[index].created.get();
            self.remotes.borrow_mut().remove(index);
        }

        let packet = LandPacket::new();
        packet.ship.set(ship);
        packet.dock_object.set(host);
        packet.base_2.set(target);

        let module = ServerModule::current();
        let own = ship == module.players.get(self.client).ship.get();
        if created || own {
            if SessionSettings::current().saves == Saves::Accounts && own {
                module.players.get(self.client).save();
            }
            module.client().send_land(self.client, &packet);
        }
    }
    pub fn ship_group_changed(&self, ship: ObjectId) {
        let object = ServerSpace::find_game_object(ship);
        if let Some(object) = object
            && self.knows_object(Some(&object))
            && let Some(common_ship) = common_as::<Ship>(&object)
        {
            ServerModule::current().client().send_ship_group(
                self.client,
                ship,
                common_ship.player_group_id.get(),
            );
        }
    }
    pub fn add_object(&self, object: Rc<dyn ServerObject>) -> Rc<RemoteObject> {
        let remote = RemoteObject::new_object(object);
        self.remotes.borrow_mut().push(remote.clone());
        remote.simulation.reset(Self::motion(&remote.object));
        remote
    }
    fn motion(object: &Rc<dyn ServerObject>) -> RemoteMotion {
        RemoteMotion {
            position: object.get_position(),
            orientation: Quat::from_mat3(&object.get_orientation()),
            velocity: Self::origin_velocity(
                object,
                common_as::<Ship>(object)
                    .map_or_else(|| object.get_velocity(), |ship| ship.get_travel_velocity()),
            ),
            angular_velocity: object.get_angular_velocity(),
        }
    }
    fn origin_velocity(object: &Rc<dyn ServerObject>, velocity: Vec3) -> Vec3 {
        ReadOnlySpaceObject::get_common_object(object.as_ref()).map_or(velocity, |common| {
            PhysicsSystem::get_origin_velocity(&common, velocity)
        })
    }
    fn send_time(&self) {
        self.send_time_at(Timing::get_global_time());
    }
    fn send_time_at(&self, time: f64) {
        if self.sent_time.get() != time {
            self.sent_time.set(time);
            ServerModule::current()
                .client()
                .send_server_time(self.client, time);
        }
    }
    fn send_update(&self, update: &Rc<SimpleObjectUpdateInfo>) {
        self.send_time();
        ServerModule::current()
            .client()
            .send_update_object(self.client, update);
    }
    pub fn in_range(&self, object: Option<&Rc<dyn ServerObject>>) -> bool {
        self.within_range(object, 1.0)
    }
    fn within_range(&self, object: Option<&Rc<dyn ServerObject>>, scale: f32) -> bool {
        let Some(object) = object else {
            return true;
        };
        let owner = object.common_simple_object().get_owner_player();
        if owner == self.client {
            return true;
        }

        let module = ServerModule::current();
        let ranges = module.stream_ranges.get();
        let range = if owner == ClientId::none() {
            ranges.object
        } else {
            let group = module.players.get(self.client).group.borrow().clone();
            let owner_group = module.players.get(owner).group.borrow().clone();
            match (group, owner_group) {
                (Some(group), Some(owner_group)) if Rc::ptr_eq(&group, &owner_group) => {
                    ranges.group.max(ranges.player)
                }
                _ => ranges.player,
            }
        };
        object.get_position().distance_squared(self.position.get()) <= (range * scale).powi(2)
    }
    pub fn knows(&self, id: ObjectId) -> bool {
        self.knows_object(ServerSpace::find_game_object(id).as_ref())
    }
    pub fn knows_object(&self, object: Option<&Rc<dyn ServerObject>>) -> bool {
        let Some(object) = object else {
            return true;
        };
        if object.common_simple_object().get_owner_player() == self.client {
            return true;
        }

        let found = self
            .remotes
            .borrow()
            .iter()
            .find(|remote| Rc::ptr_eq(&remote.object, object))
            .cloned();
        if let Some(remote) = found {
            return remote.created.get();
        }
        self.in_range(Some(object))
    }
    pub fn get_known_players(&self, players: &mut BTreeSet<ClientId>) {
        let remotes = self.remotes.borrow().clone();
        for remote in &remotes {
            let owner = remote.object.common_simple_object().get_owner_player();
            if owner != ClientId::none() && remote.created.get() {
                players.insert(owner);
            }
        }
    }
    pub fn send_target_slot_target(
        client: ClientId,
        object: ObjectId,
        slot: u16,
        target: &Rc<dyn SimpleObject>,
        sub_object: u16,
    ) {
        let set = SetTargetRequest::new();
        set.ship.set(object);
        set.slot.set(slot);
        set.target.set(target.get_id());
        set.sub_object_id.set(sub_object);
        ServerModule::current()
            .client()
            .send_set_target(client, &set);
    }
    pub fn send_target(
        client: ClientId,
        object: ObjectId,
        target: &Rc<dyn SpaceObject>,
        sub_object: u16,
    ) {
        let set = SetTargetRequest::new();
        set.ship.set(object);
        set.slot.set(SubObjectIds::NONE);
        set.target.set(target.get_id());
        set.sub_object_id.set(sub_object);
        ServerModule::current()
            .client()
            .send_set_target(client, &set);
    }
}
