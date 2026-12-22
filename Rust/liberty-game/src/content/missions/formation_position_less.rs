use crate::content::MissionShip;
use crate::content::NpcDirectives;
use crate::content::missions::Mission;
use std::rc::Rc;
use std::rc::Weak;

pub struct FormationPositionLess {
    pub this: Weak<Self>,
    pub mission: Rc<dyn Mission>,
}

impl FormationPositionLess {
    pub fn new(mission: Rc<dyn Mission>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mission,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn invoke(&self, left: &Rc<dyn MissionShip>, right: &Rc<dyn MissionShip>) -> bool {
        let first = self.mission.find_ship_nickname(&left.nickname());
        let second = self.mission.find_ship_nickname(&right.nickname());
        let (Some(first), Some(second)) = (first, second) else {
            return false;
        };
        first.get_formation_position() < second.get_formation_position()
    }
}
