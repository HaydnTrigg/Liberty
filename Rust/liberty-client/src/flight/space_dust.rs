use crate::ClientConfig;
use crate::ConfigOption;
use crate::PerformanceOptionsCallbackClass;
use crate::PerformanceOptionsCallbackClassBase;
use crate::common::EffectArchetype;
use crate::flight::Effect;
use crate::flight::EffectType;
use crate::flight::ParticleEffectBase;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::CacheString;
use liberty_game::common::NicknameId;
use liberty_game::common::StringId;
use liberty_game::common::UniverseStarSystem;
use liberty_game::common::ZoneProperties;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SPACE_DUST_DETAIL: Cell<f32> = const { Cell::new(1.0) };
    static SPACE_DUST_SYSTEM_DUST: RefCell<CacheString> = RefCell::new(Default::default());
    static SPACE_DUST_ZONE_DUST: RefCell<CacheString> = RefCell::new(Default::default());
    static SPACE_DUST_SYSTEM_COUNT_HIGH: Cell<i32> = Cell::new(Default::default());
    static SPACE_DUST_SYSTEM_COUNT_LOW: Cell<i32> = Cell::new(Default::default());
    static SPACE_DUST_ZONE_COUNT: Cell<i32> = Cell::new(Default::default());
    static SPACE_DUST_FADING_COUNT: Cell<i32> = Cell::new(Default::default());
    static SPACE_DUST_SYSTEM_EFFECT: RefCell<Option<Rc<dyn Effect>>> = RefCell::new(Default::default());
    static SPACE_DUST_ZONE_EFFECT: RefCell<Option<Rc<dyn Effect>>> = RefCell::new(Default::default());
    static SPACE_DUST_FADING_EFFECT: RefCell<Option<Rc<dyn Effect>>> = RefCell::new(Default::default());
}

pub struct SpaceDust;

