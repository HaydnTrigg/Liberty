use crate::content::CountedReference;
use crate::content::NameLimits;
use crate::content::ReputationInstance;
use crate::content::bases::BaseInfo;
use crate::content::systems::SystemInfo;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct NpcObjectInfoBase {
    pub reputation: Rc<CountedReference<dyn ReputationInstance>>,
    pub base_2: RefCell<Option<Rc<BaseInfo>>>,
    pub nickname: RefCell<String>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub hit_points: Cell<i32>,
}

impl NpcObjectInfoBase {
    pub fn new() -> Self {
        Self {
            reputation: CountedReference::new(),
            base_2: RefCell::new(None),
            nickname: RefCell::new(String::new()),
            system: RefCell::new(None),
            hit_points: Cell::new(-1),
        }
    }
}

impl Default for NpcObjectInfoBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait NpcObjectInfo: Any {
    fn npc_object_info_base(&self) -> &NpcObjectInfoBase;
    fn npc_object_info_rc(&self) -> Rc<dyn NpcObjectInfo>;
    fn nickname(&self) -> String {
        self.npc_object_info_base().nickname.borrow().clone()
    }
    fn set_nickname(&self, value: String) {
        *self.npc_object_info_base().nickname.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    fn required_system(&self) -> Rc<SystemInfo> {
        self.npc_object_info_base()
            .system
            .borrow()
            .clone()
            .expect("The object has no system.")
    }
    fn destruct(&self) {
        npc_object_info_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
}

pub fn npc_object_info_destruct<This: NpcObjectInfo + ?Sized>(this: &This) {
    this.npc_object_info_base().reputation.dispose();
}
