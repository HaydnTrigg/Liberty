use crate::content::BehaviorTaskStatus;
use crate::content::DirectiveList;
use crate::content::NpcShip;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BehaviorTaskBase {
    pub owner: RefCell<Option<Weak<NpcShip>>>,
}

impl BehaviorTaskBase {
    pub fn new(owner: Option<Rc<NpcShip>>) -> Self {
        Self {
            owner: RefCell::new(owner.map(|owner| Rc::downgrade(&owner))),
        }
    }
    pub fn new_other(other: &Rc<dyn BehaviorTask>) -> Self {
        Self {
            owner: RefCell::new(other.behavior_task_base().owner.borrow().clone()),
        }
    }
    pub fn owner(&self) -> Option<Rc<NpcShip>> {
        self.owner.borrow().as_ref().and_then(Weak::upgrade)
    }
}

pub trait BehaviorTask: Any {
    fn behavior_task_base(&self) -> &BehaviorTaskBase;
    fn behavior_task_rc(&self) -> Rc<dyn BehaviorTask>;
    fn clone_task(&self) -> Rc<dyn BehaviorTask>;
    fn update(&self, directives: &Rc<DirectiveList>) -> BehaviorTaskStatus;
    fn set_owner(&self, owner: Option<Rc<NpcShip>>) {
        behavior_task_set_owner(self, owner)
    }
    fn destruct(&self) {
        behavior_task_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn required_owner(&self) -> Rc<NpcShip> {
        self.behavior_task_base()
            .owner()
            .expect("The task has no ship.")
    }
}

pub fn behavior_task_set_owner<This: BehaviorTask + ?Sized>(
    this: &This,
    owner: Option<Rc<NpcShip>>,
) {
    *this.behavior_task_base().owner.borrow_mut() = owner.map(|owner| Rc::downgrade(&owner));
}

pub fn behavior_task_destruct<This: BehaviorTask + ?Sized>(_this: &This) {}
