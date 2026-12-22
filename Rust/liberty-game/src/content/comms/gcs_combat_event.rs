use crate::common::ObjectId;
use crate::common::ai::CombatState;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsCommEventBase;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventBase;
use crate::content::comms::GcsEventKind;
use crate::content::systems::SystemInfo;
use crate::server::ShipAiIContentCallbackFleeReason;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCombatEvent {
    pub this: Weak<Self>,
    pub base: GcsCommEventBase,
    pub kind: GcsEventKind,
    pub health: Cell<f32>,
    pub combat_state: Cell<CombatState>,
    pub flee_reason: Cell<ShipAiIContentCallbackFleeReason>,
}

impl GcsCombatEvent {
    pub fn new(system: Option<&Rc<SystemInfo>>, kind: GcsEventKind) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsCommEventBase::new_sender_receiver(system, ObjectId::none(), ObjectId::none()),
            kind,
            health: Cell::new(0.0),
            combat_state: Cell::new(CombatState::default()),
            flee_reason: Cell::new(ShipAiIContentCallbackFleeReason::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsEvent for GcsCombatEvent {
    fn gcs_event_base(&self) -> &GcsEventBase {
        &self.base.base
    }
    fn gcs_event_rc(&self) -> Rc<dyn GcsEvent> {
        self.rc()
    }
    fn get_event_type(&self) -> GcsEventKind {
        self.kind
    }
}

impl GcsCommEvent for GcsCombatEvent {
    fn gcs_comm_event_base(&self) -> &GcsCommEventBase {
        &self.base
    }
    fn gcs_comm_event_rc(&self) -> Rc<dyn GcsCommEvent> {
        self.rc()
    }
}
