use crate::common::ClientId;
use crate::common::IdString;
use crate::common::VisitState;
use crate::server::SolarCreateInfo;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NewSolarInfo {
    pub this: Weak<Self>,
    pub info: Rc<SolarCreateInfo>,
    pub visit: Cell<VisitState>,
    pub nickname: Cell<IdString>,
    pub flagged_client: Cell<ClientId>,
}

impl NewSolarInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            info: SolarCreateInfo::new(),
            visit: Cell::new(VisitState::Seen),
            nickname: Cell::new(IdString::new()),
            flagged_client: Cell::new(ClientId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
