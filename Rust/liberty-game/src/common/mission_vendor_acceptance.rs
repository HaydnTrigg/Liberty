use crate::common::BaseId;
use crate::common::FormattedText;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionVendorAcceptance {
    pub this: Weak<Self>,
    pub mission: Cell<u32>,
    pub base_2: Cell<BaseId>,
    pub accepted: Cell<bool>,
    pub text: Rc<FormattedText>,
}

impl MissionVendorAcceptance {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mission: Cell::new(0xFFFFFFFF),
            base_2: Cell::new(BaseId::none()),
            accepted: Cell::new(false),
            text: FormattedText::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<MissionVendorAcceptance>) {
        self.mission.set(other.mission.get());
        self.base_2.set(other.base_2.get());
        self.accepted.set(other.accepted.get());
        self.text.copy_from(&other.text);
    }
}
