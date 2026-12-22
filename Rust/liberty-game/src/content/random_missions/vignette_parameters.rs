use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteParameters {
    pub this: Weak<Self>,
    pub offer_group: Cell<ReputationGroupId>,
    pub enemy_group: Cell<ReputationGroupId>,
    pub reward: Cell<i32>,
    pub reputation_reward: Cell<f32>,
    pub reputation_hit: Cell<f32>,
    pub offer_base: Cell<BaseId>,
    pub difficulty: Cell<f32>,
    pub zone: Cell<u32>,
    pub position: Cell<Vector>,
    pub player: Cell<ClientId>,
    pub system: Cell<SystemId>,
}

impl VignetteParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            offer_group: Cell::new(ReputationGroupId::none()),
            enemy_group: Cell::new(ReputationGroupId::none()),
            reward: Cell::new(0),
            reputation_reward: Cell::new(0.0),
            reputation_hit: Cell::new(0.0),
            offer_base: Cell::new(BaseId::default()),
            difficulty: Cell::new(0.0),
            zone: Cell::new(0),
            position: Cell::new(Vector::default()),
            player: Cell::new(ClientId::default()),
            system: Cell::new(SystemId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<VignetteParameters> {
        let copy = VignetteParameters::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<VignetteParameters>) {
        self.offer_group.set(other.offer_group.get());
        self.enemy_group.set(other.enemy_group.get());
        self.reward.set(other.reward.get());
        self.reputation_reward.set(other.reputation_reward.get());
        self.reputation_hit.set(other.reputation_hit.get());
        self.offer_base.set(other.offer_base.get());
        self.difficulty.set(other.difficulty.get());
        self.zone.set(other.zone.get());
        self.position.set(other.position.get());
        self.player.set(other.player.get());
        self.system.set(other.system.get());
    }
}
