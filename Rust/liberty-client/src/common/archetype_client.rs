use crate::ClientConfig;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use crate::audio::ClientSoundManager;
use crate::common::EffectArchetype;
use crate::common::LodRanges;
use crate::common::MaterialHookups;
use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use crate::common::SoundClass;
use crate::common::SoundPersistence;
use liberty_audio::ArchetypeOptions;
use liberty_audio::SoundArchetypeRef;
use liberty_audio::SoundCone;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineArchetype;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_files::utf::UtfArchive;
use liberty_game::GameRandom;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeIClientObject;
use liberty_game::common::ArchetypeIClientObjectFactory;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::CacheString;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::IdString;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::NicknameId;
use liberty_game::common::UniqueCacheString;
use liberty_game::common::archetype_as_launcher;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::any::TypeId;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ARCHETYPE_CLIENT_FACTORY_INSTANCE: Rc<ArchetypeClientFactory> = ArchetypeClientFactory::new();
    static ARCHETYPE_CLIENT_INI_SOUND_NONE_ID: u32 = NicknameId::create(Some("NONE"));
    static ARCHETYPE_CLIENT_INI_SOUND_LOD_LEVEL: Cell<i32> = const { Cell::new(0) };
    static ARCHETYPE_CLIENT_INI_SOUND_SOUNDS: RefCell<BTreeMap<u32, Rc<ArchetypeClientIniSound>>> = const { RefCell::new(BTreeMap::new()) };
}

macro_rules! copy_cells {
    ($target:expr, $source:expr, [$($field:ident),* $(,)?]) => {
        $($target.$field.set($source.$field.get());)*
    };
}

macro_rules! downcast_first {
    ($value:expr, $target:ty, $($concrete:ty),+ $(,)?) => {{
        let value: Rc<dyn Any> = $value;
        $(
            let value = match value.downcast::<$concrete>() {
                Ok(concrete) => return Some(concrete as $target),
                Err(value) => value,
            };
        )+
        drop(value);
        None
    }};
}

macro_rules! cast_exact {
    ($value:expr, $target:expr, $($concrete:ty),+ $(,)?) => {
        $(
            if $target == TypeId::of::<Rc<$concrete>>() {
                return $value.downcast::<$concrete>().ok().map(|concrete| Box::new(concrete) as Box<dyn Any>);
            }
        )+
    };
}

macro_rules! client_object {
    ($class:ty { $($body:tt)* }) => {
        impl ArchetypeIClientObject for $class {
            fn add_reference(&self) {
                archetype_client_root_add_reference(self)
            }
            fn release(&self) {
                archetype_client_root_release(self)
            }
            fn read_lod(&self, ini: &mut IniReader) {
                archetype_client_root_read_lod(self, ini)
            }
            fn set_archetype(&self, archetype: Option<&Rc<dyn ArchetypeRoot>>) {
                archetype_client_root_set_archetype(self, archetype)
            }
            fn free_resources(&self) {
                archetype_client_root_free_resources(self)
            }
            $($body)*
        }
    };
}

fn copy_cell<T: Clone>(target: &RefCell<T>, source: &RefCell<T>) {
    let value = source.borrow().clone();
    *target.borrow_mut() = value;
}

fn id_value(ini: &IniReader) -> IdString {
    IdString::new_name(Some(&ini.value()))
}

fn id_string(ini: &IniReader) -> IdString {
    IdString::new_name(Some(&ini.get_string(0)))
}

fn unique_cache_string(ini: &IniReader) -> CacheString {
    CacheString {
        value: UniqueCacheString::new_text(Some(&ini.value())).value(),
    }
}

fn clone_hit_effects(
    effects: &RefCell<Vec<Rc<ArchetypeClientHitEffect>>>,
) -> Vec<Rc<ArchetypeClientHitEffect>> {
    effects
        .borrow()
        .iter()
        .map(|effect| ArchetypeClientHitEffect::duplicate(effect))
        .collect()
}

fn hit_effects(
    effects: &RefCell<Vec<Rc<ArchetypeClientHitEffect>>>,
) -> Vec<Rc<ArchetypeClientHitEffect>> {
    effects.borrow().clone()
}

fn acquire_effects(ids: &RefCell<Vec<u32>>, effects: &RefCell<Vec<Rc<EffectArchetype>>>) {
    let ids = ids.borrow().clone();
    for id in ids {
        if let Some(effect) = EffectArchetype::find(id) {
            effect.add_ref();
            effects.borrow_mut().push(effect);
        }
    }
}

fn release_effects(effects: &RefCell<Vec<Rc<EffectArchetype>>>) {
    let released = effects.take();
    for effect in released {
        effect.release();
    }
}

fn pick_effect(effects: &RefCell<Vec<Rc<EffectArchetype>>>) -> Option<Rc<EffectArchetype>> {
    let effects = effects.borrow();
    if effects.is_empty() {
        return None;
    }
    Some(effects[GameRandom::next(effects.len() as i32) as usize].clone())
}

pub fn archetype_client_as_root(object: Rc<dyn Any>) -> Option<Rc<dyn ArchetypeClientRoot>> {
    downcast_first!(
        object,
        Rc<dyn ArchetypeClientRoot>,
        ArchetypeClientRootBase,
        ArchetypeClientShip,
        ArchetypeClientSolar,
        ArchetypeClientProjectileBase,
        ArchetypeClientMunition,
        ArchetypeClientAsteroid,
        ArchetypeClientDynamicAsteroid,
        ArchetypeClientEngine,
        ArchetypeClientShieldGenerator,
        ArchetypeClientThruster,
        ArchetypeClientLauncherBase,
        ArchetypeClientGun,
        ArchetypeClientLight,
        ArchetypeClientTractor,
        ArchetypeClientAttachedEffect,
        ArchetypeClientInternalEffect,
        ArchetypeClientTradeLane,
        ArchetypeClientRepairDroid,
        ArchetypeClientShield,
    )
}

pub fn archetype_client_as_projectile(
    object: Rc<dyn Any>,
) -> Option<Rc<dyn ArchetypeClientProjectile>> {
    downcast_first!(
        object,
        Rc<dyn ArchetypeClientProjectile>,
        ArchetypeClientProjectileBase,
        ArchetypeClientMunition
    )
}

pub fn archetype_client_as_launcher(
    object: Rc<dyn Any>,
) -> Option<Rc<dyn ArchetypeClientLauncher>> {
    downcast_first!(
        object,
        Rc<dyn ArchetypeClientLauncher>,
        ArchetypeClientLauncherBase,
        ArchetypeClientGun
    )
}

fn cast_boxed(object: Rc<dyn Any>, target: TypeId) -> Option<Box<dyn Any>> {
    if target == TypeId::of::<Rc<dyn ArchetypeClientRoot>>() {
        return archetype_client_as_root(object).map(|object| Box::new(object) as Box<dyn Any>);
    }
    if target == TypeId::of::<Rc<dyn ArchetypeClientProjectile>>() {
        return archetype_client_as_projectile(object)
            .map(|object| Box::new(object) as Box<dyn Any>);
    }
    if target == TypeId::of::<Rc<dyn ArchetypeClientLauncher>>() {
        return archetype_client_as_launcher(object).map(|object| Box::new(object) as Box<dyn Any>);
    }
    cast_exact!(
        object,
        target,
        ArchetypeClientShip,
        ArchetypeClientSolar,
        ArchetypeClientMunition,
        ArchetypeClientAsteroid,
        ArchetypeClientDynamicAsteroid,
        ArchetypeClientEngine,
        ArchetypeClientShieldGenerator,
        ArchetypeClientThruster,
        ArchetypeClientGun,
        ArchetypeClientLight,
        ArchetypeClientTractor,
        ArchetypeClientAttachedEffect,
        ArchetypeClientInternalEffect,
        ArchetypeClientTradeLane,
        ArchetypeClientRepairDroid,
        ArchetypeClientShield,
    );
    None
}

pub struct ArchetypeClient;

impl ArchetypeClient {
    pub fn cast_object<TObject: ArchetypeClientRoot + ?Sized + 'static>(
        object: &Rc<dyn ArchetypeIClientObject>,
    ) -> Option<Rc<TObject>> {
        cast_boxed(object.clone(), TypeId::of::<Rc<TObject>>())
            .and_then(|object| object.downcast::<Rc<TObject>>().ok())
            .map(|object| *object)
    }
    fn require_same_class<TObject: ArchetypeClientRoot + ?Sized + 'static>(
        other: Option<&Rc<dyn ArchetypeIClientObject>>,
    ) -> Rc<TObject> {
        let other = other.unwrap_or_else(|| panic!("There is no client object of the same class."));
        Self::cast_object(other).unwrap_or_else(|| panic!("Specified cast is not valid."))
    }
    pub fn load_equipment(equipment: &Rc<EquipmentItemVector>) {
        let items = equipment.equip.borrow().clone();
        for item in items {
            if let Some(archetype) = Archetype::get_equipment(item.get_archetype_id())
                && !item.is_internal()
                && item.is_equipped()
            {
                archetype.required_client_object().load();
            }
        }
    }
    pub fn copy_archetype<T: ArchetypeClientRoot + ?Sized + 'static>(
        this_value: &Rc<T>,
        other: Option<&Rc<dyn ArchetypeIClientObject>>,
        copy_from: &mut dyn FnMut(&Rc<T>),
    ) {
        let source = Self::require_same_class::<T>(other);
        let base = this_value.archetype_client_root_base();
        let reference_count = base.ref_count.get();
        copy_from(&source);
        base.ref_count.set(reference_count);
        let lods = source.archetype_client_root_base().lods.borrow().clone();
        *base.lods.borrow_mut() = LodRanges::copy_list(lods.as_ref());
    }
    pub fn create_object(
        object: Rc<dyn ArchetypeIClientObject>,
    ) -> Option<Rc<dyn ArchetypeIClientObject>> {
        object.add_reference();
        Some(object)
    }
}

#[derive(Default)]
pub struct ArchetypeClientHitEffect {
    pub this: Weak<Self>,
    pub threshold: f32,
    pub effect_ids: RefCell<Vec<u32>>,
    pub effects: RefCell<Vec<Rc<EffectArchetype>>>,
}

