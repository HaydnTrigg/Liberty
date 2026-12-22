use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::EngineCameraBase;
use crate::common::VisualEffectArchetype;
use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_platform::Log;
use liberty_rendering::alchemy::FxEffect;
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct AlchemyEffect {
    pub this: Weak<Self>,
    pub effect: RefCell<Option<Rc<FxEffect>>>,
    pub archetype: RefCell<Option<Rc<VisualEffectArchetype>>>,
}

impl AlchemyEffect {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            effect: RefCell::new(None),
            archetype: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn archetype(&self) -> Rc<VisualEffectArchetype> {
        self.archetype
            .borrow()
            .clone()
            .expect("The effect has no archetype.")
    }
    pub fn set_archetype(&self, value: Option<Rc<VisualEffectArchetype>>) {
        *self.archetype.borrow_mut() = value;
    }
    pub fn start(&self, effect_archetype: Option<Rc<VisualEffectArchetype>>) -> bool {
        if !RenderHost::started() {
            return false;
        }

        self.set_archetype(effect_archetype);
        self.archetype().add_ref();

        let node = RenderHost::alchemy().create_node();
        let effect = RenderHost::alchemy()
            .runtime()
            .effect_library()
            .create(Some(&node), self.archetype().effect_crc.get() as u32);
        *self.effect.borrow_mut() = effect.clone();
        if effect.is_some() {
            let alchemy = RenderHost::alchemy();
            alchemy.add_node(Some(alchemy.root()), &node);
            node.release();
            return true;
        }

        Log::error(&format!(
            "ParticleEffect could not create Alchemy effect ({})",
            self.archetype().nickname.borrow().get_string()
        ));
        self.archetype().release();
        self.set_archetype(None);
        node.release();
        false
    }
    pub fn stop(&self) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.remove_nodes();
            effect.dispose();
            *self.effect.borrow_mut() = None;
            self.archetype().release();
            self.set_archetype(None);
        }
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        let effect = self.effect.borrow().clone();
        if let Some(effect) = effect
            && ClientConfig::is_option_on(ConfigOption::Effects)
            && ClientConfig::is_option_on(ConfigOption::Particles)
            && let Some(bounds) = effect.get_bounds()
            && EngineCameraBase::is_sphere_visible(Some(camera), bounds.center, bounds.radius)
        {
            let camera: Rc<dyn IFxCamera> = camera.clone();
            effect.draw(&camera);
        }
    }
}
