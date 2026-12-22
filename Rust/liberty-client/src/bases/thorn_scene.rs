use crate::ClientConfig;
use crate::ConfigOption;
use crate::audio::ClientSoundManager;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use crate::common::GlCapability;
use crate::common::OpenGl;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_game::common::RtcSlider;
use liberty_platform::EaxEnvironment;
use liberty_platform::FogMode;
use liberty_rendering::interop::RenderHost;
use liberty_thorn::LightRgb;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornFogProperties;
use liberty_thorn::ThornReverbProperties;
use liberty_thorn::ThornSceneEntity;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static THORN_SCENE_FOG: Rc<ThornSceneSceneFog> = ThornSceneSceneFog::new();
}

pub struct ThornScene {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub ambient: LightRgb,
}

impl ThornScene {
    pub fn fog() -> Rc<ThornSceneSceneFog> {
        THORN_SCENE_FOG.with(Clone::clone)
    }
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        let ambient = entity
            .downcast_ref::<ThornSceneEntity>()
            .expect("Specified cast is not valid.")
            .properties
            .get()
            .ambient;
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            ambient,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset_fog() {
        Self::fog().reset();
    }
    pub fn is_fog_on() -> bool {
        Self::fog().is_active()
    }
    pub fn apply_fog() {
        Self::fog().apply();
    }
}

impl ThornComponent for ThornScene {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
}

impl ThornControl for ThornScene {
    fn set_reverb(&self, environment: EaxEnvironment, volume: f32, decay: f32, damping: f32) {
        if ClientSoundManager::is_available() {
            ClientSoundManager::current().set_master_reverb(environment, volume, decay, damping);
        }
    }
    fn get_reverb(&self, mut reverb: ThornReverbProperties) -> ThornReverbProperties {
        if ClientSoundManager::is_available() {
            (
                reverb.environment,
                reverb.volume,
                reverb.decay,
                reverb.damping,
            ) = ClientSoundManager::current().get_master_reverb();
        }
        reverb
    }
    fn set_fog_on(&self, is_on: bool) {
        let slider_enabled = RtcSlider::is_enabled(Some("fog"));
        Self::fog().enabled.set(is_on && slider_enabled);
    }
    fn set_fog_color(&self, color: LightRgb) {
        Self::fog()
            .color
            .set(((color.r & 0xFF) << 16 | (color.g & 0xFF) << 8 | (color.b & 0xFF)) as u32);
    }
    fn set_fog_range(&self, start: f32, end: f32, density: f32) {
        let fog = Self::fog();
        fog.start.set(start);
        fog.end.set(end);
        fog.density.set(density);
    }
    fn set_fog_mode(&self, table: bool, mode: FogMode) {
        let fog = Self::fog();
        if table {
            fog.table_mode.set(mode);
            fog.vertex_mode.set(FogMode::None);
        } else {
            fog.table_mode.set(FogMode::None);
            fog.vertex_mode.set(mode);
        }
    }
    fn get_fog_properties(&self, _properties: ThornFogProperties) -> ThornFogProperties {
        let fog = Self::fog();
        let vertex = fog.vertex_mode.get() != FogMode::None;
        let color = fog.color.get();
        ThornFogProperties {
            fog_on: fog.is_active(),
            fog_color: LightRgb {
                r: ((color >> 16) & 0xFF) as i32,
                g: ((color >> 8) & 0xFF) as i32,
                b: (color & 0xFF) as i32,
            },
            fog_start: fog.start.get(),
            fog_end: fog.end.get(),
            fog_density: fog.density.get(),
            fog_table: !vertex,
            fog_mode: if vertex {
                fog.vertex_mode.get()
            } else {
                fog.table_mode.get()
            },
        }
    }
}

#[derive(Default)]
pub struct ThornSceneSceneFog {
    pub this: Weak<Self>,
    pub enabled: Cell<bool>,
    pub color: Cell<u32>,
    pub start: Cell<f32>,
    pub end: Cell<f32>,
    pub density: Cell<f32>,
    pub table_mode: Cell<FogMode>,
    pub vertex_mode: Cell<FogMode>,
}

impl ThornSceneSceneFog {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            enabled: Cell::new(Default::default()),
            color: Cell::new(Default::default()),
            start: Cell::new(Default::default()),
            end: Cell::new(Default::default()),
            density: Cell::new(Default::default()),
            table_mode: Cell::new(Default::default()),
            vertex_mode: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        self.enabled.set(false);
        self.color.set(0);
        self.start.set(0.0);
        self.end.set(0.0);
        self.density.set(0.0);
        self.table_mode.set(FogMode::None);
        self.vertex_mode.set(FogMode::None);
    }
    pub fn is_active(&self) -> bool {
        let mut active = self.enabled.get()
            && ClientConfig::is_option_on(ConfigOption::Effects)
            && ClientConfig::is_option_on(ConfigOption::Nebula);
        if active && self.table_mode.get() != FogMode::None {
            active = RenderHost::pipeline().borrow().abilities().fog_w();
        }
        active
    }
    pub fn apply(&self) {
        if self.is_active() {
            let pipeline = RenderHost::pipeline();
            let mut pipeline = pipeline.borrow_mut();
            let states = pipeline.states();
            states.fog_enable = true;
            states.fog_color = self.color.get();
            states.fog_start = self.start.get();
            states.fog_end = self.end.get();
            states.fog_density = self.density.get();
            states.fog_table_mode = self.table_mode.get();
            states.fog_vertex_mode = self.vertex_mode.get();
        } else {
            OpenGl::disable(GlCapability::Fog);
        }
    }
}
