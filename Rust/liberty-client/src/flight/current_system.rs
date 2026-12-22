use crate::ClientConfig;
use crate::ConfigOption;
use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClientRoot;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::CameraDistances;
use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::Rgb;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::common::Sound;
use crate::common::VoiceProfile;
use crate::flight::AsteroidFields;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::ClientSolar;
use crate::flight::GameLight;
use crate::flight::GameLightBase;
use crate::flight::JumpState;
use crate::flight::Nebulae;
use crate::flight::NebulaeNebula;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlanetaryRings;
use crate::flight::Space;
use crate::flight::SpaceDust;
use crate::flight::Standing;
use crate::flight::StarEffects;
use crate::flight::StarSphere;
use crate::flight::TradeLane;
use crate::screens::NeuroNet;
use crate::screens::Player;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeIArchetypeEnumerator;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::Beam;
use liberty_game::common::CacheString;
use liberty_game::common::ClientId;
use liberty_game::common::CommonAsteroids;
use liberty_game::common::DamageList;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameConstants;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::IdString;
use liberty_game::common::LoadingProgress;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::ScannerEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystem;
use liberty_game::common::ZoneProperties;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CURRENT_SYSTEM_SWITCH_ARCHETYPES: RefCell<Vec<Rc<dyn ArchetypeRoot>>> = RefCell::new(Default::default());
    static CURRENT_SYSTEM_SPACE_COLOR: Cell<Rgb> = const { Cell::new(Rgb { r: 0, g: 0, b: 64 }) };
    static CURRENT_SYSTEM_SYSTEM_AMBIENT: Cell<[u8; 3]> = const { Cell::new([0; 3]) };
    static CURRENT_SYSTEM_AMBIENT: Cell<Rgb> = Cell::new(Default::default());
    static CURRENT_SYSTEM_ZONE_AMBIENT: Cell<Rgb> = Cell::new(Default::default());
    static CURRENT_SYSTEM_MUSIC_SPACE: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_MUSIC_DANGER: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_MUSIC_BATTLE: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_MUSIC_SPECIAL: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_OVERRIDE_SPACE: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_OVERRIDE_DANGER: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_OVERRIDE_BATTLE: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_OVERRIDE_SPECIAL: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_MUSIC_FADE_TIME: Cell<f32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_MUSIC_LOOP: Cell<bool> = Cell::new(Default::default());
    static CURRENT_SYSTEM_MUSIC_CATEGORY: Cell<CurrentSystemMusicCategory> = Cell::new(Default::default());
    static CURRENT_SYSTEM_CURRENT_MUSIC: Cell<u32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_CROSSFADING: Cell<bool> = Cell::new(Default::default());
    static CURRENT_SYSTEM_CROSSFADE_TIME: Cell<f32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_BATTLE_TRIGGER: Cell<bool> = Cell::new(Default::default());
    static CURRENT_SYSTEM_TIME_SINCE_SCANNER_CHECK: Cell<f32> = Cell::new(Default::default());
    static CURRENT_SYSTEM_HOSTILE_ON_SCANNER: Cell<bool> = Cell::new(Default::default());
    static CURRENT_SYSTEM_COLLISION_DELAY_END: Cell<f64> = Cell::new(Default::default());
    static CURRENT_SYSTEM_STAR_SPHERE: Rc<StarSphere> = CurrentSystem::initial_star_sphere();
    static CURRENT_SYSTEM_NEBULAE: RefCell<Vec<Rc<NebulaeNebula>>> = RefCell::new(Default::default());
    static CURRENT_SYSTEM_TEXTURE_PANELS: Rc<dyn ShapeMap> = CurrentSystem::initial_texture_panels();
    static CURRENT_SYSTEM_SOLAR_ARCHETYPES: RefCell<Vec<Rc<dyn ArchetypeRoot>>> = RefCell::new(Default::default());
    static CURRENT_SYSTEM_PRELOADED_ARCHETYPES: RefCell<Vec<Rc<dyn ArchetypeRoot>>> = RefCell::new(Default::default());
    static CURRENT_SYSTEM_PRELOADED_SOUNDS: RefCell<Vec<IdString>> = RefCell::new(Default::default());
    static CURRENT_SYSTEM_PRELOADED_VOICE_LINES: RefCell<Vec<Rc<CurrentSystemVoiceLine>>> = RefCell::new(Default::default());
    static CURRENT_SYSTEM_SYSTEM: RefCell<Option<Rc<dyn UniverseStarSystem>>> = RefCell::new(Default::default());
}

pub struct CurrentSystem;

