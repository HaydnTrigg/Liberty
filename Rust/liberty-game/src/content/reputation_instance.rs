use crate::common::ReputationGroupId;
use crate::content::IReferenceCounted;
use crate::server::Reputations;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct ReputationInstanceBase {
    pub reputation: Cell<i32>,
    pub reference_count: Cell<i32>,
}

impl ReputationInstanceBase {
    pub fn new() -> Self {
        Self {
            reputation: Cell::new(-1),
            reference_count: Cell::new(1),
        }
    }
}

pub trait ReputationInstance: Any + IReferenceCounted {
    fn reputation_instance_base(&self) -> &ReputationInstanceBase;
    fn reputation_instance_rc(&self) -> Rc<dyn ReputationInstance>;
    fn destruct(&self) {
        reputation_instance_destruct(self)
    }
    fn get_reputation(&self) -> i32 {
        self.reputation_instance_base().reputation.get()
    }
    fn get_affiliation(&self) -> ReputationGroupId {
        let mut affiliation = ReputationGroupId::default();
        Reputations::get_affiliation(self.get_reputation(), &mut affiliation);
        affiliation
    }
}

pub fn reputation_instance_eference_count<This: ReputationInstance + ?Sized>(this: &This) -> i32 {
    this.reputation_instance_base().reference_count.get()
}

pub fn reputation_instance_set_reference_count<This: ReputationInstance + ?Sized>(
    this: &This,
    value: i32,
) {
    this.reputation_instance_base().reference_count.set(value);
}

pub fn reputation_instance_destruct<This: ReputationInstance + ?Sized>(_this: &This) {}

pub fn reputation_instance_delete<This: ReputationInstance + ?Sized>(this: &This) {
    this.destruct()
}
