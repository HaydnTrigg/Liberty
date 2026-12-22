use std::rc::Rc;

use liberty_engine::scene::{ComponentSlot, EngineInstance};

use crate::materials::AppearanceColor;

pub trait IAppearanceColor {
    fn appearance_color(&self) -> AppearanceColor;
}

static SLOT: ComponentSlot<Rc<dyn IAppearanceColor>> = ComponentSlot::new();

pub trait AppearanceColorSlot {
    fn color_source(&self) -> Option<Rc<dyn IAppearanceColor>>;

    fn set_color_source(&self, value: Option<Rc<dyn IAppearanceColor>>);
}

impl AppearanceColorSlot for EngineInstance {
    fn color_source(&self) -> Option<Rc<dyn IAppearanceColor>> {
        self.try_get(&SLOT)
    }

    fn set_color_source(&self, value: Option<Rc<dyn IAppearanceColor>>) {
        match value {
            Some(value) => self.set(&SLOT, value),
            None => self.clear(&SLOT),
        }
    }
}
