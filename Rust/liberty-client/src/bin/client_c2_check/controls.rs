use crate::Random;
use crate::Setup;
use crate::window_dump;
use crate::window_dump::b;
use liberty_client::common::FrameTiming;
use liberty_client::common::Mouse;
use liberty_client::common::Rgba;
use liberty_client::common::TextAlignment;
use liberty_client::interface::ButtonSpec;
use liberty_client::interface::CargoBarSpec;
use liberty_client::interface::ControlNotification;
use liberty_client::interface::IDataViewOwner;
use liberty_client::interface::KeyMap;
use liberty_client::interface::KeyMapState;
use liberty_client::interface::KeyMapStateBase;
use liberty_client::interface::LinkTree;
use liberty_client::interface::LinkTreeBase;
use liberty_client::interface::ScrollControlSpec;
use liberty_client::interface::ScrollPartSpec;
use liberty_client::interface::ScrollRange;
use liberty_client::interface::ScrollThumbSpec;
use liberty_client::interface::StaticSpec;
use liberty_client::interface::TextSpec;
use liberty_client::interface::UIScroll;
use liberty_client::interface::UserCommand;
use liberty_client::interface::Window3D;
use liberty_client::interface::Window3DBase;
use liberty_client::interface::WindowCommand;
use liberty_client::interface::WindowControl;
use liberty_client::interface::WindowControlBase;
use liberty_client::interface::WindowEvent;
use liberty_client::interface::WindowManager;
use liberty_client::interface::WindowManagerWindowEvents;
use liberty_client::interface::WireButtonSpec;
use liberty_client::interface::WireControls;
use liberty_client::interface::WireStaticControl;
use liberty_client::interface::window_control_delete;
use liberty_client::interface::window_control_handle_command;
use liberty_client::interface::window_control_hit_test;
use liberty_client::interface::window_control_move_to;
use liberty_client::interface::window_control_on_close;
use liberty_client::interface::window_control_on_mouse_button;
use liberty_client::interface::window_control_turn_to;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use liberty_platform::KeyInput;
use liberty_platform::VirtualKey;
use liberty_platform::interop::Point;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

struct LogParent {
    this: Weak<Self>,
    base: WindowControlBase,
    log: RefCell<String>,
}

impl LogParent {
    fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            log: RefCell::new(String::new()),
        })
    }
    fn rc(&self) -> Rc<Self> {
        self.this.upgrade().expect("the parent is alive")
    }
}

impl LinkTree<dyn Window3D> for LogParent {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl IDataViewOwner for LogParent {}

impl Window3D for LogParent {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        window_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        Some(self.rc())
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        window_control_turn_to(self, orientation)
    }
    fn on_close(&self) {
        window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        let _ = write!(self.log.borrow_mut(), " command:{}:{value}", command.0);
        window_control_handle_command(self, command, sender, value)
    }
}

impl WindowControl for LogParent {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn on_edit_changed(&self, text: Option<&str>) {
        let _ = write!(self.log.borrow_mut(), " edited:{}", text.unwrap_or("null"));
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        let name = sender
            .and_then(|sender| sender.window3_d_base().name())
            .unwrap_or_else(|| "-".to_string());
        let _ = write!(self.log.borrow_mut(), " {name}:{}:{value}", message.0);
        false
    }
}

fn state(key: VirtualKey, down: bool, double_click: bool) -> Rc<dyn KeyMapState> {
    let state = KeyMapStateBase::new_rc();
    state.key.set(key);
    state.down.set(down);
    state.double_click.set(double_click);
    state
}

const KEYS: [VirtualKey; 8] = [
    VirtualKey(0x41),
    VirtualKey(0x37),
    VirtualKey(0x08),
    VirtualKey(0x0D),
    VirtualKey(0x62),
    VirtualKey(0x25),
    VirtualKey(0x20),
    VirtualKey(0x08),
];

fn draw(parent: &Rc<LogParent>, out: &mut String) {
    WindowManager::begin_draw();
    WireControls::begin();
    parent.draw();
    let lines = WireControls::lines();
    let _ = write!(
        out,
        "lines {} {} {}",
        lines.vertex_count.get(),
        lines.index_count.get(),
        WireControls::screen_lines().vertex_count.get()
    );
    for vertex in lines
        .vertices
        .borrow()
        .iter()
        .take(lines.vertex_count.get() as usize)
    {
        let _ = write!(out, " {} {:08x}", crate::v(vertex.position), vertex.color);
    }
    for index in lines
        .indices
        .borrow()
        .iter()
        .take(lines.index_count.get() as usize)
    {
        let _ = write!(out, " {index}");
    }
    out.push('\n');
    WireControls::flush();
    WindowManager::end_draw();
}

