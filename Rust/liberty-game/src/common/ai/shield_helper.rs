use crate::common::ReadOnlySpaceObject;
use crate::common::ai::PotionHelper;
use crate::common::ai::PotionHelperBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ShieldHelper {
    pub this: Weak<Self>,
    pub base: PotionHelperBase,
}

impl ShieldHelper {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PotionHelperBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PotionHelper for ShieldHelper {
    fn potion_helper_base(&self) -> &PotionHelperBase {
        &self.base
    }
    fn potion_helper_rc(&self) -> Rc<dyn PotionHelper> {
        self.rc()
    }
    fn get_level(&self, ship: &Rc<dyn ReadOnlySpaceObject>) -> f32 {
        let mut level = 1.0;
        ship.get_shield_status(&mut level);
        level
    }
}