impl SpaceDust {
    pub fn detail() -> f32 {
        SPACE_DUST_DETAIL.with(Cell::get)
    }
    pub fn set_detail(value: f32) {
        SPACE_DUST_DETAIL.with(|cell| cell.set(value));
    }
    pub const DISTANCE: i32 = -60;
    pub fn with_system_dust<R>(f: impl FnOnce(&RefCell<CacheString>) -> R) -> R {
        SPACE_DUST_SYSTEM_DUST.with(f)
    }
    pub fn with_zone_dust<R>(f: impl FnOnce(&RefCell<CacheString>) -> R) -> R {
        SPACE_DUST_ZONE_DUST.with(f)
    }
    pub fn system_count_high() -> i32 {
        SPACE_DUST_SYSTEM_COUNT_HIGH.with(Cell::get)
    }
    pub fn set_system_count_high(value: i32) {
        SPACE_DUST_SYSTEM_COUNT_HIGH.with(|cell| cell.set(value));
    }
    pub fn system_count_low() -> i32 {
        SPACE_DUST_SYSTEM_COUNT_LOW.with(Cell::get)
    }
    pub fn set_system_count_low(value: i32) {
        SPACE_DUST_SYSTEM_COUNT_LOW.with(|cell| cell.set(value));
    }
    pub fn zone_count() -> i32 {
        SPACE_DUST_ZONE_COUNT.with(Cell::get)
    }
    pub fn set_zone_count(value: i32) {
        SPACE_DUST_ZONE_COUNT.with(|cell| cell.set(value));
    }
    pub fn fading_count() -> i32 {
        SPACE_DUST_FADING_COUNT.with(Cell::get)
    }
    pub fn set_fading_count(value: i32) {
        SPACE_DUST_FADING_COUNT.with(|cell| cell.set(value));
    }
    pub fn with_system_effect<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn Effect>>>) -> R) -> R {
        SPACE_DUST_SYSTEM_EFFECT.with(f)
    }
    pub fn with_zone_effect<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn Effect>>>) -> R) -> R {
        SPACE_DUST_ZONE_EFFECT.with(f)
    }
    pub fn with_fading_effect<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn Effect>>>) -> R) -> R {
        SPACE_DUST_FADING_EFFECT.with(f)
    }
    pub const DUST_NAME_TEXT_ID: StringId = StringId(1402);
    pub fn set_system(dust: CacheString) {
        Self::with_system_dust(|system_dust| *system_dust.borrow_mut() = dust);
        Self::set_system_count_high(80);
        Self::set_system_count_low(30);
        Self::with_zone_dust(|zone_dust| zone_dust.borrow_mut().clear());
        Self::set_zone_count(0);
        Self::set_fading_count(0);
    }
    fn release_system() {
        let mut effect = Self::with_system_effect(|effect| effect.borrow_mut().take());
        Self::release(&mut effect);
    }
    fn release_fading() {
        let mut effect = Self::with_fading_effect(|effect| effect.borrow_mut().take());
        Self::release(&mut effect);
    }
    pub fn shutdown() {
        Self::release_zone();
        Self::release_system();
        Self::with_system_dust(|system_dust| system_dust.borrow_mut().clear());
        Self::set_system_count_high(0);
    }
    pub fn update(system: Option<&Rc<dyn UniverseStarSystem>>, camera: &Rc<dyn IRenderCamera>) {
        if !ClientConfig::is_option_on(ConfigOption::Background) {
            Self::release_zone();
            Self::release_system();
            return;
        }

        let mut local = Transform::identity();
        local.translation = Vector::new(0.0, 0.0, Self::DISTANCE as f32);
        let world = Transform::new(camera.orientation(), camera.position()) * local;

        if Self::detail() > 0.75 {
            let mut dust = CacheString::new();
            let mut count = 0i32;
            let mut strength = 1.0f32;
            if let Some(zone) = system.and_then(|system| {
                system.find_zone_with_properties(world.translation, ZoneProperties::Spacedust)
            }) {
                if !zone.get_spacedust(&mut dust, &mut count) {
                    Log::warning("zone flagged as PROP_DUST_ZONE but has no dust");
                }
                if count == 0 {
                    count = 50;
                }
                strength = zone.get_immersion(world.translation);
            }

            if dust.value() != Self::with_zone_dust(|zone_dust| zone_dust.borrow().value()) {
                Self::with_zone_dust(|zone_dust| *zone_dust.borrow_mut() = dust.clone());
                Self::release_fading();
                let zone_effect = Self::with_zone_effect(|effect| effect.borrow_mut().take());
                Self::with_fading_effect(|effect| *effect.borrow_mut() = zone_effect);
                Self::set_fading_count(Self::zone_count());
                if !dust.value().is_empty() {
                    let mut effect = None;
                    Self::create(&mut effect, &dust);
                    Self::with_zone_effect(|zone_effect| *zone_effect.borrow_mut() = effect);
                }
            }

            Self::set_zone_count(count);
            let fading_effect = Self::with_fading_effect(|effect| effect.borrow().clone());
            if let Some(fading_effect) = fading_effect {
                let fading = Self::fading_count() as f32 * 0.002 * (1.0 - strength);
                if f64::from(fading) <= 1e-5 {
                    Self::release_fading();
                } else {
                    Self::show(&fading_effect, world, fading);
                }
            }

            let zone_effect = Self::with_zone_effect(|effect| effect.borrow().clone());
            if let Some(zone_effect) = zone_effect {
                Self::show(
                    &zone_effect,
                    world,
                    Self::zone_count() as f32 * 0.002 * strength,
                );
            }
        } else {
            Self::release_zone();
        }

        let system_effect = Self::with_system_effect(|effect| effect.borrow().clone());
        if let Some(system_effect) = system_effect {
            let detail = Self::detail();
            let strength = ((1.0 - f64::from(detail)) * f64::from(Self::system_count_low())
                + f64::from(Self::system_count_high() as f32 * detail))
                * 0.002;
            Self::show(&system_effect, world, strength as f32);
        } else {
            let system_dust = Self::with_system_dust(|system_dust| system_dust.borrow().clone());
            if !system_dust.value().is_empty() {
                let mut effect = None;
                Self::create(&mut effect, &system_dust);
                Self::with_system_effect(|system_effect| *system_effect.borrow_mut() = effect);
            }
        }
    }
    pub fn create(effect: &mut Option<Rc<dyn Effect>>, name: &CacheString) {
        let made = ParticleEffectBase::new_rc(EffectType::None);
        *effect = Some(made.clone());
        let archetype = EffectArchetype::find(NicknameId::create(Some(&name.value())));
        if archetype.is_some() {
            made.start_effect(archetype.as_ref());
        } else {
            Log::error(&format!(
                "no archetype found for effect named \"{}\" in space dust",
                name.value()
            ));
        }
    }
    pub fn release(effect: &mut Option<Rc<dyn Effect>>) {
        if let Some(effect) = effect.take() {
            effect.stop();
            effect.release();
        }
    }
    pub fn show(effect: &Rc<dyn Effect>, world: Transform, strength: f32) {
        effect.effect_base().transform.set(world);
        effect.set_strength(strength);
        effect.show();
    }
    pub fn release_zone() {
        Self::release_fading();
        let mut effect = Self::with_zone_effect(|effect| effect.borrow_mut().take());
        Self::release(&mut effect);
        Self::with_zone_dust(|zone_dust| zone_dust.borrow_mut().clear());
        Self::set_zone_count(0);
        Self::set_fading_count(0);
    }
}

#[derive(Default)]
pub struct SpaceDustSpaceDustDetailOption {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
}

impl SpaceDustSpaceDustDetailOption {
    pub fn new() -> Rc<Self> {
        let base =
            PerformanceOptionsCallbackClassBase::new(Some("space_dust_detail".to_string()), None);
        base.name_text_id.set(SpaceDust::DUST_NAME_TEXT_ID);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for SpaceDustSpaceDustDetailOption {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        SpaceDust::set_detail(value);
    }
}
