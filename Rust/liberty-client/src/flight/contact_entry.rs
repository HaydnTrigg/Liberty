use crate::flight::ContactKind;
use crate::flight::HudWaypoint;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::flight::same_client_object;
use crate::screens::Player;
use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseWatcher;
use liberty_game::common::ObjectId;
use liberty_game::common::SpaceObject;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::Watcher;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CONTACT_ENTRY_LIST_POSITION: Cell<Vector> = Cell::new(Default::default());
    static CONTACT_ENTRY_LIST_TARGET_ID: Cell<ObjectId> = Cell::new(Default::default());
    static CONTACT_ENTRY_LIST_TARGET_FOUND: Cell<bool> = Cell::new(Default::default());
}

pub struct ContactEntry {
    pub this: Weak<Self>,
    pub kind: ContactKind,
    pub object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub distance: Cell<f32>,
    pub object_id: Cell<ObjectId>,
    pub waypoint_or_objective_index: i32,
    pub watched: Cell<bool>,
}

impl ContactEntry {
    pub fn list_position() -> Vector {
        CONTACT_ENTRY_LIST_POSITION.with(Cell::get)
    }
    pub fn set_list_position(value: Vector) {
        CONTACT_ENTRY_LIST_POSITION.with(|cell| cell.set(value));
    }
    pub fn list_target_id() -> ObjectId {
        CONTACT_ENTRY_LIST_TARGET_ID.with(Cell::get)
    }
    pub fn set_list_target_id(value: ObjectId) {
        CONTACT_ENTRY_LIST_TARGET_ID.with(|cell| cell.set(value));
    }
    pub fn list_target_found() -> bool {
        CONTACT_ENTRY_LIST_TARGET_FOUND.with(Cell::get)
    }
    pub fn set_list_target_found(value: bool) {
        CONTACT_ENTRY_LIST_TARGET_FOUND.with(|cell| cell.set(value));
    }
    pub fn new(
        kind: ContactKind,
        object: Option<&Rc<dyn SpaceObject>>,
        distance: f32,
        id: ObjectId,
        index: i32,
    ) -> Rc<Self> {
        let entry = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            kind,
            object: Watcher::new(object),
            distance: Cell::new(distance),
            object_id: Cell::new(id),
            waypoint_or_objective_index: index,
            watched: Cell::new(false),
        });
        if let Some(own) = entry.object.get() {
            entry.object_id.set(own.get_id());
            if Self::list_target_id() == entry.object_id.get() {
                Self::set_list_target_found(true);
            }
            if !same_client_object(Some(&own), Space::get_player().as_ref()) {
                let mut center = Vector::default();
                let radius = own
                    .required_common_object()
                    .get_physical_radius(&mut center);
                entry
                    .distance
                    .set((center - Self::list_position()).magnitude() - radius);
            }
        } else if kind == ContactKind::Waypoint {
            if let Some(waypoint) = Player::get_waypoint(index) {
                entry
                    .distance
                    .set((waypoint.position.get() - Self::list_position()).magnitude());
                if waypoint.object_id.get() != ObjectId::none()
                    && let Some(target) =
                        ObjectDatabase::find_by_id(waypoint.object_id.get(), ObjectKind::Any)
                {
                    let mut center = Vector::default();
                    let radius = target
                        .required_common_object()
                        .get_physical_radius(&mut center);
                    entry
                        .distance
                        .set(FloatConversion::float_to_int(entry.distance.get()) as f32 - radius);
                }
            } else {
                entry.distance.set(0.0);
            }
            if !Self::list_target_found() && Self::matches(&entry, Self::list_target_id(), true) {
                Self::set_list_target_found(true);
            }
        } else if kind == ContactKind::Objective {
            if !Self::list_target_found() && Self::matches(&entry, Self::list_target_id(), true) {
                Self::set_list_target_found(true);
            }
            if index < Player::get_objective_count() {
                let objective = Player::require_objective(index);
                let mut position = Vector::default();
                let mut system = SystemId::none();
                if objective.get_location(&mut position, &mut system)
                    && system == Universe::require_system(Player::system()).get_id()
                {
                    entry
                        .distance
                        .set((position - Self::list_position()).magnitude());
                    if let Some(target) = objective.get_object() {
                        let mut center = Vector::default();
                        let radius = target
                            .required_common_object()
                            .get_physical_radius(&mut center);
                        entry.distance.set(
                            FloatConversion::float_to_int(entry.distance.get()) as f32 - radius,
                        );
                    }
                } else {
                    entry.distance.set(0.0);
                }
            } else {
                entry.distance.set(0.0);
            }
        }
        if entry.distance.get() < 0.0 {
            entry.distance.set(0.0);
        }
        entry
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.object.delete();
    }
    pub fn matches(entry: &Rc<ContactEntry>, id: ObjectId, include_named_objects: bool) -> bool {
        if entry.object.get().is_some() && entry.object_id.get() == id {
            return true;
        }
        if entry.kind == ContactKind::Waypoint {
            if let Some(waypoint) = Player::get_waypoint(entry.waypoint_or_objective_index) {
                if HudWaypoint::required().is_at(waypoint.position.get()) {
                    return true;
                }
                if include_named_objects
                    && waypoint.object_id.get() != ObjectId::none()
                    && waypoint.object_id.get() == id
                {
                    return true;
                }
            }
        } else if entry.kind == ContactKind::Objective
            && entry.waypoint_or_objective_index < Player::get_objective_count()
        {
            let objective = Player::require_objective(entry.waypoint_or_objective_index);
            let mut position = Vector::default();
            let mut system = SystemId::none();
            if objective.get_location(&mut position, &mut system)
                && HudWaypoint::required().is_at(position)
            {
                return true;
            }
            let object = objective.get_object();
            if include_named_objects && object.is_some_and(|object| object.get_id() == id) {
                return true;
            }
        }
        false
    }
}
