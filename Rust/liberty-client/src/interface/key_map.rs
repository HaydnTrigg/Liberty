use crate::client_main::ClientMain;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::interface::EventIHandler;
use crate::interface::EventRegistry;
use crate::interface::Key;
use crate::interface::KeyBinding;
use crate::interface::KeyCommand;
use crate::interface::KeyMapState;
use crate::interface::KeyMapStateBase;
use crate::interface::KeyModifiers;
use crate::interface::KeySet;
use crate::interface::UserCommand;
use crate::interface::same_handler;
use crate::product::Product;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_game::LinkedList;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::GamePaths;
use liberty_game::common::StringId;
use liberty_platform::KeyInput;
use liberty_platform::Keyboard;
use liberty_platform::Log;
use liberty_platform::MessageBox;
use liberty_platform::MessageBoxStyle;
use liberty_platform::VirtualKey;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static KEY_MAP_REGISTRY: RefCell<Option<Rc<EventRegistry>>> = RefCell::new(Default::default());
    static KEY_MAP_LOADED: Cell<bool> = Cell::new(Default::default());
    static KEY_MAP_USER_FILE: RefCell<String> = RefCell::new("".to_string());
    static KEY_MAP_STATE: RefCell<Rc<dyn KeyMapState>> = RefCell::new(KeyMap::initial_state());
    static KEY_MAP_PRESSED_KEYS: RefCell<Vec<Rc<Key>>> = RefCell::new(Default::default());
    static KEY_MAP_KEY_COMMANDS: RefCell<Vec<Rc<KeyCommand>>> = RefCell::new(Default::default());
    static KEY_MAP_KEY_SETS: RefCell<Vec<Rc<KeySet>>> = RefCell::new(Default::default());
    static KEY_MAP_ACTIVE_SETS: RefCell<LinkedList<Rc<KeySet>>> = RefCell::new(Default::default());
}

