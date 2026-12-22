use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Shape;
use crate::flight::SectionLoadResult;
use crate::flight::StarEffects;
use crate::flight::StarEffectsStar;
use crate::flight::StarFlareBead;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StarLensFlare {
    pub this: Weak<Self>,
    pub beads: RefCell<Vec<Rc<StarFlareBead>>>,
    pub shape_name: RefCell<String>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub min_radius: Cell<f32>,
    pub max_radius: Cell<f32>,
}

impl StarLensFlare {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            beads: RefCell::new(Default::default()),
            shape_name: RefCell::new("".to_string()),
            shape: RefCell::new(Default::default()),
            min_radius: Cell::new(5.0),
            max_radius: Cell::new(800.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {}
    pub fn load(&self, file: &str, nickname: Option<&str>) -> SectionLoadResult {
        StarEffects::read_section(file, Some("lens_flare"), nickname, &mut |ini| {
            if ini.is_value("bead") {
                let bead = StarFlareBead::new();
                bead.position.set(ini.get_float(0));
                bead.size.set(ini.get_float(1));
                bead.r.set(ini.get_float(2));
                bead.g.set(ini.get_float(3));
                bead.b.set(ini.get_float(4));
                bead.a.set(ini.get_float(5));
                self.beads.borrow_mut().push(bead);
            } else if ini.is_value("min_radius") {
                self.min_radius.set(ini.get_float(0));
            } else if ini.is_value("max_radius") {
                self.max_radius.set(ini.get_float(0));
            } else if ini.is_value("shape") {
                *self.shape_name.borrow_mut() = ini.value();
            }
        })
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>, star: &Rc<StarEffectsStar>, alpha: f32) {
        if self.shape.borrow().is_none() {
            let shape = StarEffectsStar::shapes().find_shape(Some(&self.shape_name.borrow()));
            *self.shape.borrow_mut() = shape;
        }
        let pane = camera.pane();
        let point = star.screen_point.get();
        let middle = Vector::new(
            (f64::from(pane.left + pane.right) * 0.5) as f32,
            (f64::from(pane.top + pane.bottom) * 0.5) as f32,
            0.0,
        );
        let hidden = 1.0 - f64::from(star.visibility.get());
        let visible = (1.0 - hidden * hidden) as f32;
        let mut size = star.screen_radius.get();
        if size > self.max_radius.get() {
            size = self.max_radius.get();
        } else if size < self.min_radius.get() {
            size = self.min_radius.get();
        }
        let width = pane.right - pane.left;
        let scale = size * visible * alpha;
        let toward_center = middle - point;
        let radius = (f64::from(width) * 0.1) as f32;
        let limit = radius * radius;
        let distance = toward_center.magnitude_squared();
        let mut fade = 1.0f32;
        if distance < limit {
            fade = distance / limit;
        }
        let axis = toward_center * 3.0;
        let Some(shape) = self.shape.borrow().clone() else {
            return;
        };

        OpenGl::bind_texture(shape.get_pipeline_handle(0));
        OpenGl::begin(PrimitiveMode::Quads);
        for bead in self.beads.borrow().iter() {
            OpenGl::color4f(
                bead.r.get(),
                bead.g.get(),
                bead.b.get(),
                fade * bead.a.get(),
            );
            let center = point + axis * bead.position.get();
            let half_size = scale * bead.size.get();
            OpenGl::tex_coord2f(0.0, 0.0);
            OpenGl::vertex3f(center.x - half_size, center.y - half_size, 0.0);
            OpenGl::tex_coord2f(1.0, 0.0);
            OpenGl::vertex3f(center.x + half_size, center.y - half_size, 0.0);
            OpenGl::tex_coord2f(1.0, 1.0);
            OpenGl::vertex3f(center.x + half_size, center.y + half_size, 0.0);
            OpenGl::tex_coord2f(0.0, 1.0);
            OpenGl::vertex3f(center.x - half_size, center.y + half_size, 0.0);
        }
        OpenGl::end();
    }
}
