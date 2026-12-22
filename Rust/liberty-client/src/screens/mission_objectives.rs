use crate::screens::MissionObjective;
use liberty_game::common::FormattedText;
use liberty_game::content::MissionKind;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionObjectives {
    pub this: Weak<Self>,
    pub objectives: RefCell<Vec<Rc<MissionObjective>>>,
    pub title: Rc<FormattedText>,
    pub text: Rc<FormattedText>,
    pub mission_type: Cell<MissionKind>,
}

impl MissionObjectives {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            objectives: RefCell::new(Vec::new()),
            title: FormattedText::new(),
            text: FormattedText::new(),
            mission_type: Cell::new(MissionKind::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.text.delete();
        self.title.delete();
        let objectives = self.objectives.borrow().clone();
        for objective in &objectives {
            objective.delete();
        }
    }
}
