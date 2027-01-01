use crate::ClientMain;
use crate::common::EngineCameraBase;
use crate::flight::ClientGameObject;
use crate::flight::ClientShip;
use crate::flight::LargeObjects;
use crate::flight::ObjectDatabaseView;
use crate::flight::ObjectKind;
use crate::flight::ObjectList;
use crate::flight::client_game_object::ClientObjectCast;
use crate::flight::same_client_object;
use crate::screens::Player;
use glam::Quat;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::Beam;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::GeometrySphere;
use liberty_game::common::NetworkQuality;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::RemoteMotion;
use liberty_game::common::ServerClock;
use liberty_game::common::SimpleObject;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpaceObjectDatabase;
use liberty_game::common::SpatialPartition;
use liberty_game::common::SpatialPartitionBase;
use liberty_game::common::SpatialPartitionEntry;
use liberty_game::common::SpatialPartitionQueryResult;
use liberty_game::server::ObjectUpdateInfo;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static OBJECT_DATABASE_LISTS: Vec<Rc<ObjectList>> = (0..=ObjectKind::Object as i32).map(|_| ObjectList::new()).collect();
    static OBJECT_DATABASE_LARGE_OBJECTS: RefCell<Vec<Rc<dyn ClientGameObject>>> = RefCell::new(Default::default());
    static OBJECT_DATABASE_SPATIAL_INDEX: RefCell<Option<Rc<dyn SpatialPartition<dyn SpaceObject>>>> = RefCell::new(Default::default());
    static OBJECT_DATABASE_DATABASE: Rc<ObjectDatabaseView> = ObjectDatabase::initial_database();
    static OBJECT_DATABASE_INSTANCE: Rc<dyn SpaceObjectDatabase> = ObjectDatabase::initial_instance();
}

pub struct ObjectDatabase;

