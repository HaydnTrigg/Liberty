use crate::common::ArchetypeClientIniSound;
use crate::common::PlayOptions;
use crate::common::Sound;
use crate::common::SoundSource;
use liberty_engine::scene::DestroyedHandler;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::IdString;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EngineSound {
    pub this: Weak<Self>,
    instance: RefCell<Option<Rc<EngineInstance>>>,
    pub source: RefCell<Option<Rc<dyn SoundSource>>>,
    instance_destroyed: RefCell<Option<DestroyedHandler>>,
}

impl EngineSound {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            instance: RefCell::new(Default::default()),
            source: RefCell::new(Default::default()),
            instance_destroyed: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.stop();
        self.set_instance(None);
    }
    pub fn play(&self, id: IdString) {
        let parameters = PlayOptions::new();
        parameters.position.set(
            self.instance
                .borrow()
                .as_ref()
                .map(|instance| instance.position())
                .unwrap_or_default(),
        );
        parameters.r#loop.set(true);
        parameters.is3d.set(true);
        let mut source = self.source.borrow().clone();
        Sound::play_instance(
            ArchetypeClientIniSound::find(id).as_ref(),
            Some(&parameters),
            &mut source,
            false,
        );
        *self.source.borrow_mut() = source;
    }
    pub fn stop(&self) {
        let source = self.source.borrow().clone();
        if let Some(source) = source {
            source.set_loop(false);
        }
    }
    pub fn set_volume(&self, volume: f32) {
        let source = self.source.borrow().clone();
        if let Some(source) = source {
            source.set_volume(volume);
        }
    }
    pub fn update(&self) {
        let instance = self.instance.borrow().clone();
        let source = self.source.borrow().clone();
        if let (Some(instance), Some(source)) = (instance, source) {
            source.set_position(instance.position());
        }
    }
    pub fn instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
    pub fn set_instance(&self, value: Option<Rc<EngineInstance>>) {
        let old = self.instance.borrow().clone();
        if let Some(old) = old {
            old.remove_destroyed(&self.instance_destroyed_handler());
        }
        let instance = EngineInstance::live(value.as_ref());
        *self.instance.borrow_mut() = instance.clone();
        if let Some(instance) = instance {
            instance.add_destroyed(self.instance_destroyed_handler());
        }
    }
    fn instance_destroyed_handler(&self) -> DestroyedHandler {
        self.instance_destroyed
            .borrow_mut()
            .get_or_insert_with(|| {
                let this = self.this.clone();
                Rc::new(move |instance: &Rc<EngineInstance>| {
                    if let Some(this) = this.upgrade() {
                        this.instance_destroyed(instance);
                    }
                })
            })
            .clone()
    }
    fn instance_destroyed(&self, _instance: &Rc<EngineInstance>) {
        *self.instance.borrow_mut() = None;
    }
}
