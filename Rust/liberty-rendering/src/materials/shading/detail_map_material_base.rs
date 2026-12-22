use std::cell::Cell;
use std::rc::Rc;

use crate::materials::{
    MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialTexture,
};

pub struct DetailMapMaterialBase {
    pub(super) base: MaterialFields,
    detail_name: String,
    pub(super) tile_rate: Cell<f32>,
}

impl DetailMapMaterialBase {
    pub(super) const DIFFUSE: usize = 0;

    pub(super) const DETAIL: usize = 1;

    pub(super) fn new(detail_name: &str) -> DetailMapMaterialBase {
        DetailMapMaterialBase {
            base: MaterialFields::new(vec![MaterialTexture::clamped(), MaterialTexture::new()]),
            detail_name: detail_name.to_string(),
            tile_rate: Cell::new(<dyn MaterialBase>::TILE_RATE_DEFAULT),
        }
    }

    pub(super) fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(Self::DIFFUSE).clone())
    }

    pub(super) fn load_values(&self, reader: &MaterialReader) {
        self.base
            .with_material(|material| reader.color("Ac", &mut material.ambient));
        self.base.load_diffuse(reader);
        reader.texture("Dt", self.base.texture(Self::DIFFUSE), true);
        reader.texture(&self.detail_name, self.base.texture(Self::DETAIL), true);
        let mut tile_rate = self.tile_rate.get();
        reader.float("TileRate", &mut tile_rate);
        self.tile_rate.set(tile_rate);
    }

    pub(super) fn unapply(&self, _context: Option<&MaterialContext>) {
        self.base.reset_detail_stage();
    }
}
