use crate::content::encounters::LootGoal;
use crate::content::encounters::ShipGroupSpawnKind;
use crate::content::random_missions::VignetteShipChoice;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct VignetteWave {
    pub this: Weak<Self>,
    pub required: Cell<bool>,
    pub target: Cell<bool>,
    pub must_kill: Cell<bool>,
    pub ends_ship_objectives: Cell<bool>,
    pub critical_loot: Cell<bool>,
    pub choice: Rc<VignetteShipChoice>,
    pub critical_loot_goal: Cell<LootGoal>,
    pub spawn_kind: Cell<ShipGroupSpawnKind>,
    pub spawn_value: Cell<i32>,
}

impl VignetteWave {
    pub fn new() -> Rc<Self> {
        Self::new_bool_bool_bool_bool_bool(false, false, false, false, false)
    }
    pub fn new_bool_bool_bool_bool_bool(
        required: bool,
        target: bool,
        must_kill: bool,
        ends_ship_objectives: bool,
        critical_loot: bool,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            required: Cell::new(required),
            target: Cell::new(target),
            must_kill: Cell::new(must_kill),
            ends_ship_objectives: Cell::new(ends_ship_objectives),
            critical_loot: Cell::new(critical_loot),
            choice: VignetteShipChoice::new(),
            critical_loot_goal: Cell::new(LootGoal::default()),
            spawn_kind: Cell::new(ShipGroupSpawnKind::default()),
            spawn_value: Cell::new(-1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<VignetteWave> {
        let copy = VignetteWave::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<VignetteWave>) {
        self.required.set(other.required.get());
        self.target.set(other.target.get());
        self.must_kill.set(other.must_kill.get());
        self.ends_ship_objectives
            .set(other.ends_ship_objectives.get());
        self.critical_loot.set(other.critical_loot.get());
        self.choice.copy_from(&other.choice);
        self.critical_loot_goal.set(other.critical_loot_goal.get());
        self.spawn_kind.set(other.spawn_kind.get());
        self.spawn_value.set(other.spawn_value.get());
    }
}
