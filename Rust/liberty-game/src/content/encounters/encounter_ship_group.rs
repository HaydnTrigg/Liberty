use crate::common::IdString;
use crate::content::ContentModule;
use crate::content::encounters::EncounterGroupBase;
use crate::content::encounters::EncounterShipSpawn;
use crate::content::encounters::ShipGroupSpawnKind;
use crate::content::systems::SystemInfo;
use liberty_engine::mathematics::Transform;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterShipGroup {
    pub this: Weak<Self>,
    pub required: Cell<bool>,
    pub spawned: Cell<bool>,
    pub ends_ship_objectives: Cell<bool>,
    pub spawn_kind: Cell<ShipGroupSpawnKind>,
    pub spawn_value: Cell<i32>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub transform: Cell<Transform>,
    pub attitude: Cell<f32>,
    pub formation: Cell<IdString>,
    pub ships: RefCell<Vec<Rc<EncounterShipSpawn>>>,
    pub id: i32,
}

impl EncounterShipGroup {
    pub fn new() -> Rc<Self> {
        let formation = IdString::new_name(Some("transport_liberty"));
        let module = ContentModule::current();
        let id = module.last_ship_group_id.get().wrapping_add(1);
        module.last_ship_group_id.set(id);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            required: Cell::new(true),
            spawned: Cell::new(false),
            ends_ship_objectives: Cell::new(false),
            spawn_kind: Cell::new(ShipGroupSpawnKind::default()),
            spawn_value: Cell::new(-1),
            system: RefCell::new(None),
            transform: Cell::new(Transform::identity()),
            attitude: Cell::new(EncounterGroupBase::NO_ATTITUDE),
            formation: Cell::new(formation),
            ships: RefCell::new(Vec::new()),
            id,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_id(&self) -> i32 {
        self.id
    }
    pub fn system(&self) -> Rc<SystemInfo> {
        self.system
            .borrow()
            .clone()
            .expect("The ship group has no system.")
    }
    pub fn set_system(&self, value: Rc<SystemInfo>) {
        *self.system.borrow_mut() = Some(value);
    }
}
