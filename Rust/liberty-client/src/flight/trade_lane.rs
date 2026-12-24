use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientTradeLane;
use crate::common::EffectArchetype;
use crate::common::SoundSource;
use crate::common::SoundSourceBase;
use crate::flight::ClientEquip;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::ClientSolar;
use crate::flight::ClientTradeLaneEquip;
use crate::flight::CreateEffectFactory;
use crate::flight::DistanceFade;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectInstance;
use crate::flight::EffectType;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ParticleEffect;
use crate::flight::ParticleEffectBase;
use crate::flight::Space;
use crate::flight::particle_effect_update;
use crate::flight::same_client_object;
use crate::screens::NeuroNetArrivalText;
use glam::{Affine3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::scene::HardpointInfo;
use liberty_game::LinkedList;
use liberty_game::common::BaseWatcher;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::Hierarchy;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Ship;
use liberty_game::common::Solar;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::TradeLaneEquip;
use liberty_game::common::Watcher;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static TRADE_LANE_PARTICLE_TUNNEL_FACTORY: Rc<CreateEffectFactory> = TradeLane::initial_particle_tunnel_factory();
    static TRADE_LANE_LANES: Rc<TradeLaneLaneList> = TradeLane::initial_lanes();
    static TRADE_LANE_FREE_LANES: Rc<TradeLaneLaneList> = TradeLane::initial_free_lanes();

    static TRADE_LANE_RIGHT_LANE_POINT: Cell<Vec3> = Cell::new(Default::default());
    static TRADE_LANE_LEFT_LANE_POINT: Cell<Vec3> = Cell::new(Default::default());
    static TRADE_LANE_LANE_POINTS_FOUND: Cell<bool> = Cell::new(Default::default());
}

pub struct TradeLane {
    pub this: Weak<Self>,
    pub next: RefCell<Option<Rc<TradeLane>>>,
    pub previous: RefCell<Option<Rc<TradeLane>>>,
    pub ships: LinkedList<ObjectId>,
    pub ring: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub side: Cell<bool>,
    pub active: Cell<bool>,
    pub fade: Cell<DistanceFade>,
    pub active_effect: Rc<EffectInstance>,
}

