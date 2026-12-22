use crate::server::ReputationRelation;
use crate::server::ShipTypeKills;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerStats {
    pub this: Weak<Self>,
    pub missions_completed: Cell<i32>,
    pub time_played: Cell<f32>,
    pub systems_visited: Cell<i32>,
    pub bases_visited: Cell<i32>,
    pub holes_visited: Cell<i32>,
    pub rank: Cell<i32>,
    pub worth: Cell<i32>,
    pub money_to_next_rank: Cell<i32>,
    pub kills: RefCell<Vec<ShipTypeKills>>,
    pub feelings: RefCell<Vec<ReputationRelation>>,
}

impl PlayerStats {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            missions_completed: Cell::new(0),
            time_played: Cell::new(0.0),
            systems_visited: Cell::new(0),
            bases_visited: Cell::new(0),
            holes_visited: Cell::new(0),
            rank: Cell::new(0),
            worth: Cell::new(0),
            money_to_next_rank: Cell::new(0),
            kills: RefCell::new(Default::default()),
            feelings: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<PlayerStats>) {
        self.missions_completed.set(other.missions_completed.get());
        self.time_played.set(other.time_played.get());
        self.systems_visited.set(other.systems_visited.get());
        self.bases_visited.set(other.bases_visited.get());
        self.holes_visited.set(other.holes_visited.get());
        self.rank.set(other.rank.get());
        self.worth.set(other.worth.get());
        self.money_to_next_rank.set(other.money_to_next_rank.get());
        self.kills.borrow_mut().clear();
        let kills = other.kills.borrow().clone();
        self.kills.borrow_mut().extend(kills);
        self.feelings.borrow_mut().clear();
        let feelings = other.feelings.borrow().clone();
        self.feelings.borrow_mut().extend(feelings);
    }
}
