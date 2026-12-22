use crate::common::ObjectId;
use crate::content::NpcShip;
use crate::content::NpcShipEventKind;
use crate::server::ShipAiIContentCallbackLeadProgressType;
use crate::server::ShipAiIContentCallbackTetherStatusType;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcShipEvent {
    pub this: Weak<Self>,
    pub npc: Rc<NpcShip>,
    pub report_line: Cell<i32>,
    pub timer: Cell<u32>,
    pub object: Cell<ObjectId>,
    pub lead: Cell<ShipAiIContentCallbackLeadProgressType>,
    pub tether: Cell<ShipAiIContentCallbackTetherStatusType>,
    pub distance: Cell<f32>,
    pub position: Cell<Vector>,
    pub kind: Cell<NpcShipEventKind>,
}

impl NpcShipEvent {
    pub fn new() -> Rc<Self> {
        panic!("NpcShipEvent requires its Npc member.")
    }
    pub fn new_npc(npc: Rc<NpcShip>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            npc,
            report_line: Cell::new(0),
            timer: Cell::new(0),
            object: Cell::new(Default::default()),
            lead: Cell::new(Default::default()),
            tether: Cell::new(Default::default()),
            distance: Cell::new(0.0),
            position: Cell::new(Default::default()),
            kind: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
