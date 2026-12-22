use crate::Setup;
use crate::text::{TextCamera, b, dump_vertices, f, fnv, frame, start_engine, stop_engine};
use liberty_client::PerformanceOptions;
use liberty_client::common::*;
use liberty_client::flight::EffectType;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_game::GameRandom;
use liberty_game::common::*;
use liberty_graphics::textures::{TextureObject, TextureSet};
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::{MaterialBase, MaterialSet};
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;

type Enumerate = fn(&Rc<dyn ArchetypeIArchetypeEnumerator>);

const KINDS: [(&str, Enumerate); 6] = [
    ("simple", Archetype::enumerate_simples),
    ("equipment", Archetype::enumerate_equipment),
    ("ship", Archetype::enumerate_ships),
    ("solar", Archetype::enumerate_solars),
    ("asteroid", Archetype::enumerate_asteroids),
    ("dynamic_asteroid", Archetype::enumerate_dynamic_asteroids),
];

fn every(enumerate: Enumerate) -> Vec<Rc<dyn ArchetypeRoot>> {
    let list = Rc::new(RefCell::new(Vec::new()));
    let target = list.clone();
    ClientArchetypeCensus::for_each_archetype(
        enumerate,
        Rc::new(move |archetype| target.borrow_mut().push(archetype.clone())),
    );
    list.take()
}

fn guard(out: &mut String, name: &str, dump: impl FnOnce(&mut String)) {
    let _ = writeln!(out, "== {name}");
    dump(out);
}

fn n(value: bool) -> i32 {
    i32::from(value)
}

fn entries() -> usize {
    ModelLibraryRegister::with_entries(|entries| entries.borrow().len())
}

fn joined<T>(items: impl IntoIterator<Item = T>, write: impl Fn(T) -> String) -> String {
    items.into_iter().map(write).collect::<Vec<_>>().join(",")
}

pub fn dump(setup: &Setup, out: &mut String) {
    let (pipeline, engine) = start_engine(setup);
    let detail = if std::env::var("C1_LOW_TEXTURES").is_ok() {
        0.0
    } else {
        1.0
    };
    PerformanceOptions::with_enum_values(|values| values.borrow_mut().fill(detail));
    GameRandom::seed(1234);

    let factory = ArchetypeClientFactory::instance() as Rc<dyn ArchetypeIClientObjectFactory>;
    DataConfig::startup(
        &FileSystem::join(&setup.exe, "Liberty.ini"),
        Some(&factory),
        None,
    );
    for file in setup.values("sounds") {
        ArchetypeClientIniSound::load_file(&DataFolder::path(&file), false);
    }
    for file in setup.values("effects") {
        EffectArchetype::load(&DataFolder::path(&file), false);
    }

    let census =
        CensusWriter::create(&setup.path("archetype_census.txt")).expect("the census opens");
    ArchetypeClientIniSound::write_census(&census);
    VisualEffectArchetype::write_census(&census);
    EffectArchetype::write_census(&census);
    ClientArchetypeCensus::write(&census);
    census.section(Some("copy"));
    dump_copies(&census);
    census.close();

    guard(out, "sound lods", |out| dump_sound_lods(setup, out));
    guard(out, "effect scales", dump_effect_scales);
    guard(out, "loads", dump_loads);
    guard(out, "effects", dump_effects);
    guard(out, "models", dump_models);
    guard(out, "beams", dump_beams);

    ModelLibraryRegister::release_all();
    let _ = writeln!(out, "entries {}", entries());
    stop_engine(pipeline, engine);
}

