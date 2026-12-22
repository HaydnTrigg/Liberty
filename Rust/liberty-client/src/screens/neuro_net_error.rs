use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowKey;
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetPause;
use crate::screens::current;
use crate::screens::same_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetError {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub mouse_shown_before_pause: Cell<bool>,
    pub text: RefCell<Option<Rc<dyn TextControl>>>,
    pub ok_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
}

impl NeuroNetError {
    pub fn new() -> Rc<Self> {
        let dialog = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            mouse_shown_before_pause: Cell::new(false),
            text: RefCell::new(None),
            ok_button: RefCell::new(None),
        });
        FrameTiming::pause();
        WindowManager::set_modal_count(WindowManager::modal_count() + 1);
        dialog
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn close(&self) {
        if let Some(parent) = self.window3_d_base().parent() {
            parent.handle_command(WindowCommand::ConfirmDeclined, None, 0);
        }
        NeuroNetPause::resume(self.mouse_shown_before_pause.get());
        self.release_mouse();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
}

impl LinkTree<dyn Window3D> for NeuroNetError {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetError {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        WindowManager::set_modal_count(WindowManager::modal_count() - 1);
        WindowManager::set_focus(None);
        KeyMap::remove_handler(&self.event_handler_rc());
        FrameTiming::unpause();
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        Mouse::set_cursor(Some("Arrow"), false);
        self.create_static(
            Some("Frame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\errorexplanation.cmp"),
                position: Vector::new(0.0, 0.0, -1.7),
                hardpoint: None,
                size: GeneralDialogs::ORIGIN,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let text = self.create_text(
            Some("Text"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(0.0, 0.0, -1.0),
                hardpoint: None,
                width: 0.53,
                height: 0.1335,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        text.block().set_wrap(true);
        *self.text.borrow_mut() = Some(text);
        let ok_button = self.create_button(
            Some("ErrorOkayButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(-0.012, -0.075, -1.0),
                size: Vector::new(0.133, 0.026, 0.0),
                white: false,
                tool_tip: StringId::None,
                command: UserCommand::None,
                sides: None,
            },
        );
        *self.ok_button.borrow_mut() = Some(ok_button);
        self.create_text(
            Some("ErrorOkayText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(-0.023, -0.09, -1.0),
                hardpoint: None,
                width: 0.158,
                height: 0.06,
                ids: ResourceStrings::IDS_OK,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        self.window3_d_base()
            .z_order
            .set(GeneralDialogs::DIALOG_Z_ORDER);
        self.window3_d_base()
            .layer
            .set(GeneralDialogs::DIALOG_LAYER);
        self.mouse_shown_before_pause.set(NeuroNetPause::suspend());
        WindowManager::set_focus(Some(self.window3_d_rc()));
        KeyMap::push_handler(self.event_handler_rc());
        self.add(UserCommand::Cancel);
        self.add(UserCommand::Enter);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn on_key(&self, key: VirtualKey, state: WindowKey) -> bool {
        if state.down && (key == VirtualKey::Escape || key == VirtualKey::Return) {
            self.close();
            return true;
        }
        false
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        NeuroNet::flush_controls();
        window_control_draw(self);
    }
}

impl WindowControl for NeuroNetError {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_at(&self, offset: Vector) {
        GeneralDialogs::show_dialog_at(&self.window_control_rc(), offset);
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked
            && same_object(sender, current(&self.ok_button).as_ref())
        {
            self.close();
        }
        false
    }
}

impl IDataViewOwner for NeuroNetError {}

impl EventIHandler for NeuroNetError {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::Cancel | UserCommand::Enter => {
                self.close();
                true
            }
            _ => false,
        }
    }
}
