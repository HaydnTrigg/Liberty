use crate::common::LibraryTexture;
use crate::common::LibraryTextureBase;
use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GateTunnelLayer {
    pub this: Weak<Self>,
    pub base: LibraryTextureBase,
    pub color: Cell<Vec3>,
    pub near_alpha: Cell<f32>,
    pub far_alpha: Cell<f32>,
    pub radius_factor: Cell<f32>,
    pub u_offset: Cell<f32>,
    pub v_offset: Cell<f32>,
    pub u_speed: Cell<f32>,
    pub v_speed: Cell<f32>,
    pub v_scale: Cell<f32>,
}

impl GateTunnelLayer {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: LibraryTextureBase::new(),
            color: Cell::new(Vec3::default()),
            near_alpha: Cell::new(0.0),
            far_alpha: Cell::new(0.0),
            radius_factor: Cell::new(0.0),
            u_offset: Cell::new(0.0),
            v_offset: Cell::new(0.0),
            u_speed: Cell::new(0.0),
            v_speed: Cell::new(0.0),
            v_scale: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LibraryTexture for GateTunnelLayer {
    fn library_texture_base(&self) -> &LibraryTextureBase {
        &self.base
    }
    fn library_texture_rc(&self) -> Rc<dyn LibraryTexture> {
        self.rc()
    }
}