impl ArchetypeClientHitEffect {
    pub fn new() -> Rc<Self> {
        Self::with_values(0.0, Vec::new(), Vec::new())
    }
    fn with_values(
        threshold: f32,
        effect_ids: Vec<u32>,
        effects: Vec<Rc<EffectArchetype>>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            threshold,
            effect_ids: RefCell::new(effect_ids),
            effects: RefCell::new(effects),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeClientHitEffect> {
        Self::with_values(
            self.threshold,
            self.effect_ids.borrow().clone(),
            self.effects.borrow().clone(),
        )
    }
    pub fn read_into(ini: &mut IniReader, effects: &mut Vec<Rc<ArchetypeClientHitEffect>>) {
        let threshold = ini.get_float(0);
        let mut effect_ids = Vec::new();
        let mut value_index = 1;
        while !ini.is_empty(value_index) {
            effect_ids.push(IdString::new_name(Some(&ini.get_string(value_index))).id);
            value_index += 1;
        }
        effects.push(Self::with_values(threshold, effect_ids, Vec::new()));
    }
    pub fn pick_for_hit(
        effects: &[Rc<ArchetypeClientHitEffect>],
        hit: f32,
    ) -> Option<Rc<EffectArchetype>> {
        for (hit_effect_index, effect) in effects.iter().enumerate() {
            if hit < effect.threshold {
                return if hit_effect_index != 0 {
                    effects[hit_effect_index - 1].pick()
                } else {
                    None
                };
            }
        }
        effects.last().and_then(|effect| effect.pick())
    }
    pub fn pick(&self) -> Option<Rc<EffectArchetype>> {
        pick_effect(&self.effects)
    }
    pub fn load(&self) {
        if !self.effects.borrow().is_empty() {
            self.unload();
        }
        acquire_effects(&self.effect_ids, &self.effects);
    }
    pub fn unload(&self) {
        release_effects(&self.effects);
    }
}

#[derive(Default)]
pub struct ArchetypeClientMaterialLibraryFile {
    pub this: Weak<Self>,
    pub file: UniqueCacheString,
    pub id: i32,
}

impl ArchetypeClientMaterialLibraryFile {
    pub fn new(file: UniqueCacheString, id: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            file,
            id,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeClientMaterialLibraryFile> {
        Self::new(self.file.clone(), self.id)
    }
}

#[derive(Default)]
pub struct ArchetypeClientRootBase {
    pub this: Weak<Self>,
    pub lods: RefCell<Option<Rc<LodRanges>>>,
    pub distance_render: Cell<f32>,
    pub lod_range: Cell<f32>,
    pub envmap_material: RefCell<CacheString>,
    owner: RefCell<Option<Rc<dyn ArchetypeRoot>>>,
    pub ref_count: Cell<i32>,
    pub material_libraries: RefCell<Vec<Rc<ArchetypeClientMaterialLibraryFile>>>,
    pub loaded_libraries: RefCell<Vec<Rc<ModelLibraries>>>,
    pub surface_hit_effects: RefCell<Vec<Rc<ArchetypeClientHitEffect>>>,
    pub materials_loaded: Cell<bool>,
    pub materials_active: Cell<bool>,
    pub materials_hooked_up: Cell<bool>,
    pub hit_effects_loaded: Cell<bool>,
    pub lods_applied: Cell<bool>,
}

impl ArchetypeClientRootBase {
    pub fn new() -> Self {
        Self {
            distance_render: Cell::new(-1.0),
            lod_range: Cell::new(-1.0),
            ..Default::default()
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Self::new()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ArchetypeClientRoot: Any + ArchetypeIClientObject {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase;
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot>;
    fn owner(&self) -> Rc<dyn ArchetypeRoot> {
        self.archetype_client_root_base()
            .owner
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The client object belongs to no archetype."))
    }
    fn copy_from(&self, other: &Rc<dyn ArchetypeClientRoot>) {
        let base = self.archetype_client_root_base();
        let source = other.archetype_client_root_base();
        copy_cell(&base.lods, &source.lods);
        copy_cells!(base, source, [distance_render, lod_range]);
        copy_cell(&base.envmap_material, &source.envmap_material);
        copy_cell(&base.owner, &source.owner);
        copy_cells!(base, source, [ref_count]);
        let libraries: Vec<Rc<ArchetypeClientMaterialLibraryFile>> = source
            .material_libraries
            .borrow()
            .iter()
            .map(|library| ArchetypeClientMaterialLibraryFile::duplicate(library))
            .collect();
        *base.material_libraries.borrow_mut() = libraries;
        copy_cell(&base.loaded_libraries, &source.loaded_libraries);
        let effects = clone_hit_effects(&source.surface_hit_effects);
        *base.surface_hit_effects.borrow_mut() = effects;
        copy_cells!(
            base,
            source,
            [
                materials_loaded,
                materials_active,
                materials_hooked_up,
                hit_effects_loaded,
                lods_applied
            ]
        );
    }
    fn delete(&self) {
        archetype_client_root_delete(self)
    }
    fn apply_lods(&self, source: Option<&Rc<LodRanges>>) {
        let base = self.archetype_client_root_base();
        if base.lods.borrow().is_none() {
            base.lod_range.set(-1.0);
        } else if self.owner().is_loaded() {
            self.apply_lods_to(self.owner().engine_archetype().as_ref(), source);
        }
    }
    fn apply_lods_to(
        &self,
        archetype: Option<&Rc<EngineArchetype>>,
        source: Option<&Rc<LodRanges>>,
    ) {
        let base = self.archetype_client_root_base();
        let lods = base.lods.borrow().clone();
        base.lod_range.set(match lods {
            None => -1.0,
            Some(lods) => LodRanges::apply_list(archetype, &lods, source),
        });
    }
    fn unload(&self) {
        archetype_client_root_unload(self)
    }
    fn load_materials(&self, preload: bool) -> bool {
        let base = self.archetype_client_root_base();
        if !base.materials_loaded.get() {
            base.materials_loaded.set(true);

            let references = base.material_libraries.borrow().clone();
            for reference in references {
                if let Some(library) =
                    ModelLibraryRegister::load(Some(&reference.file.value), !preload, reference.id)
                {
                    base.loaded_libraries.borrow_mut().push(library);
                }
            }

            let archetype_file = self
                .owner()
                .archetype_root_base()
                .archetype_file
                .borrow()
                .value();
            if let Some(library) = ModelLibraryRegister::load(Some(&archetype_file), !preload, -1) {
                base.loaded_libraries.borrow_mut().push(library);
            }

            if !preload {
                base.materials_active.set(true);
            }
        }
        true
    }
    fn init_materials(&self, preload: bool) {
        self.load_materials(preload);
    }
    fn activate(&self) {
        archetype_client_root_activate(self)
    }
    fn get_hit_effect(&self, hit: f32) -> Option<Rc<EffectArchetype>> {
        ArchetypeClientHitEffect::pick_for_hit(
            &self
                .archetype_client_root_base()
                .surface_hit_effects
                .borrow(),
            hit,
        )
    }
    fn load_hit_effects(&self) {
        archetype_client_root_load_hit_effects(self)
    }
    fn unload_hit_effects(&self) {
        archetype_client_root_unload_hit_effects(self)
    }
}

pub fn archetype_client_root_delete<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    *this.archetype_client_root_base().lods.borrow_mut() = None;
}

pub fn archetype_client_root_set_archetype<This: ArchetypeClientRoot + ?Sized>(
    this: &This,
    archetype: Option<&Rc<dyn ArchetypeRoot>>,
) {
    *this.archetype_client_root_base().owner.borrow_mut() = archetype.cloned();
}

pub fn archetype_client_root_copy<This: ArchetypeClientRoot + ?Sized>(
    this: &This,
    other: Option<&Rc<dyn ArchetypeIClientObject>>,
) {
    ArchetypeClient::copy_archetype(&this.archetype_client_root_rc(), other, &mut |source| {
        this.copy_from(source)
    });
}

pub fn archetype_client_root_add_reference<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    base.ref_count.set(base.ref_count.get() + 1);
}

pub fn archetype_client_root_release<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    base.ref_count.set(base.ref_count.get() - 1);
    if base.ref_count.get() == 0 {
        this.unload();
        this.delete();
    }
}

pub fn archetype_client_root_free_resources<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    this.unload();
}

pub fn archetype_client_root_unload<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    if base.materials_loaded.get() {
        let libraries = base.loaded_libraries.take();
        for library in libraries {
            ModelLibraryRegister::release(&mut Some(library));
        }

        base.materials_loaded.set(false);
        base.materials_active.set(false);
    }

    this.unload_hit_effects();
    base.materials_hooked_up.set(false);
    base.lods_applied.set(false);
}

pub fn archetype_client_root_read<This: ArchetypeClientRoot + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    let base = this.archetype_client_root_base();
    if ini.is_value("material_library") {
        let id = if !ini.is_empty(2) { ini.get_int(2) } else { -1 };
        base.material_libraries
            .borrow_mut()
            .push(ArchetypeClientMaterialLibraryFile::new(
                UniqueCacheString::new_text(Some(&ini.value())),
                id,
            ));
    } else if LodRanges::read_value(ini, &mut base.lods.borrow_mut()) {
    } else if ini.is_value("distance_render") {
        base.distance_render.set(ini.get_float(0));
    } else if ini.is_value("envmap_material") {
        *base.envmap_material.borrow_mut() = unique_cache_string(ini);
    } else if ini.is_value("surface_hit_effects") {
        ArchetypeClientHitEffect::read_into(ini, &mut base.surface_hit_effects.borrow_mut());
    } else {
        return false;
    }
    true
}

pub fn archetype_client_root_read_lod<This: ArchetypeClientRoot + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) {
    LodRanges::read_section(
        ini,
        &mut this.archetype_client_root_base().lods.borrow_mut(),
    );
}

pub fn archetype_client_root_redefine<This: ArchetypeClientRoot + ?Sized>(
    this: &This,
    other: Option<&Rc<dyn ArchetypeIClientObject>>,
) {
    let source = ArchetypeClient::require_same_class::<dyn ArchetypeClientRoot>(other);
    let base = this.archetype_client_root_base();
    let source = source.archetype_client_root_base();

    let lods = source.lods.borrow().clone();
    *base.lods.borrow_mut() = LodRanges::copy_list(lods.as_ref());
    base.distance_render.set(source.distance_render.get());
    this.apply_lods(None);
}

pub fn archetype_client_root_activate<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    if !base.materials_active.get() {
        base.materials_active.set(true);
        let libraries = base.loaded_libraries.borrow().clone();
        for library in &libraries {
            ModelLibraryRegister::activate(Some(library));
        }
    }

    if !base.materials_hooked_up.get() {
        base.materials_hooked_up.set(true);
        let owner = this.owner();
        if owner.is_loaded() {
            MaterialHookups::hook_up_archetype(owner.engine_archetype().as_ref());
        }
    }
}

