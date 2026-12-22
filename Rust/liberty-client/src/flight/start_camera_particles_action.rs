use crate::common::EffectArchetype;
use crate::flight::ClientFuseAction;
use crate::flight::ClientFuseActionBase;
use crate::flight::CreateEffectFactory;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::FuseAction;
use liberty_game::common::FuseActionBase;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::fuse_action_copy_archetype_properties;
use liberty_game::common::fuse_action_trigger;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct StartCameraParticlesAction {
    pub this: Weak<Self>,
    pub base: ClientFuseActionBase,
    pub effect: Cell<IdString>,
    pub loaded_effect: RefCell<Option<Rc<EffectArchetype>>>,
}

impl StartCameraParticlesAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientFuseActionBase::new(),
            effect: Cell::new(IdString::new()),
            loaded_effect: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_start_camera_particles_action(
        &self,
        source: &Rc<StartCameraParticlesAction>,
    ) {
        fuse_action_copy_archetype_properties(self, &source.fuse_action_rc());
        self.effect.set(source.effect.get());
    }
}

impl FuseAction for StartCameraParticlesAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = Self::new();
        action.copy_archetype_properties_start_camera_particles_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if !self.read_fuse_action_value(ini) && ini.is_value("effect") {
                self.effect.set(IdString::new_name(Some(&ini.value())));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            CreateEffectFactory::camera().create(
                self.effect.get(),
                self.owner().get_transform(),
                Vector::new(0.0, 0.0, 0.0),
                None,
            );
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
    fn untrigger(&self, sub_object: u16) {
        liberty_game::common::fuse_action_untrigger(self, sub_object);
        if self
            .fuse_action_base()
            .triggered_sub_objects
            .borrow()
            .is_empty()
        {
            self.fuse_action_base().triggered.set(false);
        }
    }
    fn load(&self) -> i32 {
        let effect = EffectArchetype::find(self.effect.get().id);
        if let Some(effect) = &effect {
            effect.add_ref();
        }
        *self.loaded_effect.borrow_mut() = effect;
        liberty_game::common::fuse_action_load(self)
    }
    fn unload(&self) -> i32 {
        let effect = self.loaded_effect.borrow().clone();
        if let Some(effect) = effect {
            effect.release();
        }
        liberty_game::common::fuse_action_unload(self)
    }
}

impl ClientFuseAction for StartCameraParticlesAction {
    fn client_fuse_action_base(&self) -> &ClientFuseActionBase {
        &self.base
    }
    fn client_fuse_action_rc(&self) -> Rc<dyn ClientFuseAction> {
        self.rc()
    }
}
