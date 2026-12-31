use crate::fixed_context::FixedContext;
use crate::server;
use crate::state;
use crate::window_dump;
use liberty_client::common::FrameTiming;
use liberty_client::common::Mouse;
use liberty_client::interface::ControlNotification;
use liberty_client::interface::KeyMap;
use liberty_client::interface::RichTextWindow;
use liberty_client::interface::UIFastTable;
use liberty_client::interface::UserCommand;
use liberty_client::interface::Window3D;
use liberty_client::interface::WindowCast;
use liberty_client::interface::WindowCommand;
use liberty_client::interface::WindowControl;
use liberty_client::interface::WindowKey;
use liberty_client::interface::WindowManager;
use liberty_client::screens::Chat;
use liberty_client::screens::NeuroNet;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::TextRenderContext;
use liberty_platform::VirtualKey;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;

pub struct Scenario {
    pub out: Rc<RefCell<String>>,
    pub module: RefCell<String>,
}

pub fn run(commands: &str) -> String {
    let scenario = Scenario {
        out: Rc::new(RefCell::new(String::new())),
        module: RefCell::new("chat".to_string()),
    };
    server::connect(&scenario.out);
    Mouse::set_is_enabled(true);
    for line in commands.lines() {
        let line = line.trim();
        if line.is_empty() || line.starts_with('#') {
            continue;
        }
        scenario.line(&format!("> {line}"));
        let words: Vec<&str> = line.split_whitespace().collect();
        scenario.execute(words[0], &words[1..], line);
    }

    scenario.out.borrow().clone()
}

impl Scenario {
    pub fn line(&self, text: &str) {
        let _ = writeln!(self.out.borrow_mut(), "{text}");
    }

    fn execute(&self, command: &str, arguments: &[&str], line: &str) {
        if state::run(self, command, arguments) {
            return;
        }
        match command {
            "keymap" => KeyMap::activate_map(Some(arguments[0])),
            "chat-startup" => Chat::startup(),
            "tips" => {
                WindowManager::create_window(
                    Some("ToolTip".to_string()),
                    Some("ToolTip".to_string()),
                    None,
                    None,
                );
                WindowManager::create_window(
                    Some("Rollover".to_string()),
                    Some("Rollover".to_string()),
                    None,
                    None,
                );
            }
            "neuronet" => NeuroNet::create(true),
            "destroy-neuronet" => NeuroNet::destroy(),
            "open" => {
                let name = arguments.get(1).unwrap_or(&arguments[0]);
                let window = WindowManager::create_window(
                    Some(name.to_string()),
                    Some(arguments[0].to_string()),
                    None,
                    None,
                );
                self.line(&format!("opened {}", window.is_some()));
            }
            "close" => WindowManager::destroy(Some(&self.window(arguments[0]))),
            "event" => {
                let event = KeyMap::find_event(Some(arguments[0]));
                assert!(
                    event != UserCommand::Blank,
                    "there is no event {}",
                    arguments[0]
                );
                self.line(&format!("event {}", KeyMap::send_event(event, false)));
            }
            "frame" => self.frames(
                arguments[0].parse().expect("no count"),
                arguments[1].parse().expect("no time"),
            ),
            "draw" => WindowManager::draw(),
            "message" => {
                let window = self.window(arguments[0]);
                let message = match arguments[1] {
                    "clicked" => ControlNotification::Clicked,
                    "doubleclicked" => ControlNotification::DoubleClicked,
                    "scroll" => ControlNotification::ScrollChanged,
                    "released" => ControlNotification::ReleasedOutside,
                    "over" => ControlNotification::MouseOver,
                    "textover" => ControlNotification::TextMouseOver,
                    name => panic!("there is no message {name}"),
                };
                let sender = arguments
                    .get(2)
                    .filter(|&&name| name != "-")
                    .map(|name| self.control(&window, name));
                let value = arguments
                    .get(3)
                    .map_or(0, |value| value.parse().expect("no value"));
                let handled = window.as_control().expect("not a control").handle_message(
                    message,
                    sender.as_ref(),
                    value,
                );
                self.line(&format!("handled {handled}"));
            }
            "command" => {
                let window = self.window(arguments[0]);
                let command = match arguments[1] {
                    "show" => WindowCommand::Show,
                    "hide" => WindowCommand::Hide,
                    "accepted" => WindowCommand::ConfirmAccepted,
                    "declined" => WindowCommand::ConfirmDeclined,
                    "entered" => WindowCommand::EditEntered,
                    "cancelled" => WindowCommand::EditCancelled,
                    "tableselected" => WindowCommand::TableSelected,
                    "itemclicked" => WindowCommand::ItemClicked,
                    name => panic!("there is no command {name}"),
                };
                let sender = arguments
                    .get(2)
                    .filter(|&&name| name != "-")
                    .map(|name| self.control(&window, name));
                let value = arguments
                    .get(3)
                    .map_or(0, |value| value.parse().expect("no value"));
                self.line(&format!(
                    "handled {}",
                    window.handle_command(command, sender.as_ref(), value)
                ));
            }
            "table-select" => {
                let window = self.window(arguments[0]);
                let table = <dyn UIFastTable>::cast_window(
                    &self.control(&window, arguments[1]).window3d_rc(),
                )
                .expect("not a table");
                self.line(&format!(
                    "selected {}",
                    table.select(arguments[2].parse().expect("no row"))
                ));
            }
            "scroll-to" => {
                let window = self.window(arguments[0]);
                self.control(&window, arguments[1])
                    .set_scroll_position(arguments[2].parse().expect("no position"));
            }
            "key" => {
                let window = self.window(arguments[0]);
                let state = WindowKey {
                    down: arguments.get(2) != Some(&"up"),
                    ..WindowKey::default()
                };
                self.line(&format!(
                    "handled {}",
                    window.on_key(VirtualKey(arguments[1].parse().expect("no key")), state)
                ));
            }
            "text" => {
                let window = self.window(arguments[0]);
                let text = line.splitn(4, ' ').nth(3).unwrap_or("");
                self.control(&window, arguments[1]).replace_text(Some(text));
            }
            "dump" => {
                let mut text = String::new();
                match WindowManager::find(Some(arguments[0])) {
                    Some(window) => self.tree(&window, &mut text),
                    None => text.push_str("no window\n"),
                }
                self.out.borrow_mut().push_str(&text);
            }
            "windows" => self.windows(),
            _ => panic!("there is no command {command}"),
        }
    }