pub fn archetype_client_root_load<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    if !base.materials_loaded.get() && this.load_materials(false) {
        this.activate();
    }

    if !base.hit_effects_loaded.get() {
        this.load_hit_effects();
    }

    if !base.lods_applied.get() {
        if this.owner().is_loaded() {
            this.apply_lods(None);
        }
        base.lods_applied.set(true);
    }
}

pub fn archetype_client_root_load_hit_effects<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    base.hit_effects_loaded.set(true);
    for effect in hit_effects(&base.surface_hit_effects) {
        effect.load();
    }
}

pub fn archetype_client_root_unload_hit_effects<This: ArchetypeClientRoot + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    if base.hit_effects_loaded.get() {
        for effect in hit_effects(&base.surface_hit_effects) {
            effect.unload();
        }
        base.hit_effects_loaded.set(false);
    }
}

impl ArchetypeClientRoot for ArchetypeClientRootBase {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        self
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientRootBase {
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_client_root_read(self, ini)
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other)
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_copy(self, other)
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientShip {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub bay_doors_open_sound: Cell<IdString>,
    pub bay_doors_close_sound: Cell<IdString>,
    pub cockpit: RefCell<CacheString>,
    pub pilot_mesh: Cell<IdString>,
    pub camera_offset_up: Cell<f32>,
    pub camera_offset_back: Cell<f32>,
    pub camera_angular_acceleration: Cell<f32>,
    pub camera_angular_slerp_multiplier: Cell<f32>,
    pub camera_horizontal_turn_angle: Cell<f32>,
    pub camera_vertical_turn_up_angle: Cell<f32>,
    pub camera_vertical_turn_down_angle: Cell<f32>,
    pub camera_turn_look_ahead_slerp_amount: Cell<f32>,
}

impl ArchetypeClientShip {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            camera_angular_acceleration: Cell::new(0.07),
            camera_angular_slerp_multiplier: Cell::new(0.04),
            camera_horizontal_turn_angle: Cell::new(0.2),
            camera_vertical_turn_up_angle: Cell::new(0.2),
            camera_vertical_turn_down_angle: Cell::new(0.2),
            camera_turn_look_ahead_slerp_amount: Cell::new(0.5),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_ship(&self, other: &Rc<ArchetypeClientShip>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(
            self,
            other,
            [
                bay_doors_open_sound,
                bay_doors_close_sound,
                pilot_mesh,
                camera_offset_up,
                camera_offset_back,
                camera_angular_acceleration,
                camera_angular_slerp_multiplier,
                camera_horizontal_turn_angle,
                camera_vertical_turn_up_angle,
                camera_vertical_turn_down_angle,
                camera_turn_look_ahead_slerp_amount
            ]
        );
        copy_cell(&self.cockpit, &other.cockpit);
    }
    pub fn read_turn_angle(ini: &mut IniReader) -> f32 {
        let mut angle = ini.get_float(0);
        angle = angle.clamp(0.0, 90.0);
        angle * MathConstants::DEGREES_TO_RADIANS
    }
}

impl ArchetypeClientRoot for ArchetypeClientShip {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientShip {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("bay_doors_open_snd") {
            self.bay_doors_open_sound.set(id_value(ini));
        } else if ini.is_value("bay_doors_close_snd") {
            self.bay_doors_close_sound.set(id_value(ini));
        } else if ini.is_value("cockpit") {
            *self.cockpit.borrow_mut() = unique_cache_string(ini);
        } else if ini.is_value("pilot_mesh") {
            self.pilot_mesh.set(id_value(ini));
        } else if ini.is_value("camera_offset") {
            self.camera_offset_up.set(ini.get_float(0));
            self.camera_offset_back.set(ini.get_float(1));
        } else if ini.is_value("camera_angular_slerp_multiplier") {
            self.camera_angular_slerp_multiplier.set(ini.get_float(0));
        } else if ini.is_value("camera_angular_acceleration") {
            self.camera_angular_acceleration.set(ini.get_float(0));
        } else if ini.is_value("camera_horizontal_turn_angle") {
            self.camera_horizontal_turn_angle.set(Self::read_turn_angle(ini));
        } else if ini.is_value("camera_vertical_turn_up_angle") {
            self.camera_vertical_turn_up_angle.set(Self::read_turn_angle(ini));
        } else if ini.is_value("camera_vertical_turn_down_angle") {
            self.camera_vertical_turn_down_angle.set(Self::read_turn_angle(ini));
        } else if ini.is_value("camera_turn_look_ahead_slerp_amount") {
            self.camera_turn_look_ahead_slerp_amount.set(ini.get_float(0));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientShip>(other);
        copy_cells!(self, source, [bay_doors_open_sound, bay_doors_close_sound, camera_angular_slerp_multiplier, camera_angular_acceleration, camera_horizontal_turn_angle, camera_vertical_turn_up_angle, camera_vertical_turn_down_angle, camera_turn_look_ahead_slerp_amount, camera_offset_up, camera_offset_back]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_ship(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientSolar {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub open_sound: Cell<IdString>,
    pub close_sound: Cell<IdString>,
    pub shape_name: RefCell<String>,
}

impl ArchetypeClientSolar {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            shape_name: RefCell::new("DEFAULT_TEXTURE".to_string()),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_solar(&self, other: &Rc<ArchetypeClientSolar>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(self, other, [open_sound, close_sound]);
        copy_cell(&self.shape_name, &other.shape_name);
    }
}

impl ArchetypeClientRoot for ArchetypeClientSolar {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientSolar {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("shape_name") {
            *self.shape_name.borrow_mut() = ini.value();
        } else if ini.is_value("open_sound") {
            self.open_sound.set(id_value(ini));
        } else if ini.is_value("close_sound") {
            self.close_sound.set(id_value(ini));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientSolar>(other);
        copy_cells!(self, source, [open_sound, close_sound]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_solar(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientProjectileBase {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub constant_effect_delay: Cell<f32>,
    pub constant_effect: Cell<IdString>,
    pub one_shot_sound: Cell<IdString>,
}

impl ArchetypeClientProjectileBase {
    pub fn new() -> Self {
        Self {
            base: ArchetypeClientRootBase::new(),
            ..Default::default()
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Self::new()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ArchetypeClientProjectile: ArchetypeClientRoot {
    fn archetype_client_projectile_base(&self) -> &ArchetypeClientProjectileBase;
    fn archetype_client_projectile_rc(&self) -> Rc<dyn ArchetypeClientProjectile>;
    fn copy_from_projectile(&self, other: &Rc<dyn ArchetypeClientProjectile>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        let base = self.archetype_client_projectile_base();
        let source = other.archetype_client_projectile_base();
        copy_cells!(
            base,
            source,
            [constant_effect_delay, constant_effect, one_shot_sound]
        );
    }
}

pub fn archetype_client_projectile_ead<This: ArchetypeClientProjectile + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    if archetype_client_root_read(this, ini) {
        return true;
    }

    let base = this.archetype_client_projectile_base();
    if ini.is_value("const_effect_delay") {
        base.constant_effect_delay.set(ini.get_float(0));
    } else if ini.is_value("const_effect") {
        base.constant_effect.set(id_value(ini));
    } else if ini.is_value("one_shot_sound") {
        base.one_shot_sound.set(id_value(ini));
    } else {
        return false;
    }
    true
}

pub fn archetype_client_projectile_edefine<This: ArchetypeClientProjectile + ?Sized>(
    this: &This,
    other: Option<&Rc<dyn ArchetypeIClientObject>>,
) {
    archetype_client_root_redefine(this, other);

    let source = ArchetypeClient::require_same_class::<dyn ArchetypeClientProjectile>(other);
    let base = this.archetype_client_projectile_base();
    let source = source.archetype_client_projectile_base();
    copy_cells!(base, source, [constant_effect_delay, constant_effect]);
}

pub fn archetype_client_projectile_copy<This: ArchetypeClientProjectile + ?Sized>(
    this: &This,
    other: Option<&Rc<dyn ArchetypeIClientObject>>,
) {
    ArchetypeClient::copy_archetype(
        &this.archetype_client_projectile_rc(),
        other,
        &mut |source| this.copy_from_projectile(source),
    );
}

impl ArchetypeClientRoot for ArchetypeClientProjectileBase {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

impl ArchetypeClientProjectile for ArchetypeClientProjectileBase {
    fn archetype_client_projectile_base(&self) -> &ArchetypeClientProjectileBase {
        self
    }
    fn archetype_client_projectile_rc(&self) -> Rc<dyn ArchetypeClientProjectile> {
        self.rc()
    }
}

client_object!(ArchetypeClientProjectileBase {
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_client_projectile_ead(self, ini)
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_projectile_edefine(self, other)
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_projectile_copy(self, other)
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientMunition {
    pub this: Weak<Self>,
    pub base: ArchetypeClientProjectileBase,
    pub hardpoint_trail_parent: RefCell<CacheString>,
    pub hit_effect_ids: RefCell<Vec<u32>>,
    pub hit_effects: RefCell<Vec<Rc<EffectArchetype>>>,
}

impl ArchetypeClientMunition {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientProjectileBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_munition(&self, other: &Rc<ArchetypeClientMunition>) {
        self.copy_from_projectile(&(other.clone() as Rc<dyn ArchetypeClientProjectile>));
        copy_cell(&self.hardpoint_trail_parent, &other.hardpoint_trail_parent);
        copy_cell(&self.hit_effect_ids, &other.hit_effect_ids);
        copy_cell(&self.hit_effects, &other.hit_effects);
    }
    pub fn load_munition_hit_effects(&self) {
        if !self.hit_effects.borrow().is_empty() {
            self.unload_munition_hit_effects();
        }
        acquire_effects(&self.hit_effect_ids, &self.hit_effects);
    }
    pub fn unload_munition_hit_effects(&self) {
        release_effects(&self.hit_effects);
    }
    pub fn get_hit_effect_default(&self) -> Option<Rc<EffectArchetype>> {
        pick_effect(&self.hit_effects)
    }
}

impl ArchetypeClientRoot for ArchetypeClientMunition {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
    fn unload(&self) {
        self.unload_munition_hit_effects();
        archetype_client_root_unload(self);
    }
}

impl ArchetypeClientProjectile for ArchetypeClientMunition {
    fn archetype_client_projectile_base(&self) -> &ArchetypeClientProjectileBase {
        &self.base
    }
    fn archetype_client_projectile_rc(&self) -> Rc<dyn ArchetypeClientProjectile> {
        self.rc()
    }
}

client_object!(ArchetypeClientMunition {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_projectile_ead(self, ini) {
            return true;
        }

        if ini.is_value("munition_hit_effect") {
            self.hit_effect_ids.borrow_mut().push(id_value(ini).id);
        } else if ini.is_value("HP_trail_parent") {
            *self.hardpoint_trail_parent.borrow_mut() = CacheString::new_text(Some(&ini.value()));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_projectile_edefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientMunition>(other);
        copy_cell(&self.hardpoint_trail_parent, &source.hardpoint_trail_parent);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_munition(source));
    }
    fn load(&self) {
        let loaded = self.base.base.materials_loaded.get() && self.base.base.hit_effects_loaded.get();
        archetype_client_root_load(self);
        if !loaded {
            self.load_munition_hit_effects();
        }
    }
});

#[derive(Default)]
pub struct ArchetypeClientAsteroid {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
}

impl ArchetypeClientAsteroid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeClientRoot for ArchetypeClientAsteroid {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientAsteroid {
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_client_root_read(self, ini)
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other)
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from(&(source.clone() as Rc<dyn ArchetypeClientRoot>)));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientDynamicAsteroid {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub particle_effect: Cell<IdString>,
    pub has_particle_effect: Cell<bool>,
}

impl ArchetypeClientDynamicAsteroid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_dynamic_asteroid(&self, other: &Rc<ArchetypeClientDynamicAsteroid>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(self, other, [particle_effect, has_particle_effect]);
    }
}

impl ArchetypeClientRoot for ArchetypeClientDynamicAsteroid {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientDynamicAsteroid {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("particle_effect") {
            self.particle_effect.set(id_value(ini));
            self.has_particle_effect.set(true);
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other)
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_dynamic_asteroid(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientEngine {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub inside_sound_cone: Cell<u32>,
    pub outside_sound_cone: Cell<u32>,
    pub outside_cone_attenuation: Cell<f32>,
    pub rumble_sound: Cell<IdString>,
    pub rumble_pitch_min: Cell<i32>,
    pub rumble_pitch_max: Cell<i32>,
    pub rumble_attenuation_min: Cell<i32>,
    pub rumble_attenuation_max: Cell<i32>,
    pub character_start_sound: Cell<IdString>,
    pub character_loop_sound: Cell<IdString>,
    pub character_pitch_min: Cell<i32>,
    pub character_pitch_max: Cell<i32>,
    pub engine_kill_sound: Cell<IdString>,
    pub cruise_start_sound: Cell<IdString>,
    pub cruise_loop_sound: Cell<IdString>,
    pub cruise_stop_sound: Cell<IdString>,
    pub cruise_disrupt_sound: Cell<IdString>,
    pub cruise_backfire_sound: Cell<IdString>,
    pub flame_effect: Cell<IdString>,
    pub trail_effect: Cell<IdString>,
    pub trail_effect_player: Cell<IdString>,
    pub cruise_disrupt_effect: Cell<IdString>,
}

impl ArchetypeClientEngine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            outside_sound_cone: Cell::new(SoundCone::FULL_ANGLE),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_engine(&self, other: &Rc<ArchetypeClientEngine>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(
            self,
            other,
            [
                inside_sound_cone,
                outside_sound_cone,
                outside_cone_attenuation,
                rumble_sound,
                rumble_pitch_min,
                rumble_pitch_max,
                rumble_attenuation_min,
                rumble_attenuation_max,
                character_start_sound,
                character_loop_sound,
                character_pitch_min,
                character_pitch_max,
                engine_kill_sound,
                cruise_start_sound,
                cruise_loop_sound,
                cruise_stop_sound,
                cruise_disrupt_sound,
                cruise_backfire_sound,
                flame_effect,
                trail_effect,
                trail_effect_player,
                cruise_disrupt_effect
            ]
        );
    }
    pub fn read_range(ini: &mut IniReader, low: &mut i32, high: &mut i32) {
        *low = ini.get_int(0);
        *high = ini.get_int(1);
        if *low > *high {
            *high = *low;
        }
    }
}

impl ArchetypeClientRoot for ArchetypeClientEngine {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientEngine {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("flame_effect") {
            self.flame_effect.set(id_string(ini));
        } else if ini.is_value("trail_effect") {
            self.trail_effect.set(id_string(ini));
        } else if ini.is_value("trail_effect_player") {
            self.trail_effect_player.set(id_string(ini));
        } else if ini.is_value("cruise_disrupt_effect") {
            self.cruise_disrupt_effect.set(id_string(ini));
        } else if ini.is_value("inside_sound_cone") {
            self.inside_sound_cone.set(ini.get_int(0) as u32);
        } else if ini.is_value("outside_sound_cone") {
            self.outside_sound_cone.set(ini.get_int(0) as u32);
        } else if ini.is_value("outside_cone_attenuation") {
            self.outside_cone_attenuation.set(ini.get_float(0));
        } else if ini.is_value("rumble_sound") {
            self.rumble_sound.set(id_value(ini));
        } else if ini.is_value("rumble_pitch_range") {
            let (mut low, mut high) = (0, 0);
            Self::read_range(ini, &mut low, &mut high);
            self.rumble_pitch_min.set(low);
            self.rumble_pitch_max.set(high);
        } else if ini.is_value("rumble_atten_range") {
            let (mut low, mut high) = (0, 0);
            Self::read_range(ini, &mut low, &mut high);
            self.rumble_attenuation_min.set(low);
            self.rumble_attenuation_max.set(high);
        } else if ini.is_value("character_start_sound") {
            self.character_start_sound.set(id_value(ini));
        } else if ini.is_value("character_loop_sound") {
            self.character_loop_sound.set(id_value(ini));
        } else if ini.is_value("character_pitch_range") {
            let (mut low, mut high) = (0, 0);
            Self::read_range(ini, &mut low, &mut high);
            self.character_pitch_min.set(low);
            self.character_pitch_max.set(high);
        } else if ini.is_value("cruise_start_sound") {
            self.cruise_start_sound.set(id_value(ini));
        } else if ini.is_value("cruise_loop_sound") {
            self.cruise_loop_sound.set(id_value(ini));
        } else if ini.is_value("cruise_stop_sound") {
            self.cruise_stop_sound.set(id_value(ini));
        } else if ini.is_value("cruise_disrupt_sound") {
            self.cruise_disrupt_sound.set(id_value(ini));
        } else if ini.is_value("cruise_backfire_sound") {
            self.cruise_backfire_sound.set(id_value(ini));
        } else if ini.is_value("engine_kill_sound") {
            self.engine_kill_sound.set(id_value(ini));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientEngine>(other);
        copy_cells!(self, source, [rumble_pitch_min, rumble_pitch_max, rumble_attenuation_min, rumble_attenuation_max, character_pitch_min, character_pitch_max]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_engine(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientShieldGenerator {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub shield_collapse_particle: Cell<IdString>,
    pub shield_collapse_sound: Cell<IdString>,
    pub shield_rebuilt_sound: Cell<IdString>,
    pub shield_hit_effects: RefCell<Vec<Rc<ArchetypeClientHitEffect>>>,
}

impl ArchetypeClientShieldGenerator {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_shield_generator(&self, other: &Rc<ArchetypeClientShieldGenerator>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(
            self,
            other,
            [
                shield_collapse_particle,
                shield_collapse_sound,
                shield_rebuilt_sound
            ]
        );
        let effects = clone_hit_effects(&other.shield_hit_effects);
        *self.shield_hit_effects.borrow_mut() = effects;
    }
    pub fn get_hit_effect_f32(&self, hit: f32) -> Option<Rc<EffectArchetype>> {
        ArchetypeClientHitEffect::pick_for_hit(&self.shield_hit_effects.borrow(), hit)
    }
}

impl ArchetypeClientRoot for ArchetypeClientShieldGenerator {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
    fn load_hit_effects(&self) {
        archetype_client_root_load_hit_effects(self);
        for effect in hit_effects(&self.shield_hit_effects) {
            effect.load();
        }
    }
    fn unload_hit_effects(&self) {
        archetype_client_root_unload_hit_effects(self);
        for effect in hit_effects(&self.shield_hit_effects) {
            effect.unload();
        }
    }
}

client_object!(ArchetypeClientShieldGenerator {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("shield_collapse_particle") {
            self.shield_collapse_particle.set(id_value(ini));
        } else if ini.is_value("shield_collapse_sound") {
            self.shield_collapse_sound.set(id_value(ini));
        } else if ini.is_value("shield_rebuilt_sound") {
            self.shield_rebuilt_sound.set(id_value(ini));
        } else if ini.is_value("shield_hit_effects") {
            ArchetypeClientHitEffect::read_into(ini, &mut self.shield_hit_effects.borrow_mut());
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientShieldGenerator>(other);
        copy_cells!(self, source, [shield_collapse_particle]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_shield_generator(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientThruster {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub particles: Cell<IdString>,
    pub hardpoint_particles: RefCell<CacheString>,
}

impl ArchetypeClientThruster {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_thruster(&self, other: &Rc<ArchetypeClientThruster>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(self, other, [particles]);
        copy_cell(&self.hardpoint_particles, &other.hardpoint_particles);
    }
}

impl ArchetypeClientRoot for ArchetypeClientThruster {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientThruster {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("particles") {
            self.particles.set(id_value(ini));
        } else if ini.is_value("hp_particles") {
            *self.hardpoint_particles.borrow_mut() = CacheString::new_text(Some(&ini.value()));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientThruster>(other);
        copy_cells!(self, source, [particles]);
        copy_cell(&self.hardpoint_particles, &source.hardpoint_particles);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_thruster(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientLauncherBase {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub flash_particle_name: Cell<IdString>,
    pub flash_radius: Cell<f32>,
    pub light_animation: RefCell<String>,
    pub dry_fire_sound: Cell<IdString>,
}

impl ArchetypeClientLauncherBase {
    pub fn new() -> Self {
        Self {
            base: ArchetypeClientRootBase::new(),
            flash_radius: Cell::new(4.0),
            ..Default::default()
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Self::new()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ArchetypeClientLauncher: ArchetypeClientRoot {
    fn archetype_client_launcher_base(&self) -> &ArchetypeClientLauncherBase;
    fn archetype_client_launcher_rc(&self) -> Rc<dyn ArchetypeClientLauncher>;
    fn copy_from_launcher(&self, other: &Rc<dyn ArchetypeClientLauncher>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        let base = self.archetype_client_launcher_base();
        let source = other.archetype_client_launcher_base();
        copy_cells!(
            base,
            source,
            [flash_particle_name, flash_radius, dry_fire_sound]
        );
        copy_cell(&base.light_animation, &source.light_animation);
    }
}

pub fn archetype_client_launcher_load<This: ArchetypeClientLauncher + ?Sized>(this: &This) {
    let base = this.archetype_client_root_base();
    let loaded = base.materials_loaded.get() && base.hit_effects_loaded.get();
    archetype_client_root_load(this);
    if !loaded {
        let launcher = archetype_as_launcher(&this.owner())
            .unwrap_or_else(|| panic!("Specified cast is not valid."));
        let projectile = launcher
            .archetype_launcher_base()
            .projectile_archetype
            .get();
        if !projectile.is_empty()
            && let Some(archetype) = Archetype::get_equipment(ArchetypeId::new(projectile.get_id()))
        {
            archetype.required_client_object().load();
        }
    }
}

pub fn archetype_client_launcher_ead<This: ArchetypeClientLauncher + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    if archetype_client_root_read(this, ini) {
        return true;
    }

    let base = this.archetype_client_launcher_base();
    if ini.is_value("flash_radius") {
        base.flash_radius.set(ini.get_float(0));
    } else if ini.is_value("light_anim") {
        *base.light_animation.borrow_mut() = ini.value();
    } else if ini.is_value("flash_particle_name") {
        base.flash_particle_name.set(id_value(ini));
    } else if ini.is_value("dry_fire_sound") {
        base.dry_fire_sound.set(id_value(ini));
    } else {
        return false;
    }
    true
}

pub fn archetype_client_launcher_edefine<This: ArchetypeClientLauncher + ?Sized>(
    this: &This,
    other: Option<&Rc<dyn ArchetypeIClientObject>>,
) {
    archetype_client_root_redefine(this, other);

    let source = ArchetypeClient::require_same_class::<dyn ArchetypeClientLauncher>(other);
    let base = this.archetype_client_launcher_base();
    let source = source.archetype_client_launcher_base();
    copy_cells!(base, source, [flash_radius, flash_particle_name]);
    copy_cell(&base.light_animation, &source.light_animation);
}

pub fn archetype_client_launcher_copy<This: ArchetypeClientLauncher + ?Sized>(
    this: &This,
    other: Option<&Rc<dyn ArchetypeIClientObject>>,
) {
    ArchetypeClient::copy_archetype(&this.archetype_client_launcher_rc(), other, &mut |source| {
        this.copy_from_launcher(source)
    });
}

impl ArchetypeClientRoot for ArchetypeClientLauncherBase {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

impl ArchetypeClientLauncher for ArchetypeClientLauncherBase {
    fn archetype_client_launcher_base(&self) -> &ArchetypeClientLauncherBase {
        self
    }
    fn archetype_client_launcher_rc(&self) -> Rc<dyn ArchetypeClientLauncher> {
        self.rc()
    }
}

client_object!(ArchetypeClientLauncherBase {
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_client_launcher_ead(self, ini)
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_launcher_edefine(self, other)
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_launcher_copy(self, other)
    }
    fn load(&self) {
        archetype_client_launcher_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientGun {
    pub this: Weak<Self>,
    pub base: ArchetypeClientLauncherBase,
    pub turret_sound: Cell<IdString>,
}

impl ArchetypeClientGun {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientLauncherBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_gun(&self, other: &Rc<ArchetypeClientGun>) {
        self.copy_from_launcher(&(other.clone() as Rc<dyn ArchetypeClientLauncher>));
        copy_cells!(self, other, [turret_sound]);
    }
}

impl ArchetypeClientRoot for ArchetypeClientGun {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

impl ArchetypeClientLauncher for ArchetypeClientGun {
    fn archetype_client_launcher_base(&self) -> &ArchetypeClientLauncherBase {
        &self.base
    }
    fn archetype_client_launcher_rc(&self) -> Rc<dyn ArchetypeClientLauncher> {
        self.rc()
    }
}

client_object!(ArchetypeClientGun {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_launcher_ead(self, ini) {
            return true;
        }

        if ini.is_value("turret_sound") {
            self.turret_sound.set(id_value(ini));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_launcher_edefine(self, other)
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_gun(source));
    }
    fn load(&self) {
        archetype_client_launcher_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientLight {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub color: Cell<Vector>,
    pub glow_color: Cell<Vector>,
    pub min_color: Cell<Vector>,
    pub bulb_size: Cell<f32>,
    pub glow_size: Cell<f32>,
    pub average_delay: Cell<f32>,
    pub blink_duration: Cell<f32>,
    pub intensity: Cell<f32>,
    pub flare_cone_min: Cell<f32>,
    pub flare_cone_max: Cell<f32>,
    pub lightsource_cone: Cell<f32>,
}

impl ArchetypeClientLight {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            bulb_size: Cell::new(1.0),
            glow_size: Cell::new(1.0),
            blink_duration: Cell::new(0.3),
            flare_cone_min: Cell::new(-1.0),
            flare_cone_max: Cell::new(-1.0),
            lightsource_cone: Cell::new(180.0),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_light(&self, other: &Rc<ArchetypeClientLight>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(
            self,
            other,
            [
                color,
                glow_color,
                min_color,
                bulb_size,
                glow_size,
                average_delay,
                blink_duration,
                intensity,
                flare_cone_min,
                flare_cone_max,
                lightsource_cone
            ]
        );
    }
}

impl ArchetypeClientRoot for ArchetypeClientLight {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientLight {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("color") {
            self.color.set(ini.get_vector() / 255.0);
            let glow_color = self.glow_color.get();
            if glow_color.x == 0.0 && glow_color.y == 0.0 && glow_color.z == 0.0 {
                self.glow_color.set(self.color.get());
            }
        } else if ini.is_value("glow_color") {
            self.glow_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("min_color") {
            self.min_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("avg_delay") {
            self.average_delay.set(ini.get_float(0));
        } else if ini.is_value("intensity") {
            self.intensity.set(ini.get_float(0));
        } else if ini.is_value("bulb_size") {
            self.bulb_size.set(ini.get_float(0));
        } else if ini.is_value("glow_size") {
            self.glow_size.set(ini.get_float(0));
        } else if ini.is_value("blink_duration") {
            self.blink_duration.set(ini.get_float(0));
        } else if ini.is_value("flare_cone") {
            let inner = ini.get_float(0);
            let outer = ini.get_float(1);
            self.flare_cone_min.set(f64::from(outer * MathConstants::DEGREES_TO_RADIANS).cos() as f32);
            self.flare_cone_max.set(f64::from(inner * MathConstants::DEGREES_TO_RADIANS).cos() as f32);
        } else if ini.is_value("lightsource_cone") {
            self.lightsource_cone.set(ini.get_float(0));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientLight>(other);
        copy_cells!(self, source, [color, glow_color, min_color, bulb_size, glow_size, average_delay, blink_duration, intensity, flare_cone_min, flare_cone_max, lightsource_cone]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_light(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientTractor {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub color: RefCell<Vec<u8>>,
    pub operating_effect: Cell<IdString>,
    pub tractor_complete_sound: Cell<IdString>,
}

impl ArchetypeClientTractor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            color: RefCell::new(vec![255; 3]),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_tractor(&self, other: &Rc<ArchetypeClientTractor>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(self, other, [operating_effect, tractor_complete_sound]);
        copy_cell(&self.color, &other.color);
    }
}

impl ArchetypeClientRoot for ArchetypeClientTractor {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientTractor {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("color") {
            for component in 0..3 {
                self.color.borrow_mut()[component] = FloatConversion::float_to_int(ini.get_float(component as u32)) as u8;
            }
        } else if ini.is_value("operating_effect") {
            self.operating_effect.set(id_value(ini));
        } else if ini.is_value("tractor_complete_snd") {
            self.tractor_complete_sound.set(id_value(ini));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientTractor>(other);
        copy_cell(&self.color, &source.color);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_tractor(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientAttachedEffect {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub particles: Cell<IdString>,
    pub use_throttle: Cell<bool>,
}

impl ArchetypeClientAttachedEffect {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_attached_effect(&self, other: &Rc<ArchetypeClientAttachedEffect>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(self, other, [particles, use_throttle]);
    }
}

impl ArchetypeClientRoot for ArchetypeClientAttachedEffect {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientAttachedEffect {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("particles") {
            self.particles.set(id_value(ini));
        } else if ini.is_value("use_throttle") {
            self.use_throttle.set(ini.get_bool(0));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientAttachedEffect>(other);
        copy_cells!(self, source, [particles, use_throttle]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_attached_effect(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientInternalEffect {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub use_sound: Cell<IdString>,
}

impl ArchetypeClientInternalEffect {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_internal_effect(&self, other: &Rc<ArchetypeClientInternalEffect>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(self, other, [use_sound]);
    }
}

impl ArchetypeClientRoot for ArchetypeClientInternalEffect {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientInternalEffect {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("use_sound") {
            self.use_sound.set(id_value(ini));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientInternalEffect>(other);
        copy_cells!(self, source, [use_sound]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_internal_effect(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

type TradeLaneField<T> = fn(&ArchetypeClientTradeLane) -> &Cell<T>;

#[derive(Default)]
pub struct ArchetypeClientTradeLane {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub player_enter: Cell<IdString>,
    pub player_travel: Cell<IdString>,
    pub player_splash: Cell<IdString>,
    pub player_exit: Cell<IdString>,
    pub player_disrupt: Cell<IdString>,
    pub ship_enter: Cell<IdString>,
    pub ship_travel: Cell<IdString>,
    pub ship_splash: Cell<IdString>,
    pub ship_exit: Cell<IdString>,
    pub ship_disrupt: Cell<IdString>,
    pub ring_active: Cell<IdString>,
    pub ring_shield: Cell<IdString>,
    pub ring_tube: Cell<IdString>,
    pub seconds_before_enter: Cell<f32>,
    pub seconds_before_exit: Cell<f32>,
    pub seconds_before_splash: Cell<f32>,
    pub activation_start: Cell<f32>,
    pub activation_end: Cell<f32>,
    pub spin_acceleration: Cell<f32>,
    pub spin_max: Cell<f32>,
    pub effect_references: Cell<i32>,
    pub effects: RefCell<Vec<Option<Rc<EffectArchetype>>>>,
}

impl ArchetypeClientTradeLane {
    const EFFECT_COUNT: usize = 5;
    const READ_EFFECT_KEYS: [(&'static str, TradeLaneField<IdString>); 13] = [
        ("tl_player_enter", |lane| &lane.player_enter),
        ("tl_player_travel", |lane| &lane.player_travel),
        ("tl_player_splash", |lane| &lane.player_splash),
        ("tl_player_exit", |lane| &lane.player_exit),
        ("tl_player_disrupt", |lane| &lane.player_disrupt),
        ("tl_ship_enter", |lane| &lane.ship_enter),
        ("tl_ship_travel", |lane| &lane.ship_travel),
        ("tl_ship_splash", |lane| &lane.ship_splash),
        ("tl_ship_exit", |lane| &lane.ship_exit),
        ("tl_ship_disrupt", |lane| &lane.ship_disrupt),
        ("tl_ring_active", |lane| &lane.ring_active),
        ("tl_ring_shield", |lane| &lane.ring_shield),
        ("tl_ring_tube", |lane| &lane.ring_tube),
    ];
    const READ_IGNORED_KEYS: [&'static str; 3] = [
        "tl_ring_active_start",
        "tl_ring_active_loop",
        "tl_ring_active_end",
    ];
    const READ_FLOAT_KEYS: [(&'static str, TradeLaneField<f32>); 7] = [
        ("secs_before_enter", |lane| &lane.seconds_before_enter),
        ("secs_before_exit", |lane| &lane.seconds_before_exit),
        ("secs_before_splash", |lane| &lane.seconds_before_splash),
        ("activation_start", |lane| &lane.activation_start),
        ("activation_end", |lane| &lane.activation_end),
        ("spin_max", |lane| &lane.spin_max),
        ("spin_accel", |lane| &lane.spin_acceleration),
    ];
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            seconds_before_enter: Cell::new(1.0),
            seconds_before_exit: Cell::new(1.0),
            seconds_before_splash: Cell::new(1.0),
            activation_start: Cell::new(600.0),
            activation_end: Cell::new(300.0),
            spin_acceleration: Cell::new(25.0),
            spin_max: Cell::new(50.0),
            effects: RefCell::new(vec![None; Self::EFFECT_COUNT]),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_trade_lane(&self, other: &Rc<ArchetypeClientTradeLane>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(
            self,
            other,
            [
                player_enter,
                player_travel,
                player_splash,
                player_exit,
                player_disrupt,
                ship_enter,
                ship_travel,
                ship_splash,
                ship_exit,
                ship_disrupt,
                ring_active,
                ring_shield,
                ring_tube,
                seconds_before_enter,
                seconds_before_exit,
                seconds_before_splash,
                activation_start,
                activation_end,
                spin_acceleration,
                spin_max,
                effect_references
            ]
        );
        copy_cell(&self.effects, &other.effects);
    }
    pub fn load_effects(&self) {
        if self.effect_references.get() == 0 {
            let player = [
                &self.player_enter,
                &self.player_travel,
                &self.player_splash,
                &self.player_exit,
                &self.player_disrupt,
            ];
            let ship = [
                &self.ship_enter,
                &self.ship_travel,
                &self.ship_splash,
                &self.ship_exit,
                &self.ship_disrupt,
            ];
            for effect_index in 0..Self::EFFECT_COUNT {
                let effect = EffectArchetype::find(player[effect_index].get().id)
                    .or_else(|| EffectArchetype::find(ship[effect_index].get().id));
                self.effects.borrow_mut()[effect_index] = effect.clone();
                if let Some(effect) = effect {
                    effect.add_ref();
                }
            }
        }
        self.effect_references.set(self.effect_references.get() + 1);
    }
    pub fn unload_effects(&self) {
        self.effect_references.set(self.effect_references.get() - 1);
        if self.effect_references.get() == 0 {
            for effect_index in 0..Self::EFFECT_COUNT {
                let effect = self.effects.borrow_mut()[effect_index].take();
                if let Some(effect) = effect {
                    effect.release();
                }
            }
        }
    }
}

impl ArchetypeClientRoot for ArchetypeClientTradeLane {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientTradeLane {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        for (name, member) in Self::READ_EFFECT_KEYS {
            if ini.is_value(name) {
                member(self).set(id_value(ini));
                return true;
            }
        }
        for (name, member) in Self::READ_FLOAT_KEYS {
            if ini.is_value(name) {
                member(self).set(ini.get_float(0));
                return true;
            }
        }
        Self::READ_IGNORED_KEYS.into_iter().any(|name| ini.is_value(name))
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        let source = ArchetypeClient::require_same_class::<ArchetypeClientTradeLane>(other);
        archetype_client_root_redefine(self, other);

        fn take(value: &Cell<f32>, other_value: f32, name: &str) {
            if other_value != value.get() {
                Log::warning(&format!("{:.6}: '{name}' changed to {other_value:.6}.", value.get()));
                value.set(other_value);
            }
        }
        take(&self.spin_max, source.spin_max.get(), "spin_max");
        take(&self.spin_acceleration, source.spin_acceleration.get(), "spin_accel");
        take(&self.seconds_before_enter, source.seconds_before_enter.get(), "secs_before_enter");
        take(&self.seconds_before_splash, source.seconds_before_splash.get(), "secs_before_splash");
        take(&self.seconds_before_exit, source.seconds_before_exit.get(), "secs_before_exit");
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_trade_lane(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientRepairDroid {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
    pub active_effect: Cell<IdString>,
}

impl ArchetypeClientRepairDroid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_repair_droid(&self, other: &Rc<ArchetypeClientRepairDroid>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeClientRoot>));
        copy_cells!(self, other, [active_effect]);
    }
}

impl ArchetypeClientRoot for ArchetypeClientRepairDroid {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
}

client_object!(ArchetypeClientRepairDroid {
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_client_root_read(self, ini) {
            return true;
        }

        if ini.is_value("active_effect") {
            self.active_effect.set(id_value(ini));
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other);

        let source = ArchetypeClient::require_same_class::<ArchetypeClientRepairDroid>(other);
        copy_cells!(self, source, [active_effect]);
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        ArchetypeClient::copy_archetype(&self.rc(), other, &mut |source| self.copy_from_repair_droid(source));
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientShield {
    pub this: Weak<Self>,
    pub base: ArchetypeClientRootBase,
}

impl ArchetypeClientShield {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientRootBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeClientRoot for ArchetypeClientShield {
    fn archetype_client_root_base(&self) -> &ArchetypeClientRootBase {
        &self.base
    }
    fn archetype_client_root_rc(&self) -> Rc<dyn ArchetypeClientRoot> {
        self.rc()
    }
    fn activate(&self) {}
}

client_object!(ArchetypeClientShield {
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_client_root_read(self, ini)
    }
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_redefine(self, other)
    }
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>) {
        archetype_client_root_copy(self, other)
    }
    fn load(&self) {
        archetype_client_root_load(self)
    }
});

#[derive(Default)]
pub struct ArchetypeClientFactory {
    pub this: Weak<Self>,
}

impl ArchetypeClientFactory {
    pub fn instance() -> Rc<ArchetypeClientFactory> {
        ARCHETYPE_CLIENT_FACTORY_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeIClientObjectFactory for ArchetypeClientFactory {
    fn create(
        &self,
        r#type: ArchetypeClassType,
        client_object: &mut Option<Rc<dyn ArchetypeIClientObject>>,
    ) {
        let object: Rc<dyn ArchetypeIClientObject> = match r#type {
            ArchetypeClassType::Ship => ArchetypeClientShip::new(),
            ArchetypeClassType::Solar => ArchetypeClientSolar::new(),
            ArchetypeClassType::Munition => ArchetypeClientMunition::new(),
            ArchetypeClassType::Mine | ArchetypeClassType::CounterMeasure => {
                ArchetypeClientProjectileBase::new_rc()
            }
            ArchetypeClassType::Asteroid => ArchetypeClientAsteroid::new(),
            ArchetypeClassType::DynamicAsteroid => ArchetypeClientDynamicAsteroid::new(),
            ArchetypeClassType::Engine => ArchetypeClientEngine::new(),
            ArchetypeClassType::Shield => ArchetypeClientShield::new(),
            ArchetypeClassType::ShieldGenerator => ArchetypeClientShieldGenerator::new(),
            ArchetypeClassType::Gun => ArchetypeClientGun::new(),
            ArchetypeClassType::MineDropper | ArchetypeClassType::CounterMeasureDropper => {
                ArchetypeClientLauncherBase::new_rc()
            }
            ArchetypeClassType::Light => ArchetypeClientLight::new(),
            ArchetypeClassType::Thruster => ArchetypeClientThruster::new(),
            ArchetypeClassType::Tractor => ArchetypeClientTractor::new(),
            ArchetypeClassType::AttachedFxEquip => ArchetypeClientAttachedEffect::new(),
            ArchetypeClassType::InternalFxEquip => ArchetypeClientInternalEffect::new(),
            ArchetypeClassType::TradeLaneEquip => ArchetypeClientTradeLane::new(),
            ArchetypeClassType::RepairDroid => ArchetypeClientRepairDroid::new(),
            _ => ArchetypeClientRootBase::new_rc(),
        };
        *client_object = ArchetypeClient::create_object(object);
    }
}

#[derive(Default)]
pub struct ArchetypeClientSoundArchetypeBase {
    pub nickname: Cell<IdString>,
}

impl ArchetypeClientSoundArchetypeBase {
    pub fn new() -> Self {
        Self {
            nickname: Cell::new(Default::default()),
        }
    }
    pub fn load(
        sound: &Rc<dyn ArchetypeClientSoundArchetype>,
        voice: Option<&UtfArchive>,
    ) -> Option<SoundArchetypeRef> {
        let mut loaded = None;
        if !ClientSoundManager::is_available() || DataFolder::root().is_empty() {
            return loaded;
        }

        let file = sound.get_file();
        let contents = match voice {
            Some(voice) => voice.root().read_all(&file),
            None => DataFolder::read_all_bytes(&file),
        };
        if let Some(contents) = contents {
            let flat =
                PerformanceOptions::get_enum_option(PerformanceOptionsEnumOptionType::Use3DSounds)
                    < 1.0;
            let pan = sound.is2d_sound() || flat;
            let bend = ClientConfig::is_option_on(ConfigOption::Audio)
                && ClientConfig::is_option_on(ConfigOption::PitchBendSounds);
            let options = ArchetypeOptions::new(!pan, pan, true, sound.is_pitch_bendable() && bend);

            loaded = ClientSoundManager::current().create_archetype(&contents, &file, options);
        } else {
            Log::warning(&format!("Sound filename \"{file}\" not found."));
        }

        if loaded.is_none() {
            Log::warning(&format!(
                "Failed to create archetype for sound filename \"{file}\""
            ));
        }

        loaded
    }
}

pub trait ArchetypeClientSoundArchetype: Any {
    fn archetype_client_sound_archetype_base(&self) -> &ArchetypeClientSoundArchetypeBase;
    fn archetype_client_sound_archetype_rc(&self) -> Rc<dyn ArchetypeClientSoundArchetype>;
    fn get_loaded(&self) -> Option<SoundArchetypeRef>;
    fn get_file(&self) -> String;
    fn get_sound_type(&self) -> SoundClass;
    fn add_ref(&self) -> bool;
    fn release(&self) -> i32;
    fn get_reference_count(&self) -> i32;
    fn get_attenuation(&self) -> i32;
    fn get_min_distance(&self) -> f32;
    fn get_max_distance(&self) -> f32;
    fn is_streamed(&self) -> bool;
    fn is2d_sound(&self) -> bool;
    fn get_pitch(&self) -> f32;
    fn get_lod_sound(&self) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
        archetype_client_sound_archetype_get_lod_sound(self)
    }
    fn is_pitch_bendable(&self) -> bool {
        archetype_client_sound_archetype_is_pitch_bendable(self)
    }
    fn get_priority(&self) -> i32 {
        archetype_client_sound_archetype_get_priority(self)
    }
}

pub fn archetype_client_sound_archetype_get_lod_sound<
    This: ArchetypeClientSoundArchetype + ?Sized,
>(
    _this: &This,
) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
    None
}

pub fn archetype_client_sound_archetype_is_pitch_bendable<
    This: ArchetypeClientSoundArchetype + ?Sized,
>(
    _this: &This,
) -> bool {
    false
}

pub fn archetype_client_sound_archetype_get_priority<
    This: ArchetypeClientSoundArchetype + ?Sized,
>(
    _this: &This,
) -> i32 {
    0
}

#[derive(Default)]
pub struct ArchetypeClientVoiceMessageArchetypeBase {
    pub base: ArchetypeClientSoundArchetypeBase,
}

impl ArchetypeClientVoiceMessageArchetypeBase {
    pub fn new() -> Self {
        Self {
            base: ArchetypeClientSoundArchetypeBase::new(),
        }
    }
}

pub trait ArchetypeClientVoiceMessageArchetype: ArchetypeClientSoundArchetype {
    fn archetype_client_voice_message_archetype_base(
        &self,
    ) -> &ArchetypeClientVoiceMessageArchetypeBase;
    fn archetype_client_voice_message_archetype_rc(
        &self,
    ) -> Rc<dyn ArchetypeClientVoiceMessageArchetype>;
}

#[derive(Default)]
pub struct ArchetypeClientVoiceArchetypeBase;

impl ArchetypeClientVoiceArchetypeBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ArchetypeClientVoiceArchetype: Any {
    fn archetype_client_voice_archetype_base(&self) -> &ArchetypeClientVoiceArchetypeBase;
    fn archetype_client_voice_archetype_rc(&self) -> Rc<dyn ArchetypeClientVoiceArchetype>;
    fn set_file(&self, line_id: u32, file: String);
    fn get_file(&self, line_id: u32) -> String;
    fn open(&self) -> Option<UtfArchive>;
    fn get_name(&self) -> String;
    fn find_line(&self, line_id: u32) -> Option<Rc<dyn ArchetypeClientSoundArchetype>>;
    fn get_scripts(&self) -> Vec<String>;
}

#[derive(Default)]
pub struct ArchetypeClientIniSound {
    pub this: Weak<Self>,
    pub base: ArchetypeClientSoundArchetypeBase,
    pub file: RefCell<UniqueCacheString>,
    pub loaded: RefCell<Option<SoundArchetypeRef>>,
    pub min_distance: Cell<f32>,
    pub max_distance: Cell<f32>,
    pub attenuation: Cell<i32>,
    pub pitch_range: Cell<i32>,
    pub r#type: Cell<SoundClass>,
    pub persistence: Cell<SoundPersistence>,
    pub pitch_bendable: Cell<bool>,
    pub random_pitch: Cell<bool>,
    pub streamer: Cell<bool>,
    pub is2d: Cell<bool>,
    pub lod_applied: Cell<bool>,
    pub lod_sound_nicknames: RefCell<Vec<IdString>>,
    pub lod_sound: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub lod_reference_count: Cell<i16>,
    pub reference_count: Cell<i16>,
}

impl ArchetypeClientIniSound {
    pub const MIN_ATTENUATION: f32 = -96.0;
    pub const RANGE_SCALE: f32 = 30.0;
    pub const SOUND_TYPES: [(&'static str, SoundClass); 5] = [
        ("normal", SoundClass::Effect),
        ("interface", SoundClass::Interface),
        ("voice", SoundClass::Voice),
        ("music", SoundClass::Music),
        ("ambience", SoundClass::Ambience),
    ];
    pub fn none_id() -> u32 {
        ARCHETYPE_CLIENT_INI_SOUND_NONE_ID.with(|id| *id)
    }
    pub fn static_lod_level() -> i32 {
        ARCHETYPE_CLIENT_INI_SOUND_LOD_LEVEL.with(Cell::get)
    }
    pub fn set_static_lod_level(value: i32) {
        ARCHETYPE_CLIENT_INI_SOUND_LOD_LEVEL.with(|cell| cell.set(value));
    }
    pub fn with_sounds<R>(
        f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<ArchetypeClientIniSound>>>) -> R,
    ) -> R {
        ARCHETYPE_CLIENT_INI_SOUND_SOUNDS.with(f)
    }
    fn all_sounds() -> Vec<Rc<ArchetypeClientIniSound>> {
        Self::with_sounds(|sounds| sounds.borrow().values().cloned().collect())
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            min_distance: Cell::new(50.0),
            max_distance: Cell::new(300.0),
            lod_sound_nicknames: RefCell::new(vec![IdString::new(); 2]),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeClientIniSound> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ArchetypeClientIniSound>) {
        copy_cells!(self.base, other.base, [nickname]);
        copy_cell(&self.file, &other.file);
        copy_cell(&self.loaded, &other.loaded);
        copy_cells!(
            self,
            other,
            [
                min_distance,
                max_distance,
                attenuation,
                pitch_range,
                r#type,
                persistence,
                pitch_bendable,
                random_pitch,
                streamer,
                is2d,
                lod_applied
            ]
        );
        copy_cell(&self.lod_sound_nicknames, &other.lod_sound_nicknames);
        copy_cell(&self.lod_sound, &other.lod_sound);
        copy_cells!(self, other, [lod_reference_count, reference_count]);
    }
    pub fn set_lod_level(level: i32) {
        if level != Self::static_lod_level() {
            Self::set_static_lod_level(level);
            for sound in Self::all_sounds() {
                sound.set_lod(level);
            }
        }
    }
    pub fn load_persistent(persistence: SoundPersistence) {
        for sound in Self::all_sounds() {
            if sound.persistence.get() == persistence {
                sound.add_ref();
            }
        }
    }
    pub fn release_persistent(persistence: SoundPersistence) {
        for sound in Self::all_sounds() {
            if sound.persistence.get() == persistence {
                sound.release();
            }
        }
    }
    pub fn find(nickname: IdString) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
        let sound = if nickname.is_empty() {
            None
        } else {
            Self::lookup(nickname)
        };
        if sound.is_none() {
            Log::warning(&format!(
                "unknown Sound archetype '{}'",
                nickname.get_string()
            ));
        }
        sound.map(|sound| sound as Rc<dyn ArchetypeClientSoundArchetype>)
    }
    pub fn load_file(file: &str, reload: bool) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("Sound") {
                continue;
            }

            let sound = Self::new();
            sound.min_distance.set(-1.0);
            sound.max_distance.set(-1.0);
            while ini.read_value() {
                if ini.is_value("nickname") {
                    sound.base.nickname.set(id_value(&ini));
                } else {
                    sound.read(&mut ini);
                }
            }

            let nickname = sound.base.nickname.get();
            let sound_file = sound.file.borrow().value();
            if nickname.is_empty() {
                Log::error(&format!(
                    "Sound has no nickname.  Skipping. Filename({sound_file}) IniFile({file})."
                ));
                continue;
            }

            let attenuation = sound.attenuation.get() as f32;
            let clamped = attenuation.clamp(Self::MIN_ATTENUATION, 0.0);
            if clamped != attenuation {
                Log::warning(&format!(
                    "sound \"{sound_file}\" has attenuation out of valid range (0, -96)"
                ));
            }

            sound
                .attenuation
                .set(FloatConversion::float_to_int(clamped));

            if sound.min_distance.get() < 0.0 {
                sound.min_distance.set(-1.0);
                sound.max_distance.set(-1.0);
            } else if sound.min_distance.get() >= sound.max_distance.get() {
                Log::warning(&format!(
                    "Sound archetype '{}' has invalid range.",
                    nickname.get_string()
                ));
            }

            Self::add(nickname, &sound, reload);
        }
    }
    pub fn shutdown() {
        for sound in Self::all_sounds() {
            while sound.release() != 0 {}
        }

        Self::with_sounds(|sounds| sounds.take());
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.sound"));
        let sounds = Self::all_sounds();
        for sound in &sounds {
            let nickname = sound.base.nickname.get();
            let _scope = CensusScope::new(census.clone(), &format!("sound 0x{:08x}", nickname.id));
            census.text(Some("nickname"), Some(&nickname.get_string()));
            census.text(Some("file"), Some(&sound.file.borrow().value));
            census.real(Some("min_distance"), sound.min_distance.get());
            census.real(Some("max_distance"), sound.max_distance.get());
            census.integer(Some("attenuation"), i64::from(sound.attenuation.get()));
            census.integer(Some("crv_pitch"), i64::from(sound.pitch_range.get()));
            census.integer(Some("type"), sound.r#type.get() as i64);
            census.hex(Some("persistent"), sound.persistence.get() as u32);
            census.flag(Some("pitch_bendable"), sound.pitch_bendable.get());
            census.flag(Some("random_pitch"), sound.random_pitch.get());
            census.flag(Some("streamer"), sound.streamer.get());
            census.flag(Some("is_2d"), sound.is2d.get());
            let lods = sound.lod_sound_nicknames.borrow();
            census.hex(Some("lod1"), lods[0].id);
            census.hex(Some("lod2"), lods[1].id);
        }
        let _scope = CensusScope::new(census.clone(), "sound");
        census.integer(Some("count"), sounds.len() as i64);
    }
    pub fn lookup(nickname: IdString) -> Option<Rc<ArchetypeClientIniSound>> {
        Self::with_sounds(|sounds| sounds.borrow().get(&nickname.id).cloned())
    }
    pub fn add(nickname: IdString, sound: &Rc<ArchetypeClientIniSound>, reload: bool) {
        let existing = if nickname.is_empty() {
            None
        } else {
            Self::lookup(nickname)
        };

        if let Some(existing) = existing {
            let existing_nickname = existing.base.nickname.get().get_string();
            if eq_ignore_case(&existing_nickname, &nickname.get_string()) {
                Log::warning(&format!("Redefining sound '{}'.", nickname.get_string()));
                existing.assign(sound, reload);
                return;
            }

            Log::error(&format!(
                "Sound nickname collision ({existing_nickname}) and ({})",
                nickname.get_string()
            ));
            return;
        }

        let copy = Self::duplicate(sound);
        Self::with_sounds(|sounds| {
            sounds
                .borrow_mut()
                .entry(copy.base.nickname.get().id)
                .or_insert(copy);
        });
    }
    fn is_own_lod(&self) -> bool {
        self.get_lod_sound()
            .is_some_and(|sound| std::ptr::addr_eq(Rc::as_ptr(&sound), self))
    }
    pub fn set_lod(&self, level: i32) {
        self.lod_applied.set(true);
        if self.lod_sound.borrow().is_none() {
            *self.lod_sound.borrow_mut() = Some(self.rc());
        }

        let nickname = if level > 0 {
            self.lod_sound_nicknames.borrow()[level as usize - 1]
        } else {
            IdString::new()
        };
        let sound: Option<Rc<dyn ArchetypeClientSoundArchetype>> =
            if !nickname.is_empty() && nickname.id != self.base.nickname.get().id {
                if nickname.id == Self::none_id() {
                    None
                } else {
                    let sound = Self::find(nickname);
                    if sound.is_none() {
                        Log::error(&format!(
                            "[Sound] {}. Specified 'lod{level} = {}' not found.  Sound won't play.",
                            self.base.nickname.get().get_string(),
                            nickname.get_string()
                        ));
                    }
                    sound
                }
            } else {
                Some(self.rc())
            };

        let current = self.lod_sound.borrow().clone();
        let same = match (&sound, &current) {
            (Some(sound), Some(current)) => {
                std::ptr::addr_eq(Rc::as_ptr(sound), Rc::as_ptr(current))
            }
            (None, None) => true,
            _ => false,
        };
        if !same {
            for _ in 0..self.get_reference_count() {
                self.release();
                if let Some(sound) = &sound {
                    sound.add_ref();
                }
            }

            *self.lod_sound.borrow_mut() = sound;
        }
    }
    pub fn read(&self, ini: &mut IniReader) {
        if ini.is_value("file") {
            *self.file.borrow_mut() = UniqueCacheString::new_text(Some(&ini.value()));
            return;
        }

        if ini.is_value("attenuation") {
            self.attenuation
                .set(FloatConversion::float_to_int(ini.get_float(0)));
            return;
        }

        if ini.is_value("range") {
            self.min_distance.set(ini.get_float(0));
            self.max_distance.set(if ini.is_empty(1) {
                Self::RANGE_SCALE * self.min_distance.get()
            } else {
                ini.get_float(1)
            });
            return;
        }

        if ini.is_value("persistent") {
            let value = ini.value();
            if eq_ignore_case("space", &value) {
                self.persistence.set(SoundPersistence::Space);
            } else if eq_ignore_case("gameflow", &value) {
                self.persistence.set(SoundPersistence::Gameflow);
            } else {
                Log::warning(&format!("unknown 'persistent' value {value}."));
            }
            return;
        }

        if ini.is_value("type") {
            let value = ini.value();
            match Self::SOUND_TYPES
                .iter()
                .find(|(name, _)| eq_ignore_case(&value, name))
            {
                Some((_, class)) => self.r#type.set(*class),
                None => Log::warning(&format!("unknown 'type' value {value}.")),
            }
            return;
        }

        if ini.is_value("streamer") {
            self.streamer.set(ini.get_bool(0));
            return;
        }

        if ini.is_value("is_2d") {
            self.is2d.set(ini.get_bool(0));
            return;
        }

        if ini.is_value("pitch_bendable") {
            self.pitch_bendable.set(ini.get_bool(0));
            return;
        }

        if ini.is_value("crv_pitch") {
            self.random_pitch.set(true);
            self.pitch_bendable.set(true);
            self.pitch_range
                .set(FloatConversion::float_to_int(ini.get_float(0)));
            return;
        }

        let level = if ini.is_value("lod1") {
            0
        } else if ini.is_value("lod2") {
            1
        } else {
            Log::warning(&format!("unknown [Sound] parameter {}.", ini.name()));
            return;
        };

        let name = id_value(ini);
        self.lod_sound_nicknames.borrow_mut()[level..].fill(name);
    }
    pub fn assign(&self, other: &Rc<ArchetypeClientIniSound>, reload: bool) {
        let same_file = self.file.borrow().value == other.file.borrow().value;
        if !reload && same_file {
            let kept_loaded = self.loaded.borrow().clone();
            let kept_reference_count = self.reference_count.get();
            let kept_lod_reference_count = self.lod_reference_count.get();
            let kept_lod_sound = self.lod_sound.borrow().clone();
            let kept_lod_applied = self.lod_applied.get();
            self.copy_from(other);
            *self.loaded.borrow_mut() = kept_loaded;
            self.reference_count.set(kept_reference_count);
            self.lod_reference_count.set(kept_lod_reference_count);
            *self.lod_sound.borrow_mut() = kept_lod_sound;
            self.lod_applied.set(kept_lod_applied);
            return;
        }

        let count = self.get_reference_count();
        for _ in 0..count {
            self.release();
        }

        self.copy_from(other);
        for _ in 0..count {
            self.add_ref();
        }
    }
}

impl ArchetypeClientSoundArchetype for ArchetypeClientIniSound {
    fn archetype_client_sound_archetype_base(&self) -> &ArchetypeClientSoundArchetypeBase {
        &self.base
    }
    fn archetype_client_sound_archetype_rc(&self) -> Rc<dyn ArchetypeClientSoundArchetype> {
        self.rc()
    }
    fn get_loaded(&self) -> Option<SoundArchetypeRef> {
        if self.is_own_lod() {
            return self.loaded.borrow().clone();
        }

        let lod_sound = self.lod_sound.borrow().clone();
        lod_sound.and_then(|sound| sound.get_loaded())
    }
    fn get_file(&self) -> String {
        self.file.borrow().value()
    }
    fn get_sound_type(&self) -> SoundClass {
        self.r#type.get()
    }
    fn add_ref(&self) -> bool {
        if self.is_own_lod() {
            if self.loaded.borrow().is_none() && ClientSoundManager::is_available() {
                let loaded = ArchetypeClientSoundArchetypeBase::load(
                    &self.archetype_client_sound_archetype_rc(),
                    None,
                );
                *self.loaded.borrow_mut() = loaded;
            }

            self.reference_count
                .set(self.reference_count.get().wrapping_add(1));
            return self.loaded.borrow().is_some();
        }

        let lod_sound = self.lod_sound.borrow().clone();
        if let Some(sound) = lod_sound {
            return sound.add_ref();
        }

        self.lod_reference_count
            .set(self.lod_reference_count.get().wrapping_add(1));
        true
    }
    fn release(&self) -> i32 {
        if self.is_own_lod() {
            if self.reference_count.get() != 0 {
                self.reference_count
                    .set(self.reference_count.get().wrapping_sub(1));
            }

            if self.reference_count.get() <= 0 {
                let loaded = self.loaded.borrow_mut().take();
                if let Some(loaded) = loaded {
                    ClientSoundManager::current().destroy_archetype(&loaded);
                }
            }

            return i32::from(self.reference_count.get());
        }

        let lod_sound = self.lod_sound.borrow().clone();
        if let Some(sound) = lod_sound {
            return sound.release();
        }

        if self.lod_reference_count.get() != 0 {
            self.lod_reference_count
                .set(self.lod_reference_count.get().wrapping_sub(1));
        }

        i32::from(self.lod_reference_count.get())
    }
    fn get_reference_count(&self) -> i32 {
        if self.is_own_lod() {
            return i32::from(self.reference_count.get());
        }

        let lod_sound = self.lod_sound.borrow().clone();
        match lod_sound {
            Some(sound) => sound.get_reference_count(),
            None => i32::from(self.lod_reference_count.get()),
        }
    }
    fn get_attenuation(&self) -> i32 {
        self.attenuation.get()
    }
    fn get_min_distance(&self) -> f32 {
        self.min_distance.get()
    }
    fn get_max_distance(&self) -> f32 {
        self.max_distance.get()
    }
    fn is_streamed(&self) -> bool {
        self.streamer.get()
    }
    fn is2d_sound(&self) -> bool {
        self.is2d.get()
    }
    fn get_pitch(&self) -> f32 {
        if self.is_own_lod() {
            let range = self.pitch_range.get();
            return if self.random_pitch.get() && range > 0 {
                GameRandom::next_minimum_limit(-range, range + 1) as f32
            } else {
                0.0
            };
        }

        let lod_sound = self.lod_sound.borrow().clone();
        lod_sound.map_or(0.0, |sound| sound.get_pitch())
    }
    fn get_lod_sound(&self) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
        if !self.lod_applied.get() {
            self.set_lod(Self::static_lod_level());
        }

        self.lod_sound.borrow().clone()
    }
    fn is_pitch_bendable(&self) -> bool {
        self.pitch_bendable.get()
    }
}