const EVENT_NAMES: [&str; KeyMap::EVENT_COUNT as usize] = [
    "USER_NONE",
    "USER_KEY",
    "USER_CHAR",
    "USER_BUTTON",
    "USER_WHEEL",
    "USER_MOVE",
    "USER_BUTTON0",
    "USER_BUTTON1",
    "USER_BUTTON2",
    "USER_BUTTON3",
    "USER_BUTTON4",
    "USER_BUTTON5",
    "USER_BUTTON6",
    "USER_BUTTON7",
    "USER_EVENTS",
    "USER_CANCEL",
    "USER_STACKABLE_CANCEL",
    "USER_ENTER",
    "USER_NO",
    "USER_YES",
    "USER_PAUSE",
    "USER_RESET",
    "USER_SAVE_GAME",
    "USER_FULLSCREEN",
    "USER_USE_ITEM",
    "USER_ACTIVATE_ITEM",
    "USER_NEXT_ITEM",
    "USER_PREV_ITEM",
    "USER_SET_TARGET",
    "USER_NEXT_TARGET",
    "USER_PREV_TARGET",
    "USER_NEXT_WEAPON_SUBTARGET",
    "USER_PREV_WEAPON_SUBTARGET",
    "USER_NEXT_SUBTARGET",
    "USER_PREV_SUBTARGET",
    "USER_CLEAR_TARGET",
    "USER_NEXT_ENEMY",
    "USER_PREV_ENEMY",
    "USER_CLOSEST_ENEMY",
    "USER_ZOOM_IN",
    "USER_ZOOM_OUT",
    "USER_ZOOM_TOGGLE",
    "USER_X_ROTATE",
    "USER_X_UNROTATE",
    "USER_Y_ROTATE",
    "USER_Y_UNROTATE",
    "USER_Z_ROTATE",
    "USER_Z_UNROTATE",
    "USER_VIEW_RESET",
    "USER_COCKPIT_CAMERA_MODE",
    "USER_LOOK_ROTATE_CAMERA_LEFT",
    "USER_LOOK_ROTATE_CAMERA_RIGHT",
    "USER_LOOK_ROTATE_CAMERA_UP",
    "USER_LOOK_ROTATE_CAMERA_DOWN",
    "USER_LOOK_ROTATE_CAMERA_RESET",
    "USER_CHASE_CAMERA_MODE",
    "USER_REARVIEW_CAMERA_MODE",
    "USER_REARVIEW_CAMERA_MODE_OFF",
    "USER_AFTERBURN",
    "USER_AFTERBURN_OFF",
    "USER_AFTERBURN_ON",
    "USER_TOGGLE_AUTO_AVOIDANCE",
    "USER_TOGGLE_AUTO_LEVEL",
    "USER_TOGGLE_LEVEL_CAMERA",
    "USER_WARP",
    "USER_ENGINE_TOGGLE",
    "USER_SET_THROTTLE",
    "USER_INC_THROTTLE",
    "USER_DEC_THROTTLE",
    "USER_CRUISE",
    "USER_THROTTLE_0",
    "USER_THROTTLE_10",
    "USER_THROTTLE_20",
    "USER_THROTTLE_25",
    "USER_THROTTLE_30",
    "USER_THROTTLE_40",
    "USER_THROTTLE_50",
    "USER_THROTTLE_60",
    "USER_THROTTLE_70",
    "USER_THROTTLE_75",
    "USER_THROTTLE_80",
    "USER_THROTTLE_90",
    "USER_THROTTLE_100",
    "USER_RADAR",
    "USER_CONTACT_LIST",
    "USER_RADAR_ZOOM",
    "USER_SWITCH_TO_PLAYER_SHIP",
    "USER_SWITCH_TO_WEAPON_LIST",
    "USER_SWITCH_TO_TARGET",
    "USER_FORMATION_LIST",
    "USER_RADAR_ZOOM_IN",
    "USER_RADAR_ZOOM_OUT",
    "USER_RADIO",
    "USER_CHAT",
    "USER_STATUS",
    "USER_TARGET",
    "USER_STATUS_MODE",
    "USER_TOGGLE_MAINFRAME",
    "USER_NN",
    "USER_NAV_MAP",
    "USER_NAVMAP",
    "USER_PLAYER_STATS",
    "USER_INVENTORY",
    "USER_STORY_STAR",
    "USER_CHAT_WINDOW",
    "USER_GROUP_WINDOW",
    "USER_HELP",
    "USER_INVENTORY_CLOSE",
    "NN_TOGGLE_OPEN",
    "USER_MINIMIZE_HUD",
    "USER_DISPLAY_LAST_OBJECTIVE",
    "USER_COLLECT_LOOT",
    "USER_ACTIONS",
    "USER_MANEUVER",
    "USER_SET_MANEUVER_DIRECTION",
    "USER_MANEUVER_WINDOW",
    "USER_MANEUVER_TRAIL",
    "USER_MANEUVER_AFTERBURNER",
    "USER_MANEUVER_EVADE",
    "USER_MANEUVER_ENGINEKILL",
    "USER_MANEUVER_BRAKE_REVERSE",
    "USER_MANEUVER_DOCK",
    "USER_MANEUVER_GOTO",
    "USER_MANEUVER_FACE",
    "USER_MANEUVER_CRUISE",
    "USER_MANEUVER_TRADE_LANE",
    "USER_MANEUVER_DRASTIC_EVADE",
    "USER_MANEUVER_FORMATION",
    "USER_MANEUVER_STRAFE",
    "USER_MANEUVER_TRAIL_CLOSER",
    "USER_MANEUVER_TRAIL_FARTHER",
    "USER_MANEUVER_CORKSCREW_EVADE",
    "USER_MANEUVER_SLIDE_EVADE",
    "USER_MANEUVER_SLIDE_EVADE_LEFT",
    "USER_MANEUVER_SLIDE_EVADE_RIGHT",
    "USER_MANEUVER_SLIDE_EVADE_UP",
    "USER_MANEUVER_SLIDE_EVADE_DOWN",
    "USER_ACTIVATE_MANEUVER",
    "USER_SCAN_CARGO",
    "USER_TRACTOR_BEAM",
    "USER_JAMMER",
    "USER_STEALTH",
    "USER_CLOAK",
    "USER_REPAIR_HEALTH",
    "USER_REPAIR_SHIELD",
    "USER_WEAPON_GROUP1",
    "USER_WEAPON_GROUP2",
    "USER_WEAPON_GROUP3",
    "USER_WEAPON_GROUP4",
    "USER_WEAPON_GROUP5",
    "USER_WEAPON_GROUP6",
    "USER_TOGGLE_WEAPON1",
    "USER_TOGGLE_WEAPON2",
    "USER_TOGGLE_WEAPON3",
    "USER_TOGGLE_WEAPON4",
    "USER_TOGGLE_WEAPON5",
    "USER_TOGGLE_WEAPON6",
    "USER_TOGGLE_WEAPON7",
    "USER_TOGGLE_WEAPON8",
    "USER_TOGGLE_WEAPON9",
    "USER_TOGGLE_WEAPON10",
    "USER_FIRE_WEAPON1",
    "USER_FIRE_WEAPON2",
    "USER_FIRE_WEAPON3",
    "USER_FIRE_WEAPON4",
    "USER_FIRE_WEAPON5",
    "USER_FIRE_WEAPON6",
    "USER_FIRE_WEAPON7",
    "USER_FIRE_WEAPON8",
    "USER_FIRE_WEAPON9",
    "USER_FIRE_WEAPON10",
    "USER_FIRE_WEAPON_GROUP1",
    "USER_FIRE_WEAPON_GROUP2",
    "USER_FIRE_WEAPON_GROUP3",
    "USER_FIRE_WEAPON_GROUP4",
    "USER_FIRE_WEAPON_GROUP5",
    "USER_FIRE_WEAPON_GROUP6",
    "USER_ASSIGN_WEAPON_GROUP1",
    "USER_ASSIGN_WEAPON_GROUP2",
    "USER_ASSIGN_WEAPON_GROUP3",
    "USER_ASSIGN_WEAPON_GROUP4",
    "USER_ASSIGN_WEAPON_GROUP5",
    "USER_ASSIGN_WEAPON_GROUP6",
    "USER_REMAPPABLE_LEFT",
    "USER_REMAPPABLE_RIGHT",
    "USER_REMAPPABLE_UP",
    "USER_REMAPPABLE_DOWN",
    "USER_FIRE_FORWARD",
    "USER_LAUNCH_MISSILES",
    "USER_LAUNCH_MINES",
    "USER_LAUNCH_COUNTERMEASURES",
    "USER_AUTO_TURRET",
    "USER_LAUNCH_TORPEDOS",
    "USER_LAUNCH_CRUISE_DISRUPTORS",
    "USER_TURN",
    "USER_NEXT_OBJECT",
    "USER_PREV_OBJECT",
    "USER_EXIT_GAME",
    "USER_MANEUVER_FREE_FLIGHT",
    "USER_FIRE_WEAPONS",
    "USER_TURN_SHIP",
    "USER_GROUP_INVITE",
    "USER_TRADE_REQUEST",
    "USER_SCREEN_SHOT",
];