pub fn dump(_setup: &Setup, out: &mut String) {
    let events = WindowManagerWindowEvents::new();
    let parent = LogParent::new();
    parent.window3_d_base().set_name(Some("root".to_string()));
    parent.setup(None, None);
    parent.move_to(Vector::new(0.0, 0.0, -1.0));

    let none = StringId::None;
    let button_size = Vector::new(0.03, 0.02, 0.0);
    let at = |x: f32, y: f32| Vector::new(x, y, 0.0);
    parent.create_button_control(
        Some("b1"),
        ButtonSpec {
            model: None,
            toggled_model: None,
            sound: Some("ui_select_item"),
            event_name: None,
            offset: at(-0.2, 0.15),
            hardpoint: None,
            size: button_size,
            no_mesh_render: true,
            no_color_change: false,
            tool_tip: none,
            toggled_tool_tip: none,
        },
        UserCommand::None,
    );
    parent.create_button_control(
        Some("b2"),
        ButtonSpec {
            model: None,
            toggled_model: None,
            sound: None,
            event_name: Some("nextx"),
            offset: at(-0.1, 0.15),
            hardpoint: None,
            size: button_size,
            no_mesh_render: true,
            no_color_change: false,
            tool_tip: none,
            toggled_tool_tip: none,
        },
        UserCommand::NextTarget,
    );
    parent.create_toggle_button(
        Some("t1"),
        ButtonSpec {
            model: None,
            toggled_model: None,
            sound: None,
            event_name: None,
            offset: at(0.0, 0.15),
            hardpoint: None,
            size: button_size,
            no_mesh_render: true,
            no_color_change: false,
            tool_tip: none,
            toggled_tool_tip: none,
        },
    );
    let wires = [
        parent.create_button(
            Some("w1"),
            WireButtonSpec {
                sound: Some("ui_filter_select"),
                position: at(-0.2, 0.05),
                size: button_size,
                white: false,
                tool_tip: none,
                command: UserCommand::None,
                sides: None,
            },
        ),
        parent.create_button(
            Some("w2"),
            WireButtonSpec {
                sound: None,
                position: at(-0.1, 0.05),
                size: button_size,
                white: false,
                tool_tip: none,
                command: UserCommand::None,
                sides: None,
            },
        ),
        parent.create_button(
            Some("w3"),
            WireButtonSpec {
                sound: None,
                position: at(0.0, 0.05),
                size: button_size,
                white: false,
                tool_tip: none,
                command: UserCommand::Cruise,
                sides: None,
            },
        ),
    ];
    parent.create_wire_static(Some("s1"), at(0.1, 0.05), button_size, false, none, None);
    parent.create_static(
        Some("s2"),
        StaticSpec {
            model: None,
            position: at(0.1, 0.15),
            hardpoint: None,
            size: button_size,
            z_enable: false,
            z_clear: false,
            no_mesh_render: true,
            no_wire_render: true,
            no_coloring: false,
            render_to_window: false,
            force_radius: 0,
        },
    );
    let text = parent.create_text(
        Some("x1"),
        TextSpec {
            font: None,
            position: at(-0.15, -0.05),
            hardpoint: None,
            width: 0.1,
            height: 0.03,
            ids: none,
            justification: TextAlignment::Near,
            tool_tip: none,
        },
        false,
    );
    text.set_clickable(true);
    text.set_text(Some("Hello world"));
    let edit = parent.create_edit(
        Some("e1"),
        TextSpec {
            font: None,
            position: at(0.0, -0.05),
            hardpoint: None,
            width: 0.1,
            height: 0.03,
            ids: none,
            justification: TextAlignment::Near,
            tool_tip: none,
        },
    );
    edit.start_editing(12);
    for (index, (name, slider)) in [("c1", false), ("c2", true)].into_iter().enumerate() {
        parent.create_scroll_control(
            Some(name),
            ScrollControlSpec {
                back: ScrollPartSpec {
                    mesh: None,
                    offset: at(0.15 + index as f32 * 0.05, 0.0),
                    hardpoint: None,
                    mouse: Vector::new(0.012, 0.14, 0.0),
                    no_mesh_render: true,
                },
                next_button: ScrollPartSpec {
                    mesh: None,
                    offset: at(0.15 + index as f32 * 0.05, -0.15),
                    hardpoint: None,
                    mouse: Vector::new(0.012, 0.01, 0.0),
                    no_mesh_render: true,
                },
                previous_button: ScrollPartSpec {
                    mesh: Some(""),
                    offset: at(0.15 + index as f32 * 0.05, 0.15),
                    hardpoint: None,
                    mouse: Vector::new(0.012, 0.01, 0.0),
                    no_mesh_render: true,
                },
                thumb: ScrollThumbSpec {
                    mesh: None,
                    first_offset: at(0.15 + index as f32 * 0.05, 0.13),
                    last_offset: at(0.15 + index as f32 * 0.05, -0.13),
                    first_hardpoint: None,
                    last_hardpoint: None,
                    mouse: Vector::new(0.012, 0.012, 0.0),
                    no_mesh_render: true,
                },
                min_range: 0,
                max_range: 20,
                page_size: 5,
                slider_behavior: slider,
            },
        );
    }
    let cargo = parent.create_cargobar(
        Some("g1"),
        CargoBarSpec {
            model: "",
            offset: at(-0.1, -0.12),
            hardpoint_name: None,
            mouse_size: Vector::new(0.08, 0.01, 0.0),
            label_ids: none,
            color: Rgba {
                r: 1,
                g: 2,
                b: 3,
                a: 4,
            },
        },
    );
    cargo.set_amount(50, 20);
    let scrolls: [Rc<dyn UIScroll>; 3] = [
        parent.create_scroll(
            Some("u1"),
            at(-0.25, 0.1),
            0.02,
            0.2,
            ScrollRange {
                first: 0,
                last: 100,
                page: 10,
            },
            false,
        ),
        parent.create_scroll(
            Some("u2"),
            at(-0.2, -0.16),
            0.2,
            0.02,
            ScrollRange {
                first: 0,
                last: 7,
                page: 3,
            },
            true,
        ),
        parent.create_cycle(
            Some("u3"),
            at(0.02, -0.16),
            0.1,
            0.02,
            ScrollRange {
                first: 0,
                last: 5,
                page: 1,
            },
            true,
        ),
    ];
    window_dump::tree(&parent.window3_d_rc(), 0, out);

    let names: Vec<Rc<dyn Window3D>> = parent.window3_d_base().children();
    let mut random = Random::new(3);
    let mut held = false;
    WireControls::startup();
    for step in 0..12000 {
        let action = random.next(28);
        let pick = names[if random.next(3) == 0 {
            9 + random.next(6)
        } else {
            random.next(names.len() as u32)
        } as usize]
            .clone();
        let control = pick.as_control().expect("the child is a control");
        let mut result = false;
        match action {
            0..=5 => {
                let reach = [0.02, 0.05, 0.16][random.next(3) as usize];
                let x = (random.next(2001) as f32 / 1000.0 - 1.0) * reach;
                let y = (random.next(2001) as f32 / 1000.0 - 1.0) * reach;
                let mut screen = Vector::default();
                WindowManager::camera().point_to_screen(
                    &mut screen.x,
                    &mut screen.y,
                    &mut screen.z,
                    control.get_position() + Vector::new(x, y, 0.0),
                );
                Mouse::set_position(Point {
                    x: screen.x as i32,
                    y: screen.y as i32,
                });
                result = KeyMap::send_event(UserCommand::Move, true);
            }
            6..=10 => {
                held = !held;
                result =
                    KeyMap::mouse_event(&state(KeyMap::KEY_BUTTON0, held, random.next(5) == 0));
            }
            11 => {
                result =
                    KeyMap::mouse_event(&state(KeyMap::KEY_BUTTON1, random.next(2) == 0, false))
            }
            12 => {
                Mouse::set_wheel([-120, 120][random.next(2) as usize]);
                result = KeyMap::mouse_event(&state(KeyMap::KEY_WHEEL, true, false));
            }
            13..=16 => {
                let delta = (1 + random.next(12)) as f64 / 30.0;
                FrameTiming::set_clamped_delta(delta);
                FrameTiming::set_total_time(FrameTiming::total_time() + delta);
                WindowManager::update(delta);
            }
            17..=19 => {
                let key = KEYS[random.next(8) as usize];
                result = KeyMap::on_key(KeyInput::new(key, random.next(2) == 0, false, 0));
            }
            20 => match random.next(6) {
                0 => control.set_selected(random.next(2) == 0),
                1 => control.set_custom_color(
                    Rgba {
                        r: 9,
                        g: 8,
                        b: 7,
                        a: 6,
                    },
                    random.next(2) == 0,
                ),
                2 => control.set_shown(random.next(5) != 0),
                3 => control.set_rotate(random.next(2) == 0),
                4 => control.set_draw_disabled(random.next(2) == 0),
                _ => control.window3_d_base().active.set(random.next(4) != 0),
            },
            21 => {
                let first = random.next(20) as i32;
                let last = random.next(20) as i32;
                control.set_scroll_range(first, last);
                control.set_scroll_position(random.next(30) as i32 - 5);
            }
            22 => {
                if random.next(6) == 0 {
                    let x = (random.next(2001) as f32 / 1000.0 - 1.0) * 0.02;
                    parent.move_to(Vector::new(x, -x, -1.0));
                }
            }
            23 => match random.next(4) {
                0 => text.type_out(40),
                1 => text.replace_text(Some("Some other words")),
                2 => text.set_blink(random.next(2) == 0),
                _ => edit.replace_text(Some("42")),
            },
            24 => {
                let scroll = &scrolls[random.next(3) as usize];
                match random.next(4) {
                    0 => scroll.set_range(random.next(5) as f32, random.next(40) as f32),
                    1 => scroll.set_scroll_value(random.next(50) as f32 - 3.0),
                    2 => scroll.set_page(random.next(12) as f32),
                    _ => scroll.set_step(random.next(4) as f32),
                }
            }
            25 => {
                let shared: Vec<Option<Rc<dyn WireStaticControl>>> = wires
                    .iter()
                    .map(|wire| Some(wire.clone() as Rc<dyn WireStaticControl>))
                    .collect();
                WireControls::share_sides(&shared, 1 + random.next(3) as i32);
            }
            26 => {
                if random.next(3) == 0 {
                    parent.capture_mouse();
                } else {
                    parent.release_mouse();
                }
                WindowManager::set_modal_count(random.next(2) as i32);
            }
            _ => {
                result = pick.handle_command(
                    if random.next(4) == 0 {
                        WindowCommand::Hide
                    } else {
                        WindowCommand::Show
                    },
                    None,
                    0,
                );
            }
        }
        let mouse_over = WindowManager::mouse_over()
            .and_then(|window| window.window3_d_base().name())
            .unwrap_or_else(|| "-".to_string());
        let _ = write!(
            out,
            "step {step} {action} {} over {mouse_over} capture",
            b(result)
        );
        let mut capture = WindowManager::capture();
        while let Some(window) = capture {
            let _ = write!(
                out,
                " {}",
                window.window3_d_base().name().unwrap_or_default()
            );
            capture = window.window3_d_base().next_capture.borrow().clone();
        }
        let _ = writeln!(out, " log{}", parent.log.borrow());
        parent.log.borrow_mut().clear();
        window_dump::line(&pick, 1, out);
        if step % 100 == 0 {
            window_dump::tree(&parent.window3_d_rc(), 0, out);
            draw(&parent, out);
        }
    }

    for name in ["b1", "W2", "u1", "nothing"] {
        let _ = writeln!(
            out,
            "find {name} {} {}",
            b(WindowManager::find(Some(name)).is_some()),
            b(parent.find_child(Some(name)).is_some())
        );
    }
    let _ = writeln!(
        out,
        "type {}",
        b(WindowManager::find_by_type(Some("textcontrol")).is_some())
    );
    parent.set_hidden(true);
    parent.set_offset(Vector::new(0.1, 0.2, 0.3));
    window_dump::tree(&parent.window3_d_rc(), 0, out);
    WindowManager::set_modal_count(0);
    WindowManager::destroy(Some(&parent.window3_d_rc()));
    WindowManager::remove_closed();
    let _ = writeln!(
        out,
        "left {} {}",
        b(WindowManager::with_open_head(|head| head
            .borrow()
            .is_some())),
        parent.window3_d_base().children().len()
    );
    events.delete();
    let _ = writeln!(
        out,
        "handlers {}",
        KeyMap::registry().handlers.borrow().len()
    );
}
