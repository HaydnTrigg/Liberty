use std::cell::Cell;

use crate::{ThornEntity, ThornEntityBase};

#[derive(Default)]
pub struct ThornCompoundEntity {
    base: ThornEntityBase,
    pub floor_height: Cell<f32>,
    pub(crate) current_floor_height: Cell<f32>,
}

impl ThornCompoundEntity {
    pub fn new() -> ThornCompoundEntity {
        ThornCompoundEntity::default()
    }

    #[cfg(feature = "testing")]
    pub fn current_floor_height_for_testing(&self) -> f32 {
        self.current_floor_height.get()
    }
}

impl ThornEntity for ThornCompoundEntity {
    fn base(&self) -> &ThornEntityBase {
        &self.base
    }

    fn initialize(&self) {
        self.current_floor_height.set(self.floor_height.get());
    }
}
