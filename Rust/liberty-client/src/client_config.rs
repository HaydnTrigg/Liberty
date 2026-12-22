use crate::ConfigOption;
use crate::Product;
use crate::common::DisplayMode;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_platform::Log;
use liberty_platform::WindowMode;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_CONFIG_CURRENT: Rc<ClientConfig> = ClientConfig::initial_current();
    static CLIENT_CONFIG_REGISTRY_KEY: RefCell<Option<String>> = RefCell::new(Some(Product::REGISTRY_KEY.to_string()));
    static CLIENT_CONFIG_DEBUG_OPTIONS: RefCell<Vec<Rc<ClientConfigDebugOption>>> = RefCell::new(ClientConfig::initial_debug_options());
}

pub struct ClientConfig {
    pub this: Weak<Self>,
    pub display: Rc<DisplayMode>,
    pub debug_option_values: RefCell<Vec<i32>>,
    pub ini_file: RefCell<String>,
    pub data_path: RefCell<String>,
    pub movie_files: RefCell<Vec<String>>,
    pub gate_tunnels: RefCell<String>,
    pub jump_effect: RefCell<String>,
    pub run_inactive: Cell<bool>,
}

impl ClientConfig {
    pub const MAX_MOVIE_FILES: i32 = 3;
    const DEBUG_OPTION_DEFAULTS: [(ConfigOption, &str, i32); 44] = [
        (ConfigOption::Interface, "[INTERFACE]", 1),
        (ConfigOption::Text, "TEXT", 1),
        (ConfigOption::NeuroNet, "NEURONET", 2),
        (ConfigOption::Hud, "HUD", 1),
        (ConfigOption::TargetWindowLock, "TARGET WINDOW LOCK", 0),
        (ConfigOption::DrawMouse, "DRAW MOUSE", 1),
        (ConfigOption::ShipWires, "SHIP WIRES", 1),
        (ConfigOption::DrawTextControls, "DRAW TEXT CONTROLS", 1),
        (ConfigOption::DrawButtonControls, "DRAW BUTTON CONTROLS", 1),
        (ConfigOption::DrawStaticControls, "DRAW STATIC CONTROLS", 1),
        (
            ConfigOption::DrawScrollBarControls,
            "DRAW SCROLL BAR CONTROLS",
            1,
        ),
        (ConfigOption::InverseMouse, "INVERSE MOUSE", 0),
        (ConfigOption::Lighting, "LIGHTING", 2),
        (ConfigOption::Background, "[BACKGROUND]", 1),
        (ConfigOption::Stars, "STARS", 1),
        (ConfigOption::Objects, "[OBJECTS]", 1),
        (ConfigOption::Characters, "CHARACTERS", 1),
        (ConfigOption::Ships, "SHIPS", 1),
        (ConfigOption::Projectiles, "PROJECTILES", 1),
        (ConfigOption::Debris, "DEBRIS", 1),
        (ConfigOption::Solar, "SOLAR", 1),
        (ConfigOption::Asteroids, "ASTEROIDS", 1),
        (ConfigOption::DynamicAsteroids, "DYN_ASTEROIDS", 1),
        (ConfigOption::Planets, "PLANETS", 1),
        (ConfigOption::Sun, "SUN", 1),
        (ConfigOption::Effects, "[EFFECTS]", 1),
        (ConfigOption::Particles, "PARTICLES", 1),
        (ConfigOption::Nebula, "NEBULA", 1),
        (ConfigOption::SunEffects, "SUN_EFFECTS", 1),
        (ConfigOption::FlashLights, "FLASHLIGHTS", 1),
        (ConfigOption::TradeLanes, "TRADE_LANES", 1),
        (ConfigOption::Shadows, "SHADOWS", 1),
        (ConfigOption::AsteroidExt, "ASTEROID_EXT", 2),
        (ConfigOption::Audio, "[AUDIO]", 1),
        (ConfigOption::PitchBendSounds, "PITCH_BEND_SOUNDS", 1),
        (ConfigOption::Player, "[PLAYER]", 0),
        (ConfigOption::AutoAim, "AUTO_AIM", 0),
        (ConfigOption::DisableCollide, "DISABLE_COLLIDE", 0),
        (ConfigOption::SurfaceHitEffects, "SURFACE_HIT_EFFECTS", 1),
        (ConfigOption::SplashHitEffects, "SPLASH_HIT_EFFECTS", 0),
        (ConfigOption::Ambient, "AMBIENT", 0),
        (ConfigOption::LikePetal, "LIKE_PETAL", 0),
        (ConfigOption::AlchemyLod, "ALCHEMY_LOD", 1),
        (ConfigOption::BatchParticles, "BATCH_PARTICLES", 0),
    ];
    fn initial_debug_options() -> Vec<Rc<ClientConfigDebugOption>> {
        Self::DEBUG_OPTION_DEFAULTS
            .iter()
            .map(|&(id, name, default_value)| ClientConfigDebugOption::new(id, name, default_value))
            .collect()
    }
    fn initial_current() -> Rc<ClientConfig> {
        ClientConfig::new()
    }
    pub fn current() -> Rc<ClientConfig> {
        CLIENT_CONFIG_CURRENT.with(Clone::clone)
    }
    pub fn with_registry_key<R>(f: impl FnOnce(&RefCell<Option<String>>) -> R) -> R {
        CLIENT_CONFIG_REGISTRY_KEY.with(f)
    }
    pub fn with_debug_options<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ClientConfigDebugOption>>>) -> R,
    ) -> R {
        CLIENT_CONFIG_DEBUG_OPTIONS.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            display: DisplayMode::new(),
            debug_option_values: RefCell::new(vec![0; ConfigOption::Count as usize]),
            ini_file: RefCell::new(String::new()),
            data_path: RefCell::new(String::new()),
            movie_files: RefCell::new(vec![String::new(); Self::MAX_MOVIE_FILES as usize]),
            gate_tunnels: RefCell::new(String::new()),
            jump_effect: RefCell::new(String::new()),
            run_inactive: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.config"));
        let _scope = CensusScope::new(census.clone(), "config");
        let current = Self::current();
        census.text(Some("ini_file"), Some(&current.ini_file.borrow()));
        census.text(Some("data_path"), Some(&current.data_path.borrow()));
        for (movie_index, movie) in current.movie_files.borrow().iter().enumerate() {
            census.text(Some(&format!("movie_file[{movie_index}]")), Some(movie));
        }
        census.text(Some("gate_tunnels"), Some(&current.gate_tunnels.borrow()));
        census.text(Some("jump_effect"), Some(&current.jump_effect.borrow()));
        census.flag(Some("run_inactive"), current.run_inactive.get());
        for option in Self::with_debug_options(|cell| cell.borrow().clone()) {
            let _element = CensusScope::new(
                census.clone(),
                &format!("option {}", option.name.as_deref().unwrap_or("")),
            );
            census.integer(
                Some("value"),
                current.debug_option_values.borrow()[option.id as usize] as i64,
            );
        }
    }
    pub fn get_option(option: ConfigOption) -> i32 {
        if option < ConfigOption::Count {
            return Self::current().debug_option_values.borrow()[option as usize];
        }
        0
    }
    pub fn is_option_on(option: ConfigOption) -> bool {
        Self::get_option(option) != 0
    }
    pub fn load(&self) {
        for option in Self::with_debug_options(|cell| cell.borrow().clone()) {
            self.debug_option_values.borrow_mut()[option.id as usize] = option.default_value;
        }

        *self.ini_file.borrow_mut() = Product::INI_FILE.to_string();
        *self.data_path.borrow_mut() = DataFolder::find("");
        self.run_inactive.set(true);

        self.display.color_bpp.set(-1);
        self.display.depth_bpp.set(-1);
        self.display.stencil_bpp.set(0);
        self.display.width.set(1024);
        self.display.height.set(768);
        self.display.present_interval.set(1);
        self.display.buffer_count.set(2);
        self.display.flip.set(true);
        self.display.window_mode.set(WindowMode::default());

        let mut movie_count = 0;
        let mut ini = IniReader::new();
        if !ini.open(Product::INI_FILE) {
            Log::error(&format!(
                "Unable to read Liberty config file ({})",
                Product::INI_FILE
            ));
            return;
        }
        while ini.read_header() {
            if ini.is_header(Product::NAME) {
                while ini.read_value() {
                    if ini.is_value("data path") {
                        *self.data_path.borrow_mut() = DataFolder::find(&ini.value());
                    }
                }
            } else if ini.is_header("Startup") {
                while ini.read_value() {
                    if ini.is_value("movie_file") && movie_count < Self::MAX_MOVIE_FILES as usize {
                        self.movie_files.borrow_mut()[movie_count] = ini.value();
                        movie_count += 1;
                    }
                }
            } else if ini.is_header("Data") {
                while ini.read_value() {
                    if ini.is_value("gate_tunnels") {
                        *self.gate_tunnels.borrow_mut() = ini.value();
                    } else if ini.is_value("jump_effect") {
                        *self.jump_effect.borrow_mut() = ini.value();
                    }
                }
            }
        }
    }
}

#[derive(Default)]
pub struct ClientConfigDebugOption {
    pub this: Weak<Self>,
    pub id: ConfigOption,
    pub name: Option<String>,
    pub default_value: i32,
}

impl ClientConfigDebugOption {
    pub fn new(id: ConfigOption, name: &str, default_value: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id,
            name: Some(name.to_string()),
            default_value,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
