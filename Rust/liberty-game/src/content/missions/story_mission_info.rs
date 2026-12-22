use crate::common::StringId;
use crate::content::StoryState;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StoryMissionInfo {
    pub this: Weak<Self>,
    pub story_state: StoryState,
    pub save_text_id: StringId,
    pub script_file: String,
}

impl StoryMissionInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            story_state: Default::default(),
            save_text_id: Default::default(),
            script_file: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
