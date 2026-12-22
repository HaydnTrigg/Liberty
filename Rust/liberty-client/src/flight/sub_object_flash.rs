use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Rgba;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_game::common::SubObjectIds;
use liberty_graphics::BlendFactor;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SubObjectFlash {
    pub this: Weak<Self>,
    pub sub_object: Cell<u16>,
    pub time_left: Cell<f32>,
    pub duration: f32,
    pub base_size: f32,
    pub corner_size: f32,
    pub triangle_width: f32,
    pub triangle_depth: f32,
    pub color: Rgba,
}

impl SubObjectFlash {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sub_object: Cell::new(0),
            time_left: Cell::new(0.0),
            duration: 0.6,
            base_size: 16.0,
            corner_size: 2.5 / 11.0,
            triangle_width: 3.0 / 11.0,
            triangle_depth: 4.0 / 11.0,
            color: Rgba::new_u8_u8_u8_u8(255, 0, 0, 255),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn frame_vertex(x: f32, y: f32) {
        OpenGl::vertex3f(x, y, 0.0);
    }
    pub fn get_color(&self, factor: f32) -> Rgba {
        Rgba::scale(self.color, factor)
    }
    pub fn update(&self, seconds: f32, sub_object: u16) {
        if sub_object != self.sub_object.get() {
            self.sub_object.set(sub_object);
            self.time_left.set(self.duration);
            if sub_object != SubObjectIds::NONE {
                InterfaceSound::play_or_restart(InterfaceSoundId::Subtarget);
            }
        }
        if self.time_left.get() > 0.0 {
            self.time_left.set(self.time_left.get() - seconds);
            if self.time_left.get() < 0.0 {
                self.time_left.set(0.0);
            }
        }
    }
    pub fn draw_ring(&self, position: Vector, size: f32) {
        let corner_side = size * self.corner_size * 2.0;
        let triangle_half_base = size * self.triangle_width;
        let triangle_depth = size * self.triangle_depth * 2.0;
        let left = position.x - size;
        let right = position.x + size;
        let bottom = position.y - size;
        let top = position.y + size;

        OpenGl::begin(PrimitiveMode::Lines);

        Self::frame_vertex(left, bottom);
        Self::frame_vertex(left + corner_side, bottom);
        Self::frame_vertex(left + corner_side, bottom);
        Self::frame_vertex(left + corner_side, bottom + corner_side);
        Self::frame_vertex(left + corner_side, bottom + corner_side);
        Self::frame_vertex(left, bottom + corner_side);
        Self::frame_vertex(left, bottom + corner_side);
        Self::frame_vertex(left, bottom);

        Self::frame_vertex(position.x, bottom + triangle_depth);
        Self::frame_vertex(position.x - triangle_half_base, bottom);
        Self::frame_vertex(position.x - triangle_half_base, bottom);
        Self::frame_vertex(position.x + triangle_half_base, bottom);
        Self::frame_vertex(position.x + triangle_half_base, bottom);
        Self::frame_vertex(position.x, bottom + triangle_depth);

        Self::frame_vertex(right, bottom);
        Self::frame_vertex(right - corner_side, bottom);
        Self::frame_vertex(right - corner_side, bottom);
        Self::frame_vertex(right - corner_side, bottom + corner_side);
        Self::frame_vertex(right - corner_side, bottom + corner_side);
        Self::frame_vertex(right, bottom + corner_side);
        Self::frame_vertex(right, bottom + corner_side);
        Self::frame_vertex(right, bottom);

        Self::frame_vertex(right - triangle_depth, position.y);
        Self::frame_vertex(right, position.y - triangle_half_base);
        Self::frame_vertex(right, position.y - triangle_half_base);
        Self::frame_vertex(right, position.y + triangle_half_base);
        Self::frame_vertex(right, position.y + triangle_half_base);
        Self::frame_vertex(right - triangle_depth, position.y);

        Self::frame_vertex(right, top);
        Self::frame_vertex(right - corner_side, top);
        Self::frame_vertex(right - corner_side, top);
        Self::frame_vertex(right - corner_side, top - corner_side);
        Self::frame_vertex(right - corner_side, top - corner_side);
        Self::frame_vertex(right, top - corner_side);
        Self::frame_vertex(right, top - corner_side);
        Self::frame_vertex(right, top);

        Self::frame_vertex(position.x, top - triangle_depth);
        Self::frame_vertex(position.x + triangle_half_base, top);
        Self::frame_vertex(position.x + triangle_half_base, top);
        Self::frame_vertex(position.x - triangle_half_base, top);
        Self::frame_vertex(position.x - triangle_half_base, top);
        Self::frame_vertex(position.x, top - triangle_depth);

        Self::frame_vertex(left, top);
        Self::frame_vertex(left + corner_side, top);
        Self::frame_vertex(left + corner_side, top);
        Self::frame_vertex(left + corner_side, top - corner_side);
        Self::frame_vertex(left + corner_side, top - corner_side);
        Self::frame_vertex(left, top - corner_side);
        Self::frame_vertex(left, top - corner_side);
        Self::frame_vertex(left, top);

        Self::frame_vertex(left + triangle_depth, position.y);
        Self::frame_vertex(left, position.y + triangle_half_base);
        Self::frame_vertex(left, position.y + triangle_half_base);
        Self::frame_vertex(left, position.y - triangle_half_base);
        Self::frame_vertex(left, position.y - triangle_half_base);
        Self::frame_vertex(left + triangle_depth, position.y);

        OpenGl::end();
    }
    pub fn draw(&self, camera: Option<&Rc<dyn IRenderCamera>>, position: &mut Vector) {
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::ortho_camera(camera);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::One, BlendFactor::InverseSourceColor);

        position.x = FloatConversion::double_to_int(f64::from(position.x) + 0.5) as f32;
        position.y = FloatConversion::double_to_int(f64::from(position.y) + 0.5) as f32;
        let size = 2.0f64.powf(f64::from(7.0 / self.duration * self.time_left.get())) as f32
            * self.base_size;
        if self.time_left.get() > 0.0 {
            let mut dim_color = self.get_color(0.25);
            OpenGl::color3ubv(&[dim_color.r, dim_color.g, dim_color.b]);
            self.draw_ring(*position, (f64::from(size) * 1.4) as f32);
            dim_color = self.get_color(0.5);
            OpenGl::color3ubv(&[dim_color.r, dim_color.g, dim_color.b]);
            self.draw_ring(*position, (f64::from(size) * 1.2) as f32);
        }
        OpenGl::color3ubv(&[self.color.r, self.color.g, self.color.b]);
        self.draw_ring(*position, size);
        OpenGl::set_camera(camera);
    }
}
