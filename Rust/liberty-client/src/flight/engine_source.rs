use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::SoundSource;
use crate::common::SoundSource3D;
use crate::common::SoundSource3DBase;
use crate::common::SoundSourceBase;
use crate::common::sound_source_play_from;
use crate::common::sound_source_stop;
use crate::common::sound_source3_d_delete;
use liberty_audio::SoundSourceState;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::IdString;
use std::rc::Rc;
use std::rc::Weak;

pub struct EngineSource {
    pub this: Weak<Self>,
    pub base: SoundSource3DBase,
    pub sound: Rc<dyn ArchetypeClientSoundArchetype>,
}

impl EngineSource {
    pub fn new(sound: Rc<dyn ArchetypeClientSoundArchetype>) -> Rc<Self> {
        let source = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SoundSource3DBase::new(),
            sound,
        });
        source.sound.add_ref();
        source
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn play(&self) {
        sound_source_play_from(self, Some(&self.sound), 0);
    }
    pub fn create(name: IdString) -> Option<Rc<EngineSource>> {
        if !name.is_empty()
            && let Some(sound) = ArchetypeClientIniSound::find(name)
        {
            return Some(Self::new(sound));
        }
        None
    }
}

impl SoundSource for EngineSource {
    fn sound_source_base(&self) -> &SoundSourceBase {
        &self.base.base
    }
    fn sound_source_rc(&self) -> Rc<dyn SoundSource> {
        self.rc()
    }
    fn is3_d(&self) -> bool {
        crate::common::sound_source3_d_is3_d(self)
    }
    fn world_position(&self) -> Vector {
        crate::common::sound_source3_d_world_position(self)
    }
    fn describe(&self, state: &mut SoundSourceState) {
        crate::common::sound_source3_d_describe(self, state)
    }
    fn set_position(&self, position: Vector) {
        crate::common::sound_source3_d_set_position(self, position)
    }
    fn set_velocity(&self, velocity: Vector) {
        crate::common::sound_source3_d_set_velocity(self, velocity)
    }
    fn attach(&self, instance: Option<&Rc<EngineInstance>>, offset: Transform) {
        crate::common::sound_source3_d_attach(self, instance, offset)
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        crate::common::sound_source3_d_get_instance(self)
    }
    fn delete(&self) {
        sound_source_stop(self);
        self.sound.release();
        sound_source3_d_delete(self);
    }
    fn update_frame(&self, ear: Vector, seconds: f32) -> bool {
        crate::common::sound_source3_d_update_frame(self, ear, seconds)
    }
}

impl SoundSource3D for EngineSource {
    fn sound_source3_d_base(&self) -> &SoundSource3DBase {
        &self.base
    }
    fn sound_source3_d_rc(&self) -> Rc<dyn SoundSource3D> {
        self.rc()
    }
}
