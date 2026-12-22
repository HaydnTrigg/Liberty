use crate::common::DirectiveInfoKind;
use crate::common::ai::BehaviorType;
use crate::server::ShipAiDirectivePriority;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DirectiveInfo {
    pub this: Weak<Self>,
    pub kind: Cell<DirectiveInfoKind>,
    pub fire_weapons: Cell<ShipAiDirectivePriority>,
    pub behavior: Cell<BehaviorType>,
}

impl DirectiveInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            kind: Cell::new(DirectiveInfoKind::default()),
            fire_weapons: Cell::new(ShipAiDirectivePriority::HoldFire),
            behavior: Cell::new(BehaviorType::None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<DirectiveInfo>) {
        self.kind.set(other.kind.get());
        self.fire_weapons.set(other.fire_weapons.get());
        self.behavior.set(other.behavior.get());
    }
}
