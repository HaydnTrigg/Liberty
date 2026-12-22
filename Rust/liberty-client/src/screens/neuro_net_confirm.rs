use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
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
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::current;
use crate::screens::same_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetConfirm {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    question: RefCell<Option<Rc<dyn TextControl>>>,
    yes_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
    no_button: RefCell<Option<Rc<dyn WireButtonControl>>>,
}

impl NeuroNetConfirm {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            question: RefCell::new(None),
            yes_button: RefCell::new(None),
            no_button: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn close(&self, yes: bool) {
        if let Some(parent) = self.window3_d_base().parent() {
            parent.handle_command(
                if yes {
                    WindowCommand::ConfirmAccepted
                } else {
                    WindowCommand::ConfirmDeclined
                },
                None,
                0,
            );
        }
        self.release_mouse();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
}

impl LinkTree<dyn Window3D> for NeuroNetConfirm {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetConfirm {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        WindowManager::set_modal_count(WindowManager::modal_count() - 1);
        WindowManager::set_focus(None);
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
        let confirm = Window3DBase::require_setup::<NeuroNetConfirmConfirmSetup>(setup);
        let zero = Vector::new(0.0, 0.0, 0.0);
        let position = Vector::new(-0.018, 0.0, -1.0);
        let box_position = position + Vector::new(0.02, 0.015, 0.0);
        self.create_static(
            Some("Confirm_deleteBox"),
            StaticSpec {
                model: Some(WindowManager::DIMMING_FRAME),
                position: box_position,
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let question = self.create_text(
            Some("Confirm_delTxt"),
            TextSpec {
                font: Some(&confirm.question_style),
                position: position + Vector::new(0.025, 0.05, 0.0),
                hardpoint: None,
                width: 0.4,
                height: 0.12,
                ids: ResourceStrings::IDS_ACCEPT_BUTTON,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        question.block().set_wrap(true);
        question.replace_text(Some(&confirm.text));
        *self.question.borrow_mut() = Some(question);
        let yes_position = position - Vector::new(0.085, 0.05, 0.0);
        let no_position = position + Vector::new(0.13, -0.05, 0.0);
        let button_size = Vector::new(0.09, 0.021, 0.0);
        *self.yes_button.borrow_mut() = Some(self.create_button(
            Some("Confirm_delBtnYes"),
            WireButtonSpec {
                sound: None,
                position: yes_position,
                size: button_size,
                white: false,
                tool_tip: StringId::None,
                command: UserCommand::None,
                sides: None,
            },
        ));
        *self.no_button.borrow_mut() = Some(self.create_button(
            Some("Confirm_delBtnNo"),
            WireButtonSpec {
                sound: None,
                position: no_position,
                size: button_size,
                white: false,
                tool_tip: StringId::None,
                command: UserCommand::None,
                sides: None,
            },
        ));
        for (name, text_position, ids) in [
            (
                "Confirm_delBtnYesText",
                yes_position,
                ResourceStrings::IDS_YES,
            ),
            ("Confirm_delBtnNoText", no_position, ResourceStrings::IDS_NO),
        ] {
            self.create_text(
                Some(name),
                TextSpec {
                    font: Some("ButtonText"),
                    position: text_position,
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            );
        }
        self.window3_d_base()
            .z_order
            .set(GeneralDialogs::DIALOG_Z_ORDER);
        self.window3_d_base().layer.set(NeuroNet::TOP_LAYER);
        self.add(UserCommand::Yes);
        self.add(UserCommand::No);
        self.add(UserCommand::Cancel);
        self.add(UserCommand::Enter);
        WindowManager::set_focus(Some(self.window3_d_rc()));
        WindowManager::set_modal_count(WindowManager::modal_count() + 1);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if command == WindowCommand::EditCancelled {
            self.handle(UserCommand::Cancel);
        }
        false
    }
    fn draw(&self) {
        NeuroNet::flush_controls();
        window_control_draw(self);
    }
}

impl WindowControl for NeuroNetConfirm {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_at(&self, offset: Vector) {
        self.set_offset(offset);
        self.move_to(self.window3_d_base().transform.get().translation);
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked {
            if same_object(sender, current(&self.yes_button).as_ref()) {
                self.close(true);
            } else if same_object(sender, current(&self.no_button).as_ref()) {
                self.close(false);
            } else {
                Log::error("Invalid button in confirmation dialog");
            }
        }
        false
    }
}

impl IDataViewOwner for NeuroNetConfirm {}

impl EventIHandler for NeuroNetConfirm {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::Cancel | UserCommand::No => {
                self.close(false);
                true
            }
            UserCommand::Enter | UserCommand::Yes => {
                self.close(true);
                true
            }
            _ => false,
        }
    }
}

#[derive(Default)]
pub struct NeuroNetConfirmConfirmSetup {
    pub this: Weak<Self>,
    pub text: String,
    pub question_style: String,
}

impl NeuroNetConfirmConfirmSetup {
    pub fn new(text: String, question_style: &str) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            text,
            question_style: question_style.to_string(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl IWindowSetup for NeuroNetConfirmConfirmSetup {}