impl CurrentSystem {
    pub const SCANNER_CHECK_INTERVAL: f32 = 2.0;
    pub const SCANNER_CHECK_DUE: f32 = 1000.0;
    pub const STAR_SPHERE_NAME_TEXT_ID: StringId = StringId(1403);
    pub const MAX_OBJECT_LIGHTS: i32 = 128;
    pub fn with_switch_archetypes<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn ArchetypeRoot>>>) -> R,
    ) -> R {
        CURRENT_SYSTEM_SWITCH_ARCHETYPES.with(f)
    }
    pub fn space_color() -> Rgb {
        CURRENT_SYSTEM_SPACE_COLOR.with(Cell::get)
    }
    pub fn set_space_color(value: Rgb) {
        CURRENT_SYSTEM_SPACE_COLOR.with(|cell| cell.set(value));
    }
    pub fn system_ambient() -> [u8; 3] {
        CURRENT_SYSTEM_SYSTEM_AMBIENT.with(Cell::get)
    }
    pub fn set_system_ambient(value: [u8; 3]) {
        CURRENT_SYSTEM_SYSTEM_AMBIENT.with(|cell| cell.set(value));
    }
    pub fn ambient() -> Rgb {
        CURRENT_SYSTEM_AMBIENT.with(Cell::get)
    }
    pub fn set_ambient(value: Rgb) {
        CURRENT_SYSTEM_AMBIENT.with(|cell| cell.set(value));
    }
    pub fn zone_ambient() -> Rgb {
        CURRENT_SYSTEM_ZONE_AMBIENT.with(Cell::get)
    }
    pub fn set_zone_ambient(value: Rgb) {
        CURRENT_SYSTEM_ZONE_AMBIENT.with(|cell| cell.set(value));
    }
    pub fn music_space() -> u32 {
        CURRENT_SYSTEM_MUSIC_SPACE.with(Cell::get)
    }
    pub fn set_music_space(value: u32) {
        CURRENT_SYSTEM_MUSIC_SPACE.with(|cell| cell.set(value));
    }
    pub fn music_danger() -> u32 {
        CURRENT_SYSTEM_MUSIC_DANGER.with(Cell::get)
    }
    pub fn set_music_danger(value: u32) {
        CURRENT_SYSTEM_MUSIC_DANGER.with(|cell| cell.set(value));
    }
    pub fn music_battle() -> u32 {
        CURRENT_SYSTEM_MUSIC_BATTLE.with(Cell::get)
    }
    pub fn set_music_battle(value: u32) {
        CURRENT_SYSTEM_MUSIC_BATTLE.with(|cell| cell.set(value));
    }
    pub fn music_special() -> u32 {
        CURRENT_SYSTEM_MUSIC_SPECIAL.with(Cell::get)
    }
    pub fn set_music_special(value: u32) {
        CURRENT_SYSTEM_MUSIC_SPECIAL.with(|cell| cell.set(value));
    }
    pub fn override_space() -> u32 {
        CURRENT_SYSTEM_OVERRIDE_SPACE.with(Cell::get)
    }
    pub fn set_override_space(value: u32) {
        CURRENT_SYSTEM_OVERRIDE_SPACE.with(|cell| cell.set(value));
    }
    pub fn override_danger() -> u32 {
        CURRENT_SYSTEM_OVERRIDE_DANGER.with(Cell::get)
    }
    pub fn set_override_danger(value: u32) {
        CURRENT_SYSTEM_OVERRIDE_DANGER.with(|cell| cell.set(value));
    }
    pub fn override_battle() -> u32 {
        CURRENT_SYSTEM_OVERRIDE_BATTLE.with(Cell::get)
    }
    pub fn set_override_battle(value: u32) {
        CURRENT_SYSTEM_OVERRIDE_BATTLE.with(|cell| cell.set(value));
    }
    pub fn override_special() -> u32 {
        CURRENT_SYSTEM_OVERRIDE_SPECIAL.with(Cell::get)
    }
    pub fn set_override_special(value: u32) {
        CURRENT_SYSTEM_OVERRIDE_SPECIAL.with(|cell| cell.set(value));
    }
    pub fn music_fade_time() -> f32 {
        CURRENT_SYSTEM_MUSIC_FADE_TIME.with(Cell::get)
    }
    pub fn set_music_fade_time(value: f32) {
        CURRENT_SYSTEM_MUSIC_FADE_TIME.with(|cell| cell.set(value));
    }
    pub fn music_loop() -> bool {
        CURRENT_SYSTEM_MUSIC_LOOP.with(Cell::get)
    }
    pub fn set_music_loop(value: bool) {
        CURRENT_SYSTEM_MUSIC_LOOP.with(|cell| cell.set(value));
    }
    pub fn music_category() -> CurrentSystemMusicCategory {
        CURRENT_SYSTEM_MUSIC_CATEGORY.with(Cell::get)
    }
    pub fn set_music_category(value: CurrentSystemMusicCategory) {
        CURRENT_SYSTEM_MUSIC_CATEGORY.with(|cell| cell.set(value));
    }
    pub fn current_music() -> u32 {
        CURRENT_SYSTEM_CURRENT_MUSIC.with(Cell::get)
    }
    pub fn set_current_music(value: u32) {
        CURRENT_SYSTEM_CURRENT_MUSIC.with(|cell| cell.set(value));
    }
    pub fn crossfading() -> bool {
        CURRENT_SYSTEM_CROSSFADING.with(Cell::get)
    }
    pub fn set_crossfading(value: bool) {
        CURRENT_SYSTEM_CROSSFADING.with(|cell| cell.set(value));
    }
    pub fn crossfade_time() -> f32 {
        CURRENT_SYSTEM_CROSSFADE_TIME.with(Cell::get)
    }
    pub fn set_crossfade_time(value: f32) {
        CURRENT_SYSTEM_CROSSFADE_TIME.with(|cell| cell.set(value));
    }
    pub fn battle_trigger() -> bool {
        CURRENT_SYSTEM_BATTLE_TRIGGER.with(Cell::get)
    }
    pub fn set_battle_trigger(value: bool) {
        CURRENT_SYSTEM_BATTLE_TRIGGER.with(|cell| cell.set(value));
    }
    pub fn time_since_scanner_check() -> f32 {
        CURRENT_SYSTEM_TIME_SINCE_SCANNER_CHECK.with(Cell::get)
    }
    pub fn set_time_since_scanner_check(value: f32) {
        CURRENT_SYSTEM_TIME_SINCE_SCANNER_CHECK.with(|cell| cell.set(value));
    }
    pub fn static_hostile_on_scanner() -> bool {
        CURRENT_SYSTEM_HOSTILE_ON_SCANNER.with(Cell::get)
    }
    pub fn set_static_hostile_on_scanner(value: bool) {
        CURRENT_SYSTEM_HOSTILE_ON_SCANNER.with(|cell| cell.set(value));
    }
    pub fn collision_delay_end() -> f64 {
        CURRENT_SYSTEM_COLLISION_DELAY_END.with(Cell::get)
    }
    pub fn set_collision_delay_end(value: f64) {
        CURRENT_SYSTEM_COLLISION_DELAY_END.with(|cell| cell.set(value));
    }
    fn initial_star_sphere() -> Rc<StarSphere> {
        StarSphere::new()
    }
    pub fn star_sphere() -> Rc<StarSphere> {
        CURRENT_SYSTEM_STAR_SPHERE.with(Clone::clone)
    }
    pub fn with_nebulae<R>(f: impl FnOnce(&RefCell<Vec<Rc<NebulaeNebula>>>) -> R) -> R {
        CURRENT_SYSTEM_NEBULAE.with(f)
    }
    fn initial_texture_panels() -> Rc<dyn ShapeMap> {
        ShapeMapBase::new_rc()
    }
    pub fn texture_panels() -> Rc<dyn ShapeMap> {
        CURRENT_SYSTEM_TEXTURE_PANELS.with(Clone::clone)
    }
    pub fn with_solar_archetypes<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn ArchetypeRoot>>>) -> R,
    ) -> R {
        CURRENT_SYSTEM_SOLAR_ARCHETYPES.with(f)
    }
    pub fn with_preloaded_archetypes<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn ArchetypeRoot>>>) -> R,
    ) -> R {
        CURRENT_SYSTEM_PRELOADED_ARCHETYPES.with(f)
    }
    pub fn with_preloaded_sounds<R>(f: impl FnOnce(&RefCell<Vec<IdString>>) -> R) -> R {
        CURRENT_SYSTEM_PRELOADED_SOUNDS.with(f)
    }
    pub fn with_preloaded_voice_lines<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<CurrentSystemVoiceLine>>>) -> R,
    ) -> R {
        CURRENT_SYSTEM_PRELOADED_VOICE_LINES.with(f)
    }
    pub fn draw_background(camera: Option<&Rc<dyn IRenderCamera>>) {
        if ClientConfig::is_option_on(ConfigOption::Background)
            && ClientConfig::is_option_on(ConfigOption::Stars)
        {
            Self::star_sphere().draw(camera);
        }
    }
    pub fn on_ship_damaged(ship: &Rc<dyn ClientGameObject>, damage: &Rc<DamageList>) {
        let Some(player) = Space::get_player() else {
            return;
        };

        let id = player.get_id();
        let inflictor = damage.inflictor_id.get();
        let mut battle = false;
        if ship.get_id() == id
            && Self::is_hostile(ObjectDatabase::find_by_id(inflictor, ObjectKind::Any).as_ref())
        {
            battle = true;
        }
        if inflictor == id && Self::is_hostile(Some(ship)) {
            battle = true;
        }
        if battle {
            Self::set_battle_trigger(true);
        }
    }
    pub fn on_player_fired(ship: ObjectId) {
        let player = Space::get_player();
        if player.is_none_or(|player| ship != player.get_id()) {
            return;
        }

        let common_ship = ObjectDatabase::find_by_id(ship, ObjectKind::Any)
            .and_then(|object| ReadOnlySpaceObject::get_common_object(&*object))
            .and_then(|object| object.downcast::<Ship>());
        let Some(common_ship) = common_ship else {
            return;
        };
        if let Some(target) = common_ship.get_target()
            && Self::is_hostile(Some(&target.require_client_game_object()))
        {
            Self::set_battle_trigger(true);
        }
    }
    pub fn set_music_override(
        space_music: u32,
        danger_music: u32,
        battle_music: u32,
        special_music: u32,
        fade_time: f32,
        once: bool,
    ) {
        Self::set_override_space(space_music);
        Self::set_override_danger(danger_music);
        Self::set_override_battle(battle_music);
        Self::set_override_special(special_music);
        Self::set_music_fade_time(fade_time);
        Self::set_music_loop(!once);
    }
    pub fn clear_music_override() {
        Self::set_override_special(0);
        Self::set_override_battle(0);
        Self::set_override_danger(0);
        Self::set_override_space(0);
        Self::set_music_fade_time(-1.0);
        Self::set_music_loop(true);
    }
    pub fn preload_voice_line(voice: u32, line: u32) {
        let Some(profile) = VoiceProfile::find(voice) else {
            Log::warning(&format!("Voice {voice} is invalid"));
            return;
        };

        let Some(sound) = profile.find_line(line) else {
            Log::warning(&format!(
                "Voice message {line} is invalid for voice {voice}"
            ));
            return;
        };

        sound.add_ref();
        CURRENT_SYSTEM_PRELOADED_VOICE_LINES.with(|cell| {
            cell.borrow_mut()
                .push(Rc::new_cyclic(|this| CurrentSystemVoiceLine {
                    this: this.clone(),
                    voice,
                    line,
                }))
        });
    }
    pub fn is_voice_line_preloaded(voice: u32, line: u32) -> bool {
        CURRENT_SYSTEM_PRELOADED_VOICE_LINES.with(|cell| {
            cell.borrow()
                .iter()
                .any(|entry| entry.line == line && entry.voice == voice)
        })
    }
    pub fn set_collision_delay(seconds: f64) {
        Self::set_collision_delay_end(FrameTiming::total_time() + seconds);
    }
    pub fn load(system: SystemId) {
        LoadingProgress::refresh();

        let mut file = String::new();
        Self::set_system(Universe::get_system(system));
        if let Some(system) = Self::system() {
            Universe::get_filename(&mut file, &system.get_file());
        } else {
            Log::error("Player trying to ENTER invalid system");
        }

        Self::set_override_special(0);
        Self::set_music_special(0);
        Self::set_override_battle(0);
        Self::set_music_battle(0);
        Self::set_override_danger(0);
        Self::set_music_danger(0);
        Self::set_override_space(0);
        Self::set_music_space(0);
        Self::set_music_loop(true);
        Self::set_music_fade_time(-1.0);

        Self::set_music_category(CurrentSystemMusicCategory::Space);
        Self::set_current_music(0);
        Self::set_crossfading(false);
        Self::set_crossfade_time(0.0);
        Self::set_battle_trigger(false);
        Self::set_time_since_scanner_check(Self::SCANNER_CHECK_DUE);
        Self::set_static_hostile_on_scanner(false);

        Self::preload_solars(&file);

        PhysicsSystem::with_collision_filter(|cell| {
            *cell.borrow_mut() = Some(Rc::new(Self::collision_filter))
        });
        PhysicsSystem::startup(system);

        LoadingProgress::refresh();
        Self::load_file(&file);
        LoadingProgress::refresh();

        let mut archetypes = Self::with_solar_archetypes(RefCell::take);
        Self::release_list(&mut archetypes);

        LoadingProgress::refresh();

        let ship = Space::get_player()
            .and_then(|player| ReadOnlySpaceObject::get_common_object(&*player))
            .and_then(|object| object.as_equipped_object());
        if let Some(ship) = ship {
            ship.connect(Some(ObjectDatabase::instance()));
        }

        let mut archetypes = Self::with_switch_archetypes(RefCell::take);
        Self::release_list(&mut archetypes);
    }
    pub fn unload(keep: Option<&Rc<dyn ClientGameObject>>) {
        if keep.is_some() {
            let enumerator: Rc<dyn ArchetypeIArchetypeEnumerator> =
                CurrentSystemSwitchArchetypeEnumerator::new();
            Archetype::enumerate_simples(&enumerator);
            Archetype::enumerate_ships(&enumerator);
            Archetype::enumerate_solars(&enumerator);
            Archetype::enumerate_asteroids(&enumerator);
            Archetype::enumerate_dynamic_asteroids(&enumerator);
            Archetype::enumerate_equipment(&enumerator);
        }

        let mut kept = Vec::new();
        if let Some(keep) = keep {
            kept.push(keep.clone());
            keep.reset_zone();
        }

        LoadingProgress::refresh();
        AsteroidFields::destroy_all();
        if !GameMode::is_single_player() {
            CommonAsteroids::unload(Self::get_id());
        }

        LoadingProgress::refresh();
        TradeLane::release_all();
        ObjectDatabase::remove_all(Some(&kept));
        GameLightBase::clear_tree();
        GameLightBase::restart_lights();
        PhysicsSystem::shutdown(Self::get_id());

        LoadingProgress::refresh();
        Self::star_sphere().release();

        LoadingProgress::refresh();
        SpaceDust::shutdown();

        LoadingProgress::refresh();
        StarEffects::destroy_all();

        let nebulae = Self::with_nebulae(RefCell::take);
        for nebula in &nebulae {
            Nebulae::destroy(Some(nebula));
        }

        PlanetaryRings::destroy_all();
        Self::texture_panels().unload();
        Self::release_archetypes();

        LoadingProgress::refresh();
    }
    pub fn shutdown() {
        Self::unload(None);
    }
    pub fn update(delta: f32) {
        let camera = EngineCameraBase::current();
        if let Some(camera) = &camera {
            SpaceDust::update(Self::system().as_ref(), camera);
        } else {
            Log::error("No active camera in CurrentSystem.Update");
        }

        if ClientConfig::is_option_on(ConfigOption::Effects) {
            if ClientConfig::is_option_on(ConfigOption::Nebula) {
                for nebula in Self::get_nebulae() {
                    nebula.update(camera.as_ref(), delta);
                }
            }

            for ring in PlanetaryRings::rings() {
                ring.update(camera.as_ref(), delta);
            }
        }

        if AsteroidFields::get_count() > 0 {
            if !GameMode::is_single_player() && ClientConfig::is_option_on(ConfigOption::Asteroids)
            {
                CommonAsteroids::update(&ObjectDatabase::instance(), delta);
            }
            AsteroidFields::update(camera.as_ref().expect("There is no current camera."), delta);
        }

        let mut music = None;
        if Sound::get_music(&mut music)
            && let Some(music) = music
        {
            if music.is_finished() {
                Self::clear_music_override();
            }
            music.release();
        }

        let mut space_music = if Self::override_space() == 0 {
            Self::music_space()
        } else {
            Self::override_space()
        };
        let danger_music = if Self::override_danger() == 0 {
            Self::music_danger()
        } else {
            Self::override_danger()
        };
        let battle_music = if Self::override_battle() == 0 {
            Self::music_battle()
        } else {
            Self::override_battle()
        };
        let special_music = if Self::override_special() == 0 {
            Self::music_special()
        } else {
            Self::override_special()
        };

        if Self::override_space() == 0
            && let Some(system) = Self::system()
            && let Some(ship) = Space::get_player()
            && let Some(zone) =
                system.find_zone_with_properties(ship.get_position(), ZoneProperties::Music)
        {
            let zone_music = zone.get_music();
            if !zone_music.is_empty() {
                space_music = zone_music.get_id();
            }
        }

        let battle = Self::music_category() == CurrentSystemMusicCategory::Battle;
        let triggered = Self::battle_trigger();
        Self::set_battle_trigger(false);

        let jumping = Space::get_player().is_some_and(|player| {
            player.require_client::<ClientShip>().jump_state.get() != JumpState::None
        });

        if battle && triggered {
            Self::set_crossfading(true);
            Self::set_crossfade_time(0.0);
        }

        if Self::crossfading() {
            Self::set_crossfade_time(Self::crossfade_time() + delta);
            if Self::crossfade_time() >= GameConstants::music_cross_fade_delay() {
                Self::set_crossfading(false);
                Self::set_crossfade_time(0.0);
                Self::set_time_since_scanner_check(Self::SCANNER_CHECK_DUE);
            }
        }

        if special_music != 0 {
            Self::set_crossfading(false);
        }

        if Self::crossfading() {
            return;
        }

        Self::set_time_since_scanner_check(Self::time_since_scanner_check() + delta);
        if Self::time_since_scanner_check() >= Self::SCANNER_CHECK_INTERVAL {
            Self::set_static_hostile_on_scanner(Self::hostile_on_scanner());
            Self::set_time_since_scanner_check(0.0);
        }

        let mut category = if triggered {
            CurrentSystemMusicCategory::Battle
        } else if Self::static_hostile_on_scanner() {
            CurrentSystemMusicCategory::Danger
        } else if jumping {
            CurrentSystemMusicCategory::None
        } else {
            CurrentSystemMusicCategory::Space
        };
        if special_music != 0 {
            category = CurrentSystemMusicCategory::Special;
        }

        if category != Self::music_category() {
            Self::set_music_category(category);
            Self::set_crossfading(true);
            Self::set_crossfade_time(0.0);
        }

        let id = match Self::music_category() {
            CurrentSystemMusicCategory::Space => space_music,
            CurrentSystemMusicCategory::Danger => danger_music,
            CurrentSystemMusicCategory::Battle => battle_music,
            CurrentSystemMusicCategory::Special => special_music,
            CurrentSystemMusicCategory::None => 0,
        };

        if Self::current_music() != id {
            let mut music_name = IdString::new();
            music_name.id = id;
            Sound::play_music(music_name, Self::music_loop(), Self::music_fade_time());
            Self::set_current_music(id);
        }
    }
    pub fn get_clear_color(position: Vector, color: &mut [u8]) {
        let (nebula, immersion) = Self::find_nebula(position, None);
        if let Some(nebula) = nebula.filter(|_| immersion >= 1.0) {
            let fog = nebula.get_flashing_fog_color();
            color[0] = FloatConversion::float_to_int(fog.x * 255.0) as u8;
            color[1] = FloatConversion::float_to_int(fog.y * 255.0) as u8;
            color[2] = FloatConversion::float_to_int(fog.z * 255.0) as u8;
        } else {
            let space_color = Self::space_color();
            color[0] = space_color.r;
            color[1] = space_color.g;
            color[2] = space_color.b;
        }
    }
    pub fn get_nebulae() -> Vec<Rc<NebulaeNebula>> {
        CURRENT_SYSTEM_NEBULAE.with(|cell| cell.borrow().clone())
    }
    pub fn find_nebula(
        position: Vector,
        first: Option<&Rc<NebulaeNebula>>,
    ) -> (Option<Rc<NebulaeNebula>>, f32) {
        if ClientConfig::is_option_on(ConfigOption::Effects)
            && ClientConfig::is_option_on(ConfigOption::Nebula)
        {
            if let Some(first) = first {
                let value = first.get_immersion(position);
                if value > 0.0 {
                    return (Some(first.clone()), value);
                }
            }

            for nebula in Self::get_nebulae() {
                let value = nebula.get_immersion(position);
                if value > 0.0 {
                    return (Some(nebula), value);
                }
            }
        }

        (None, 0.0)
    }
    pub fn get_background_color() -> Rgb {
        Self::space_color()
    }
    pub fn get_ambient() -> Rgb {
        let brightness = ClientConfig::get_option(ConfigOption::Ambient);
        let system_ambient = Self::system_ambient();
        let component = |index: usize| {
            let value = system_ambient[index] as i32 + brightness;
            (if value < 255 { value } else { 255 }) as u8
        };
        Self::set_ambient(Rgb {
            r: component(0),
            g: component(1),
            b: component(2),
        });
        Self::ambient()
    }
    pub fn light_object(
        position: Vector,
        radius: f32,
        camera: Option<&Rc<dyn IRenderCamera>>,
        nebula: Option<&Rc<NebulaeNebula>>,
        immersion: f32,
        include_effect_lights: bool,
    ) {
        OpenGl::disable(GlCapability::Fog);

        if !ClientConfig::is_option_on(ConfigOption::Lighting) {
            EngineLightBase::disable_all();
            EngineLightBase::set_ambient(Rgb {
                r: 255,
                g: 255,
                b: 255,
            });
            return;
        }

        let mut light = Self::get_ambient();
        if let Some(nebula) = nebula {
            if let Some(color) = nebula.get_ambient() {
                let ambient = Self::ambient();
                let blend = |color: u8, ambient: u8| {
                    FloatConversion::double_to_int(
                        ((color as i32 - ambient as i32) as f32 * immersion + ambient as f32)
                            as f64
                            + 0.5,
                    ) as u8
                };
                Self::set_zone_ambient(Rgb {
                    r: blend(color.r, ambient.r),
                    g: blend(color.g, ambient.g),
                    b: blend(color.b, ambient.b),
                });
                light = Self::zone_ambient();
            }
            let fog = nebula.fog_color.get();
            let fog_end = nebula.get_fog_end(position);
            let fog_start = nebula.fog_start.get();
            OpenGl::set_fog(&[fog.x, fog.y, fog.z], fog_start, fog_end);
        }

        EngineLightBase::set_ambient(light);

        let mut lights = vec![None; Self::MAX_OBJECT_LIGHTS as usize];
        let count = GameLightBase::find_near(
            &mut lights,
            Self::MAX_OBJECT_LIGHTS,
            position,
            radius,
            include_effect_lights,
        );
        EngineLightBase::update_all(&mut lights, count as u32, camera, Some(position));
    }
    pub fn get_id() -> SystemId {
        Self::system().map_or(SystemId::none(), |system| system.get_id())
    }
    pub fn set_star_sphere_detail(value: f32) {
        let detail = if value > 0.75 {
            3
        } else if value > 0.5 {
            2
        } else if value > 0.001 {
            1
        } else {
            0
        };
        Self::star_sphere().wanted_detail.set(detail);
    }
    pub fn preload_archetype(name: Option<&str>, r#type: ArchetypeClassType) {
        let nickname = IdString::new_name(name);
        let archetype: Option<Rc<dyn ArchetypeRoot>> = match r#type {
            ArchetypeClassType::Root => Archetype::get_simple(Archetype::get_simple_id(nickname)),
            ArchetypeClassType::Solar => {
                let id = Archetype::get_solar_id(nickname);
                if id.is_valid() {
                    Archetype::get_solar(id).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
                } else {
                    Log::error(&format!(
                        "unknown Solar archetype ({})",
                        name.unwrap_or_default()
                    ));
                    None
                }
            }
            ArchetypeClassType::Asteroid => {
                let id = Archetype::get_asteroid_id(nickname);
                if id.is_valid() {
                    Archetype::get_asteroid(id).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
                } else {
                    Log::error(&format!(
                        "unknown Asteroid archetype ({})",
                        name.unwrap_or_default()
                    ));
                    None
                }
            }
            _ => None,
        };

        let Some(archetype) = archetype else {
            return;
        };

        archetype
            .require_client_object::<dyn ArchetypeClientRoot>()
            .init_materials(false);
        archetype.add_reference();
        Self::with_solar_archetypes(|cell| cell.borrow_mut().push(archetype));
    }
    pub fn preload_solars(file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }
        while ini.read_header() {
            if !ini.is_header("Object") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("archetype") {
                    Self::preload_archetype(Some(&ini.value()), ArchetypeClassType::Solar);
                }
            }
        }
    }
    pub fn release_list(archetypes: &mut Vec<Rc<dyn ArchetypeRoot>>) {
        for archetype in archetypes.iter() {
            archetype.release();
        }
        archetypes.clear();
    }
    pub fn preload_archetypes(ini: &mut IniReader) {
        while ini.read_value() {
            let name = ini.value();
            let id = IdString::new_name(Some(&name));
            if ini.is_value("snd") {
                Sound::add_archetype_reference(id);
                Self::with_preloaded_sounds(|cell| cell.borrow_mut().push(id));
                continue;
            }
            if ini.is_value("voice") {
                let voice = NicknameId::create(Some(&ini.get_string(0)));
                let line = NicknameId::create(Some(&ini.get_string(1)));
                Self::preload_voice_line(voice, line);
                continue;
            }

            let mut archetype: Option<Rc<dyn ArchetypeRoot>> = None;
            if ini.is_value("ship") {
                archetype = Archetype::get_ship_by_name(id)
                    .map(|archetype| archetype as Rc<dyn ArchetypeRoot>);
            } else if ini.is_value("equipment") {
                archetype = Archetype::get_equipment_by_name(id)
                    .map(|archetype| archetype as Rc<dyn ArchetypeRoot>);
            } else if ini.is_value("simple") {
                archetype = Archetype::get_simple_by_name(id);
            } else if ini.is_value("solar") {
                archetype = Archetype::get_solar_by_name(id)
                    .map(|archetype| archetype as Rc<dyn ArchetypeRoot>);
            } else if ini.is_value("asteroid") {
                archetype = Archetype::get_asteroid_by_name(id)
                    .map(|archetype| archetype as Rc<dyn ArchetypeRoot>);
            } else {
                Log::warning(&format!(
                    "unknown (or old-style) preload archetype\n  ({})",
                    ini.line()
                ));
            }

            if let Some(archetype) = archetype {
                archetype.load();
                let client_object = archetype
                    .archetype_root_base()
                    .client_object
                    .borrow()
                    .clone();
                if let Some(client_object) = client_object {
                    client_object.load();
                }
                Self::with_preloaded_archetypes(|cell| cell.borrow_mut().push(archetype));
            } else {
                Log::warning(&format!("Failed to preload archetype\n  {}", ini.line()));
            }
        }
    }
    pub fn collision_filter(
        object_a: Option<&Rc<dyn GameObject>>,
        object_b: Option<&Rc<dyn GameObject>>,
    ) -> bool {
        if GameMode::is_single_player() {
            return true;
        }

        if Beam::cast_game_object_3(object_a).is_some()
            || Beam::cast_game_object_3(object_b).is_some()
        {
            return true;
        }

        let owner_of = |object| {
            SimpleObjectBase::cast(object).map_or(ClientId::none(), |simple| {
                simple.simple_object_base().owner_player.get()
            })
        };
        let owner_a = owner_of(object_a);
        let owner_b = owner_of(object_b);
        if owner_a == Player::client_id() || owner_b == Player::client_id() {
            return FrameTiming::total_time() > Self::collision_delay_end();
        }
        false
    }
    pub fn release_archetypes() {
        let mut archetypes = Self::with_preloaded_archetypes(RefCell::take);
        Self::release_list(&mut archetypes);

        for sound in Self::with_preloaded_sounds(RefCell::take) {
            Sound::release_archetype(sound);
        }

        for line in Self::with_preloaded_voice_lines(RefCell::take) {
            let Some(profile) = VoiceProfile::find(line.voice) else {
                Log::warning(&format!("Voice {} is invalid", line.voice));
                continue;
            };

            if let Some(sound) = profile.find_line(line.line) {
                sound.release();
            } else {
                Log::warning(&format!(
                    "Voice message {} is invalid for voice {}",
                    line.line, line.voice
                ));
            }
        }
    }
    pub fn is_hostile(object: Option<&Rc<dyn ClientGameObject>>) -> bool {
        NeuroNet::get_standing(Space::get_player().as_ref(), object) == Standing::Hostile
    }
    pub fn hostile_on_scanner() -> bool {
        let ship = Space::get_player()
            .and_then(|player| ReadOnlySpaceObject::get_common_object(&*player))
            .and_then(|object| object.downcast::<Ship>());
        let Some(ship) = ship else {
            return false;
        };

        let Some(scanner) = ScannerEquip::cast(
            ship.equipped_object_base()
                .equip_manager
                .find_first(EquipType::Scanner)
                .as_ref(),
        ) else {
            return false;
        };

        let mut scan_index = 0;
        while scan_index < scanner.scan_list.count.get() {
            let object = scanner.scan_list.objects[scan_index as usize].get();
            if object
                .is_some_and(|object| Self::is_hostile(Some(&object.require_client_game_object())))
            {
                return true;
            }
            scan_index += 1;
        }
        false
    }
    pub fn system() -> Option<Rc<dyn UniverseStarSystem>> {
        CURRENT_SYSTEM_SYSTEM.with(|cell| cell.borrow().clone())
    }
    pub fn set_system(value: Option<Rc<dyn UniverseStarSystem>>) {
        CURRENT_SYSTEM_SYSTEM.with(|cell| *cell.borrow_mut() = value);
    }
    fn read_byte(ini: &mut IniReader, index: u32) -> u8 {
        FloatConversion::float_to_int(ini.get_float(index)) as u8
    }
    pub fn load_file(file: &str) {
        ObjectDatabase::release_spatial_index();
        CameraDistances::reset_far_distance();

        let mut asteroids_loaded = false;

        let mut ini = IniReader::new();
        if !ini.open(file) {
            Log::warning(&format!("unknown system ({file})"));
            ObjectDatabase::build_spatial_index();
            return;
        }

        while ini.read_header() {
            if ini.is_header("System") || ini.is_header("SystemInfo") {
                while ini.read_value() {
                    if ini.is_value("space_color") {
                        Self::set_space_color(Rgb {
                            r: Self::read_byte(&mut ini, 0),
                            g: Self::read_byte(&mut ini, 1),
                            b: Self::read_byte(&mut ini, 2),
                        });
                    } else if ini.is_value("space_farclip") {
                        CameraDistances::set_far_distance(ini.get_float(0));
                    }
                }
            } else if ini.is_header("Music") {
                while ini.read_value() {
                    if ini.is_value("space") {
                        Self::set_music_space(NicknameId::create(Some(&ini.value())));
                    } else if ini.is_value("danger") {
                        Self::set_music_danger(NicknameId::create(Some(&ini.value())));
                    } else if ini.is_value("battle") {
                        Self::set_music_battle(NicknameId::create(Some(&ini.value())));
                    } else if ini.is_value("explore") {
                        Log::warning(&format!(
                            "explore music is obsolete in system file {file}, valid types are space, danger and battle"
                        ));
                    }
                }
            } else if ini.is_header("Archetype") {
                Self::preload_archetypes(&mut ini);
            } else if ini.is_header("Ambient") {
                while ini.read_value() {
                    if ini.is_value("color") {
                        Self::set_system_ambient([
                            Self::read_byte(&mut ini, 0),
                            Self::read_byte(&mut ini, 1),
                            Self::read_byte(&mut ini, 2),
                        ]);
                    }
                }
            } else if ini.is_header("Background") {
                Self::star_sphere().read(&mut ini);
            } else if ini.is_header("Dust") {
                let mut dust = CacheString::default();
                while ini.read_value() {
                    if ini.is_value("spacedust") {
                        dust = CacheString::new_text(Some(&ini.value()));
                    }
                }
                SpaceDust::set_system(dust);
            } else if ini.is_header("LightSource") {
                let light = GameLightBase::new_rc();
                light.read(&mut ini);
                light.release();
            } else if ini.is_header("Object") {
                ClientSolar::create(&mut ini);
            } else if ini.is_header("TexturePanels") {
                while ini.read_value() {
                    if ini.is_value("file") {
                        Self::texture_panels().load(&DataFolder::full_path(&ini.value()));
                    }
                }
            } else if ini.is_header("Asteroids") {
                if !asteroids_loaded {
                    CommonAsteroids::load(Self::get_id());
                    asteroids_loaded = true;
                }

                let mut field_name = String::new();
                let mut zone = String::new();
                while ini.read_value() {
                    if ini.is_value("file") {
                        field_name = ini.value();
                    } else if ini.is_value("zone") {
                        zone = ini.value();
                    }
                }
                AsteroidFields::create(Some(&field_name), Some(&zone));
            } else if ini.is_header("Nebula") {
                let mut nebula = None;
                let mut field_name = String::new();
                let mut zone = String::new();
                while ini.read_value() {
                    if ini.is_value("file") {
                        field_name = ini.value();
                        if nebula.is_none() {
                            nebula = Some(Nebulae::create());
                        }
                    } else if ini.is_value("zone") {
                        zone = ini.value();
                    }
                }
                if let Some(nebula) = nebula {
                    nebula.load(&field_name, &zone);
                    if nebula.zone.borrow().is_some() {
                        CURRENT_SYSTEM_NEBULAE.with(|cell| cell.borrow_mut().push(nebula));
                    } else {
                        Nebulae::destroy(Some(&nebula));
                    }
                }
            }
        }
        ini.close();

        ObjectDatabase::build_spatial_index();
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CurrentSystemMusicCategory {
    #[default]
    Space = 0,
    Danger = 1,
    Battle = 2,
    Special = 3,
    None = 4,
}

#[derive(Default)]
pub struct CurrentSystemVoiceLine {
    pub this: Weak<Self>,
    pub voice: u32,
    pub line: u32,
}

impl CurrentSystemVoiceLine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            voice: Default::default(),
            line: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct CurrentSystemSwitchArchetypeEnumerator {
    pub this: Weak<Self>,
}

impl CurrentSystemSwitchArchetypeEnumerator {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeIArchetypeEnumerator for CurrentSystemSwitchArchetypeEnumerator {
    fn enumerate(&self, archetype: &Rc<dyn ArchetypeRoot>) -> bool {
        if archetype.get_reference_count() > 0 {
            archetype.add_reference();
            CurrentSystem::with_switch_archetypes(|cell| cell.borrow_mut().push(archetype.clone()));
        }
        true
    }
}
