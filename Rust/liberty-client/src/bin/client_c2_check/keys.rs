use crate::Random;
use crate::Setup;
use liberty_client::interface::EventIHandler;
use liberty_client::interface::HardpointTypes;
use liberty_client::interface::InterfaceColors;
use liberty_client::interface::InterfaceSound;
use liberty_client::interface::Key;
use liberty_client::interface::KeyBinding;
use liberty_client::interface::KeyMap;
use liberty_client::interface::KeyMapStateBase;
use liberty_client::interface::KeyModifiers;
use liberty_client::interface::TgaHeader;
use liberty_client::interface::UserCommand;
use liberty_client::interface::WindowManager;
use liberty_client::interface::WindowSize;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusWriter;
use liberty_game::common::HardpointType;
use liberty_platform::KeyInput;
use liberty_platform::VirtualKey;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

struct Handler {
    this: Weak<Self>,
    name: &'static str,
    handled: Vec<UserCommand>,
    log: Rc<RefCell<String>>,
}

impl Handler {
    fn new(name: &'static str, handled: &[UserCommand], log: &Rc<RefCell<String>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name,
            handled: handled.to_vec(),
            log: log.clone(),
        })
    }
}

impl EventIHandler for Handler {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.this.upgrade().expect("the handler is alive")
    }
    fn handle(&self, event: UserCommand) -> bool {
        let _ = write!(self.log.borrow_mut(), " {}:{}", self.name, event.0);
        self.handled.contains(&event)
    }
}

const BUTTONS: [VirtualKey; 9] = [
    KeyMap::KEY_BUTTON0,
    KeyMap::KEY_BUTTON1,
    KeyMap::KEY_BUTTON2,
    KeyMap::KEY_BUTTON3,
    KeyMap::KEY_BUTTON4,
    KeyMap::KEY_BUTTON5,
    KeyMap::KEY_BUTTON6,
    KeyMap::KEY_BUTTON7,
    KeyMap::KEY_WHEEL,
];

pub fn dump(setup: &Setup, out: &mut String) {
    let census = CensusWriter::create(&setup.path("keymap_census.txt")).expect("the census opens");
    KeyMap::write_census(&census);
    census.close();

    bindings(out);
    key_text(setup, out);
    user_keys(setup, out);
    dispatch(out);
    tables(out);
}

fn bindings(out: &mut String) {
    for id in 0..KeyMap::EVENT_COUNT + 3 {
        let name = KeyMap::get_event_name(id).unwrap_or_default();
        let _ = write!(
            out,
            "event {id} {name} {}",
            KeyMap::find_event(Some(&name.to_ascii_lowercase())).0
        );
        let command = UserCommand(id as i32);
        for alternative in [false, true] {
            let binding = KeyBinding::new();
            let found = if alternative {
                KeyMap::get_alt_key(command, &binding)
            } else {
                KeyMap::get_key(command, &binding)
            };
            if found {
                for size in [64, 12, 4] {
                    let mut text = String::new();
                    KeyMap::get_key_name(&binding, &mut text, size);
                    let _ = write!(out, " [{text}]");
                }
            }
        }
        out.push('\n');
    }
}

fn key_text(setup: &Setup, out: &mut String) {
    let texts = [
        "\"A",
        "\"",
        "0x41",
        "0",
        "65",
        "300",
        "-3",
        "-9",
        "-10",
        "13, shift",
        "13, SHIFT, control",
        "13, alt, shiftless",
        "13, controls,alt",
        "13, bogus",
        "0xffffffff, alt",
        "abc",
        "27, alt, , shift",
    ];
    let mut ini = String::from("[Keys]\n");
    for text in texts {
        let _ = writeln!(ini, "key = {text}");
    }
    let path = setup.path("keytext.ini");
    FileSystem::write_all_bytes(&path, ini.as_bytes()).expect("the key text is written");
    let mut reader = IniReader::new();
    let _ = writeln!(out, "open {}", reader.open(&path) as u8);
    reader.read_header();
    while reader.read_value() {
        let key = Key::new();
        let read = key.read(&mut reader);
        let _ = writeln!(
            out,
            "key [{}] {} {} {:02x}",
            reader.line(),
            read as u8,
            key.code.get().0,
            key.modifiers.get().census_value()
        );
    }
}

fn user_keys(setup: &Setup, out: &mut String) {
    KeyMap::set_key(
        UserCommand::Cruise,
        VirtualKey(0x41),
        KeyModifiers::new(true, false, true),
        VirtualKey(0x57),
        KeyModifiers::new(true, false, false),
    );
    KeyMap::set_key(
        UserCommand::Cruise,
        VirtualKey(0x42),
        KeyModifiers::new(false, true, false),
        VirtualKey(0),
        KeyModifiers::default(),
    );
    KeyMap::set_key(
        UserCommand::Cruise,
        VirtualKey(0x43),
        KeyModifiers::default(),
        VirtualKey(0),
        KeyModifiers::default(),
    );
    KeyMap::set_key(
        UserCommand::Afterburn,
        VirtualKey(0),
        KeyModifiers::default(),
        VirtualKey(9),
        KeyModifiers::default(),
    );
    let path = setup.path("userkeys.ini");
    KeyMap::save_user(Some(&path));
    let _ = writeln!(out, "load {}", KeyMap::load_user(Some(&path)));
    KeyMap::save_user(Some(&setup.path("userkeys2.ini")));
}

