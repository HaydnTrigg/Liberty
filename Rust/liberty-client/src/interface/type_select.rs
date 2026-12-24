use crate::ClientMain;
use crate::Modal;
use crate::common::DisplayManager;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextControlBase;
use crate::interface::TextMessageButton;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNetExit;
use crate::screens::NeuroNetPreferences;
use liberty_engine::mathematics::Vector;
use liberty_game::FormatArgument;
use liberty_game::ResourceFormat;
use liberty_game::common::PlayerAccount;
use liberty_game::common::StringId;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static TYPE_SELECT_OPEN_LABELS: RefCell<Vec<StringId>> = RefCell::new(vec![StringId(1268), ResourceStrings::IDS_LOAD_GAME, StringId(1270), NeuroNetPreferences::IDS_OPTIONS, StringId(1273)]);
    static TYPE_SELECT_OPEN_MESSAGES: RefCell<Vec<IntroState>> = RefCell::new(vec![IntroState::NewGame, IntroState::LoadGame, IntroState::Multiplayer, IntroState::Options, IntroState::Exit]);
}

#[derive(Default)]
pub struct TypeSelect {
    pub this: Weak<Self>,
    pub base: Window3DBase,
    pub selection: Cell<IntroState>,
    pub buttons: Vec<Rc<TextMessageButton>>,
    pub frames: RefCell<Vec<Rc<dyn Window3D>>>,
    pub version_text: RefCell<Option<Rc<dyn TextControl>>>,
    pub time: Cell<f64>,
    pub pending: Cell<IntroState>,
    pub closing: Cell<bool>,
    pub close_frames: Cell<i32>,
}

