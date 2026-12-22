use crate::common::ObjectHandle;
use crate::common::Rgba;
use crate::interface::Object3D;
use crate::interface::WindowManager;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DamageArrow {
    pub this: Weak<Self>,
    pub model: Rc<Object3D>,
    pub light_left: Cell<f32>,
}

impl DamageArrow {
    pub const MAX_LIGHT: f32 = 1.0;
    pub const HIT_LIGHT: f32 = 0.7;
    pub const MAX_ALPHA: f32 = 0.8;
    pub fn new(file: Option<&str>, angle: f32) -> Rc<Self> {
        let arrow = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            model: Object3D::new(),
            light_left: Cell::new(0.0),
        });
        arrow.model.load(file, None, true);
        if arrow.model.instance().is_none() {
            Log::error(&format!(
                "HUD_DamageIndicator is missing: {}.",
                file.unwrap_or("")
            ));
            return arrow;
        }
        let mut transform = Transform::identity();
        transform.translation = Vector::new(0.0, 0.0, -1.0);
        transform
            .orientation
            .set_z_rotation(angle * MathConstants::DEGREES_TO_RADIANS);
        arrow.model.set_transform(transform);
        arrow.model.update_instance();
        arrow
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        if self.model.instance().is_some() {
            self.model.release();
        }
        self.model.delete();
    }
    pub fn draw(&self, base_color: Rgba) {
        let alpha = self.light_left.get() / Self::HIT_LIGHT;
        if alpha > 0.0 {
            let mut color = Rgba::new();
            color.set(
                f32::from(base_color.r) / 255.0,
                f32::from(base_color.g) / 255.0,
                f32::from(base_color.b) / 255.0,
                if Self::MAX_ALPHA < alpha {
                    Self::MAX_ALPHA
                } else {
                    alpha
                },
            );
            self.model.set_color(color);
            let camera: Rc<dyn IRenderCamera> = WindowManager::camera();
            self.model.draw_instance(&camera, false);
        }
    }
    pub fn add_light(arrow: &Rc<DamageArrow>, amount: f32) {
        let lit = arrow.light_left.get() + amount;
        arrow.light_left.set(if Self::MAX_LIGHT < lit {
            Self::MAX_LIGHT
        } else {
            lit
        });
    }
    pub fn fade(arrow: &Rc<DamageArrow>, delta: f64) {
        if arrow.light_left.get() > 0.0 {
            arrow
                .light_left
                .set((f64::from(arrow.light_left.get()) - delta) as f32);
        } else {
            arrow.light_left.set(0.0);
        }
    }
}
