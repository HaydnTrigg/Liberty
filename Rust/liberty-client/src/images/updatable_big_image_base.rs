use crate::images::BigImageBase;
use crate::images::BigImageBaseBase;
use liberty_files::file_systems::GeneralResult;
use liberty_graphics::PixelFormat;
use std::rc::Rc;

#[derive(Default)]
pub struct UpdatableBigImageBaseBase {
    pub base: BigImageBaseBase,
}

impl UpdatableBigImageBaseBase {
    pub fn new() -> Self {
        Self {
            base: BigImageBaseBase::new(),
        }
    }
}

pub trait UpdatableBigImageBase: BigImageBase {
    fn updatable_big_image_base_base(&self) -> &UpdatableBigImageBaseBase;
    fn updatable_big_image_base_rc(&self) -> Rc<dyn UpdatableBigImageBase>;
    fn update_textures(
        &self,
        bits: &mut [u8],
        format: PixelFormat,
        width: u32,
        height: u32,
        stride: i32,
    ) -> GeneralResult;
}
