use crate::ClientCensus;
use crate::ClientConfig;
use crate::ConfigOption;
use crate::PerformanceOptionsCallbackClass;
use crate::PerformanceOptionsCallbackClassBase;
use crate::common::OpenGl;
use crate::common::QuadCache;
use crate::common::QuadGroup;
use crate::common::Required;
use crate::common::ShapeMapBase;
use crate::flight::BeamEffect;
use crate::flight::Effect;
use crate::flight::EffectKindList;
use crate::flight::EffectMeshes;
use crate::flight::EffectType;
use crate::flight::EffectTypes;
use liberty_engine::cameras::IRenderCamera;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::UniqueCacheString;
use liberty_graphics::CompareFunction;
use liberty_graphics::ScopedState;
use liberty_rendering::alchemy::IFxMeshFactory;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static EFFECT_SYSTEM_SHAPE_FILES: RefCell<Vec<UniqueCacheString>> = RefCell::new(Default::default());
    static EFFECT_SYSTEM_LISTS: RefCell<Vec<Rc<EffectKindList>>> = RefCell::new(EffectType::ALL.iter().map(|_| EffectKindList::new()).collect());
    static EFFECT_SYSTEM_MESH_FACTORY: RefCell<Option<Rc<dyn IFxMeshFactory>>> = RefCell::new(Default::default());
    static EFFECT_SYSTEM_MINIMUM_PRIORITY: Cell<f32> = const { Cell::new(1.0) };
}

pub struct EffectSystem;

impl EffectSystem {
    pub fn with_shape_files<R>(f: impl FnOnce(&RefCell<Vec<UniqueCacheString>>) -> R) -> R {
        EFFECT_SYSTEM_SHAPE_FILES.with(f)
    }
    pub fn with_lists<R>(f: impl FnOnce(&RefCell<Vec<Rc<EffectKindList>>>) -> R) -> R {
        EFFECT_SYSTEM_LISTS.with(f)
    }
    pub fn with_mesh_factory<R>(
        f: impl FnOnce(&RefCell<Option<Rc<dyn IFxMeshFactory>>>) -> R,
    ) -> R {
        EFFECT_SYSTEM_MESH_FACTORY.with(f)
    }
    pub(crate) fn list(kind: EffectType) -> Rc<EffectKindList> {
        Self::with_lists(|lists| lists.borrow()[kind as usize].clone())
    }
    pub fn get_generic_effect_performance() -> f32 {
        1.0 - Self::minimum_priority()
    }
    pub fn load_shapes() {
        let shape_files: Vec<String> = Self::with_shape_files(|files| {
            files.borrow().iter().map(|file| file.value()).collect()
        });
        for file in &shape_files {
            ShapeMapBase::effects().load(file);
        }
        if RenderHost::started() {
            let mut mesh_factory = Self::with_mesh_factory(|factory| factory.borrow().clone());
            if mesh_factory.is_none() && EffectMeshes::create_factory(&mut mesh_factory) {
                Self::with_mesh_factory(|factory| *factory.borrow_mut() = mesh_factory.clone());
                RenderHost::alchemy()
                    .runtime()
                    .set_mesh_factory(mesh_factory);
            }
        }
    }
    pub fn shutdown() {
        Self::remove_all();
        Self::with_mesh_factory(|factory| *factory.borrow_mut() = None);
        ShapeMapBase::effects().unload();
    }
    pub fn add_shape_file(file: Option<&str>) {
        Self::with_shape_files(|files| files.borrow_mut().push(UniqueCacheString::new_text(file)));
    }
    pub fn clear_shape_files() {
        Self::with_shape_files(|files| files.borrow_mut().clear());
    }
    pub fn remove_all() {
        let lists = Self::with_lists(|lists| lists.borrow().clone());
        for list in &lists {
            loop {
                let tail = list.tail.borrow().clone();
                let Some(tail) = tail else {
                    break;
                };
                let effect = Required::require(tail.effect.borrow().as_ref());
                effect.stop();
                Self::unlist(&effect);
            }
        }
    }
    pub fn draw_list(camera: &Rc<dyn IRenderCamera>, seconds: f32, kind: Option<EffectType>) {
        if !ClientConfig::is_option_on(ConfigOption::Effects) {
            return;
        }

        OpenGl::perspective_camera(Some(camera));
        let pipeline = RenderHost::pipeline();
        let _depth_function = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::LessEqual,
        );
        let _dither = ScopedState::new(&pipeline, |states| &mut states.dither_enable, false);
        QuadCache::set_group(QuadGroup::new_name("effects"));

