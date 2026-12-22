use crate::common::ObjectId;
use crate::common::SystemId;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockReservation {
    pub this: Weak<Self>,
    pub system: Cell<SystemId>,
    pub ship: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub dock_point_index: Cell<i32>,
    pub at_point: Cell<bool>,
    pub creation_time: f64,
    pub scripted: Cell<bool>,
}

impl DockReservation {
    pub fn new_system_id_object_id_object_id_i32_bool(
        system: SystemId,
        ship: ObjectId,
        target: ObjectId,
        index: i32,
        scripted: bool,
    ) -> Rc<Self> {
        let creation_time = GameSupport::get_game_time();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(system),
            ship: Cell::new(ship),
            target: Cell::new(target),
            dock_point_index: Cell::new(index),
            at_point: Cell::new(false),
            creation_time,
            scripted: Cell::new(scripted),
        })
    }
    pub fn new_npc_target_index(
        npc: &Rc<dyn NpcDirectives>,
        target: ObjectId,
        index: i32,
    ) -> Rc<Self> {
        let creation_time = GameSupport::get_game_time();
        let system = npc.required_system().get_id();
        let ship = npc.controlled_object_base().id.get();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(system),
            ship: Cell::new(ship),
            target: Cell::new(target),
            dock_point_index: Cell::new(index),
            at_point: Cell::new(false),
            creation_time,
            scripted: Cell::new(false),
        })
    }
    pub fn new() -> Rc<Self> {
        let creation_time = GameSupport::get_game_time();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(SystemId::default()),
            ship: Cell::new(ObjectId::default()),
            target: Cell::new(ObjectId::default()),
            dock_point_index: Cell::new(-1),
            at_point: Cell::new(false),
            creation_time,
            scripted: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<DockReservation> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(self.system.get()),
            ship: Cell::new(self.ship.get()),
            target: Cell::new(self.target.get()),
            dock_point_index: Cell::new(self.dock_point_index.get()),
            at_point: Cell::new(self.at_point.get()),
            creation_time: self.creation_time,
            scripted: Cell::new(self.scripted.get()),
        })
    }
}
