use crate::interface::IWindowSetup;
use liberty_game::common::ArchetypeId;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CommoditySetup {
    pub this: Weak<Self>,
    pub archetype_id: ArchetypeId,
}

impl CommoditySetup {
    pub fn new(archetype_id: ArchetypeId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype_id,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn archetype_id(&self) -> ArchetypeId {
        self.archetype_id
    }
}

impl IWindowSetup for CommoditySetup {}