fn utf16_length(text: &str) -> i32 {
    text.encode_utf16().count() as i32
}

pub struct KeyMap;

impl KeyMap {
    fn key_commands() -> Vec<Rc<KeyCommand>> {
        Self::with_key_commands(|commands| commands.borrow().clone())
    }
    pub const EVENT_COUNT: u32 = 204;
    pub const DEFAULT_FILE: &str = "interface/KeyMap.ini";
    pub const KEYMAP_VERSION: &str = "KeyMap=1.1";
    pub fn with_static_registry<R>(f: impl FnOnce(&RefCell<Option<Rc<EventRegistry>>>) -> R) -> R {
        KEY_MAP_REGISTRY.with(f)
    }
    pub fn loaded() -> bool {
        KEY_MAP_LOADED.with(Cell::get)
    }
    pub fn set_loaded(value: bool) {
        KEY_MAP_LOADED.with(|cell| cell.set(value));
    }
    pub fn with_user_file<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        KEY_MAP_USER_FILE.with(f)
    }
    fn initial_state() -> Rc<dyn KeyMapState> {
        KeyMapStateBase::new_rc()
    }
    pub fn with_pressed_keys<R>(f: impl FnOnce(&RefCell<Vec<Rc<Key>>>) -> R) -> R {
        KEY_MAP_PRESSED_KEYS.with(f)
    }
    pub fn with_key_commands<R>(f: impl FnOnce(&RefCell<Vec<Rc<KeyCommand>>>) -> R) -> R {
        KEY_MAP_KEY_COMMANDS.with(f)
    }
    pub fn with_key_sets<R>(f: impl FnOnce(&RefCell<Vec<Rc<KeySet>>>) -> R) -> R {
        KEY_MAP_KEY_SETS.with(f)
    }
    pub fn with_active_sets<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<KeySet>>>) -> R) -> R {
        KEY_MAP_ACTIVE_SETS.with(f)
    }
    pub const KEY_BUTTON0: VirtualKey = VirtualKey(-1);
    pub const KEY_BUTTON1: VirtualKey = VirtualKey(-2);
    pub const KEY_BUTTON2: VirtualKey = VirtualKey(-3);
    pub const KEY_BUTTON3: VirtualKey = VirtualKey(-4);
    pub const KEY_BUTTON4: VirtualKey = VirtualKey(-5);
    pub const KEY_BUTTON5: VirtualKey = VirtualKey(-6);
    pub const KEY_BUTTON6: VirtualKey = VirtualKey(-7);
    pub const KEY_BUTTON7: VirtualKey = VirtualKey(-8);
    pub const KEY_WHEEL: VirtualKey = VirtualKey(-9);
    pub fn save_user(path: Option<&str>) {
        let Some(path) = path.filter(|path| !path.is_empty()) else {
            return;
        };

        let mut text = Product::KEYMAP_HEADER.to_string();
        text.push_str(&format!("\n[{}]\n", Self::KEYMAP_VERSION));
        for command in Self::key_commands() {
            if command.keys.borrow().is_empty() || command.id.get() == UserCommand::None {
                continue;
            }

            text.push_str("\n[KeyCmd]\n");
            text.push_str(&format!(
                "nickname = {}\n",
                Self::get_event_name(command.id.get().0 as u32).unwrap_or_default()
            ));
            for key in command.keys.borrow().iter() {
                text.push_str(&format!("key = {}", key.code.get().0));
                let modifiers = key.modifiers.get();
                if modifiers.shift {
                    text.push_str(",SHIFT");
                }
                if modifiers.control {
                    text.push_str(",CONTROL");
                }
                if modifiers.alt {
                    text.push_str(",ALT");
                }
                text.push('\n');
            }
        }
        let _ = FileSystem::write_all_bytes(path, text.replace('\n', "\r\n").as_bytes());
    }
    pub fn activate_map(name: Option<&str>) {
        let Some(set) = Self::get_set(name) else {
            MessageBox::show(
                0,
                Some("Invalid accelerator"),
                Some("Error:"),
                MessageBoxStyle::Ok,
            );
            return;
        };

        Self::with_active_sets(|sets| {
            let sets = sets.borrow();
            if sets.find_by(|active| Rc::ptr_eq(active, &set)).is_none() {
                sets.add_first(set.clone());
            }
        });
    }
    pub fn deactivate_map(name: Option<&str>) {
        if Self::with_active_sets(|sets| sets.borrow().count()) == 0 {
            return;
        }

        let Some(set) = Self::get_set(name) else {
            MessageBox::show(
                0,
                Some("Invalid accelerator"),
                Some("Error:"),
                MessageBoxStyle::Ok,
            );
            return;
        };

        Self::with_active_sets(|sets| {
            let sets = sets.borrow();
            if let Some(node) = sets.find_by(|active| Rc::ptr_eq(active, &set)) {
                sets.remove_node(&node);
            }
        });
    }
    pub fn mouse_event(event: &Rc<dyn KeyMapState>) -> bool {
        let id = match event.key_map_state_base().key.get() {
            Self::KEY_BUTTON0 => UserCommand::Button0,
            Self::KEY_BUTTON1 => UserCommand::Button1,
            Self::KEY_BUTTON2 => UserCommand::Button2,
            Self::KEY_BUTTON3 => UserCommand::Button3,
            Self::KEY_BUTTON4 => UserCommand::Button4,
            Self::KEY_BUTTON5 => UserCommand::Button5,
            Self::KEY_BUTTON6 => UserCommand::Button6,
            Self::KEY_BUTTON7 => UserCommand::Button7,
            Self::KEY_WHEEL => UserCommand::Wheel,
            _ => UserCommand::None,
        };

        let state = Self::state();
        state.copy_from(event);
        let base = state.key_map_state_base();
        base.from_keyboard.set(false);
        base.character.set(0);
        base.modifiers.set(Self::get_modifiers());
        if Self::dispatch(id, 2) {
            return true;
        }
        Self::dispatch_key(2)
    }
    pub fn on_key(input: KeyInput) -> bool {
        let event = if input.key == VirtualKey::None {
            UserCommand::Character
        } else {
            UserCommand::Key
        };
        let state = Self::state();
        let state = state.key_map_state_base();
        state.key.set(input.key);
        state.down.set(input.down);
        state.repeat.set(input.repeat);
        state.from_keyboard.set(true);
        state.character.set(input.character);
        state.modifiers.set(Self::get_modifiers());
        if Self::dispatch(event, 1) {
            return true;
        }

        let key = state.key.get();
        if key != VirtualKey::None {
            let mut restore = false;
            let modifiers = state.modifiers.get();
            if event == UserCommand::Key
                && key != VirtualKey::Shift
                && key != VirtualKey::Control
                && key != VirtualKey::Menu
                && !state.repeat.get()
            {
                Self::with_pressed_keys(|pressed| {
                    let mut pressed = pressed.borrow_mut();
                    if state.down.get() {
                        pressed.push(Key::new_key_modifiers(key, modifiers));
                    } else {
                        pressed.retain(|listed| {
                            if listed.code.get() == key {
                                state.modifiers.set(listed.modifiers.get());
                                restore = true;
                                false
                            } else {
                                true
                            }
                        });
                    }
                });
            }

            if Self::dispatch_key(1) {
                return true;
            }

            if restore {
                state.modifiers.set(modifiers);
            }
        }

        event == UserCommand::Key && input.key == VirtualKey::Menu
    }
    pub fn push_handler(handler: Rc<dyn EventIHandler>) {
        let registry = Self::registry();
        let current = registry.current_handler.replace(Some(handler));
        if let Some(current) = current {
            registry.handler_stack.borrow_mut().push(current);
        }
    }
    pub fn remove_handler(handler: &Rc<dyn EventIHandler>) {
        let registry = Self::registry();
        let is_current = registry
            .current_handler
            .borrow()
            .as_ref()
            .is_some_and(|current| same_handler(current, handler));
        let mut stack = registry.handler_stack.borrow_mut();
        if is_current {
            *registry.current_handler.borrow_mut() = stack.pop();
            return;
        }

        if let Some(index) = stack
            .iter()
            .position(|listed| same_handler(listed, handler))
        {
            stack.remove(index);
        }
    }
    pub fn get_handler() -> Option<Rc<dyn EventIHandler>> {
        Self::registry().current_handler.borrow().clone()
    }
    pub fn find_binding(id: UserCommand, binding: &Rc<KeyBinding>) -> bool {
        for set in Self::with_active_sets(|sets| sets.borrow().values()) {
            for command in set.commands.borrow().iter() {
                if command.id.get() == id && Self::get_binding(command, binding, 0) {
                    return true;
                }
            }
        }
        false
    }
    pub fn get_key(id: UserCommand, binding: &Rc<KeyBinding>) -> bool {
        Self::get_command_binding(id, binding, 0)
    }
    pub fn get_alt_key(id: UserCommand, binding: &Rc<KeyBinding>) -> bool {
        Self::get_command_binding(id, binding, 1)
    }
    pub fn find_command(id: UserCommand) -> Option<Rc<KeyCommand>> {
        Self::key_commands()
            .into_iter()
            .find(|command| command.id.get() == id)
    }
    pub fn find_command_name(name: Option<&str>) -> Option<Rc<KeyCommand>> {
        Self::find_command(Self::find_event(name))
    }
    pub fn get_key_name(binding: &Rc<KeyBinding>, buffer: &mut String, size: i32) {
        const IDS_UNKNOWN_KEY: StringId = StringId(942);
        const IDS_MOUSE_BUTTON1: StringId = StringId(934);
        const IDS_MOUSE_BUTTON2: StringId = StringId(935);
        const IDS_MOUSE_BUTTON3: StringId = StringId(936);
        const IDS_MOUSE_BUTTON4: StringId = StringId(937);
        const IDS_MOUSE_BUTTON5: StringId = StringId(938);
        const IDS_MOUSE_BUTTON6: StringId = StringId(939);
        const IDS_MOUSE_BUTTON7: StringId = StringId(940);
        const IDS_MOUSE_BUTTON8: StringId = StringId(941);
        const IDS_MOUSE_WHEEL: StringId = StringId(1258);
        const IDS_SHIFT_PREFIX: StringId = StringId(1259);
        const IDS_CONTROL_PREFIX: StringId = StringId(1260);
        const IDS_ALT_PREFIX: StringId = StringId(1261);

        let key = binding.key.get();
        if key.0 as u32 > 256 {
            let ids = match key {
                Self::KEY_BUTTON0 => IDS_MOUSE_BUTTON1,
                Self::KEY_BUTTON1 => IDS_MOUSE_BUTTON2,
                Self::KEY_BUTTON2 => IDS_MOUSE_BUTTON3,
                Self::KEY_BUTTON3 => IDS_MOUSE_BUTTON4,
                Self::KEY_BUTTON4 => IDS_MOUSE_BUTTON5,
                Self::KEY_BUTTON5 => IDS_MOUSE_BUTTON6,
                Self::KEY_BUTTON6 => IDS_MOUSE_BUTTON7,
                Self::KEY_BUTTON7 => IDS_MOUSE_BUTTON8,
                Self::KEY_WHEEL => IDS_MOUSE_WHEEL,
                _ => IDS_UNKNOWN_KEY,
            };
            *buffer = ResourceStrings::load(ids, size);
        } else {
            let name = Keyboard::key_name(key, size);
            *buffer = if name.is_empty() {
                ResourceStrings::load(IDS_UNKNOWN_KEY, size)
            } else {
                name
            };
        }

        let modifiers = binding.modifiers.get();
        if modifiers == KeyModifiers::default() {
            return;
        }

        let key_name = std::mem::take(buffer);
        if modifiers.shift {
            Self::add_modifier_name(buffer, size, VirtualKey::Shift, IDS_SHIFT_PREFIX);
        }
        if modifiers.control {
            Self::add_modifier_name(buffer, size, VirtualKey::Control, IDS_CONTROL_PREFIX);
        }
        if modifiers.alt {
            Self::add_modifier_name(buffer, size, VirtualKey::Menu, IDS_ALT_PREFIX);
        }

        if ((utf16_length(buffer) + utf16_length(&key_name)) as u32) < size as u32 {
            buffer.push_str(&key_name);
        } else {
            *buffer = ResourceStrings::load(IDS_UNKNOWN_KEY, size);
        }
    }
    pub fn set_key(
        id: UserCommand,
        key: VirtualKey,
        modifiers: KeyModifiers,
        old_key: VirtualKey,
        old_modifiers: KeyModifiers,
    ) {
        let Some(command) = Self::find_command(id) else {
            return;
        };

        let old = Key::new_key_modifiers(old_key, old_modifiers);
        let mut keys = command.keys.borrow_mut();
        if let Some(index) = keys.iter().position(|listed| listed.equal(&old)) {
            if key == VirtualKey::None {
                keys.remove(index);
            } else {
                keys[index].copy_from(&Key::new_key_modifiers(key, modifiers));
            }
            return;
        }

        if keys.len() < 2 && key != VirtualKey::None {
            keys.push(Key::new_key_modifiers(key, modifiers));
        }
    }
    pub fn is_command_key_down(id: UserCommand) -> bool {
        let Some(command) = Self::find_command(id) else {
            return false;
        };

        command.keys.borrow().iter().any(|key| {
            Self::get_modifiers().includes(key.modifiers.get()) && Self::is_key_down(key.code.get())
        })
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        if !Self::loaded() {
            Self::get_set(Some(""));
        }

        census.section(Some("client.keymap"));
        let mut index = 0;
        for command in Self::key_commands() {
            let scope = CensusScope::new(census.clone(), &format!("keycmd[{index}]"));
            index += 1;
            census.text(
                Some("nickname"),
                Self::get_event_name(command.id.get().0 as u32).as_deref(),
            );
            census.integer_value(Some("ids_name"), command.ids_name.get());
            census.integer_value(Some("ids_info"), command.ids_info.get());
            census.hex(
                Some("state"),
                (if command.on_key_down.get() { 1 } else { 0 })
                    + (if command.on_key_up.get() { 2 } else { 0 })
                    + (if command.on_repeat.get() { 4 } else { 0 })
                    + (if command.ignores_modifiers.get() {
                        8
                    } else {
                        0
                    }),
            );
            let keys = command.keys.borrow();
            census.integer(Some("key.count"), keys.len() as i64);
            for (key_index, key) in keys.iter().enumerate() {
                let key_scope = CensusScope::new(census.clone(), &format!("key[{key_index}]"));
                census.integer(Some("key"), key.code.get().0 as i64);
                census.hex(Some("modifiers"), key.modifiers.get().census_value());
                key_scope.dispose();
            }
            scope.dispose();
        }
        let scope = CensusScope::new(census.clone(), "keycmd");
        census.integer(Some("count"), index);
        scope.dispose();

        index = 0;
        for set in Self::with_key_sets(|sets| sets.borrow().clone()) {
            let scope = CensusScope::new(census.clone(), &format!("keymap[{index}]"));
            index += 1;
            census.text(Some("nickname"), Some(&set.name.borrow()));
            let commands = set.commands.borrow();
            census.integer(Some("key.count"), commands.len() as i64);
            for (key, command) in commands.iter().enumerate() {
                census.text(
                    Some(&format!("key[{key}]")),
                    Self::get_event_name(command.id.get().0 as u32).as_deref(),
                );
            }
            scope.dispose();
        }
        let scope = CensusScope::new(census.clone(), "keymap");
        census.integer(Some("count"), index);
        scope.dispose();

        index = 0;
        for set in Self::with_active_sets(|sets| sets.borrow().values()) {
            census.text(Some(&format!("active[{index}]")), Some(&set.name.borrow()));
            index += 1;
        }
        census.integer(Some("active.count"), index);
    }
    pub fn get_user_path() -> Option<String> {
        Self::with_user_file(|file| {
            let mut file = file.borrow_mut();
            if file.is_empty() {
                GamePaths::get_user_data_path(&mut file);
                file.push_str("/UserKeyMap.ini");
            }
            Some(file.clone())
        })
    }
    pub fn get_modifiers() -> KeyModifiers {
        KeyModifiers::new(
            Keyboard::is_down(VirtualKey::Shift),
            Keyboard::is_down(VirtualKey::Control),
            Keyboard::is_down(VirtualKey::Menu),
        )
    }
    pub fn send_event(event: UserCommand, keep_state: bool) -> bool {
        if !keep_state {
            let state = Self::state();
            state.zero();
            state
                .key_map_state_base()
                .modifiers
                .set(Self::get_modifiers());
            state.key_map_state_base().down.set(true);
        }
        Self::dispatch(event, 0)
    }
    pub fn load_user(name: Option<&str>) -> u32 {
        let mut count = 0;
        let path = DataFolder::path(name.unwrap_or_default());

        let mut reader = IniReader::new();
        if !reader.open(&path) {
            return 0;
        }
        if !Self::read_version(&mut reader) {
            return 0;
        }

        for command in Self::key_commands() {
            command.keys.borrow_mut().clear();
        }

        while reader.read_header() {
            if !reader.is_header("KeyCmd") {
                continue;
            }

            let mut command: Option<Rc<KeyCommand>> = None;
            while reader.read_value() {
                if reader.is_value("nickname") {
                    command = Self::find_command_name(Some(&reader.value()));
                } else if reader.is_value("key")
                    && let Some(command) = &command
                {
                    let key = Key::new();
                    if key.read(&mut reader) {
                        command.keys.borrow_mut().push(key);
                    }
                }
            }
            count += 1;
        }
        count
    }
    pub fn registry() -> Rc<EventRegistry> {
        Self::with_static_registry(|registry| {
            registry
                .borrow_mut()
                .get_or_insert_with(EventRegistry::new)
                .clone()
        })
    }
    pub fn state() -> Rc<dyn KeyMapState> {
        KEY_MAP_STATE.with(|cell| cell.borrow().clone())
    }
    pub fn set_state(value: Rc<dyn KeyMapState>) {
        KEY_MAP_STATE.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn find_event(name: Option<&str>) -> UserCommand {
        let index = name.and_then(|name| {
            EVENT_NAMES
                .iter()
                .position(|event| eq_ignore_case(name, event))
        });
        index.map_or(UserCommand::None, |index| UserCommand(index as i32))
    }
    pub fn get_event_name(id: u32) -> Option<String> {
        Some(
            EVENT_NAMES
                .get(id as usize)
                .copied()
                .unwrap_or("USER_NONE")
                .to_string(),
        )
    }
    pub fn is_key_down(key: VirtualKey) -> bool {
        if key < VirtualKey::None {
            return match key {
                Self::KEY_BUTTON0 => Mouse::left_down(),
                Self::KEY_BUTTON1 => Mouse::right_down(),
                Self::KEY_BUTTON2 => Mouse::middle_down(),
                _ => false,
            };
        }
        Keyboard::is_down(key)
    }
    pub fn dispatch(event: UserCommand, r#type: i32) -> bool {
        let registry = Self::registry();
        if registry.handlers.borrow().is_empty() {
            return false;
        }

        let current = registry.current_handler.borrow().clone();
        let found: Vec<Rc<dyn EventIHandler>> = registry
            .handlers
            .borrow()
            .get(&event)
            .into_iter()
            .flatten()
            .filter(|handler| {
                r#type != 1
                    || current
                        .as_ref()
                        .is_none_or(|current| same_handler(current, handler))
            })
            .cloned()
            .collect();

        for handler in found.iter().rev() {
            if handler.handle(event) {
                return true;
            }
        }

        if r#type == 1
            && event == UserCommand::Cancel
            && Self::state().key_map_state_base().down.get()
        {
            let handler = registry.cancel_stack.borrow_mut().pop();
            if let Some(handler) = handler {
                handler.handle(UserCommand::StackableCancel);
                return true;
            }
        }
        false
    }
    pub fn read_set(reader: &mut IniReader) {
        let set = KeySet::new();
        Self::with_key_sets(|sets| sets.borrow_mut().push(set.clone()));
        while reader.read_value() {
            if reader.is_value("nickname") {
                *set.name.borrow_mut() = reader.value();
            } else if reader.is_value("key")
                && let Some(command) = Self::find_command_name(Some(&reader.get_string(0)))
            {
                set.commands.borrow_mut().push(command);
            }
        }
    }
    pub fn read_version(reader: &mut IniReader) -> bool {
        reader.read_header() && reader.is_header(Self::KEYMAP_VERSION)
    }
    pub fn find_set(name: Option<&str>) -> Option<Rc<KeySet>> {
        let name = name?;
        Self::with_key_sets(|sets| {
            sets.borrow()
                .iter()
                .find(|set| eq_ignore_case(&set.name.borrow(), name))
                .cloned()
        })
    }
    pub fn load_file(name: Option<&str>) -> i32 {
        let mut count = 0;
        let path = DataFolder::path(name.unwrap_or_default());

        let mut reader = IniReader::new();
        if reader.open(&path) {
            if !Self::read_version(&mut reader) {
                Log::error(&format!("KeyMap file ({path}) is an old version"));
                reader.reset();
            }

            while reader.read_header() {
                if reader.is_header("KeyCmd") {
                    let command = KeyCommand::new();
                    if command.read(&mut reader) {
                        Self::with_key_commands(|commands| commands.borrow_mut().push(command));
                    }
                } else if reader.is_header("KeyMap") {
                    count += 1;
                    Self::read_set(&mut reader);
                }
            }
        } else {
            ClientMain::fatal_error(ClientMain::FILE_OPEN_FAILED_TEXT_ID, Some(&path));
        }
        count
    }
    pub fn get_set(name: Option<&str>) -> Option<Rc<KeySet>> {
        if !Self::loaded() {
            Self::set_loaded(true);
            if Self::load_file(Some(Self::DEFAULT_FILE)) != 0 {
                Self::load_user(Self::get_user_path().as_deref());
            }
        }
        Self::find_set(name)
    }
    pub fn dispatch_key(r#type: i32) -> bool {
        let state = Self::state();
        let base = state.key_map_state_base();
        if base.key.get() == VirtualKey::None {
            return false;
        }

        let mut node = Self::with_active_sets(|sets| sets.borrow().first());
        while let Some(current) = node {
            let commands = current.value().commands.borrow().clone();
            for command in commands {
                let keys = command.keys.borrow().clone();
                for key in keys {
                    if key.code.get() == base.key.get()
                        && command.r#match(&key, &state)
                        && Self::dispatch(command.id.get(), r#type)
                    {
                        return true;
                    }
                }
            }
            node = current.next();
        }
        false
    }
    pub fn get_binding(command: &Rc<KeyCommand>, binding: &Rc<KeyBinding>, index: u32) -> bool {
        let keys = command.keys.borrow();
        let Some(key) = keys.get(index as usize) else {
            return false;
        };
        binding.key.set(key.code.get());
        binding.modifiers.set(key.modifiers.get());
        true
    }
    pub fn get_command_binding(id: UserCommand, binding: &Rc<KeyBinding>, index: u32) -> bool {
        Self::key_commands()
            .iter()
            .any(|command| command.id.get() == id && Self::get_binding(command, binding, index))
    }
    pub fn add_modifier_name(buffer: &mut String, size: i32, key: VirtualKey, ids: StringId) {
        let length = utf16_length(buffer);
        let name = Keyboard::key_name(key, size - length);
        if name.is_empty() {
            buffer.push_str(&ResourceStrings::load(ids, size - length));
        } else {
            buffer.push_str(&name);
            if ((utf16_length(buffer) + 3) as u32) < size as u32 {
                buffer.push_str(" + ");
            }
        }
    }
}
