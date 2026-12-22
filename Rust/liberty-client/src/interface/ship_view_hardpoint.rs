use crate::interface::HardpointKind;
use liberty_game::common::StringId;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ShipViewHardpoint {
    pub this: Weak<Self>,
    pub ids: StringId,
    pub name: String,
    pub order: i32,
    pub kind: HardpointKind,
    pub group: i32,
}

impl ShipViewHardpoint {
    pub fn new(
        ids: StringId,
        name: String,
        kind: HardpointKind,
        group: i32,
        order: i32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ids,
            name,
            order,
            kind,
            group,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