fn dump_copies(census: &Rc<CensusWriter>) {
    for (name, enumerate) in KINDS {
        let mut last: Vec<(ArchetypeClassType, Rc<dyn ArchetypeRoot>)> = Vec::new();
        for archetype in every(enumerate) {
            let r#type = archetype.get_class_type();
            let Some(entry) = last.iter_mut().find(|entry| entry.0 == r#type) else {
                last.push((r#type, archetype));
                continue;
            };
            let previous = std::mem::replace(&mut entry.1, archetype.clone());
            let mut copy = None;
            ArchetypeClientFactory::instance().create(r#type, &mut copy);
            let copy = copy.expect("the factory creates an object");
            let root = ArchetypeClient::cast_object::<dyn ArchetypeClientRoot>(&copy)
                .expect("a client object");
            root.set_archetype(Some(&archetype));
            root.copy(
                archetype
                    .archetype_root_base()
                    .client_object
                    .borrow()
                    .as_ref(),
            );
            {
                let _scope = CensusScope::new(
                    census.clone(),
                    &format!("copy.{name} 0x{:08x}", archetype.get_id().value),
                );
                ClientArchetypeCensus::write_object(census, &root);
                census.integer(
                    Some("ref_count"),
                    i64::from(root.archetype_client_root_base().ref_count.get()),
                );
            }
            root.redefine(
                previous
                    .archetype_root_base()
                    .client_object
                    .borrow()
                    .as_ref(),
            );
            {
                let _scope = CensusScope::new(
                    census.clone(),
                    &format!("redefine.{name} 0x{:08x}", archetype.get_id().value),
                );
                ClientArchetypeCensus::write_object(census, &root);
            }
        }
    }
}

fn dump_sound_lods(setup: &Setup, out: &mut String) {
    let list: Vec<Rc<ArchetypeClientIniSound>> =
        ArchetypeClientIniSound::with_sounds(|sounds| sounds.borrow().values().cloned().collect());
    for level in [0, 1, 2, 0, 2] {
        ArchetypeClientIniSound::set_lod_level(level);
        for (index, sound) in list.iter().enumerate() {
            for _ in 0..index % 4 {
                sound.add_ref();
            }
            if index % 5 == 0 {
                sound.release();
            }
            let lod = sound.get_lod_sound();
            let _ = writeln!(
                out,
                "{level} {:08x} {:08x} {} {} {} {} {}",
                sound.base.nickname.get().id,
                lod.map_or(0, |lod| lod
                    .archetype_client_sound_archetype_base()
                    .nickname
                    .get()
                    .id),
                sound.get_reference_count(),
                sound.reference_count.get(),
                sound.lod_reference_count.get(),
                f(sound.get_pitch()),
                n(sound.get_loaded().is_some())
            );
        }
        ArchetypeClientIniSound::load_persistent(if level == 1 {
            SoundPersistence::Gameflow
        } else {
            SoundPersistence::Space
        });
    }
    ArchetypeClientIniSound::release_persistent(SoundPersistence::Space);
    for file in setup.values("sounds") {
        ArchetypeClientIniSound::load_file(&DataFolder::path(&file), file.contains("engine"));
    }
    for sound in &list {
        let _ = writeln!(
            out,
            "reloaded {:08x} {} {} {} {}",
            sound.base.nickname.get().id,
            sound.get_reference_count(),
            sound.reference_count.get(),
            sound.lod_reference_count.get(),
            b(sound.lod_applied.get())
        );
    }
    ArchetypeClientIniSound::shutdown();
    let _ = writeln!(
        out,
        "left {}",
        ArchetypeClientIniSound::with_sounds(|sounds| sounds.borrow().len())
    );
}

fn effect_types() -> Vec<EffectType> {
    use EffectType::*;
    vec![
        None,
        ExplosionSmall,
        ExplosionMedium,
        ExplosionLarge,
        ExplosionDebris,
        ExplosionShip,
        ExplosionMissile,
        ExplosionMine,
        MuzzleFlash,
        MuzzleLargeFlash,
        MissileDrive,
        WeaponProjectile,
        WeaponLargeProjectile,
        WeaponImpact,
        WeaponLargeImpact,
        WeaponCounterMeasure,
        WeaponMine,
        DamageHull,
        DamageLargeShield,
        DamageShield,
        DamageCruise,
        DamageSmoke,
        DamageLargeSmoke,
        DebrisTrail,
        EngineContrail,
        EngineTrail,
        EngineLargeTrail,
        EngineFire,
        EngineLargeFire,
        EngineThruster,
        EquipCloak,
        EquipLargeCloak,
        EquipAttached,
        EquipAttachedLarge,
        EquipAttachedInsanelyLarge,
        MiscDust,
        MotionDust,
        JumpEffects,
        JumpGateEffects,
        LaneActive,
        LaneTube,
        LaneShip,
        LaneShipTravel,
        CustomEffects,
        CodeProjectileEffect,
        TractorBeam,
        Flashlight,
    ]
}

fn dump_effect_scales(out: &mut String) {
    let camera = TextCamera::shared(Vector::default(), 800, 600);
    for effect_type in effect_types() {
        for distance in [0.0, 0.000001, 1.0, 33.3, 250.0, 2000.0, 40000.0] {
            let mut scale = 7.0;
            let visible = EffectLods::get_scale(effect_type, &camera, distance, &mut scale);
            let _ = writeln!(
                out,
                "{} {} {} {}",
                effect_type as i32,
                f(distance),
                n(visible),
                f(scale)
            );
        }
    }
}

fn library(library: &Rc<ModelLibraries>) -> String {
    format!(
        "{:08x}:{}:{}{}{}:{}",
        library.id,
        library.reference_count.get(),
        n(*library.textures.borrow() != TextureSet::none()),
        n(*library.materials.borrow() != MaterialSet::none()),
        n(!library.meshes.borrow().is_empty()),
        library
            .animations
            .borrow()
            .as_ref()
            .map_or(-1, |animations| animations.len() as i32)
    )
}

fn material_list() -> Vec<String> {
    let materials = RenderHost::materials();
    (0..materials.material_count())
        .map(|index| {
            materials
                .get_material(index)
                .expect("a listed material")
                .name()
        })
        .collect()
}

fn material_names() -> u64 {
    fnv(&material_list()
        .iter()
        .map(|name| format!("{name}\n"))
        .collect::<String>())
}

fn effect_id(effect: Option<Rc<EffectArchetype>>) -> u32 {
    effect.map_or(0, |effect| effect.nickname.get().id)
}

fn dump_loads(out: &mut String) {
    let materials = RenderHost::materials();
    let renderer = RenderHost::renderer();
    for (name, enumerate) in KINDS {
        for (index, archetype) in every(enumerate).into_iter().enumerate() {
            LodRanges::set_options(index % 3 == 1, if index % 4 == 3 { 2.5 } else { 1.0 });
            let loaded = archetype.load();
            let object = archetype.required_client_object();
            let client = ArchetypeClient::cast_object::<dyn ArchetypeClientRoot>(&object)
                .expect("a client object");
            if index % 2 == 1 {
                client.init_materials(true);
                client.activate();
            }
            client.load();
            let base = client.archetype_client_root_base();
            let _ = write!(
                out,
                "{name} {:08x} {} {}{}{}{}{} {}",
                archetype.get_id().value,
                n(loaded),
                n(base.materials_loaded.get()),
                n(base.materials_active.get()),
                n(base.materials_hooked_up.get()),
                n(base.hit_effects_loaded.get()),
                n(base.lods_applied.get()),
                f(base.lod_range.get())
            );
            let _ = write!(
                out,
                " [{}] {} {:016x}",
                joined(base.loaded_libraries.borrow().iter(), library),
                materials.material_count(),
                material_names()
            );
            for hit in [0.0, 5.0, 100.0, 5000.0] {
                let _ = write!(out, " {:08x}", effect_id(client.get_hit_effect(hit)));
            }
            if let Some(munition) = ArchetypeClient::cast_object::<ArchetypeClientMunition>(&object)
            {
                let count = munition.hit_effects.borrow().len();
                let _ = write!(
                    out,
                    " munition {count} {:08x}",
                    effect_id(munition.get_hit_effect_default())
                );
            }
            if let Some(shield) =
                ArchetypeClient::cast_object::<ArchetypeClientShieldGenerator>(&object)
            {
                let _ = write!(
                    out,
                    " shield {:08x}",
                    effect_id(shield.get_hit_effect_f32(50.0))
                );
            }
            if let Some(lane) = ArchetypeClient::cast_object::<ArchetypeClientTradeLane>(&object) {
                lane.load_effects();
                lane.load_effects();
                let effects = joined(lane.effects.borrow().iter(), |effect| match effect {
                    Some(effect) => format!(
                        "{:08x}:{}",
                        effect.nickname.get().id,
                        effect.reference_count.get()
                    ),
                    None => "-".to_string(),
                });
                let _ = write!(out, " lane {} {effects}", lane.effect_references.get());
                lane.unload_effects();
                lane.unload_effects();
            }
            if archetype.is_loaded()
                && let Some(instance) = EngineHost::engine()
                    .create_instance(archetype.engine_archetype().as_ref(), None)
            {
                MaterialHookups::hook_up_instance(Some(&instance));
                let mut saved: Vec<(Rc<EngineInstance>, i32)> = Vec::new();
                InstanceLods::force(Some(&instance), 1, Some(&mut saved));
                let _ = write!(
                    out,
                    " lods {}",
                    joined(&saved, |(part, level)| format!(
                        "{level}>{}",
                        renderer.instance_lod(Some(part))
                    ))
                );
                InstanceLods::restore(&saved);
                let _ = write!(
                    out,
                    " restored {}",
                    joined(&saved, |(part, _)| renderer
                        .instance_lod(Some(part))
                        .to_string())
                );
                instance.destroy();
            }
            out.push('\n');
            client.free_resources();
            archetype.release();
            let _ = writeln!(
                out,
                "  freed {} {} {} {}",
                n(archetype.is_loaded()),
                base.loaded_libraries.borrow().len(),
                entries(),
                materials.material_count()
            );
        }
    }
    LodRanges::set_options(false, 1.0);
}

fn dump_effects(out: &mut String) {
    let effects: Vec<Rc<EffectArchetype>> =
        EffectArchetype::with_effects(|effects| effects.borrow().values().cloned().collect());
    for effect in &effects {
        effect.add_ref();
        let visual = effect.visual_effect.borrow().clone();
        let (count, id, libraries, textures) = match &visual {
            Some(visual) => (
                visual.reference_count.get(),
                visual.alchemy_library_id.get(),
                joined(visual.texture_libraries.borrow().iter(), library),
                visual.textures.borrow().len() as i32,
            ),
            None => (-1, -2, String::new(), -1),
        };
        let _ = writeln!(
            out,
            "{:08x} {} visual {count} {id} [{libraries}] {textures}",
            effect.nickname.get().id,
            effect.reference_count.get()
        );
    }
    for effect in &effects {
        effect.release();
        let id = effect
            .visual_effect
            .borrow()
            .as_ref()
            .map_or(-2, |visual| visual.alchemy_library_id.get());
        let _ = writeln!(out, "{} {id} {}", effect.reference_count.get(), entries());
    }
    AlchemyLibraries::shutdown();
    let missing =
        AlchemyLibraries::load(&UniqueCacheString::new_text(Some("fx\\no_such_file.ale")));
    let _ = writeln!(
        out,
        "missing {missing} {}",
        AlchemyLibraries::load(&UniqueCacheString::new_text(Some("")))
    );
}

fn texture_text(texture: &Rc<LibraryTextureBase>) -> String {
    let object = texture.texture();
    let alpha = LibraryTextureBase::query_alpha(&(texture.clone() as Rc<dyn LibraryTexture>));
    format!(
        "{} {:?} {} {}",
        object.frame_count(),
        object.format(),
        b(alpha),
        n(object == TextureObject::none())
    )
}

fn dump_models(out: &mut String) {
    let files = [
        "ships\\civilian\\cv_starflier\\cv_starflier.cmp",
        "ships\\liberty\\li_elite\\li_elite.cmp",
        "solar\\dockable\\TLR_lod.3db",
        "ships\\no_such_model.cmp",
    ];
    let materials = RenderHost::materials();
    let libraries = [
        ArchetypeClientMaterialLibraryFile::new(
            UniqueCacheString::new_text(Some("ships\\civilian\\cv_ships.mat")),
            -1,
        ),
        ArchetypeClientMaterialLibraryFile::new(
            UniqueCacheString::new_text(Some("ships\\liberty\\li_playerships.mat")),
            0,
        ),
    ];
    let mut loaded: Vec<Option<Rc<ModelLibraries>>> = Vec::new();
    for file in files.iter().chain(files.iter()) {
        let (instance, archetype) = ModelLoader::load_instance_archetype(
            Some(file),
            None,
            Some(&libraries),
            Some(&mut loaded),
        );
        let _ = writeln!(
            out,
            "{file} {} {} {} [{}] {} {:016x}",
            n(instance.is_some()),
            archetype
                .as_ref()
                .map_or(-1, |archetype| archetype.parts().len() as i32),
            archetype
                .as_ref()
                .map_or("", |archetype| b(archetype.is_compound())),
            joined(loaded.iter(), |entry| entry
                .as_ref()
                .map_or("-".to_string(), library)),
            materials.material_count(),
            material_names()
        );
    }

    let mut names = material_list();
    names.push("no_such_material".to_string());
    let cursors = ModelLoader::load_texture_library(Some("interface\\buttontextures.txm"));
    let swapped = SwappedMaterial::new();
    for name in names {
        let found = swapped.set_material_str(name.clone());
        let material = SwappedMaterial::find_material(&name);
        let texture = |material: &Option<Rc<dyn MaterialBase>>| {
            material
                .as_ref()
                .and_then(|material| material.diffuse_texture())
                .and_then(|texture| texture.name())
                .unwrap_or_default()
        };
        let _ = write!(
            out,
            "material {name} {} {} {} {}",
            b(found),
            swapped.material().unwrap_or_default(),
            material
                .as_ref()
                .map(|material| material.name())
                .unwrap_or_default(),
            texture(&material)
        );
        swapped.swap(
            Some("cv_playerships.tga"),
            Some("ships\\civilian\\cv_ships.mat"),
        );
        let _ = write!(out, " > {}", texture(&material));
        swapped.release();
        let _ = writeln!(
            out,
            " > {} {}",
            texture(&material),
            swapped.material().unwrap_or_else(|| "null".to_string())
        );
    }
    cursors.dispose();

    for file in [
        "interface\\buttontextures.txm",
        "fx\\envmapbasic.mat",
        "ships\\civilian\\cv_ships.mat",
        "missing.mat",
    ] {
        let textures = ModelLoader::load_texture_library(Some(file));
        let library_materials = ModelLoader::load_material_library(Some(file));
        let _ = writeln!(
            out,
            "library {file} {} {} {}",
            n(textures != TextureSet::none()),
            n(library_materials != MaterialSet::none()),
            materials.material_count()
        );
        let texture = LibraryTextureBase::new_rc();
        for name in [
            "cv_playerships.tga",
            "envmapbasic.tga",
            "nav_space.tga",
            "no_such_texture.tga",
        ] {
            texture.load(name);
            let _ = writeln!(out, "  {name} {}", texture_text(&texture));
            texture.has_alpha.set(None);
            let second = LibraryTextureBase::new_rc();
            second.set(&texture.texture());
            let _ = writeln!(out, "  second {}", texture_text(&second));
            second.delete();
            let _ = writeln!(
                out,
                "  released {}",
                n(second.texture() == TextureObject::none())
            );
        }
        texture.release();
        library_materials.dispose();
        textures.dispose();
    }
    let cache = ArchetypeCache::instance();
    for library in loaded {
        let index = cache.count.get();
        cache.materials.borrow_mut()[index as usize] = library;
        cache.count.set(index + 1);
    }
    cache.release();
    let _ = writeln!(
        out,
        "cache {} {} {}",
        cache.count.get(),
        entries(),
        materials.material_count()
    );
}

fn dump_beams(out: &mut String) {
    let mut library = ModelLibraryRegister::load(Some("fx\\envmapbasic.mat"), true, -1);
    let texture = LibraryTextureBase::new_rc();
    texture.load("envmapbasic.tga");
    GameRandom::seed(77);
    frame(out, "beams", 800, 600, |out| {
        OpenGl::init();
        OpenGl::set_camera(Some(&TextCamera::shared(
            Vector::new(0.0, 0.0, 50.0),
            800,
            600,
        )));
        for variant in 0..8 {
            let offset = variant as f32;
            let beam = BeamSegment::new();
            beam.bulb.set(variant % 2 == 1);
            *beam.texture.borrow_mut() = if variant < 4 {
                TextureObject::none()
            } else {
                texture.texture()
            };
            beam.start.set(Vector::new(-10.0 - offset, 1.0, 0.5));
            beam.end.set(Vector::new(4.0, 9.0 + offset, -3.0));
            beam.center.set(Vector::new(0.0, -2.0, 1.0));
            beam.eye.set(Vector::new(0.0, 0.0, 50.0));
            beam.color.set(Vector::new(0.25, 0.5, 1.0));
            beam.piece_length.set(2.5 + offset * 0.3);
            beam.wander.set(if variant >= 2 { 0.2 } else { 0.0 });
            beam.thickness.set(1.5);
            BeamSegment::draw(&beam);
            dump_vertices(out);
        }
    });
    texture.release();
    ModelLibraryRegister::release(&mut library);
}