    pub fn window(&self, name: &str) -> Rc<dyn Window3D> {
        WindowManager::find(Some(name)).unwrap_or_else(|| panic!("there is no window {name}"))
    }

    pub fn control(&self, window: &Rc<dyn Window3D>, name: &str) -> Rc<dyn WindowControl> {
        fn find(window: &Rc<dyn Window3D>, name: &str) -> Option<Rc<dyn Window3D>> {
            for child in window.window3d_base().children() {
                if child
                    .window3d_base()
                    .name()
                    .as_deref()
                    .is_some_and(|child_name| child_name.replace(' ', "_") == name)
                {
                    return Some(child);
                }
                if let Some(found) = find(&child, name) {
                    return Some(found);
                }
            }
            None
        }
        find(window, name)
            .and_then(|control| control.as_control())
            .unwrap_or_else(|| panic!("there is no control {name}"))
    }

    fn frames(&self, count: i32, seconds: f64) {
        for _ in 0..count {
            FrameTiming::set_clamped_delta(seconds);
            WindowManager::update(seconds);
        }
    }

    fn windows(&self) {
        let mut node = WindowManager::with_open_head(|head| head.borrow().clone());
        while let Some(current) = node {
            if let Some(window) = current.window()
                && window.window3d_base().parent().is_none()
            {
                let base = window.window3d_base();
                let (kind, name) = (
                    base.r#type.borrow().clone().unwrap_or_default(),
                    base.name().unwrap_or_default(),
                );
                self.line(&format!(
                    "window {kind} {name} {}{}",
                    base.visible.get() as i32,
                    base.active.get() as i32
                ));
            }
            node = current.next();
        }
    }

    fn tree(&self, window: &Rc<dyn Window3D>, out: &mut String) {
        window_dump::tree(window, 1, out);
        self.texts(window, out);
    }

    fn texts(&self, window: &Rc<dyn Window3D>, out: &mut String) {
        let name = window.window3d_base().name().unwrap_or_default();
        if let Some(instance) = window
            .as_control()
            .and_then(|control| control.window_control_base().object.instance())
        {
            let _ = writeln!(
                out,
                "  model {name} {}",
                window_dump::t(instance.transform())
            );
        }
        if let Some(rich) = <dyn RichTextWindow>::cast_window(window) {
            let _ = writeln!(
                out,
                "  text {name}{}",
                list_text(&rich.rich_text_window_base().list)
            );
        }
        if let Some(table) = <dyn UIFastTable>::cast_window(window) {
            for (index, cell) in table.ui_fast_table_base().cells.borrow().iter().enumerate() {
                let _ = writeln!(out, "  cell {name} {index}{}", list_text(&cell.text));
            }
            for (index, row) in table
                .ui_fast_table_base()
                .row_info
                .borrow()
                .iter()
                .enumerate()
            {
                let _ = writeln!(
                    out,
                    "  row {name} {index} {}{}{} {}",
                    row.highlight.get() as i32,
                    row.selectable.get() as i32,
                    row.line.get() as i32,
                    row.group.get()
                );
            }
        }
        for child in window.window3d_base().children() {
            self.texts(&child, out);
        }
    }
}

pub fn list_text(list: &Rc<dyn RenderDisplayList>) -> String {
    let context = FixedContext::new();
    let render: Rc<dyn TextRenderContext> = context.clone();
    render.reset_to_default();
    render.set_position_x(0);
    render.set_position_y(0);
    list.execute(&render, true);

    context.log.borrow().clone()
}
