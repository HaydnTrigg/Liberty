use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Shape;
use crate::flight::SectionLoadResult;
use crate::flight::StarEffects;
use crate::flight::StarEffectsStar;
use crate::flight::StarSpine;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_graphics::BlendFactor;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StarSpineSet {
    pub this: Weak<Self>,
    pub spines: RefCell<Vec<Rc<StarSpine>>>,
    pub shape_name: RefCell<String>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub min_radius: Cell<f32>,
    pub max_radius: Cell<f32>,
}

impl StarSpineSet {
    pub const GLOW_VALUE_WEIGHT: f32 = 0.8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            spines: RefCell::new(Default::default()),
            shape_name: RefCell::new("".to_string()),
            shape: RefCell::new(Default::default()),
            min_radius: Cell::new(1.0),
            max_radius: Cell::new(1000.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load(&self, file: &str, nickname: Option<&str>) -> SectionLoadResult {
        let mut radius_scale = 1.0f32;
        let result = StarEffects::read_section(file, Some("spines"), nickname, &mut |ini| {
            if ini.is_value("radius_scale") {
                radius_scale = ini.get_float(0);
            } else if ini.is_value("shape") {
                *self.shape_name.borrow_mut() = ini.get_string(0);
            } else if ini.is_value("min_radius") {
                self.min_radius.set(ini.get_float(0));
            } else if ini.is_value("max_radius") {
                self.max_radius.set(ini.get_float(0));
            } else if ini.is_value("spine") {
                let spine = StarSpine::new();
                spine.length.set(ini.get_float(0));
                spine.width.set(ini.get_float(1));
                spine.inner_color.set(StarEffects::read_color(ini, 2));
                spine.outer_color.set(StarEffects::read_color(ini, 5));
                spine.alpha.set(ini.get_float(8));
                self.spines.borrow_mut().push(spine);
            }
        });

        let spines = self.spines.borrow();
        if result == SectionLoadResult::Found {
            let mut angle = 0.0f32;
            let step = 2.0 * MathConstants::PI / spines.len() as f32;
            for spine in spines.iter() {
                spine.x.set(angle.cos());
                spine.y.set(angle.sin());
                angle += step;
            }
        }

        for spine in spines.iter() {
            spine.length.set(spine.length.get() * radius_scale);
            spine.width.set(spine.width.get() * radius_scale);
        }
        result
    }
    pub fn draw(&self, star: &Rc<StarEffectsStar>, alpha: f32) {
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::One);
        if self.shape.borrow().is_none() {
            let shape = StarEffectsStar::shapes().find_shape(Some(&self.shape_name.borrow()));
            *self.shape.borrow_mut() = shape;
        }
        let Some(shape) = self.shape.borrow().clone() else {
            return;
        };

        let mut size = star.screen_radius.get();
        if size > self.max_radius.get() {
            size = self.max_radius.get();
        } else if size < self.min_radius.get() {
            size = self.min_radius.get();
        }
        let point = star.screen_point.get();
        let glow = &star.lens_glow;
        let tween = glow.interior_tween.get();
        let inner = tween * glow.radius_scale.get() * size;
        let outer =
            ((f64::from(tween) + 1.0) * f64::from(size * glow.radius_scale.get()) * 0.5) as f32;
        let center_value = glow.ring[0].visibility.get();
        let spines = self.spines.borrow().clone();
        let count = spines.len() as i32;

        let vertex = |u: f32, v: f32, color: Vector, alpha: f32, corner: Vector| {
            OpenGl::tex_coord2f(u, v);
            OpenGl::color4f(color.x, color.y, color.z, alpha);
            OpenGl::vertex3fv(corner);
        };
        let (u0, v0, u1, v1) = (
            shape.u0.get(),
            shape.v0.get(),
            shape.u1.get(),
            shape.v1.get(),
        );
        OpenGl::bind_texture(shape.get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        for (spine_index, spine) in spines.iter().enumerate() {
            let length = size * spine.length.get();
            let width = (f64::from(size * spine.width.get()) * 0.5) as f32;
            let x = spine.x.get();
            let y = spine.y.get();
            let spine_inner = spine.inner_color.get();
            let spine_outer = spine.outer_color.get();

            let corner = |along: f32, across: f32| {
                Vector::new(
                    point.x + along * x + across * y,
                    point.y + across * x - along * y,
                    0.0,
                )
            };

            let base_left = corner(0.0, -width);
            let inner_left = corner(inner, -width);
            let outer_left = corner(outer, -width);
            let tip_left = corner(length, -width);
            let base_right = corner(0.0, width);
            let inner_right = corner(inner, width);
            let outer_right = corner(outer, width);
            let tip_right = corner(length, width);

            let inner_fraction = inner / length;
            let outer_fraction = outer / length;
            let spine_value = self.get_spine_value(spine_index as i32, count, star);
            let weighted = (1.0 - f64::from(Self::GLOW_VALUE_WEIGHT))
                * f64::from(star.visibility.get())
                + f64::from(spine_value * Self::GLOW_VALUE_WEIGHT);
            let value = (weighted * f64::from(spine.alpha.get()) * f64::from(alpha)) as f32;
            let inner_u = u0 * (1.0 - inner_fraction) + u1 * inner_fraction;
            let outer_u = u0 * (1.0 - outer_fraction) + u1 * outer_fraction;
            let inner_color = (1.0 - inner_fraction) * spine_inner + inner_fraction * spine_outer;
            let outer_color = (1.0 - outer_fraction) * spine_inner + outer_fraction * spine_outer;

            vertex(u0, v0, spine_inner, 0.0, base_left);
            vertex(inner_u, v0, inner_color, value * center_value, inner_left);
            vertex(inner_u, v1, inner_color, value * center_value, inner_right);
            vertex(u0, v1, spine_inner, 0.0, base_right);

            vertex(inner_u, v0, inner_color, value * center_value, inner_left);
            vertex(outer_u, v0, outer_color, value, outer_left);
            vertex(outer_u, v1, outer_color, value, outer_right);
            vertex(inner_u, v1, inner_color, value * center_value, inner_right);

            vertex(outer_u, v0, outer_color, value, outer_left);
            vertex(u1, v0, spine_outer, value, tip_left);
            vertex(u1, v1, spine_outer, value, tip_right);
            vertex(outer_u, v1, outer_color, value, outer_right);
        }
        OpenGl::end();
    }
    pub fn get_spine_value(&self, index: i32, count: i32, star: &Rc<StarEffectsStar>) -> f32 {
        let glow = &star.lens_glow;
        let ring = |entry: i32| glow.ring[entry as usize].visibility.get();
        let inner_ring = |entry: i32| glow.inner_ring[entry as usize].visibility.get();
        let times = |value: f32, factor: f64| (f64::from(value) * factor) as f32;
        let wrap_ring = |entry: i32| if entry > 12 { entry - 12 } else { entry };
        let wrap_inner = |entry: i32| {
            if entry < 0 {
                entry + 12
            } else if entry > 11 {
                entry - 12
            } else {
                entry
            }
        };
        let detailed = glow.detail.get() > 2;
        let mut value;
        let mut weight;
        match count {
            12 => {
                value = ring(wrap_ring(index + 1));
                weight = 1.0;
                if detailed {
                    value += inner_ring(index);
                    weight = 2.0;
                }
            }
            4 | 6 => {
                let entry = if count == 6 { index * 2 } else { index * 3 };
                value = times(ring(wrap_ring(entry + 1)), 2.0);
                value += ring((entry + 11) % 12 + 1);
                value += ring(wrap_ring(entry + 2));
                weight = 4.0;
                if detailed {
                    value += inner_ring(wrap_inner(entry - 1));
                    value += times(inner_ring(entry), 3.0);
                    value += inner_ring(wrap_inner(entry + 1));
                    weight = 9.0;
                }
            }
            2 => {
                let entry = index * 6;
                value = ring(if entry < 2 { entry + 11 } else { entry - 1 });
                value += times(ring((entry + 11) % 12 + 1), 2.0);
                value += times(ring(wrap_ring(entry + 1)), 4.0);
                value += times(ring(wrap_ring(entry + 2)), 2.0);
                value += ring(entry + 3);
                weight = 10.0;
                if detailed {
                    value += inner_ring(wrap_inner(entry - 2));
                    value += times(inner_ring(wrap_inner(entry - 1)), 3.0);
                    value += times(inner_ring(entry), 6.0);
                    value += times(inner_ring(wrap_inner(entry + 1)), 3.0);
                    value += inner_ring(wrap_inner(entry + 2));
                    weight = 24.0;
                }
            }
            _ => return 0.0,
        }
        value / weight
    }
}
