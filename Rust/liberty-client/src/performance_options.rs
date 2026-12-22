use crate::ClientConfig;
use crate::bases::ClientObjectsTrait;
use crate::bases::ScriptSequence;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientRoot;
use crate::common::DisplayManagerDitherControlCallback;
use crate::common::DisplayManagerGammaCallback;
use crate::common::DisplayManagerMipFilterControlCallback;
use crate::common::DisplayMode;
use crate::common::InterfaceLayout;
use crate::common::LodRanges;
use crate::common::MouseMouseSpeedOption;
use crate::common::Sound;
use crate::flight::AsteroidFields;
use crate::flight::ClientSolar;
use crate::flight::CurrentSystem;
use crate::flight::DockAssist;
use crate::flight::EffectSystemGenericEffectPerformanceOption;
use crate::flight::Nebulae;
use crate::flight::PlanetaryRingsPlanetRing;
use crate::flight::PlayerControls;
use crate::flight::SpaceDustSpaceDustDetailOption;
use crate::flight::StarEffects;
use crate::screens::NeuroNetPreferences;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeIArchetypeEnumerator;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::GamePaths;
use liberty_game::common::RtcSlider;
use liberty_game::common::StringId;
use liberty_graphics::AntiAliasing;
use liberty_platform::FloatConversion;
use liberty_platform::WindowMode;
use liberty_platform::latin1_bytes;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialLibrary;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PERFORMANCE_OPTIONS_ENUM_VALUES: RefCell<Vec<f32>> = RefCell::new(vec![0.0; PerformanceOptionsEnumOptionType::Count as usize]);
    static PERFORMANCE_OPTIONS_MAX_SUBMITTED_SOUNDS: Cell<i32> = const { Cell::new(32) };
    static PERFORMANCE_OPTIONS_CALLBACKS: RefCell<Vec<Rc<dyn PerformanceOptionsCallbackClass>>> = RefCell::new(PerformanceOptions::initial_callbacks());
}

pub struct PerformanceOptions;