fn dispatch(out: &mut String) {
    let names: Vec<String> = KeyMap::with_key_sets(|sets| {
        sets.borrow()
            .iter()
            .map(|set| set.name.borrow().clone())
            .collect()
    });
    KeyMap::activate_map(Some(&names[0]));
    let log = Rc::new(RefCell::new(String::new()));
    let handlers = [
        Handler::new(
            "a",
            &[
                UserCommand::Button1,
                UserCommand::Cruise,
                UserCommand::NextTarget,
                UserCommand::Character,
            ],
            &log,
        ),
        Handler::new("b", &[UserCommand::Button0, UserCommand::Cancel], &log),
        Handler::new("c", &[UserCommand::Wheel, UserCommand::Afterburn], &log),
    ];
    let keys: Vec<(VirtualKey, KeyModifiers)> = KeyMap::with_key_commands(|commands| {
        commands
            .borrow()
            .iter()
            .flat_map(|command| {
                command
                    .keys
                    .borrow()
                    .iter()
                    .map(|key| (key.code.get(), key.modifiers.get()))
                    .collect::<Vec<_>>()
            })
            .collect()
    });
    let mut random = Random::new(7);
    for step in 0..6000 {
        let handler = &handlers[random.next(3) as usize];
        let action = random.next(24);
        let mut result = 0;
        match action {
            0 | 1 => handler.add(UserCommand(random.next(204) as i32)),
            2 => handler.remove(UserCommand(random.next(204) as i32)),
            3 => {
                if random.next(8) == 0 {
                    handler.remove_all();
                }
            }
            4 => handler.add_cancel(),
            5 => handler.remove_cancel(),
            6 => KeyMap::push_handler(handler.event_handler_rc()),
            7 => KeyMap::remove_handler(&handler.event_handler_rc()),
            8 => <dyn EventIHandler>::destruct(&handler.event_handler_rc()),
            9 => KeyMap::activate_map(Some(&names[random.next(names.len() as u32) as usize])),
            10 => KeyMap::deactivate_map(Some(&names[random.next(names.len() as u32) as usize])),
            11..=13 => {
                let state = KeyMapStateBase::new_rc();
                state.key.set(BUTTONS[random.next(9) as usize]);
                state.down.set(random.next(2) == 0);
                state.double_click.set(random.next(4) == 0);
                result =
                    KeyMap::mouse_event(&(state as Rc<dyn liberty_client::interface::KeyMapState>))
                        as i32;
            }
            14 | 15 => {
                result =
                    KeyMap::send_event(UserCommand(random.next(204) as i32), random.next(2) == 0)
                        as i32
            }
            16 => handler.add(
                [
                    UserCommand::Cancel,
                    UserCommand::Key,
                    UserCommand::Character,
                    UserCommand::Cruise,
                    UserCommand::StackableCancel,
                ][random.next(5) as usize],
            ),
            17 => result = KeyMap::on_key(KeyInput::typed(random.next(200) as u16)) as i32,
            _ => {
                let (key, _) = keys[random.next(keys.len() as u32) as usize];
                let input = KeyInput::new(key, random.next(2) == 0, random.next(4) == 0, 0);
                result = KeyMap::on_key(input) as i32;
            }
        }
        let state = KeyMap::state();
        let state = state.key_map_state_base();
        let current = KeyMap::get_handler().is_some() as u8;
        let _ = writeln!(
            out,
            "step {step} {action} {result} {current} {} {} {} {:02x}{}",
            state.key.get().0,
            state.down.get() as u8,
            state.repeat.get() as u8,
            state.modifiers.get().census_value(),
            log.borrow()
        );
        log.borrow_mut().clear();
    }
    for handler in &handlers {
        <dyn EventIHandler>::destruct(&handler.event_handler_rc());
    }
}

fn tables(out: &mut String) {
    for index in -1..=HardpointTypes::get_count() {
        let r#type: HardpointType = HardpointTypes::get(index);
        let _ = writeln!(
            out,
            "hardpoint {index} {} {} {} {}",
            r#type as i32,
            HardpointTypes::get_group(r#type),
            HardpointTypes::get_kind(r#type) as i32,
            HardpointTypes::is_shield_generator(r#type) as u8
        );
    }
    for name in [
        "ui_select_item",
        "UI_ROLLOVER",
        "hud_comm_window",
        "nothing",
        "",
    ] {
        let _ = writeln!(out, "sound {name} {}", InterfaceSound::find(Some(name)).0);
    }

    let mut random = Random::new(11);
    for _ in 0..40 {
        let bytes: Vec<u8> = (0..18)
            .map(|_| [0, 1, 2, 3, 8, 16, 24, 32, 200, 255][random.next(10) as usize])
            .collect();
        let header = TgaHeader::read(&bytes);
        let _ = writeln!(
            out,
            "tga {} {} {} {} {}",
            header.has_alpha() as u8,
            header.color_map_size(),
            header.format().0,
            header.pixels(),
            header.width
        );
    }
    for _ in 0..400 {
        let mut number = || random.next(2001) as f32 / 1000.0 - 1.0;
        let size = WindowSize::new_x_y_z(
            number().abs() * 0.4,
            number().abs() * 0.4,
            number().abs() * 0.4,
        );
        let place = Transform::from_translation(Vector::new(number(), number(), number() - 1.0));
        let mouse = Vector::new(number(), number(), -1.0);
        let _ = write!(out, "{}", size.hit(place, mouse) as u8);
    }
    out.push('\n');
    for phase in [false, true] {
        WindowManager::set_blink(phase);
        for step in 0..32 {
            WindowManager::set_blink_time(step as f32 * 0.3 / 31.0);
            let blink = InterfaceColors::blink();
            let color = InterfaceColors::blink_color(InterfaceColors::purple());
            let _ = writeln!(
                out,
                "blink {} {} {} {} {} {} {} {}",
                blink.r, blink.g, blink.b, blink.a, color.r, color.g, color.b, color.a
            );
        }
    }
    WindowManager::reset_blink();
}