impl TypeSelect {
    pub const BUTTON_COUNT: i32 = 5;
    const REFERENCE_LINES: f32 = 768.0;
    fn with_open_labels<R>(f: impl FnOnce(&RefCell<Vec<StringId>>) -> R) -> R {
        TYPE_SELECT_OPEN_LABELS.with(f)
    }
    fn with_open_messages<R>(f: impl FnOnce(&RefCell<Vec<IntroState>>) -> R) -> R {
        TYPE_SELECT_OPEN_MESSAGES.with(f)
    }
    const IDS_ONLINE_PLAY_NOTICE: StringId = StringId(393707);
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Window3DBase::new(),
            buttons: (0..Self::BUTTON_COUNT)
                .map(|_| TextMessageButton::new())
                .collect(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn slide_out(&self, button: IntroState) -> bool {
        if self.closing.get() {
            return false;
        }
        self.close_frames.set(0);
        self.pending.set(button);
        self.closing.set(true);
        self.time.set(0.35);
        true
    }
    pub fn slide(&self) {
        for button_index in 0..Self::BUTTON_COUNT {
            let frame_x = f64::from(6 - button_index) * 0.1 + self.time.get();
            let button_y = 0.1725f32 - button_index as f32 * 0.0822f32;
            let button = &self.buttons[button_index as usize];
            let frame = self.frames.borrow()[button_index as usize].clone();
            if frame_x - f64::from(0.455f32) > f64::from(-0.455f32) {
                button.move_to(Vector::new(-0.455, button_y, -1.0));
                frame.move_to(Vector::new(0.0, 0.0, 0.0));
            } else {
                button.move_to(Vector::new(
                    (frame_x - f64::from(0.455f32)) as f32,
                    button_y,
                    -1.0,
                ));
                frame.move_to(Vector::new(frame_x as f32, 0.0, 0.0));
            }
        }
    }
    pub fn open(&self) {
        self.selection.set(IntroState::None);
        self.closing.set(false);
        self.pending.set(IntroState::None);
        self.setup(None, None);
        let height =
            Font::require_font("Normal").get_height() as f32 * 0.002 * Self::REFERENCE_LINES
                / DisplayManager::layout_height() as f32;
        let this = self.window3_d_rc();
        for frame_index in 0..Self::BUTTON_COUNT {
            let frame = WindowManager::require_new_window::<StaticControl>(
                Some("bImg"),
                "StaticControl",
                Some(&this),
                None,
            );
            {
                let mut frames = self.frames.borrow_mut();
                let window = frame.clone() as Rc<dyn Window3D>;
                if (frame_index as usize) < frames.len() {
                    frames[frame_index as usize] = window;
                } else {
                    frames.push(window);
                }
            }
            frame.initialize(StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\FRONT_button.cmp"),
                position: Vector::new(-0.33, 0.155f32 - frame_index as f32 * 0.0815f32, -1.0),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            });
        }

        for button_index in 0..Self::BUTTON_COUNT {
            let label_id = Self::with_open_labels(|labels| labels.borrow()[button_index as usize]);
            let message =
                Self::with_open_messages(|messages| messages.borrow()[button_index as usize]);
            let label = ResourceStrings::load(label_id, 64);
            self.buttons[button_index as usize].create(
                Some(&this),
                Some(&label),
                0.25,
                height,
                message.0,
            );
        }
        for button_index in 0..Self::BUTTON_COUNT {
            self.buttons[button_index as usize]
                .base
                .horizontal_align
                .set(TextAlignment::Center);
        }
        self.time.set(-2.0);

        let version_text = WindowManager::create_window(
            Some("Version".to_string()),
            Some("TextControl".to_string()),
            Some(&this),
            None,
        )
        .map(|window| {
            (window as Rc<dyn Any>)
                .downcast::<TextControlBase>()
                .unwrap_or_else(|_| panic!("Unable to cast the window to TextControl."))
                as Rc<dyn TextControl>
        });
        *self.version_text.borrow_mut() = version_text.clone();
        if let Some(version_text) = version_text {
            version_text.initialize(
                TextSpec {
                    font: Some("Normal"),
                    position: Vector::new(0.32, -0.35, -1.0),
                    hardpoint: None,
                    width: 0.25,
                    height,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            );
            let format = ResourceStrings::load(ResourceStrings::IDS_VERSION_FORMAT, 256);
            let client_version = ClientMain::client_version();
            let version = ResourceFormat::format_wide(
                &format,
                &[
                    FormatArgument::I32(i32::from((client_version >> 24) as u8)),
                    FormatArgument::I32(((client_version >> 16) & 0xFF) as i32),
                ],
            );
            version_text.replace_text(Some(&version));
        }
        self.add(UserCommand::Cancel);
    }
}

impl LinkTree<dyn Window3D> for TypeSelect {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for TypeSelect {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        for button_index in (0..Self::BUTTON_COUNT).rev() {
            self.buttons[button_index as usize].delete();
        }
        <dyn EventIHandler>::destruct(&(self.rc() as Rc<dyn EventIHandler>));
        crate::interface::window3_d_delete(self);
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.time.set(1.0);
        crate::interface::window3_d_setup(self, parent, setup);
        true
    }
    fn on_close(&self) {
        self.remove_all();
        self.base.active.set(false);
        self.base.visible.set(false);
        Intro::close_children(&self.window3_d_rc());
        let version_text = self.version_text.borrow().clone();
        if let Some(version_text) = version_text {
            version_text.delete();
        }
        *self.version_text.borrow_mut() = None;
        WindowManager::close(&self.window3_d_rc());
    }
    fn update(&self) {
        crate::interface::window3_d_update(self);

        if self.time.get() <= 1.0 && !self.closing.get() {
            let mut delta_time = FrameTiming::get_delta();
            if delta_time > 0.5 {
                delta_time = 0.5;
            }
            self.time.set(self.time.get() + delta_time * 1.5);
            self.slide();
            if self.time.get() > -0.8 && self.time.get() < -0.1 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
        } else if self.closing.get() {
            self.time
                .set(self.time.get() - FrameTiming::get_delta() * 1.5);
            self.slide();
            if self.time.get() < 0.0 && self.time.get() > -0.4 {
                InterfaceSound::play(InterfaceSoundId::MotionSwish);
            }
            if self.time.get() <= -0.9 {
                self.close_frames.set(self.close_frames.get() + 1);
                for button_index in 0..Self::BUTTON_COUNT {
                    self.buttons[button_index as usize].hide();
                    let frame = self.frames.borrow()[button_index as usize].clone();
                    frame.hide();
                }
                if self.close_frames.get() >= 2 {
                    self.selection.set(self.pending.get());
                    self.closing.set(false);
                }
            }
        }
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command != WindowCommand::TextMessageButtonClicked {
            return false;
        }

        InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
        match IntroState(value) {
            IntroState::Multiplayer => {
                let this = self.rc();
                Modal::run(async move {
                    if PlayerAccount::exists()
                        || GeneralDialogs::ask_yes_no(Self::IDS_ONLINE_PLAY_NOTICE).await
                    {
                        this.slide_out(IntroState::Multiplayer);
                    }
                });
                true
            }
            IntroState::LoadGame | IntroState::Options | IntroState::NewGame => {
                self.slide_out(IntroState(value))
            }
            IntroState::Exit => {
                NeuroNetExit::open();
                true
            }
            _ => false,
        }
    }
}

impl EventIHandler for TypeSelect {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Cancel {
            return false;
        }
        NeuroNetExit::open();
        true
    }
}