        if RenderHost::started() {
            RenderHost::alchemy()
                .set_batching(ClientConfig::is_option_on(ConfigOption::BatchParticles));
        }
        RenderHost::batcher().set_sorting(false);

        let mut seconds = seconds;
        if seconds > 0.1 {
            seconds = 0.1;
        }

        if kind.is_none_or(|kind| kind < EffectType::CustomEffects)
            && ClientConfig::is_option_on(ConfigOption::Particles)
            && RenderHost::started()
            && RenderHost::alchemy().begin()
        {
            if let Some(only) = kind {
                Self::update_kind(camera, seconds, only);
            } else {
                for effect_kind in EffectType::ALL
                    .into_iter()
                    .take_while(|kind| *kind < EffectType::CustomEffects)
                {
                    Self::update_kind(camera, seconds, effect_kind);
                }
            }
            RenderHost::alchemy().end();
        }

        if kind.is_none() {
            let beams = BeamEffect::alive_count() != 0
                && BeamEffect::with_texture(|texture| texture.borrow().is_some());
            if beams {
                BeamEffect::builder().reset();
            }
            for effect_kind in [
                EffectType::CodeProjectileEffect,
                EffectType::TractorBeam,
                EffectType::Flashlight,
            ] {
                Self::update_kind(camera, seconds, effect_kind);
            }
            if beams {
                BeamEffect::draw_batch(camera);
            }
        }

        {
            let _flush_depth_function = ScopedState::new(
                &pipeline,
                |states| &mut states.z_function,
                CompareFunction::LessEqual,
            );
            let _depth_write =
                ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);
            QuadCache::flush(&pipeline, QuadCache::current_group_key());
        }
    }
    pub fn update_kind(camera: &Rc<dyn IRenderCamera>, seconds: f32, kind: EffectType) {
        let mut next = Self::list(kind).tail.borrow().clone();
        while let Some(link) = next {
            let effect = Required::require(link.effect.borrow().as_ref());
            next = link.previous.borrow().clone();
            let base = effect.effect_base();
            if !base.stopped.get() {
                if effect.attached_instance().is_none() {
                    let mut transform = base.transform.get();
                    transform.translation += base.velocity.get() * seconds;
                    base.transform.set(transform);
                }
                let seen = effect.update_visibility(seconds, camera);
                if !EffectTypes::require(base.kind.get()).exist_offscreen.get() && !seen {
                    effect.stop_own();
                } else if effect.update(seconds, camera) && seen {
                    effect.draw(camera);
                }
                if base.stopped.get() || !effect.is_active() {
                    Self::unlist(&effect);
                }
            } else {
                Self::unlist(&effect);
            }
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.effect_shape"));
        let shape_files: Vec<String> = Self::with_shape_files(|files| {
            files.borrow().iter().map(|file| file.value()).collect()
        });
        census.integer(Some("effect_shape.file.count"), shape_files.len() as i64);
        for (file_index, file) in shape_files.iter().enumerate() {
            let _scope =
                CensusScope::new(census.clone(), &format!("effect_shape.file[{file_index}]"));
            census.text(Some(""), ClientCensus::data_path(Some(file)).as_deref());
        }
        ClientCensus::write_shape_map(census, "effect_shape", &ShapeMapBase::effects());
    }
    pub fn unlist(effect: &Rc<dyn Effect>) {
        let base = effect.effect_base();
        let listed = base.link.effect.borrow_mut().take();
        if listed.is_some() {
            Self::list(base.kind.get()).remove(Some(&base.link));
            effect.release();
        }
    }
    pub fn minimum_priority() -> f32 {
        EFFECT_SYSTEM_MINIMUM_PRIORITY.with(Cell::get)
    }
    pub fn set_minimum_priority(value: f32) {
        EFFECT_SYSTEM_MINIMUM_PRIORITY.with(|cell| cell.set(value));
    }
}

#[derive(Default)]
pub struct EffectSystemGenericEffectPerformanceOption {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
}

impl EffectSystemGenericEffectPerformanceOption {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsCallbackClassBase::new(
                Some("generic_effect_perf".to_string()),
                None,
            ),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for EffectSystemGenericEffectPerformanceOption {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        EffectSystem::set_minimum_priority(1.0 - value);
    }
}
