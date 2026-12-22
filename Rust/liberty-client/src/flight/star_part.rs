use crate::common::GlCapability;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Shape;
use crate::flight::SectionLoadResult;
use crate::flight::StarEffects;
use crate::flight::StarEffectsStar;
use liberty_engine::mathematics::Vector;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_graphics::BlendFactor;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StarPart {
    pub this: Weak<Self>,
    pub shape_name: RefCell<String>,
    pub radius: Cell<f32>,
    pub inner_color: Cell<Vector>,
    pub outer_color: Cell<Vector>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub texture_alpha: Cell<bool>,
}

impl StarPart {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            radius: Cell::new(1.0),
            inner_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            outer_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_shape(part: &Rc<StarPart>) {
        let shape = StarEffectsStar::shapes().find_shape(Some(&part.shape_name.borrow()));
        part.texture_alpha
            .set(StarEffects::has_texture_alpha(shape.as_ref()));
        *part.shape.borrow_mut() = shape;
    }
    pub fn load(&self, file: &str, nickname: Option<&str>) -> SectionLoadResult {
        StarEffects::read_section(file, Some("star_glow"), nickname, &mut |ini| {
            if ini.is_value("shape") {
                *self.shape_name.borrow_mut() = ini.value();
            } else if ini.is_value("scale") {
                self.radius.set(ini.get_number(0) as f32);
            } else if ini.is_value("inner_color") {
                self.inner_color.set(StarEffects::read_color(ini, 0));
            } else if ini.is_value("outer_color") {
                self.outer_color.set(StarEffects::read_color(ini, 0));
            }
        })
    }
    pub fn draw(&self, position: Vector, size: f32, up_axis: Vector, right: Vector, alpha: f32) {
        let Some(shape) = self.shape.borrow().clone() else {
            return;
        };
        OpenGl::enable(GlCapability::Blend);
        if self.texture_alpha.get() {
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        } else {
            OpenGl::blend_function(BlendFactor::One, BlendFactor::InverseSourceColor);
        }
        OpenGl::bind_texture(shape.get_pipeline_handle(0));

        let half_right = right * size * self.radius.get();
        let half_up = up_axis * size * self.radius.get();
        let top_left = position - half_right + half_up;
        let top_right = position + half_right + half_up;
        let bottom_right = position + half_right - half_up;
        let bottom_left = position - half_right - half_up;
        let middle = (top_left + top_right + bottom_right + bottom_left) * 0.25;
        let top = (top_left + top_right) * 0.5;
        let right_middle = (bottom_right + top_right) * 0.5;
        let bottom = (bottom_left + bottom_right) * 0.5;
        let left_middle = (bottom_left + top_left) * 0.5;

        let u_left = shape.u0.get();
        let u_right = shape.u1.get();
        let u_middle = (u_left + u_right) * 0.5;
        let v_top = shape.v0.get();
        let v_bottom = shape.v1.get();
        let v_middle = (v_top + v_bottom) * 0.5;

        let inner_color = self.inner_color.get();
        let outer_color = self.outer_color.get();
        OpenGl::begin(PrimitiveMode::TriangleFan);
        OpenGl::color4f(inner_color.x, inner_color.y, inner_color.z, alpha);
        OpenGl::tex_coord2f(u_middle, v_middle);
        OpenGl::vertex3fv(middle);
        OpenGl::color4f(outer_color.x, outer_color.y, outer_color.z, alpha);
        OpenGl::tex_coord2f(u_left, v_top);
        OpenGl::vertex3fv(top_left);
        OpenGl::tex_coord2f(u_middle, v_top);
        OpenGl::vertex3fv(top);
        OpenGl::tex_coord2f(u_right, v_top);
        OpenGl::vertex3fv(top_right);
        OpenGl::tex_coord2f(u_right, v_middle);
        OpenGl::vertex3fv(right_middle);
        OpenGl::tex_coord2f(u_right, v_bottom);
        OpenGl::vertex3fv(bottom_right);
        OpenGl::tex_coord2f(u_middle, v_bottom);
        OpenGl::vertex3fv(bottom);
        OpenGl::tex_coord2f(u_left, v_bottom);
        OpenGl::vertex3fv(bottom_left);
        OpenGl::tex_coord2f(u_left, v_middle);
        OpenGl::vertex3fv(left_middle);
        OpenGl::tex_coord2f(u_left, v_top);
        OpenGl::vertex3fv(top_left);
        OpenGl::end();
    }
}
