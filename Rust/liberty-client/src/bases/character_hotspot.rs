use crate::bases::Hotspot;
use crate::bases::HotspotBase;
use crate::bases::SupportObject;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterHotspot {
    pub this: Weak<Self>,
    pub base: HotspotBase,
}

impl CharacterHotspot {
    pub fn new(target: Rc<dyn SupportObject>) -> Rc<Self> {
        let hotspot = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HotspotBase::new(target),
        });
        HotspotBase::register(&hotspot.hotspot_rc());
        hotspot
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_owner(&self, object: Option<Rc<dyn SupportObject>>) {
        self.base.enabled.set(true);
        *self.base.owner.borrow_mut() = object;
    }
}

impl Hotspot for CharacterHotspot {
    fn hotspot_base(&self) -> &HotspotBase {
        &self.base
    }
    fn hotspot_rc(&self) -> Rc<dyn Hotspot> {
        self.rc()
    }
}
