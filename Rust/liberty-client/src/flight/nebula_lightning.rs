use crate::common::GlCapability;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Required;
use crate::common::Shape;
use crate::flight::LightningBolt;
use crate::flight::SpaceRandom;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_graphics::BlendFactor;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NebulaLightning {
    pub this: Weak<Self>,
    pub timer: Cell<f32>,
    pub intensity: f32,
    pub color: Cell<Vector>,
    pub gap: Cell<f32>,
    pub shapes: RefCell<Vec<Option<Rc<Shape>>>>,
    pub bolts: Vec<Rc<LightningBolt>>,
    pub states: Vec<i32>,
    pub active: Cell<bool>,
}

impl NebulaLightning {
    pub const BOLT_COUNT: i32 = 8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            shapes: RefCell::new(vec![None; 4]),
            bolts: (0..Self::BOLT_COUNT)
                .map(|_| LightningBolt::new())
                .collect(),
            states: vec![0; Self::BOLT_COUNT as usize],
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.stop();
    }
    pub fn load(&self, ini: &mut IniReader) {
        self.stop();
        while ini.read_value() {
            if ini.is_value("gap") {
                self.gap.set(ini.get_float(0));
            } else if ini.is_value("color") {
                let rgb = Vector::new(ini.get_float(0), ini.get_float(1), ini.get_float(2));
                self.color.set(rgb / 255.0);
            }
        }
        self.shapes.borrow_mut().fill(None);
        self.timer.set(
            ((f64::from(-0.8f32) - SpaceRandom::next_fraction() * f64::from(0.7f32))
                * f64::from(self.gap.get())) as f32,
        );
        self.active.set(true);
    }
    pub fn stop(&self) {
        self.active.set(false);
    }
    pub fn draw_bolt(&self, bolt: &Rc<LightningBolt>, camera: Vector) {
        let mut side = Vector::cross(bolt.end - bolt.start, camera - bolt.start);
        let center = (bolt.start + bolt.end) * 0.5;
        side.resize((center - bolt.start).magnitude());
        let back = (bolt.start - center) * 1.15;
        let across = side * 1.15;
        let corners = [
            center + back,
            center + across,
            center - back,
            center - across,
        ];
        let shape = Required::require(bolt.shape.as_ref());

        OpenGl::tex_coord2f(shape.u0.get(), shape.v0.get());
        OpenGl::vertex3f(corners[0].x, corners[0].y, corners[0].z);
        OpenGl::tex_coord2f(shape.u1.get(), shape.v0.get());
        OpenGl::vertex3f(corners[1].x, corners[1].y, corners[1].z);
        OpenGl::tex_coord2f(shape.u1.get(), shape.v1.get());
        OpenGl::vertex3f(corners[2].x, corners[2].y, corners[2].z);
        OpenGl::tex_coord2f(shape.u0.get(), shape.v1.get());
        OpenGl::vertex3f(corners[3].x, corners[3].y, corners[3].z);
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        let first = self.shapes.borrow()[0].clone();
        let Some(first) = first.filter(|_| {
            self.active.get()
                && self
                    .timer
                    .get()
                    .partial_cmp(&0.0)
                    .is_none_or(Ordering::is_ge)
        }) else {
            return;
        };
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::One, BlendFactor::One);
        OpenGl::depth_mask(false);
        let mut flicker = self.color.get() * SpaceRandom::next_fraction() as f32;
        flicker *= self.intensity;
        OpenGl::set_camera(Some(camera));
        OpenGl::bind_texture(first.get_pipeline_handle(0));
        OpenGl::color3f(flicker.x, flicker.y, flicker.z);
        OpenGl::begin(PrimitiveMode::Quads);
        for (bolt, state) in self.bolts.iter().zip(&self.states) {
            if *state < 3 {
                self.draw_bolt(bolt, camera.position());
            }
        }
        OpenGl::end();
        OpenGl::depth_mask(true);
        OpenGl::disable(GlCapability::Blend);
        OpenGl::enable(GlCapability::CullFace);
    }
}
