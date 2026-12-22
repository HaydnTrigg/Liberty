use std::cell::Cell;
use std::rc::Rc;

use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialTexture,
};

pub struct TwoPassDetailMapMaterial {
    pub(super) base: MaterialFields,
    pub(super) tile_rate0: Cell<f32>,
    pub(super) tile_rate1: Cell<f32>,
    pub(super) current_pass_count: Cell<u32>,
    pub(super) use_detail_maps: Cell<bool>,
    pub(super) use_detail_stage: Cell<bool>,
}

impl TwoPassDetailMapMaterial {
    pub(super) const DIFFUSE: usize = 0;

    pub(super) const DETAIL0: usize = 1;

    pub(super) const DETAIL1: usize = 2;

    pub(super) fn new() -> TwoPassDetailMapMaterial {
        TwoPassDetailMapMaterial {
            base: MaterialFields::new(vec![
                MaterialTexture::clamped(),
                MaterialTexture::new(),
                MaterialTexture::new(),
            ]),
            tile_rate0: Cell::new(<dyn MaterialBase>::TILE_RATE_DEFAULT),
            tile_rate1: Cell::new(<dyn MaterialBase>::TILE_RATE_DEFAULT),
            current_pass_count: Cell::new(2),
            use_detail_maps: Cell::new(true),
            use_detail_stage: Cell::new(true),
        }
    }

    pub(super) fn pass_count(&self) -> u32 {
        self.current_pass_count.get()
    }

    pub(super) fn is_translucent(&self) -> bool {
        false
    }

    pub(super) fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(Self::DIFFUSE).clone())
    }

    pub(super) fn load_values(&self, reader: &MaterialReader) {
        self.base
            .with_material(|material| reader.color("Ac", &mut material.ambient));
        self.base.load_diffuse(reader);
        reader.texture("Dt", self.base.texture(Self::DIFFUSE), true);
        reader.texture("Dm0", self.base.texture(Self::DETAIL0), true);
        let mut tile_rate0 = self.tile_rate0.get();
        reader.float("TileRate0", &mut tile_rate0);
        self.tile_rate0.set(tile_rate0);
        reader.texture("Dm1", self.base.texture(Self::DETAIL1), true);
        let mut tile_rate1 = self.tile_rate1.get();
        reader.float("TileRate1", &mut tile_rate1);
        self.tile_rate1.set(tile_rate1);
    }

    pub(super) fn apply(&self, _context: Option<&MaterialContext>) {}

    pub(super) fn unapply(&self, _context: Option<&MaterialContext>) {
        self.base.reset_detail_stage();
    }

    pub(super) fn update_use_detail_maps(&self) {
        self.use_detail_maps
            .set(self.base.services().library().detail_texture());
    }
}