impl TradeLane {
    pub const LANE_SPEED: f32 = 2500.0;
    pub const SECONDS_TO_RING_WHEN_STILL: f32 = 100.0;
    fn initial_particle_tunnel_factory() -> Rc<CreateEffectFactory> {
        CreateEffectFactory::new(
            Rc::new(|| Some(TradeLaneParticleTunnel::new() as Rc<dyn Effect>)),
            Rc::new(|| Some(SoundSourceBase::new_rc(true) as Rc<dyn SoundSource>)),
        )
    }
    pub fn particle_tunnel_factory() -> Rc<CreateEffectFactory> {
        TRADE_LANE_PARTICLE_TUNNEL_FACTORY.with(Clone::clone)
    }
    fn initial_lanes() -> Rc<TradeLaneLaneList> {
        TradeLaneLaneList::new()
    }
    pub fn lanes() -> Rc<TradeLaneLaneList> {
        TRADE_LANE_LANES.with(Clone::clone)
    }
    fn initial_free_lanes() -> Rc<TradeLaneLaneList> {
        TradeLaneLaneList::new()
    }
    pub fn free_lanes() -> Rc<TradeLaneLaneList> {
        TRADE_LANE_FREE_LANES.with(Clone::clone)
    }
    pub const RIGHT_LANE_HARDPOINT: &str = "HpRightLane";
    pub const LEFT_LANE_HARDPOINT: &str = "HpLeftLane";
    pub fn right_lane_point() -> Vec3 {
        TRADE_LANE_RIGHT_LANE_POINT.with(Cell::get)
    }
    pub fn set_right_lane_point(value: Vec3) {
        TRADE_LANE_RIGHT_LANE_POINT.with(|cell| cell.set(value));
    }
    pub fn left_lane_point() -> Vec3 {
        TRADE_LANE_LEFT_LANE_POINT.with(Cell::get)
    }
    pub fn set_left_lane_point(value: Vec3) {
        TRADE_LANE_LEFT_LANE_POINT.with(|cell| cell.set(value));
    }
    pub fn lane_points_found() -> bool {
        TRADE_LANE_LANE_POINTS_FOUND.with(Cell::get)
    }
    pub fn set_lane_points_found(value: bool) {
        TRADE_LANE_LANE_POINTS_FOUND.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(None),
            previous: RefCell::new(None),
            ships: LinkedList::new(),
            ring: Watcher::new(None),
            side: Cell::new(false),
            active: Cell::new(true),
            fade: Cell::new(DistanceFade::new()),
            active_effect: EffectInstance::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.clear();
        self.active_effect.delete();
        self.ring.delete();
    }
    fn required_ring(&self) -> Rc<dyn SpaceObject> {
        self.ring.get().expect("The lane's ring is gone.")
    }
    pub fn set_active(&self, active: bool) {
        self.active.set(active);
        if !active && self.active_effect.alive() {
            self.active_effect.stop();
        }
    }
    pub fn get_lane_point(ring: &Rc<dyn SpaceObject>, side: bool) -> Vec3 {
        if !Self::lane_points_found() {
            Self::set_lane_points_found(true);
            let mut part = None;
            let mut hardpoint = HardpointInfo::default();
            let instance = ring.get_instance();
            Hierarchy::find_hardpoint_in_parent_space(
                instance.as_ref(),
                Some(Self::RIGHT_LANE_HARDPOINT),
                &mut part,
                &mut hardpoint,
            );
            Self::set_right_lane_point(hardpoint.point);
            Hierarchy::find_hardpoint_in_parent_space(
                instance.as_ref(),
                Some(Self::LEFT_LANE_HARDPOINT),
                &mut part,
                &mut hardpoint,
            );
            Self::set_left_lane_point(hardpoint.point);
        }
        if side {
            Self::right_lane_point()
        } else {
            Self::left_lane_point()
        }
    }
    pub fn lane_position(ring: &Rc<dyn SpaceObject>, side: bool) -> Vec3 {
        ring.get_transform()
            .transform_point3(Self::get_lane_point(ring, side))
    }
    fn ship_effect(ship: &Rc<ClientShip>, name: IdString, instance: Option<&Rc<EffectInstance>>) {
        let owner: Rc<dyn SpaceObject> = ship.clone();
        CreateEffectFactory::basic().create_owner_engine_instance(
            name,
            Some(&owner),
            ship.get_instance().as_ref(),
            Affine3::IDENTITY,
            instance,
        );
    }
    pub fn player_camera_effect(ship: &Rc<ClientShip>, name: IdString) {
        let mut radius = 0.0;
        let mut center = Vec3::default();
        ship.get_physical_radius(&mut radius, &mut center);
        CreateEffectFactory::camera().create(
            name,
            Affine3::from_translation(Vec3::new(0.0, 0.0, -radius)),
            Vec3::new(0.0, 0.0, 0.0),
            None,
        );
    }
    pub fn find_lane(
        ring: &Rc<dyn ClientGameObject>,
        side: bool,
        create: bool,
    ) -> Option<Rc<TradeLane>> {
        if !ring
            .required_common_object()
            .downcast::<Solar>()
            .expect("Specified cast is not valid.")
            .is_lane_ring()
        {
            return None;
        }

        let mut lane = Self::lanes().following(None);
        while let Some(current) = &lane {
            if same_client_object(current.ring.get().as_ref(), Some(ring))
                && current.side.get() == side
            {
                break;
            }
            lane = Self::lanes().following(Some(current));
        }

        if lane.is_none() && create {
            let created = if Self::free_lanes().count.get() == 0 {
                TradeLane::new()
            } else {
                let free = Self::free_lanes()
                    .head
                    .borrow()
                    .clone()
                    .expect("There is no free lane.");
                Self::free_lanes().remove(&free);
                free
            };
            created.init(ring, side);
            let head = Self::lanes().head.borrow().clone();
            Self::lanes().insert(created.clone(), head);
            lane = Some(created);
        }
        lane
    }
    fn require_lane(ring: &Rc<dyn ClientGameObject>, side: bool) -> Rc<TradeLane> {
        Self::find_lane(ring, side, true).expect("The object is no lane ring.")
    }
    pub fn remove_from_lane(object: &Rc<dyn ClientGameObject>) -> Option<Rc<TradeLane>> {
        let ship = object.require_client::<ClientShip>();
        let lane = ship.lane_state.lane.borrow().clone()?;

        let id = ship.get_id();
        if let Some(node) = lane.ships.find_by(|entry| *entry == id) {
            if ship.lane_state.progress.get().traveling && lane.ring.get().is_some() {
                lane.disrupt(&ship);
            }
            lane.release(&ship);
            lane.ships.remove_node(&node);
            return Some(lane);
        }
        Log::error("LaneList.RemoveFromLane: the ship is on no lane");
        None
    }
    pub fn update_lanes(delta: f32) {
        let mut lane = Self::lanes().head.borrow().clone();
        while let Some(current) = lane {
            let next = current.next.borrow().clone();
            if !current.update(delta) {
                Self::lanes().remove(&current);
                Self::free_lanes().insert(current.clone(), None);
                current.clear();
            }
            lane = next;
        }
    }
    pub fn find_lane_equip(ring: &Rc<ClientSolar>) -> Rc<ClientTradeLaneEquip> {
        let equipment = ring
            .client_equipped_object_base()
            .client_equipment
            .borrow()
            .clone();
        for client_equipment in equipment {
            let common = client_equipment
                .client_equip_base()
                .equipment
                .borrow()
                .clone();
            if TradeLaneEquip::cast(common.as_ref()).is_some() {
                return client_equipment
                    .downcast::<ClientTradeLaneEquip>()
                    .expect("Specified cast is not valid.");
            }
        }
        panic!("The ring has no trade lane equipment.");
    }
    pub fn set_lane_active(ring: &Rc<ClientSolar>, side: bool, active: bool) {
        let ring: Rc<dyn ClientGameObject> = ring.clone();
        if let Some(lane) = Self::find_lane(&ring, side, false) {
            lane.set_active(active);
        }
    }
    pub fn get_lane_archetype(ring: &Rc<dyn SpaceObject>) -> Rc<ArchetypeClientTradeLane> {
        let solar = ring
            .required_common_object()
            .downcast::<Solar>()
            .expect("Specified cast is not valid.");
        Self::get_lane_archetype_equipment(
            solar
                .equipped_object_base()
                .equip_manager
                .find_first(EquipType::TradeLaneEquip)
                .as_ref(),
        )
    }
    pub fn get_lane_archetype_equipment(
        equipment: Option<&Rc<dyn Equip>>,
    ) -> Rc<ArchetypeClientTradeLane> {
        equipment
            .and_then(|equipment| {
                equipment
                    .get_archetype()
                    .archetype_root_base()
                    .client_object
                    .borrow()
                    .clone()
            })
            .map(|object| {
                ArchetypeClient::cast_object::<ArchetypeClientTradeLane>(&object)
                    .expect("Specified cast is not valid.")
            })
            .expect("There is no trade lane equipment with a client archetype.")
    }
    pub fn update_all(delta: f32) {
        if let Some(player) = Space::get_player() {
            let common_ship = ReadOnlySpaceObject::get_common_object(&*player)
                .and_then(|object| object.downcast::<Ship>());
            if common_ship.is_some_and(|ship| !ship.is_using_tradelane()) {
                let ship = player.require_client::<ClientShip>();
                if ship.lane_state.progress.get().traveling {
                    Self::remove_from_lane(&player);
                    ship.lane_state.lane_effect.stop();
                    ship.lane_state.tunnel_effect.stop();
                }
            }
        }

        Self::update_lanes(delta);
    }
    pub fn release_all() {
        for lanes in [Self::lanes(), Self::free_lanes()] {
            loop {
                let Some(lane) = lanes.head.borrow().clone() else {
                    break;
                };
                lanes.remove(&lane);
                lane.delete();
            }
        }
    }
    pub fn start_travel(
        entrance_ring: Option<&Rc<dyn ClientGameObject>>,
        exit_ring: Option<&Rc<dyn ClientGameObject>>,
        object: &Rc<dyn ClientGameObject>,
        entered: bool,
    ) {
        let entrance_ring =
            entrance_ring.expect("Value cannot be null. (Parameter 'entranceRing')");
        let exit_ring = exit_ring.expect("Value cannot be null. (Parameter 'exitRing')");
        let mut forward = true;
        let mut next = ObjectId::none();
        let mut found = entrance_ring.traverse_rings(&mut next, forward) >= ObjectResult::Ok
            && next == exit_ring.get_id();
        if !found {
            forward = false;
            found = entrance_ring.traverse_rings(&mut next, forward) >= ObjectResult::Ok
                && next == exit_ring.get_id();
            if !found {
                Log::error(
                    "server passed non-contigious ring information.... start tradlane command ignored",
                );
                return;
            }
        }

        let ring = if entered { exit_ring } else { entrance_ring };
        let lane = Self::require_lane(ring, forward);
        let ship = object.require_client::<ClientShip>();
        let current = ship.lane_state.lane.borrow().clone();
        if current.is_some_and(|current| !Rc::ptr_eq(&current, &lane)) {
            Self::remove_from_lane(object);
        }

        let mut side = false;
        exit_ring.get_ring_side(ship.get_transform(), &mut side);
        let mut progress = ship.lane_state.progress.get();
        progress.ring_side = side;
        progress.traveling = true;
        progress.lane_side = lane.side.get();
        if entered {
            progress.entered = true;
        }
        ship.lane_state.progress.set(progress);
        lane.add(&ship);
    }
    pub fn stop_travel(ship: &Rc<dyn ClientGameObject>) {
        Self::remove_from_lane(ship);
    }
    pub fn activate_ring(ring: &Rc<ClientSolar>, ship_id: ObjectId, activate: bool) {
        let Some(object) = ObjectDatabase::find_by_id(ship_id, ObjectKind::Ship) else {
            return;
        };
        let ship = object.require_client::<ClientShip>();

        if !activate {
            if let Some(lane) = Self::remove_from_lane(&object) {
                lane.update(0.0);
            }
            return;
        }

        if ship.lane_state.lane.borrow().is_some() {
            Log::warning(
                "tradelane activate: server activating a tradelane twice for the same ship. ignoring. ",
            );
            if let Some(lane) = Self::remove_from_lane(&object) {
                lane.update(0.0);
            }
        }

        let mut side = false;
        if ring.get_lane_direction(ship.get_transform(), &mut side) != ObjectResult::Ok {
            Log::warning(" couldnt find lane direction for activation effect. ignoring. ");
            return;
        }

        let ring: Rc<dyn ClientGameObject> = ring.clone();
        if let Some(lane) = Self::find_lane(&ring, side, true) {
            lane.add(&ship);
        }
    }
    pub fn set_ring_state(ring: &Rc<ClientSolar>, enable: bool) -> bool {
        let lane_equipment = Self::find_lane_equip(ring);
        let change = if enable { -1 } else { 1 };
        lane_equipment
            .disable_count
            .set(lane_equipment.disable_count.get() + change);
        if lane_equipment.disable_count.get() != 0 {
            lane_equipment
                .client_equip_base()
                .owner
                .client_game_object_base()
                .effects
                .clear(EffectType::LaneTube);
        } else {
            lane_equipment.create_effects();
        }

        let active = lane_equipment.disable_count.get() == 0;
        Self::set_lane_active(ring, true, active);
        Self::set_lane_active(ring, false, active);
        active
    }
    pub fn clear(&self) {
        while let Some(first) = self.ships.first() {
            if let Some(ship) = ObjectDatabase::find_by_id(first.value(), ObjectKind::Ship) {
                self.release(&ship.require_client::<ClientShip>());
            }
            self.ships.remove_first();
        }
        self.active_effect.stop();
    }
    pub fn release(&self, ship: &Rc<ClientShip>) {
        let state = &ship.lane_state;
        if same_client_object(Some(ship), Space::get_player().as_ref()) {
            state.tunnel_effect.stop();
        }
        if state.lane_effect.alive() {
            ship.client_game_object_base()
                .effects
                .remove(&state.lane_effect);
        }
        state.progress.set(Default::default());
        let lane = state.lane.borrow_mut().take();
        drop(lane);
    }
    pub fn update(&self, delta: f32) -> bool {
        if self.ring.get().is_none() {
            return false;
        }

        let nearest = self.update_ships();

        let ring = self.required_ring();
        let point = Self::lane_position(&ring, self.side.get());
        if nearest.is_some() && !self.active_effect.alive() && self.active.get() {
            let archetype = Self::get_lane_archetype(&ring);
            CreateEffectFactory::basic().create_owner_engine_instance(
                archetype.ring_active.get(),
                Some(&ring),
                ring.get_instance().as_ref(),
                Affine3::from_translation(Self::get_lane_point(&ring, self.side.get())),
                Some(&self.active_effect),
            );
        }

        let mut fade = self.fade.get();
        let level = fade.update(delta, point, nearest.map(|nearest| nearest.get_position()));
        self.fade.set(fade);
        if self.ships.count() == 0 && level <= 0.001 {
            return false;
        }
        self.active_effect.set_strength(level);
        true
    }
    pub fn next_ring(&self) -> Option<Rc<dyn ClientGameObject>> {
        let ring = self.required_ring();
        let mut id = ObjectId::none();
        if ring.traverse_rings(&mut id, self.side.get()) != ObjectResult::Ok {
            return None;
        }

        let mut health = 1.0;
        ring.get_status(&mut health);
        if health == 0.0 {
            return None;
        }
        ObjectDatabase::find_by_id(id, ObjectKind::Solar)
    }
    pub fn add(&self, ship: &Rc<ClientShip>) {
        let state = &ship.lane_state;
        let current = state.lane.borrow().clone();
        if let Some(current) = current {
            if Rc::ptr_eq(&current, &self.rc()) {
                if state.progress.get().traveling {
                    self.travel(ship);
                }
                return;
            }
            let object: Rc<dyn ClientGameObject> = ship.clone();
            Self::remove_from_lane(&object);
        }
        *state.lane.borrow_mut() = Some(self.rc());
        let mut progress = state.progress.get();
        progress.splashed = false;
        progress.exited = false;
        state.progress.set(progress);
        if progress.traveling {
            self.travel(ship);
        }
        self.ships.add_last(ship.get_id());
    }
    pub fn enter(&self, ship: &Rc<ClientShip>) {
        let mut progress = ship.lane_state.progress.get();
        if progress.entered {
            return;
        }
        progress.splashed = true;
        progress.entered = true;
        ship.lane_state.progress.set(progress);

        let archetype = Self::get_lane_archetype(&self.required_ring());
        let player = same_client_object(Some(ship), Space::get_player().as_ref());
        let name = if player && !archetype.player_enter.get().is_empty() {
            archetype.player_enter.get()
        } else {
            archetype.ship_enter.get()
        };
        Self::ship_effect(ship, name, None);
    }
    pub fn travel(&self, ship: &Rc<ClientShip>) {
        let mut progress = ship.lane_state.progress.get();
        if progress.travel_started {
            return;
        }
        progress.travel_started = true;
        ship.lane_state.progress.set(progress);

        let archetype = Self::get_lane_archetype(&self.required_ring());
        if same_client_object(Some(ship), Space::get_player().as_ref()) {
            let mut orientation = self.required_ring().get_orientation();
            if !progress.lane_side {
                orientation.z_axis = -orientation.z_axis;
            }
            let owner: Rc<dyn SpaceObject> = ship.clone();
            Self::particle_tunnel_factory().create_owner_engine_instance(
                archetype.player_travel.get(),
                Some(&owner),
                None,
                Affine3::from_mat3_translation(orientation, ship.get_position()),
                Some(&ship.lane_state.tunnel_effect),
            );
        } else {
            Self::ship_effect(
                ship,
                archetype.ship_travel.get(),
                Some(&ship.lane_state.lane_effect),
            );
        }
    }
    pub fn splash(&self, ship: &Rc<ClientShip>) {
        let mut progress = ship.lane_state.progress.get();
        if progress.splashed {
            return;
        }
        progress.splashed = true;
        ship.lane_state.progress.set(progress);

        let ring = self.required_ring();
        let archetype = Self::get_lane_archetype(&ring);
        if same_client_object(Some(ship), Space::get_player().as_ref())
            && !archetype.player_splash.get().is_empty()
        {
            Self::player_camera_effect(ship, archetype.player_splash.get());
        } else {
            let transform =
                Affine3::from_translation(Self::lane_position(&ring, progress.lane_side));
            CreateEffectFactory::basic().create(
                archetype.ship_splash.get(),
                transform,
                Vec3::new(0.0, 0.0, 0.0),
                None,
            );
        }
    }
    pub fn exit(&self, ship: &Rc<ClientShip>, arrive: bool) {
        let mut progress = ship.lane_state.progress.get();
        if progress.exited {
            return;
        }
        progress.splashed = true;
        progress.exited = true;
        ship.lane_state.progress.set(progress);

        let player = same_client_object(Some(ship), Space::get_player().as_ref());
        let archetype = Self::get_lane_archetype(&self.required_ring());
        if player {
            if arrive {
                let solar = self
                    .ring
                    .get()
                    .and_then(|ring| ring.get_common_object())
                    .and_then(|object| object.downcast::<Solar>());
                if let Some(solar) = solar {
                    let name = solar.tradelane_space_name.get();
                    if name != StringId::None {
                        NeuroNetArrivalText::show_arrival_location(name);
                    }
                }
            }
            ship.lane_state.tunnel_effect.stop();
        }
        if ship.lane_state.lane_effect.alive() {
            ship.client_game_object_base()
                .effects
                .remove(&ship.lane_state.lane_effect);
        }

        if player && !archetype.player_exit.get().is_empty() {
            Self::player_camera_effect(ship, archetype.player_exit.get());
        } else {
            Self::ship_effect(ship, archetype.ship_exit.get(), None);
        }
    }
    pub fn disrupt(&self, ship: &Rc<ClientShip>) {
        if ship.lane_state.progress.get().exited {
            return;
        }

        let archetype = Self::get_lane_archetype(&self.required_ring());
        let player = same_client_object(Some(ship), Space::get_player().as_ref());
        if player {
            ship.lane_state.tunnel_effect.stop();
        }
        if ship.lane_state.lane_effect.alive() {
            ship.client_game_object_base()
                .effects
                .remove(&ship.lane_state.lane_effect);
        }

        let lane = ship
            .lane_state
            .lane
            .borrow()
            .clone()
            .expect("The ship is on no lane.");
        let solar = lane.required_ring().require_client::<ClientSolar>();
        if !solar.ring_active.get() {
            if player && !archetype.player_disrupt.get().is_empty() {
                Self::player_camera_effect(ship, archetype.player_disrupt.get());
            } else {
                Self::ship_effect(ship, archetype.ship_disrupt.get(), None);
            }
        } else {
            self.exit(ship, false);
        }
        let mut progress = ship.lane_state.progress.get();
        progress.splashed = true;
        progress.exited = true;
        ship.lane_state.progress.set(progress);
    }
    pub fn init(&self, ring: &Rc<dyn ClientGameObject>, lane_side: bool) {
        self.active.set(true);
        let ring: Rc<dyn SpaceObject> = ring.clone();
        self.ring.copy_from(Some(&ring));
        self.side.set(lane_side);

        let archetype = Self::get_lane_archetype(&self.required_ring());
        let mut fade = self.fade.get();
        fade.level = 0.0;
        fade.set(
            0.0,
            archetype.activation_end.get(),
            archetype.activation_start.get(),
        );
        self.fade.set(fade);
    }
    pub fn update_ships(&self) -> Option<Rc<ClientShip>> {
        let mut nearest = None;
        let mut nearest_distance = 1.0e7;
        let mut node = self.ships.first();
        while let Some(current) = node {
            node = current.next();
            let ship = ObjectDatabase::find_by_id(current.value(), ObjectKind::Ship)
                .map(|ship| ship.require_client::<ClientShip>());
            let on_lane = ship.as_ref().is_some_and(|ship| {
                ship.lane_state
                    .lane
                    .borrow()
                    .as_ref()
                    .is_some_and(|lane| Rc::ptr_eq(lane, &self.rc()))
            });
            let Some(ship) = ship.filter(|_| on_lane) else {
                self.ships.remove_node(&current);
                continue;
            };

            let ring = self.required_ring();
            let archetype = Self::get_lane_archetype(&ring);
            let distance = (ship.get_position() - ring.get_position()).length();
            let speed = if ship.lane_state.progress.get().traveling {
                Self::LANE_SPEED
            } else {
                ship.get_velocity().length()
            };
            let mut seconds_to_ring = Self::SECONDS_TO_RING_WHEN_STILL;
            if speed > 1.0 {
                seconds_to_ring = distance / speed;
            }

            if seconds_to_ring < archetype.seconds_before_enter.get() {
                self.enter(&ship);
            }

            if !ship.lane_state.progress.get().traveling {
                if distance < nearest_distance {
                    nearest_distance = distance;
                    nearest = Some(ship);
                }
                continue;
            }

            let next_ring = self.next_ring();
            if next_ring.is_some() {
                if seconds_to_ring < archetype.seconds_before_splash.get() {
                    self.splash(&ship);
                }
            } else if seconds_to_ring < archetype.seconds_before_exit.get() {
                self.exit(&ship, true);
            }

            let mut ring_side = true;
            ring.get_ring_side(ship.get_transform(), &mut ring_side);
            if ship.lane_state.progress.get().ring_side != ring_side {
                self.ships.remove_node(&current);
                let lane = ship.lane_state.lane.borrow_mut().take();
                drop(lane);
                if let Some(next_ring) = next_ring {
                    let lane = Self::require_lane(&next_ring, self.side.get());
                    lane.add(&ship);
                } else {
                    ship.lane_state.progress.set(Default::default());
                }
            }
        }
        nearest
    }
}

