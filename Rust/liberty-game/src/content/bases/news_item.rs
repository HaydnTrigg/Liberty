use crate::common::BaseId;
use crate::common::NewsBroadcastDescription;
use crate::content::StoryState;
use crate::content::VectorSet;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NewsItem {
    pub this: Weak<Self>,
    pub bases: Rc<VectorSet<BaseId>>,
    pub first_story_state: Cell<StoryState>,
    pub last_story_state: Cell<StoryState>,
    pub description: Rc<NewsBroadcastDescription>,
}

impl NewsItem {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            bases: VectorSet::new(),
            first_story_state: Cell::new(StoryState::default()),
            last_story_state: Cell::new(StoryState::End),
            description: NewsBroadcastDescription::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.description.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
