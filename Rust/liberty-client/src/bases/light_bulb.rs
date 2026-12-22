use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::ArchetypeClientLight;
use crate::common::GlCapability;
use crate::common::ModelLoader;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::flight::SpaceRandom;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Csys;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_graphics::textures::TextureLease;
use liberty_platform::DacomCrc;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LIGHT_BULB_BULB_TEXTURE: RefCell<TextureLease> = RefCell::new(TextureLease::none());
    static LIGHT_BULB_SHINE_TEXTURE: RefCell<TextureLease> = RefCell::new(TextureLease::none());
}

#[derive(Default)]
pub struct LightBulb {
    pub this: Weak<Self>,
    pub color: Vector,
    pub min_color: Vector,
    pub bulb_color: Cell<Vector>,
    pub glow_color: Cell<Vector>,
    pub rate: f32,
    pub phase: Cell<f32>,
    pub bulb_size: f32,
    pub glow_size: f32,
    pub on_fraction: f32,
    pub cone_min: f32,
    pub cone_max: f32,
    pub transform: Cell<Transform>,
}

impl LightBulb {
    pub fn with_bulb_texture<R>(f: impl FnOnce(&RefCell<TextureLease>) -> R) -> R {
        LIGHT_BULB_BULB_TEXTURE.with(f)
    }
    pub fn with_shine_texture<R>(f: impl FnOnce(&RefCell<TextureLease>) -> R) -> R {
        LIGHT_BULB_SHINE_TEXTURE.with(f)
    }
    pub fn new_vector_vector_f32_f32_f32_f32_f32(
        color: Vector,
        min_color: Vector,
        delay: f32,
        phase: f32,
        on_time: f32,
        bulb_size: f32,
        glow_size: f32,
    ) -> Rc<Self> {
        let mut rate = 0.0;
        let mut on_fraction = 1.0;
        if delay > 0.0 {
            rate = 1.0 / delay;
            on_fraction = rate * if on_time < delay { on_time } else { delay };
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            color,
            min_color,
            rate,
            phase: Cell::new(phase),
            bulb_size,
            glow_size,
            on_fraction,
            transform: Cell::new(Transform::identity()),
            ..Default::default()
        })
    }
    pub fn new(archetype: &Rc<ArchetypeClientLight>) -> Rc<Self> {
        let delay = SpaceRandom::range(0.9, 1.1) * archetype.average_delay.get();
        let mut rate = 0.0;
        let mut on_fraction = 1.0;
        if delay > 0.0 {
            rate = 1.0 / delay;
            let blink_duration = archetype.blink_duration.get();
            on_fraction = rate
                * if blink_duration > delay {
                    delay
                } else {
                    blink_duration
                };
        }
        let phase = SpaceRandom::next_fraction() as f32;
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            color: archetype.color.get(),
            min_color: archetype.min_color.get(),
            rate,
            phase: Cell::new(phase),
            bulb_size: archetype.bulb_size.get(),
            glow_size: archetype.glow_size.get(),
            on_fraction,
            cone_min: archetype.flare_cone_min.get(),
            cone_max: archetype.flare_cone_max.get(),
            transform: Cell::new(Transform::identity()),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load_textures() {
        let library = ModelLoader::load_texture_library(Some("fx\\efx.txm"));
        let textures = RenderHost::textures();
        let bulb = textures
            .borrow_mut()
            .acquire_crc(DacomCrc::compute_str("bulb"));
        Self::with_bulb_texture(|texture| texture.replace(bulb));
        let shine = textures
            .borrow_mut()
            .acquire_crc(DacomCrc::compute_str("shine"));
        Self::with_shine_texture(|texture| texture.replace(shine));
        library.dispose();
    }
    pub fn release_textures() {
        Self::with_bulb_texture(|texture| texture.replace(TextureLease::none())).dispose();
        Self::with_shine_texture(|texture| texture.replace(TextureLease::none())).dispose();
    }
    pub fn draw_all(bulbs: &[Rc<LightBulb>], camera: &Rc<dyn IRenderCamera>) {
        if !ClientConfig::is_option_on(ConfigOption::Effects)
            || !ClientConfig::is_option_on(ConfigOption::FlashLights)
            || bulbs.is_empty()
        {
            return;
        }

        OpenGl::set_viewport_to_camera(Some(camera));
        OpenGl::set_camera(Some(camera));
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::One, BlendFactor::One);
        OpenGl::depth_mask(false);
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_function(CompareFunction::LessEqual);
        OpenGl::disable(GlCapability::Fog);

        let shine = Self::with_shine_texture(|lease| lease.borrow().texture().frame(0));
        OpenGl::bind_texture(shine.texture());
        OpenGl::begin(PrimitiveMode::Quads);
        for light in bulbs {
            light.draw_shine(camera);
        }
        OpenGl::end();

        let bulb = Self::with_bulb_texture(|lease| lease.borrow().texture().frame(0));
        OpenGl::bind_texture(bulb.texture());
        OpenGl::begin(PrimitiveMode::Quads);
        for light in bulbs {
            light.draw_bulb(camera);
        }
        OpenGl::end();

        OpenGl::depth_function(CompareFunction::Less);
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_mask(true);
        OpenGl::enable(GlCapability::CullFace);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
    }
    pub fn draw_billboard(center: Vector, right: Vector, upward: Vector) {
        OpenGl::tex_coord2f(0.0, 0.0);
        OpenGl::vertex3fv(center - right + upward);
        OpenGl::tex_coord2f(1.0, 0.0);
        OpenGl::vertex3fv(center + right + upward);
        OpenGl::tex_coord2f(1.0, 1.0);
        OpenGl::vertex3fv(center + right - upward);
        OpenGl::tex_coord2f(0.0, 1.0);
        OpenGl::vertex3fv(center - right - upward);
    }
    pub fn set_frame(&self, frame: &Rc<Csys>) {
        self.transform.set(frame.get_transform());
    }
    pub fn update(&self, elapsed: f32) {
        self.bulb_color.set(self.color);
        self.glow_color.set(self.color);
        if self.rate == 0.0 {
            return;
        }

        self.phase.set(self.phase.get() + elapsed * self.rate);
        if self.phase.get() >= 1.0 {
            let phase = self.phase.get() as f64;
            self.phase.set((phase - phase.floor()) as f32);
        }

        let mut phase = self.phase.get();
        if phase > self.on_fraction {
            phase = 0.0;
        } else {
            phase *= 2.0 / self.on_fraction;
            if phase > 1.0 {
                phase = 2.0 - phase;
            }
        }
        self.glow_color.set(self.color * phase);
        self.bulb_color
            .set(self.min_color + (self.color - self.min_color) * phase);
    }
    pub fn get_flare_alpha(&self, camera: &Rc<dyn IRenderCamera>) -> f32 {
        if self.cone_min <= self.cone_max {
            return 1.0;
        }
        let transform = self.transform.get();
        let mut direction = transform.translation - camera.position();
        Self::normalize_by_double_root(&mut direction);
        let cosine = Vector::dot(direction, transform.orientation.get_k());
        if cosine < self.cone_max {
            return 0.0;
        }
        if cosine < self.cone_min {
            return (cosine - self.cone_max) / (self.cone_min - self.cone_max);
        }
        1.0
    }
    fn normalize_by_double_root(direction: &mut Vector) {
        let inverse_magnitude = (1.0
            / ((direction.x * direction.x + direction.y * direction.y + direction.z * direction.z)
                as f64)
                .sqrt()) as f32;
        direction.x *= inverse_magnitude;
        direction.y *= inverse_magnitude;
        direction.z *= inverse_magnitude;
    }
    pub fn draw_shine(&self, camera: &Rc<dyn IRenderCamera>) {
        let glow_color = self.glow_color.get();
        if glow_color.x == 0.0 && glow_color.y == 0.0 && glow_color.z == 0.0 {
            return;
        }
        let glow = glow_color * self.get_flare_alpha(camera);
        OpenGl::color3f(glow.x, glow.y, glow.z);
        let orientation = camera.orientation();
        Self::draw_billboard(
            self.transform.get().translation,
            orientation.get_i() * self.glow_size,
            orientation.get_j() * self.glow_size,
        );
    }
    pub fn draw_bulb(&self, camera: &Rc<dyn IRenderCamera>) {
        let bulb_color = self.bulb_color.get();
        if bulb_color.x == 0.0 && bulb_color.y == 0.0 && bulb_color.z == 0.0 {
            return;
        }
        OpenGl::color3f(bulb_color.x, bulb_color.y, bulb_color.z);
        let orientation = camera.orientation();
        Self::draw_billboard(
            self.transform.get().translation,
            orientation.get_i() * self.bulb_size,
            orientation.get_j() * self.bulb_size,
        );
    }
}