pub struct TradeLaneParticleTunnel {
    pub this: Weak<Self>,
    pub base: ParticleEffectBase,
}

impl TradeLaneParticleTunnel {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ParticleEffectBase::new(EffectType::None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Effect for TradeLaneParticleTunnel {
    fn effect_base(&self) -> &EffectBase {
        &self.base.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vec3) -> f32 {
        crate::flight::particle_effect_get_sphere(self, center)
    }
    fn is_active(&self) -> bool {
        crate::flight::particle_effect_is_active(self)
    }
    fn update_visibility(&self, _seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        let same = |view: Option<Rc<dyn IRenderCamera>>| {
            view.is_some_and(|view| std::ptr::addr_eq(Rc::as_ptr(&view), Rc::as_ptr(camera)))
        };
        self.base.shown.set(
            same(Space::get_first_person_camera())
                || same(Space::get_third_person_camera())
                || same(Space::get_turret_camera()),
        );
        self.base.shown.get()
    }
    fn update(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        let world = self.get_world_transform();
        self.effect_base()
            .transform
            .set(Affine3::from_mat3_translation(
                world.matrix3,
                camera.position(),
            ));
        particle_effect_update(self, seconds, camera)
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        crate::flight::particle_effect_draw(self, camera)
    }
    fn delete(&self) {
        crate::flight::particle_effect_delete(self)
    }
    fn start_effect(&self, archetype: Option<&Rc<EffectArchetype>>) -> bool {
        crate::flight::particle_effect_start_effect(self, archetype)
    }
    fn stop(&self) {
        crate::flight::particle_effect_stop(self)
    }
    fn set_strength(&self, strength: f32) {
        crate::flight::particle_effect_set_strength(self, strength)
    }
}

impl ParticleEffect for TradeLaneParticleTunnel {
    fn particle_effect_base(&self) -> &ParticleEffectBase {
        &self.base
    }
    fn particle_effect_rc(&self) -> Rc<dyn ParticleEffect> {
        self.rc()
    }
}

#[derive(Default)]
pub struct TradeLaneLaneList {
    pub this: Weak<Self>,
    pub head: RefCell<Option<Rc<TradeLane>>>,
    pub tail: RefCell<Option<Rc<TradeLane>>>,
    pub count: Cell<i32>,
}

impl TradeLaneLaneList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            head: RefCell::new(Default::default()),
            tail: RefCell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn following(&self, lane: Option<&Rc<TradeLane>>) -> Option<Rc<TradeLane>> {
        match lane {
            None => self.head.borrow().clone(),
            Some(lane) => lane.next.borrow().clone(),
        }
    }
    pub fn remove(&self, lane: &Rc<TradeLane>) {
        let previous = lane.previous.borrow().clone();
        let next = lane.next.borrow().clone();
        match &previous {
            None => *self.head.borrow_mut() = next.clone(),
            Some(previous) => *previous.next.borrow_mut() = next.clone(),
        }
        match &next {
            None => *self.tail.borrow_mut() = previous.clone(),
            Some(next) => *next.previous.borrow_mut() = previous.clone(),
        }
        self.count.set(self.count.get() - 1);
    }
    pub fn insert(&self, lane: Rc<TradeLane>, before: Option<Rc<TradeLane>>) {
        let after = match &before {
            None => self.tail.replace(Some(lane.clone())),
            Some(before) => before.previous.replace(Some(lane.clone())),
        };
        match &after {
            None => *self.head.borrow_mut() = Some(lane.clone()),
            Some(after) => *after.next.borrow_mut() = Some(lane.clone()),
        }
        *lane.next.borrow_mut() = before;
        *lane.previous.borrow_mut() = after;
        self.count.set(self.count.get() + 1);
    }
}
