use crate::common::Blend;
use crate::common::Paint;
use crate::common::Required;
use crate::common::Rgba;
use crate::common::add_line_loop;
use crate::common::draw_mesh;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use epaint::Color32;
use epaint::Mesh;
use epaint::Pos2;
use epaint::pos2;
use glam::{Vec2, Vec3};
use liberty_engine::cameras::IRenderCamera;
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
    pub fn draw_ring(&self, mesh: &mut Mesh, origin: Vec2, position: Vec3, size: f32, color: Rgba) {
        let corner = size * self.corner_size * 2.0;
        let half_base = size * self.triangle_width;
        let depth = size * self.triangle_depth * 2.0;
        let (x, y) = (position.x, position.y);
        let (left, right) = (x - size, x + size);
        let (bottom, top) = (y - size, y + size);
        let loops: [&[(f32, f32)]; 8] = [
            &[
                (left, bottom),
                (left + corner, bottom),
                (left + corner, bottom + corner),
                (left, bottom + corner),
            ],
            &[
                (x, bottom + depth),
                (x - half_base, bottom),
                (x + half_base, bottom),
            ],
            &[
                (right, bottom),
                (right - corner, bottom),
                (right - corner, bottom + corner),
                (right, bottom + corner),
            ],
            &[
                (right - depth, y),
                (right, y - half_base),
                (right, y + half_base),
            ],
            &[
                (right, top),
                (right - corner, top),
                (right - corner, top - corner),
                (right, top - corner),
            ],
            &[(x, top - depth), (x + half_base, top), (x - half_base, top)],
            &[
                (left, top),
                (left + corner, top),
                (left + corner, top - corner),
                (left, top - corner),
            ],
            &[
                (left + depth, y),
                (left, y + half_base),
                (left, y - half_base),
            ],
        ];
        let color = Color32::from_rgb(color.r, color.g, color.b);
        for points in loops {
            let points: Vec<Pos2> = points
                .iter()
                .map(|&(x, y)| pos2(origin.x + x, origin.y + y))
                .collect();
            add_line_loop(mesh, &points, color);
        }
    }
    pub fn draw(&self, camera: Option<&Rc<dyn IRenderCamera>>, position: &mut Vec3) {
        let pane = Required::require(camera).pane();
        let origin = Vec2::new(pane.left as f32, pane.top as f32);
        position.x = FloatConversion::double_to_int(f64::from(position.x) + 0.5) as f32;
        position.y = FloatConversion::double_to_int(f64::from(position.y) + 0.5) as f32;
        let size = 2.0f64.powf(f64::from(7.0 / self.duration * self.time_left.get())) as f32
            * self.base_size;
        let mut mesh = Mesh::default();
        if self.time_left.get() > 0.0 {
            let ring =
                |share: f32, scale: f64| (self.get_color(share), (f64::from(size) * scale) as f32);
            for (color, ring_size) in [ring(0.25, 1.4), ring(0.5, 1.2)] {
                self.draw_ring(&mut mesh, origin, *position, ring_size, color);
            }
        }
        self.draw_ring(&mut mesh, origin, *position, size, self.color);
        draw_mesh(
            &mesh,
            &Paint::flat(Blend(BlendFactor::One, BlendFactor::InverseSourceColor)),
        );
    }
}
