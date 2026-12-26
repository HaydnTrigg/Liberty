use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::ArchetypeClientLight;
use crate::common::Blend;
use crate::common::EngineLight;
use crate::common::LibraryTexture;
use crate::common::Paint;
use crate::common::ScreenVertex;
use crate::common::ShapeMapBase;
use crate::common::clip_rect;
use crate::common::draw_vertices;
use crate::common::quad_indices;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectType;
use crate::flight::HeadLight;
use crate::flight::SpaceRandom;
use crate::flight::effect_delete;
use crate::flight::game_light::GameLight;
use epaint::pos2;
use glam::{Vec2, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_graphics::CompareFunction;
use liberty_graphics::PipelineTexture;
use liberty_graphics::TextureFilter;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static FLASH_LIGHT_FLARES: RefCell<Vec<(PipelineTexture, Vec<ScreenVertex>)>> = const { RefCell::new(Vec::new()) };
}

pub struct FlashLight {
    pub this: Weak<Self>,
    pub base: EffectBase,
    pub equipment: RefCell<Option<Rc<ArchetypeClientLight>>>,
    pub on_fraction: Cell<f32>,
    pub rate: Cell<f32>,
    pub phase: Cell<f32>,
    pub intensity: Cell<f32>,
    pub headlight: bool,
    pub image: RefCell<(PipelineTexture, epaint::Rect)>,
    pub light: RefCell<Option<Rc<HeadLight>>>,
}