impl ObjectDatabase {
    pub const LARGE_RADIUS: f32 = 200.0;
    pub const SOLAR_UPDATE_RANGE: f32 = 10000.0;
    pub const KIND_ORDER: [ObjectKind; 10] = [
        ObjectKind::Ship,
        ObjectKind::Beam,
        ObjectKind::Guided,
        ObjectKind::Mine,
        ObjectKind::Countermeasure,
        ObjectKind::Solar,
        ObjectKind::Object,
        ObjectKind::Loot,
        ObjectKind::Asteroid,
        ObjectKind::DynamicAsteroid,
    ];
    pub fn list(kind: ObjectKind) -> Rc<ObjectList> {
        OBJECT_DATABASE_LISTS.with(|lists| lists[kind as usize].clone())
    }
    pub fn traverse_order() -> [(ObjectTypeSet, ObjectKind); 9] {
        [
            (ObjectTypeSet::ships(), ObjectKind::Ship),
            (ObjectTypeSet::solars(), ObjectKind::Solar),
            (ObjectTypeSet::create(&[ObjectType::Loot]), ObjectKind::Loot),
            (
                ObjectTypeSet::create(&[ObjectType::Asteroid]),
                ObjectKind::Asteroid,
            ),
            (
                ObjectTypeSet::create(&[ObjectType::DynamicAsteroid]),
                ObjectKind::DynamicAsteroid,
            ),
            (
                ObjectTypeSet::create(&[ObjectType::Guided]),
                ObjectKind::Guided,
            ),
            (ObjectTypeSet::create(&[ObjectType::Mine]), ObjectKind::Mine),
            (
                ObjectTypeSet::create(&[ObjectType::Countermeasure]),
                ObjectKind::Countermeasure,
            ),
            (
                ObjectTypeSet::create(&[ObjectType::Bullet]),
                ObjectKind::Beam,
            ),
        ]
    }
    pub fn spatial_index() -> Option<Rc<dyn SpatialPartition<dyn SpaceObject>>> {
        OBJECT_DATABASE_SPATIAL_INDEX.with(|cell| cell.borrow().clone())
    }
    fn set_spatial_index(value: Option<Rc<dyn SpatialPartition<dyn SpaceObject>>>) {
        let previous = OBJECT_DATABASE_SPATIAL_INDEX.with(|cell| cell.replace(value));
        drop(previous);
    }
    pub fn with_large_objects<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn ClientGameObject>>>) -> R,
    ) -> R {
        OBJECT_DATABASE_LARGE_OBJECTS.with(f)
    }
    pub fn with_spatial_index<R>(
        f: impl FnOnce(&RefCell<Option<Rc<dyn SpatialPartition<dyn SpaceObject>>>>) -> R,
    ) -> R {
        OBJECT_DATABASE_SPATIAL_INDEX.with(f)
    }
    fn initial_database() -> Rc<ObjectDatabaseView> {
        ObjectDatabaseView::new()
    }
    pub fn database() -> Rc<ObjectDatabaseView> {
        OBJECT_DATABASE_DATABASE.with(Clone::clone)
    }
    fn initial_instance() -> Rc<dyn SpaceObjectDatabase> {
        Self::database()
    }
    pub fn instance() -> Rc<dyn SpaceObjectDatabase> {
        OBJECT_DATABASE_INSTANCE.with(Clone::clone)
    }
    pub fn get_list(kind: ObjectKind) -> Option<Rc<ObjectList>> {
        if kind >= ObjectKind::Ship && kind <= ObjectKind::Object {
            Some(Self::list(kind))
        } else {
            None
        }
    }
    pub fn find_of_kind(id: ObjectId, kind: ObjectKind) -> Option<Rc<dyn ClientGameObject>> {
        Self::get_list(kind).and_then(|list| list.find(id))
    }
    pub fn find_of_reputation(
        reputation: u32,
        kind: ObjectKind,
    ) -> Option<Rc<dyn ClientGameObject>> {
        let mut object = Self::first(kind);
        while let Some(current) = object {
            let vibe = current
                .required_common_object()
                .as_equipped_object()
                .expect("Specified cast is not valid.")
                .equipped_object_base()
                .vibe
                .get();
            if vibe as u32 == reputation {
                return Some(current);
            }
            object = current.client_game_object_base().next.borrow().clone();
        }
        None
    }
    pub fn is_large(object: &Rc<dyn ClientGameObject>) -> bool {
        let radius = object.required_common_object().get_radius();
        if radius.is_nan() || radius <= Self::LARGE_RADIUS {
            return false;
        }
        let mut r#type = ObjectType::None;
        object.query_object_type(&mut r#type);
        r#type != ObjectType::TradelaneRing
    }
    pub fn is_large_object(object: Option<&Rc<dyn ClientGameObject>>) -> bool {
        let objects = LargeObjects::new();
        let mut large = objects.first();
        while large.is_some() {
            if same_client_object(large.as_ref(), object) {
                return true;
            }
            large = objects.next();
        }
        false
    }
    pub fn move_beams(delta: f32) {
        let mut object = Self::first(ObjectKind::Beam);
        while let Some(current) = object {
            current
                .required_common_object()
                .downcast::<Beam>()
                .expect("Specified cast is not valid.")
                .r#move(delta);
            object = current.client_game_object_base().next.borrow().clone();
        }
    }
    pub fn add(object: &Rc<dyn ClientGameObject>) {
        if object.client_game_object_base().kind == ObjectKind::Solar {
            if Self::is_large(object) {
                OBJECT_DATABASE_LARGE_OBJECTS.with(|cell| cell.borrow_mut().push(object.clone()));
            }
            Self::list(ObjectKind::Solar).add(Some(object.clone()));
            if let Some(index) = Self::spatial_index() {
                let simple = object
                    .required_common_object()
                    .as_simple_object()
                    .expect("Specified cast is not valid.");
                if simple.simple_object_base().r#type.get().is_solar() {
                    index.add(&SpatialPartitionEntry::new_entry_object_position_radius(
                        Some(object.clone()),
                        simple.get_position(),
                        simple.get_radius(),
                    ));
                }
            }
        } else if let Some(list) = Self::get_list(object.client_game_object_base().kind) {
            list.add(Some(object.clone()));
        }
    }
    pub fn release_spatial_index() {
        if let Some(index) = Self::spatial_index() {
            SpatialPartitionBase::free(Some(&index));
            Self::set_spatial_index(None);
        }
    }
    pub fn build_spatial_index() {
        if let Some(index) = Self::spatial_index() {
            index.clear();
        }

        let solars = Self::list(ObjectKind::Solar);
        if solars.count.get() <= 0 {
            return;
        }

        if Self::spatial_index().is_none() {
            Self::set_spatial_index(SpatialPartitionBase::<dyn SpaceObject>::create(Some("BSP")));
        }
        let Some(index) = Self::spatial_index() else {
            return;
        };

        let mut entries = Vec::with_capacity(solars.count.get() as usize);
        let mut walker = None;
        while let Some(object) = solars.next(&mut walker) {
            let mut r#type = ObjectType::None;
            if object.query_object_type(&mut r#type) == ObjectResult::Ok && r#type.is_solar() {
                let common = object.required_common_object();
                entries.push(SpatialPartitionEntry::new_entry_object_position_radius(
                    Some(object.clone() as Rc<dyn SpaceObject>),
                    common.get_position(),
                    common.get_radius(),
                ));
            }
        }
        index.build(&entries, entries.len() as u32);
    }
    pub fn first(kind: ObjectKind) -> Option<Rc<dyn ClientGameObject>> {
        Self::get_list(kind).and_then(|list| list.head.borrow().clone())
    }
    pub fn remove(object: &Rc<dyn ClientGameObject>) {
        if let Some(ship) = object.as_client::<ClientShip>() {
            *ship.remote.borrow_mut() = None;
        }

        let Some(list) = Self::get_list(object.client_game_object_base().kind) else {
            return;
        };
        list.remove(Some(object));

        if object.client_game_object_base().kind == ObjectKind::Solar {
            OBJECT_DATABASE_LARGE_OBJECTS.with(|cell| {
                let mut large = cell.borrow_mut();
                if let Some(position) = large
                    .iter()
                    .position(|entry| same_client_object(Some(entry), Some(object)))
                {
                    large.remove(position);
                }
            });

            let mut r#type = ObjectType::None;
            if let Some(index) = Self::spatial_index()
                && object.query_object_type(&mut r#type) == ObjectResult::Ok
                && r#type.is_solar()
            {
                let object: Rc<dyn SpaceObject> = object.clone();
                index.remove(Some(&object));
            }
        }
    }
    pub fn remove_all(keep: Option<&[Rc<dyn ClientGameObject>]>) {
        for kind in Self::KIND_ORDER {
            if kind == ObjectKind::Solar {
                let large = OBJECT_DATABASE_LARGE_OBJECTS.with(|cell| cell.take());
                drop(large);
            }
            Self::list(kind).remove_all(keep, true);
        }
        Self::release_spatial_index();
    }
    pub fn update(delta: f32) {
        for kind in Self::KIND_ORDER {
            if kind != ObjectKind::Solar {
                Self::list(kind).update(delta);
                continue;
            }

            let Some(index) = Self::spatial_index() else {
                continue;
            };

            let result = SpatialPartitionQueryResult::new();
            let camera = EngineCameraBase::current().expect("There is no current camera.");
            index.query(
                GeometrySphere::new_sphere_center_sphere_radius(
                    camera.position(),
                    Self::SOLAR_UPDATE_RANGE,
                ),
                &result,
            );
            for solar_index in 0..result.count.get() {
                let object = result.require(solar_index);
                let mut r#type = ObjectType::None;
                let radius = object.required_common_object().get_radius();
                let mut selected = radius.is_nan() || radius <= Self::LARGE_RADIUS;
                if !selected {
                    object.query_object_type(&mut r#type);
                    selected = r#type == ObjectType::TradelaneRing;
                }
                if selected && let Some(object) = object.as_client_game_object() {
                    object.update(delta);
                }
            }

            let large_objects = OBJECT_DATABASE_LARGE_OBJECTS.with(|cell| cell.borrow().clone());
            for large in large_objects {
                large.update(delta);
            }
        }
    }
    pub fn remove_gone() {
        for kind in Self::KIND_ORDER {
            Self::list(kind).remove_gone();
        }
    }
    pub fn update_remote(delta: f32) {
        let mut object = Self::first(ObjectKind::Ship);
        while let Some(current) = object {
            let ship = current.as_client::<ClientShip>();
            let remote = ship.as_ref().and_then(|ship| ship.remote.borrow().clone());
            if let Some(client_ship) = ship
                && let Some(remote) = remote
            {
                let ship = client_ship.common_ship();
                remote.simulation.advance(delta as f64);
                let motion = RemoteMotion {
                    position: ship.get_position(),
                    orientation: Quat::from_mat3(&ship.get_orientation()),
                    velocity: PhysicsSystem::get_origin_velocity(
                        &(ship.clone() as Rc<dyn GameObject>),
                        ship.get_travel_velocity(),
                    ),
                    angular_velocity: ship.get_angular_velocity(),
                };
                let camera = EngineCameraBase::current().expect("There is no current camera.");
                let state = ship.equipped_object_base().own_behavior.get();
                if remote.simulation.check_for_sync(
                    camera.position(),
                    motion.position,
                    motion.orientation,
                    NetworkQuality::High,
                ) || state != remote.state.replace(state)
                {
                    let update = ObjectUpdateInfo::new();
                    let time = ServerClock::render_time();
                    let stamp = ServerClock::on_wire(time);
                    update.object_id.set(ship.get_id());
                    update.motion.set(motion.extrapolate(stamp - time));
                    update.time.set(stamp);
                    update.throttle.set(ship.get_throttle());
                    update.state.set(state);
                    ClientMain::server().update_object(&update, Player::client_id());
                    remote.simulation.remote_update(motion);
                }
            }
            object = current.client_game_object_base().next.borrow().clone();
        }
    }
    pub fn find_by_id(id: ObjectId, kind: ObjectKind) -> Option<Rc<dyn ClientGameObject>> {
        if !id.is_valid() {
            return None;
        }
        if kind != ObjectKind::Any {
            return Self::find_of_kind(id, kind);
        }

        for list_kind in Self::any_kinds() {
            let found = Self::find_of_kind(id, list_kind);
            if found.is_some() {
                return found;
            }
        }
        None
    }
    pub fn find_by_reputation(id: u32, kind: ObjectKind) -> Option<Rc<dyn ClientGameObject>> {
        if NicknameId::is_null(id) {
            return None;
        }
        if kind != ObjectKind::Any {
            return Self::find_of_kind(ObjectId::new(id), kind);
        }

        Self::find_of_reputation(id, ObjectKind::Ship)
            .or_else(|| Self::find_of_reputation(id, ObjectKind::Solar))
    }
    fn any_kinds() -> Vec<ObjectKind> {
        vec![
            ObjectKind::Ship,
            ObjectKind::Guided,
            ObjectKind::Mine,
            ObjectKind::Countermeasure,
            ObjectKind::Loot,
            ObjectKind::Solar,
        ]
    }
    pub fn find(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<dyn ClientGameObject>> {
        let object = object.expect("Value cannot be null. (Parameter 'object')");
        let wrapper = object
            .game_object_base()
            .client_wrapper
            .borrow()
            .as_ref()
            .and_then(|wrapper| wrapper.upgrade());
        wrapper
            .and_then(|wrapper| wrapper.as_client_game_object())
            .filter(|wrapper| wrapper.client_game_object_base().list.borrow().is_some())
    }
    pub fn find_kind(
        object: Option<&Rc<dyn GameObject>>,
        kind: ObjectKind,
    ) -> Option<Rc<dyn ClientGameObject>> {
        Self::find(Some(object?)).filter(|wrapper| {
            let base = wrapper.client_game_object_base();
            base.listed_id.get().is_valid()
                && if kind == ObjectKind::Any {
                    Self::any_kinds().contains(&base.kind)
                } else {
                    base.kind == kind
                }
        })
    }
    pub fn find_object_kind(
        object: Option<&Rc<dyn ReadOnlySpaceObject>>,
        kind: ObjectKind,
    ) -> Option<Rc<dyn ClientGameObject>> {
        let common = object.and_then(|object| object.get_common_object());
        Self::find_kind(common.as_ref(), kind)
    }
}
