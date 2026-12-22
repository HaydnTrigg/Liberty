use crate::common::SequenceScriptType;
use crate::content::SceneStringId;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SceneLine {
    pub this: Weak<Self>,
    pub id: SceneStringId,
    pub r#type: SequenceScriptType,
}

impl SceneLine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Default::default(),
            r#type: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn id(&self) -> SceneStringId {
        self.id
    }
    pub fn r#type(&self) -> SequenceScriptType {
        self.r#type
    }
}