impl FlashLight {
    pub fn new(headlight: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EffectBase::new(EffectType::Flashlight),
            equipment: RefCell::new(None),
            on_fraction: Cell::new(0.0),
            rate: Cell::new(0.0),
            phase: Cell::new(0.0),
            intensity: Cell::new(0.0),
            headlight,
            image: RefCell::new((PipelineTexture::none(), epaint::Rect::ZERO)),
            light: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equipment(&self) -> Rc<ArchetypeClientLight> {
        self.equipment
            .borrow()
            .clone()
            .expect("The flash light has no equipment.")
    }
    pub fn set_equipment(&self, value: Rc<ArchetypeClientLight>) {
        *self.equipment.borrow_mut() = Some(value);
    }
    pub fn init(&self, equipment: Rc<ArchetypeClientLight>) -> bool {
        self.set_equipment(equipment.clone());
        self.rate.set(0.0);
        self.on_fraction.set(1.0);

        let light = equipment;
        let delay = light.average_delay.get() * SpaceRandom::range(0.9, 1.1);
        if delay > 0.0 {
            self.rate.set(1.0 / delay);
            self.on_fraction.set(
                self.rate.get()
                    * if delay < light.blink_duration.get() {
                        delay
                    } else {
                        light.blink_duration.get()
                    },
            );
        }

        self.phase.set(SpaceRandom::next_fraction() as f32);
        self.intensity.set(1.0);

        *self.image.borrow_mut() = match ShapeMapBase::effects().find_shape(Some("shine")) {
            Some(shape) => {
                let frame = shape.texture().frame(0);
                let uv =
                    epaint::Rect::from_min_max(pos2(frame.u0, frame.v0), pos2(frame.u1, frame.v1));
                (frame.texture(), uv)
            }
            None => (PipelineTexture::none(), epaint::Rect::ZERO),
        };

        if light.intensity.get() > 0.0 {
            if self.rate.get() != 0.0 {
                Log::warning("FlashLight: real light sources no longer blink");
            }

            if self.headlight {
                let head_light = HeadLight::new(self.rc());
                *self.light.borrow_mut() = Some(head_light.clone());
                if !head_light.setup(&light) {
                    head_light.release();
                    *self.light.borrow_mut() = None;
                }
            }
        }
        true
    }
    pub fn draw_flare(&self, camera: &Rc<dyn IRenderCamera>) {
        let world = self.get_world_transform();

        let mut alpha = 1.0f32;
        let equipment = self.equipment();
        let flare_cone_min = equipment.flare_cone_min.get();
        let flare_cone_max = equipment.flare_cone_max.get();
        if flare_cone_min > flare_cone_max {
            let mut direction = world.translation - camera.position();
            let inverse_length = (1.0
                / f64::from(
                    direction.x * direction.x
                        + direction.y * direction.y
                        + direction.z * direction.z,
                )
                .sqrt()) as f32;
            direction.x *= inverse_length;
            direction.y *= inverse_length;
            direction.z *= inverse_length;
            let cosine = Vec3::dot(direction, world.matrix3.z_axis);
            if cosine < flare_cone_max {
                alpha = 0.0;
            } else if cosine < flare_cone_min {
                alpha = (cosine - flare_cone_max) / (flare_cone_min - flare_cone_max);
            }
        }

        let mut glow = equipment.glow_color.get() * self.intensity.get();
        let color = equipment.min_color.get()
            + (equipment.color.get() - equipment.min_color.get()) * self.intensity.get();
        glow *= alpha;
        self.add_flare(
            camera,
            world.translation,
            [color.x, color.y, color.z],
            [glow.x, glow.y, glow.z],
            equipment.bulb_size.get(),
            equipment.glow_size.get(),
        );
    }
    fn add_flare(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        position: Vec3,
        first_color: [f32; 3],
        second_color: [f32; 3],
        first_size: f32,
        second_size: f32,
    ) {
        let mut view_point = camera.inverse_transform().transform_point3(position);
        view_point.z = (f64::from(view_point.z) - f64::from(view_point.z) * 0.001) as f32;
        if view_point.z - camera.z_near() >= 0.0 {
            return;
        }

        let rhw = -1.0 / view_point.z;
        let pixels_per_unit_x = camera.horizontal_projection_constant() * camera.z_near();
        let pixels_per_unit_y = camera.vertical_projection_constant() * camera.z_near();
        let half_size = |size: f32| {
            Vec2::new(
                pixels_per_unit_x * rhw * size,
                (pixels_per_unit_y * rhw * size).abs(),
            )
        };
        let (first_half, second_half) = (half_size(first_size), half_size(second_size));
        if first_half.x < 1.0 && second_half.x < 1.0 {
            return;
        }

        let pane = camera.pane();
        let width = (pane.right - pane.left) as f32;
        let height = (pane.bottom - pane.top) as f32;
        let center = Vec2::new(
            width * 0.5 + view_point.x * pixels_per_unit_x * rhw + pane.left as f32,
            height * 0.5 + view_point.y * pixels_per_unit_y * rhw + pane.top as f32,
        );
        let depth = 1.0 - camera.z_near() * rhw;
        let clip = epaint::Rect::from_min_max(
            pos2(pane.left as f32, pane.top as f32),
            pos2(pane.right as f32, pane.bottom as f32),
        );
        let (texture, uv) = self.image.borrow().clone();
        for (color, half) in [(first_color, first_half), (second_color, second_half)] {
            if half.x <= 1.0 {
                continue;
            }
            let [red, green, blue] =
                color.map(|channel| FloatConversion::float_to_int(channel * 255.0) as u32);
            if red.wrapping_add(green).wrapping_add(blue) <= 1 {
                continue;
            }
            let rect = epaint::Rect::from_min_max(
                pos2(center.x - half.x, center.y - half.y),
                pos2(center.x + half.x, center.y + half.y),
            );
            let Some((rect, uv)) = clip_rect(rect, uv, clip) else {
                continue;
            };
            let diffuse =
                (0xffu32 << 24) | ((red & 0xff) << 16) | ((green & 0xff) << 8) | (blue & 0xff);
            let corner = |x: f32, y: f32, u: f32, v: f32| {
                ScreenVertex::new(Vec3::new(x, y, depth), rhw, diffuse, Vec2::new(u, v))
            };
            let quad = [
                corner(rect.min.x, rect.min.y, uv.min.x, uv.min.y),
                corner(rect.min.x, rect.max.y, uv.min.x, uv.max.y),
                corner(rect.max.x, rect.max.y, uv.max.x, uv.max.y),
                corner(rect.max.x, rect.min.y, uv.max.x, uv.min.y),
            ];
            FLASH_LIGHT_FLARES.with(|flares| {
                let mut flares = flares.borrow_mut();
                match flares.iter_mut().find(|(used, _)| *used == texture) {
                    Some((_, vertices)) => vertices.extend(quad),
                    None => flares.push((texture.clone(), quad.to_vec())),
                }
            });
        }
    }
    pub fn flush_flares() {
        let flares = FLASH_LIGHT_FLARES.with(|flares| std::mem::take(&mut *flares.borrow_mut()));
        for (texture, vertices) in flares {
            let paint = Paint {
                depth: CompareFunction::LessEqual,
                ..Paint::new(texture, Blend::ADDITIVE, TextureFilter::Linear)
            };
            draw_vertices(&vertices, &quad_indices(vertices.len() / 4), &paint);
        }
    }
}

impl Effect for FlashLight {
    fn effect_base(&self) -> &EffectBase {
        &self.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vec3) -> f32 {
        let world = self.get_world_transform();
        *center = world.translation;
        let equipment = self.equipment();
        if equipment.glow_size.get() > equipment.bulb_size.get() {
            equipment.glow_size.get()
        } else {
            equipment.bulb_size.get()
        }
    }
    fn is_active(&self) -> bool {
        self.base.shown_this_frame.get()
    }
    fn update_visibility(&self, _seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        self.base.shown_this_frame.replace(false)
    }
    fn update(&self, seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        if self.rate.get() != 0.0 {
            self.phase.set(self.phase.get() + seconds * self.rate.get());
            if self.phase.get() >= 1.0 {
                self.phase.set(self.phase.get() - self.phase.get().floor());
            }

            let mut brightness = self.phase.get();
            if brightness > self.on_fraction.get() {
                brightness = 0.0;
            } else {
                brightness *= 2.0 / self.on_fraction.get();
                if brightness > 1.0 {
                    brightness = 2.0 - brightness;
                }
            }
            self.intensity.set(brightness);
        }
        true
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        if !ClientConfig::is_option_on(ConfigOption::FlashLights) {
            return;
        }
        if self.intensity.get() < 0.0 {
            return;
        }
        if ClientConfig::get_option(ConfigOption::FlashLights) == 1 {
            self.draw_flare(camera);
        }
    }
    fn delete(&self) {
        let light = self.light.borrow().clone();
        if let Some(light) = light {
            light.disable();
            light.release();
            *self.light.borrow_mut() = None;
        }
        effect_delete(self);
    }
}