impl PerformanceOptions {
    pub const RUN_IN_BACKGROUND_TEXT_ID: StringId = StringId(1695);
    pub const RUN_IN_BACKGROUND_TIP_TEXT_ID: StringId = StringId(1696);
    pub const PERF_VERSION: f32 = 5.0;
    pub fn with_enum_values<R>(f: impl FnOnce(&RefCell<Vec<f32>>) -> R) -> R {
        PERFORMANCE_OPTIONS_ENUM_VALUES.with(f)
    }
    pub fn with_callbacks<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn PerformanceOptionsCallbackClass>>>) -> R,
    ) -> R {
        PERFORMANCE_OPTIONS_CALLBACKS.with(f)
    }
    fn option(
        callback: Rc<dyn PerformanceOptionsCallbackClass>,
        name_text_id: StringId,
        value: f32,
    ) -> Rc<dyn PerformanceOptionsCallbackClass> {
        let base = callback.performance_options_callback_class_base();
        base.name_text_id.set(name_text_id);
        base.value.set(value);
        callback
    }
    fn initial_callbacks() -> Vec<Rc<dyn PerformanceOptionsCallbackClass>> {
        vec![
            Self::option(
                PerformanceOptionsMaterialCallback::new(
                    Some("AtmosphereMaterialConfig"),
                    Rc::new(|materials, enabled| materials.set_atmosphere(enabled)),
                ),
                StringId(1481),
                0.0,
            ),
            Self::option(
                PerformanceOptionsMaterialCallback::new(
                    Some("HUDAnimConfig"),
                    Rc::new(|materials, enabled| materials.set_hud_animation(enabled)),
                ),
                StringId(1630),
                0.0,
            ),
            Self::option(
                PerformanceOptionsLevelOfDetailOption::new(),
                StringId(1493),
                0.0,
            ),
            Self::option(
                PerformanceOptionsEnvironmentMapCallback::new(),
                NeuroNetPreferences::IDS_OPTION_ENVIRONMENT_MAPS,
                0.0,
            ),
            Self::option(
                PerformanceOptionsTextureDetailCallback::new(),
                PlanetaryRingsPlanetRing::TEXTURE_DETAIL_OPTION,
                0.0,
            ),
            Self::option(
                PerformanceOptionsEnumOptionBase::new_rc(
                    Some("sound_max_dist_scale"),
                    PerformanceOptionsEnumOptionType::SoundMaxDistanceScale,
                ),
                StringId(1914),
                0.0,
            ),
            Self::option(
                PerformanceOptionsSoundLevelOfDetailOption::new(),
                StringId(1915),
                0.0,
            ),
            Self::option(
                PerformanceOptionsEnumOptionBase::new_rc(
                    Some("USE_3D_SOUNDS"),
                    PerformanceOptionsEnumOptionType::Use3DSounds,
                ),
                StringId(1918),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("audio_music".to_string()),
                    Some(Rc::new(Sound::set_music_volume)),
                ),
                NeuroNetPreferences::IDS_OPTION_MUSIC_VOLUME,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("audio_ambient".to_string()),
                    Some(Rc::new(Sound::set_ambience_volume)),
                ),
                NeuroNetPreferences::IDS_OPTION_AMBIENT_VOLUME,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("audio_sfx".to_string()),
                    Some(Rc::new(Sound::set_effects_volume)),
                ),
                NeuroNetPreferences::IDS_OPTION_SOUND_EFFECTS_VOLUME,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("audio_interface".to_string()),
                    Some(Rc::new(Sound::set_interface_volume)),
                ),
                NeuroNetPreferences::IDS_OPTION_INTERFACE_VOLUME,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("audio_voice".to_string()),
                    Some(Rc::new(Sound::set_voice_volume)),
                ),
                NeuroNetPreferences::IDS_OPTION_VOICE_VOLUME,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("audio_master".to_string()),
                    Some(Rc::new(Sound::set_master_volume)),
                ),
                NeuroNetPreferences::IDS_OPTION_MASTER_VOLUME,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("rtc_performance".to_string()),
                    Some(Rc::new(RtcSlider::set_slider)),
                ),
                StringId(1622),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("general_graphics".to_string()),
                    None,
                ),
                StringId::None,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("advanced_graphics".to_string()),
                    None,
                ),
                StringId::None,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("default_graphics".to_string()),
                    None,
                ),
                StringId::None,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("skip_transition_scripts".to_string()),
                    Some(Rc::new(ScriptSequence::set_transition_scripts)),
                ),
                StringId(1495),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("enable_tooltips".to_string()),
                    None,
                ),
                StringId(1400),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("enable_rollover".to_string()),
                    None,
                ),
                StringId(1401),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(Some("cockpit".to_string()), None),
                StringId(1498),
                0.0,
            ),
            Self::option(
                PerformanceOptionsEnumOptionBase::new_rc(
                    Some("USE_DYNAMIC_COMM_HEAD"),
                    PerformanceOptionsEnumOptionType::UseDynamicCommHead,
                ),
                StringId(1585),
                0.0,
            ),
            Self::option(
                PerformanceOptionsEnumOptionBase::new_rc(
                    Some("DIFFICULTY_SCALE"),
                    PerformanceOptionsEnumOptionType::DifficultyScale,
                ),
                NeuroNetPreferences::IDS_OPTION_DIFFICULTY,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("autohide_maneuver_bar".to_string()),
                    None,
                ),
                StringId(1555),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("max_submitted_sounds".to_string()),
                    Some(Rc::new(Self::set_max_submitted_sounds_f32)),
                ),
                NeuroNetPreferences::IDS_OPTION_MAX_SOUNDS,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("run_in_background".to_string()),
                    Some(Rc::new(Self::set_run_in_background)),
                ),
                Self::RUN_IN_BACKGROUND_TEXT_ID,
                1.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("dock_assist".to_string()),
                    Some(Rc::new(Self::set_dock_assist)),
                ),
                StringId::None,
                1.0,
            ),
            DisplayManagerGammaCallback::new(),
            DisplayManagerDitherControlCallback::new(),
            DisplayManagerMipFilterControlCallback::new(),
            MouseMouseSpeedOption::new(),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("Asteroids".to_string()),
                    Some(Rc::new(AsteroidFields::set_detail)),
                ),
                NeuroNetPreferences::IDS_OPTION_ASTEROIDS,
                0.0,
            ),
            Self::option(
                EffectSystemGenericEffectPerformanceOption::new(),
                StringId(1483),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("TurnSensitivity".to_string()),
                    Some(Rc::new(PlayerControls::set_turn_sensitivity)),
                ),
                StringId(1556),
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("Nebula".to_string()),
                    Some(Rc::new(Nebulae::set_detail)),
                ),
                NeuroNetPreferences::IDS_OPTION_NEBULA,
                0.0,
            ),
            SpaceDustSpaceDustDetailOption::new(),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("SunEffect".to_string()),
                    Some(Rc::new(StarEffects::set_detail)),
                ),
                NeuroNetPreferences::IDS_OPTION_SUN_EFFECT,
                0.0,
            ),
            Self::option(
                PerformanceOptionsCallbackClassBase::new_rc(
                    Some("star_sphere".to_string()),
                    Some(Rc::new(CurrentSystem::set_star_sphere_detail)),
                ),
                CurrentSystem::STAR_SPHERE_NAME_TEXT_ID,
                0.0,
            ),
        ]
    }
    fn callbacks() -> Vec<Rc<dyn PerformanceOptionsCallbackClass>> {
        Self::with_callbacks(|cell| cell.borrow().clone())
    }
    fn set_enum_value(slot: PerformanceOptionsEnumOptionType, value: f32) {
        Self::with_enum_values(|cell| cell.borrow_mut()[slot as usize] = value);
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.perf_options"));
        let callbacks = Self::callbacks();
        for (index, callback) in callbacks.iter().enumerate() {
            let _scope = CensusScope::new(census.clone(), &format!("perf_option[{index}]"));
            let base = callback.performance_options_callback_class_base();
            census.text(Some("name"), base.name.as_deref());
            census.integer_value(Some("ids_name"), base.name_text_id.get());
            census.real(Some("value"), base.value.get());
            census.real(Some("applied"), base.applied.get());
        }
        {
            let _scope = CensusScope::new(census.clone(), "perf_option");
            census.integer(Some("count"), callbacks.len() as i64);
        }
        for (option_index, value) in Self::with_enum_values(|cell| cell.borrow().clone())
            .into_iter()
            .enumerate()
        {
            let _scope = CensusScope::new(census.clone(), &format!("enum_option[{option_index}]"));
            census.real(Some("value"), value);
        }
    }
    pub fn max_submitted_sounds() -> i32 {
        PERFORMANCE_OPTIONS_MAX_SUBMITTED_SOUNDS.with(Cell::get)
    }
    pub fn set_max_submitted_sounds(value: i32) {
        PERFORMANCE_OPTIONS_MAX_SUBMITTED_SOUNDS.with(|cell| cell.set(value));
    }
    pub fn get_path(file: &str) -> String {
        let mut directory = String::new();
        GamePaths::get_user_data_path(&mut directory);
        FileSystem::join(&directory, file)
    }
    pub fn set_run_in_background(value: f32) {
        ClientConfig::current().run_inactive.set(value > 0.5);
    }
    pub fn set_dock_assist(value: f32) {
        DockAssist::set_enabled(value > 0.5);
    }
    pub fn set_max_submitted_sounds_f32(value: f32) {
        Self::set_max_submitted_sounds(FloatConversion::float_to_int(value * 100.0 + 0.5));
    }
    pub fn get_enum_option(r#type: PerformanceOptionsEnumOptionType) -> f32 {
        Self::with_enum_values(|cell| cell.borrow()[r#type as usize])
    }
    pub fn find_callback(name: Option<&str>) -> Option<Rc<dyn PerformanceOptionsCallbackClass>> {
        Self::callbacks().into_iter().find(|callback| {
            callback
                .performance_options_callback_class_base()
                .name
                .as_deref()
                == name
        })
    }
    pub fn find_callback_ids_name(
        ids_name: StringId,
    ) -> Option<Rc<dyn PerformanceOptionsCallbackClass>> {
        Self::callbacks().into_iter().find(|callback| {
            callback
                .performance_options_callback_class_base()
                .name_text_id
                .get()
                == ids_name
        })
    }
    pub fn require_callback(name: &str) -> Rc<dyn PerformanceOptionsCallbackClass> {
        Self::find_callback(Some(name))
            .unwrap_or_else(|| panic!("There is no performance option {name}."))
    }
    pub fn require_callback_ids_name(
        ids_name: StringId,
    ) -> Rc<dyn PerformanceOptionsCallbackClass> {
        Self::find_callback_ids_name(ids_name).unwrap_or_else(|| {
            panic!(
                "There is no performance option named by string {}.",
                ids_name.0
            )
        })
    }
    pub fn load(file: &str, display: Option<&Rc<DisplayMode>>) -> bool {
        let path = Self::get_path(file);

        Self::with_enum_values(|cell| cell.borrow_mut().fill(0.0));

        let mut up_to_date = false;
        let mut count = 0;
        let mut read = 0;
        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return false;
        }

        while ini.read_header() {
            if ini.is_header("PerfVersion") {
                while ini.read_value() {
                    if ini.is_value("version") {
                        up_to_date = ini.get_float(0) >= Self::PERF_VERSION;
                    }
                }
            } else if ini.is_header("PerfCount") {
                while ini.read_value() {
                    if ini.is_value("count") {
                        count = FloatConversion::float_to_int(ini.get_float(0));
                    }
                }
            } else if ini.is_header("PerfOptions") {
                if !up_to_date {
                    break;
                }
                while ini.read_value() && up_to_date {
                    if let Some(callback) = Self::find_callback(Some(ini.name())) {
                        let value = ini.get_float(0);
                        read += 1;
                        if value >= 0.0 {
                            callback
                                .performance_options_callback_class_base()
                                .value
                                .set(value);
                        } else {
                            up_to_date = false;
                        }
                    }
                }
            } else if ini.is_header("Display")
                && let Some(display) = display
            {
                while ini.read_value() {
                    if ini.is_value("size") {
                        display.width.set(ini.get_int(0) as u32);
                        display.height.set(ini.get_int(1) as u32);
                    } else if ini.is_value("color_bpp") {
                        display.color_bpp.set(ini.get_int(0));
                    } else if ini.is_value("depth_bpp") {
                        display.depth_bpp.set(ini.get_int(0));
                    } else if ini.is_value("window_mode")
                        && let Some(mode) = WindowMode::from_name(&ini.value())
                    {
                        display.window_mode.set(mode);
                    } else if ini.is_value("anti_aliasing")
                        && let Some(anti_aliasing) = AntiAliasing::from_name(&ini.value())
                    {
                        display.anti_aliasing.set(anti_aliasing);
                    } else if ini.is_value("interface_layout")
                        && let Some(layout) = InterfaceLayout::from_name(&ini.value())
                    {
                        display.interface_layout.set(layout);
                    }
                }
            }
        }
        if read != count {
            up_to_date = false;
        }
        ini.close();
        if up_to_date {
            Self::apply_all();
        }
        up_to_date
    }
    pub fn save(file: &str) {
        let callbacks = Self::callbacks();
        let mut text = format!("[PerfVersion]\r\nversion={}\r\n\r\n", Self::PERF_VERSION);
        text += &format!("[PerfCount]\r\ncount={}\r\n\r\n", callbacks.len());
        text += "[PerfOptions]\r\n";
        for callback in &callbacks {
            let base = callback.performance_options_callback_class_base();
            let value = base.applied.get();
            if value >= 0.0 {
                text += &format!(
                    "{} = {:.2}\r\n",
                    base.name.as_deref().unwrap_or(""),
                    value as f64
                );
            }
        }
        text += "\r\n[Display]\r\n";
        let display = ClientConfig::current().display.clone();
        text += &format!(
            "size= {}, {}\r\n",
            display.width.get(),
            display.height.get()
        );
        text += &format!("color_bpp= {}\r\n", display.color_bpp.get());
        text += &format!("depth_bpp= {}\r\n", display.depth_bpp.get());
        text += &format!("window_mode= {}\r\n", display.window_mode.get().name());
        text += &format!("anti_aliasing= {}\r\n", display.anti_aliasing.get().name());
        text += &format!(
            "interface_layout= {}\r\n",
            display.interface_layout.get().name()
        );
        let _ = FileSystem::write_all_bytes(&Self::get_path(file), &latin1_bytes(&text));
    }
    pub fn shutdown() {
        for callback in Self::callbacks() {
            callback.delete();
        }
        let callbacks = Self::with_callbacks(|cell| std::mem::take(&mut *cell.borrow_mut()));
        drop(callbacks);
    }
    pub fn apply_all() {
        for callback in Self::callbacks() {
            callback.update();
        }
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PerformanceOptionsEnumOptionType {
    #[default]
    UseEnvironmentMaps = 0,
    HighDetailTextures = 1,
    SoundMaxDistanceScale = 2,
    SoundLevelOfDetail = 3,
    Use3DSounds = 4,
    UseDynamicCommHead = 5,
    DifficultyScale = 6,
    Count = 7,
}

pub type PerformanceOptionsCallback = Rc<dyn Fn(f32)>;

#[derive(Default)]
pub struct PerformanceOptionsCallbackClassBase {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub name_text_id: Cell<StringId>,
    pub value: Cell<f32>,
    pub applied: Cell<f32>,
    pub callback: Option<PerformanceOptionsCallback>,
}

impl PerformanceOptionsCallbackClassBase {
    pub fn new(name: Option<String>, callback: Option<PerformanceOptionsCallback>) -> Self {
        Self {
            name,
            applied: Cell::new(-1.0),
            callback,
            ..Default::default()
        }
    }
    pub fn new_rc(name: Option<String>, callback: Option<PerformanceOptionsCallback>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(name, callback);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait PerformanceOptionsCallbackClass: Any {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase;
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass>;
    fn apply(&self, value: f32) {
        performance_options_callback_class_apply(self, value)
    }
    fn delete(&self) {
        performance_options_callback_class_delete(self)
    }
    fn update(&self) {
        let base = self.performance_options_callback_class_base();
        if base.applied.get() != base.value.get() {
            base.applied.set(base.value.get());
            self.apply(base.applied.get());
        }
    }
}

pub fn performance_options_callback_class_apply<This: PerformanceOptionsCallbackClass + ?Sized>(
    this: &This,
    value: f32,
) {
    let callback = this
        .performance_options_callback_class_base()
        .callback
        .clone();
    if let Some(callback) = callback {
        callback(value);
    }
}

pub fn performance_options_callback_class_delete<This: PerformanceOptionsCallbackClass + ?Sized>(
    _this: &This,
) {
}

impl PerformanceOptionsCallbackClass for PerformanceOptionsCallbackClassBase {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        self
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
}

#[derive(Default)]
pub struct PerformanceOptionsEnumOptionBase {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
    slot: PerformanceOptionsEnumOptionType,
}

impl PerformanceOptionsEnumOptionBase {
    pub fn new(name: Option<&str>, slot: PerformanceOptionsEnumOptionType) -> Self {
        Self {
            base: PerformanceOptionsCallbackClassBase::new(name.map(str::to_string), None),
            slot,
            ..Default::default()
        }
    }
    pub fn new_rc(name: Option<&str>, slot: PerformanceOptionsEnumOptionType) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(name, slot);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait PerformanceOptionsEnumOption: PerformanceOptionsCallbackClass {
    fn performance_options_enum_option_base(&self) -> &PerformanceOptionsEnumOptionBase;
    fn performance_options_enum_option_rc(&self) -> Rc<dyn PerformanceOptionsEnumOption>;
}

pub fn performance_options_enum_option_apply<This: PerformanceOptionsEnumOption + ?Sized>(
    this: &This,
    value: f32,
) {
    PerformanceOptions::set_enum_value(this.performance_options_enum_option_base().slot, value);
}

impl PerformanceOptionsCallbackClass for PerformanceOptionsEnumOptionBase {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        performance_options_enum_option_apply(self, value)
    }
}

impl PerformanceOptionsEnumOption for PerformanceOptionsEnumOptionBase {
    fn performance_options_enum_option_base(&self) -> &PerformanceOptionsEnumOptionBase {
        self
    }
    fn performance_options_enum_option_rc(&self) -> Rc<dyn PerformanceOptionsEnumOption> {
        self.rc()
    }
}

pub type MaterialCallback = Rc<dyn Fn(&Rc<MaterialLibrary>, bool)>;

pub struct PerformanceOptionsMaterialCallback {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
    pub set: MaterialCallback,
}

impl PerformanceOptionsMaterialCallback {
    pub fn new(name: Option<&str>, set: MaterialCallback) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsCallbackClassBase::new(name.map(str::to_string), None),
            set,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for PerformanceOptionsMaterialCallback {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        if RenderHost::started() {
            let materials = RenderHost::materials();
            (self.set)(&materials, value as f64 > 0.999);
            materials.update_materials(0.0);
        }
    }
}

#[derive(Default)]
pub struct PerformanceOptionsLevelOfDetailOption {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
}

impl PerformanceOptionsLevelOfDetailOption {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsCallbackClassBase::new(
                Some("level_of_detail".to_string()),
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

impl PerformanceOptionsCallbackClass for PerformanceOptionsLevelOfDetailOption {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        let min_spec_lod = (value as f64) < 0.75;
        let lod_scale = if !min_spec_lod {
            ((value as f64 - 0.75) * 4.0 + 1.0) as f32
        } else {
            (value as f64 / 0.75) as f32 * 0.5 + 0.5
        };
        LodRanges::set_options(min_spec_lod, lod_scale);
        let enumerator: Rc<dyn ArchetypeIArchetypeEnumerator> = self.rc();
        Archetype::enumerate_simples(&enumerator);
        Archetype::enumerate_ships(&enumerator);
        Archetype::enumerate_equipment(&enumerator);
        Archetype::enumerate_solars(&enumerator);
        ClientSolar::set_lod_scale(lod_scale);
    }
}

impl ArchetypeIArchetypeEnumerator for PerformanceOptionsLevelOfDetailOption {
    fn enumerate(&self, archetype: &Rc<dyn ArchetypeRoot>) -> bool {
        let has_client_object = archetype
            .archetype_root_base()
            .client_object
            .borrow()
            .is_some();
        if has_client_object {
            archetype
                .require_client_object::<dyn ArchetypeClientRoot>()
                .apply_lods(None);
        }
        true
    }
}

#[derive(Default)]
pub struct PerformanceOptionsEnvironmentMapCallback {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsEnumOptionBase,
}

impl PerformanceOptionsEnvironmentMapCallback {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsEnumOptionBase::new(
                Some("use_environment_maps"),
                PerformanceOptionsEnumOptionType::UseEnvironmentMaps,
            ),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for PerformanceOptionsEnvironmentMapCallback {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        let cubemaps = value > 0.0
            && RenderHost::started()
            && RenderHost::pipeline().borrow().abilities().cube_maps();
        PerformanceOptions::set_enum_value(
            PerformanceOptionsEnumOptionType::UseEnvironmentMaps,
            if cubemaps { value } else { 0.0 },
        );
    }
}

impl PerformanceOptionsEnumOption for PerformanceOptionsEnvironmentMapCallback {
    fn performance_options_enum_option_base(&self) -> &PerformanceOptionsEnumOptionBase {
        &self.base
    }
    fn performance_options_enum_option_rc(&self) -> Rc<dyn PerformanceOptionsEnumOption> {
        self.rc()
    }
}

#[derive(Default)]
pub struct PerformanceOptionsTextureDetailCallback {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsEnumOptionBase,
}

impl PerformanceOptionsTextureDetailCallback {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsEnumOptionBase::new(
                Some("high_detail_textures"),
                PerformanceOptionsEnumOptionType::HighDetailTextures,
            ),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for PerformanceOptionsTextureDetailCallback {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        let high_detail = value as f64 > 0.6;
        let detail_textures = value as f64 > 0.4;
        let emissive_textures = value as f64 > 0.3;
        if RenderHost::started() {
            let materials = RenderHost::materials();
            materials.set_detail_texture(detail_textures);
            materials.set_emissive_texture(emissive_textures);
            materials.update_materials(0.0);
            RenderHost::textures()
                .borrow_mut()
                .set_lod_load_min(if high_detail { 0 } else { 0x80 });
        }
        performance_options_enum_option_apply(self, if high_detail { 1.0 } else { 0.0 });
    }
}

impl PerformanceOptionsEnumOption for PerformanceOptionsTextureDetailCallback {
    fn performance_options_enum_option_base(&self) -> &PerformanceOptionsEnumOptionBase {
        &self.base
    }
    fn performance_options_enum_option_rc(&self) -> Rc<dyn PerformanceOptionsEnumOption> {
        self.rc()
    }
}

#[derive(Default)]
pub struct PerformanceOptionsSoundLevelOfDetailOption {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsEnumOptionBase,
}

impl PerformanceOptionsSoundLevelOfDetailOption {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsEnumOptionBase::new(
                Some("sound_level_of_detail"),
                PerformanceOptionsEnumOptionType::SoundLevelOfDetail,
            ),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for PerformanceOptionsSoundLevelOfDetailOption {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        PerformanceOptions::set_enum_value(
            PerformanceOptionsEnumOptionType::SoundLevelOfDetail,
            value,
        );
        ArchetypeClientIniSound::set_lod_level(FloatConversion::float_to_int(
            ((1.0 - value) * 2.0).floor(),
        ));
    }
}

impl PerformanceOptionsEnumOption for PerformanceOptionsSoundLevelOfDetailOption {
    fn performance_options_enum_option_base(&self) -> &PerformanceOptionsEnumOptionBase {
        &self.base
    }
    fn performance_options_enum_option_rc(&self) -> Rc<dyn PerformanceOptionsEnumOption> {
        self.rc()
    }
}
