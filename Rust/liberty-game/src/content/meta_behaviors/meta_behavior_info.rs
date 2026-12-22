use crate::content::NpcShip;
use crate::content::meta_behaviors::MetaBehaviorType;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct MetaBehaviorInfoBase {
    pub r#type: Cell<MetaBehaviorType>,
    pub owner: RefCell<Option<Rc<NpcShip>>>,
}

impl MetaBehaviorInfoBase {
    pub fn new(r#type: MetaBehaviorType, owner: Option<Rc<NpcShip>>) -> Self {
        Self {
            r#type: Cell::new(r#type),
            owner: RefCell::new(owner),
        }
    }
}

pub trait MetaBehaviorInfo: Any {
    fn meta_behavior_info_base(&self) -> &MetaBehaviorInfoBase;
    fn meta_behavior_info_rc(&self) -> Rc<dyn MetaBehaviorInfo>;
}
