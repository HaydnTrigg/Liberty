use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextWindow;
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
use crate::interface::window3_d_setup;
use crate::screens::KnowledgeMap;
use crate::screens::OfferAnswer;
use crate::screens::OfferDialogMode;
use crate::screens::formatted_text_list;
use crate::screens::same_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::FormattedText;
use liberty_game::common::StringId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type OfferCallback = Rc<dyn Fn(OfferAnswer)>;

pub struct NeuroNetOfferDialog {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub callback: RefCell<Option<OfferCallback>>,
    pub accept_only: Cell<bool>,
    pub controls: RefCell<Option<Rc<NeuroNetOfferDialogControlSet>>>,
}

impl NeuroNetOfferDialog {
    const TITLES_BY_MODE: [StringId; 5] = [
        StringId(0x546),
        StringId(0x650),
        StringId(0x547),
        StringId(0x651),
        StringId(0x651),
    ];
    pub const IDS_DIALOG_TITLE: StringId = StringId(1000);
    pub const IDS_ACCEPT_TIP: StringId = StringId(818);
    pub const IDS_DECLINE_TIP: StringId = StringId(819);
    pub const IDS_CLOSE_TIP: StringId = StringId(820);
    pub const IDS_DECLINE: StringId = StringId(1352);
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            callback: RefCell::new(None),
            accept_only: Cell::new(false),
            controls: RefCell::new(None),
        });
        WindowManager::set_neuro_net_dialog_open(true);
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn controls(&self) -> Rc<NeuroNetOfferDialogControlSet> {
        self.controls
            .borrow()
            .clone()
            .expect("The offer dialog has no controls.")
    }
    fn set_controls(&self, value: Rc<NeuroNetOfferDialogControlSet>) {
        *self.controls.borrow_mut() = Some(value);
    }
    fn answer(&self, answer: OfferAnswer) {
        let callback = self.callback.borrow().clone();
        if let Some(callback) = callback {
            callback(answer);
        }
    }
    pub fn open(
        &self,
        mode: OfferDialogMode,
        text: &Rc<FormattedText>,
        accept_only: bool,
        callback: Option<OfferCallback>,
    ) {
        if mode != OfferDialogMode::Bribe {
            KnowledgeMap::learn_text(text);
        }
        *self.callback.borrow_mut() = callback;

        let controls = self.controls();
        let list = formatted_text_list(text);
        controls.offer_text.set_scroll(0, 0);
        controls.offer_text.clear();
        controls.offer_text.append(&list);

        controls
            .title
            .replace_text_ids(Self::TITLES_BY_MODE[mode as usize]);

        if mode == OfferDialogMode::Mission
            || mode == OfferDialogMode::InformationOffer
            || mode == OfferDialogMode::Bribe
        {
            controls.bottom_close_button.hide();
            controls.bottom_close_text.hide();
            controls.accept_button.show();
            controls.accept_text.show();
            controls.decline_button.show();
            controls.decline_text.show();
        } else if mode == OfferDialogMode::Rumor || mode == OfferDialogMode::Information {
            controls.accept_button.hide();
            controls.accept_text.hide();
            controls.decline_button.hide();
            controls.decline_text.hide();
            controls.bottom_close_button.show();
            controls.bottom_close_text.show();
        }

        if accept_only {
            controls.decline_button.hide();
            controls.decline_text.hide();
            controls.close_button.hide();
            self.accept_only.set(true);

            let offset = controls.accept_button.window_control_base().offset.get();
            let middle = Vector::new(0.0, -0.21, 0.0);
            controls.accept_button.set_model_offset(middle);
            let moved = middle - offset;

            let mut text_offset = controls.accept_text.window_control_base().offset.get();
            text_offset += moved;
            controls.accept_text.set_model_offset(text_offset);
        }
        list.delete();
    }
}

impl LinkTree<dyn Window3D> for NeuroNetOfferDialog {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetOfferDialog {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        WindowManager::set_neuro_net_dialog_open(false);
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
        self.set_controls(NeuroNetOfferDialogControlSet::new(&self.rc()));
        self.move_to(Vector::new(0.0, 0.0, -1.288));
        self.add(UserCommand::Cancel);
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
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for NeuroNetOfferDialog {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked {
            let controls = self.controls();
            if same_object(sender, Some(&controls.close_button))
                || same_object(sender, Some(&controls.decline_button))
                || same_object(sender, Some(&controls.bottom_close_button))
            {
                self.answer(OfferAnswer::Declined);
                return true;
            }
            if same_object(sender, Some(&controls.accept_button)) {
                self.answer(OfferAnswer::Accepted);
                return true;
            }
        }
        false
    }
}

impl IDataViewOwner for NeuroNetOfferDialog {}

impl EventIHandler for NeuroNetOfferDialog {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event == UserCommand::Cancel && !self.accept_only.get() {
            self.answer(OfferAnswer::Declined);
            return true;
        }
        false
    }
}

pub struct NeuroNetOfferDialogControlSet {
    pub this: Weak<Self>,
    pub accept_button: Rc<dyn WireButtonControl>,
    pub accept_text: Rc<dyn TextControl>,
    pub close_button: Rc<dyn ButtonControl>,
    pub title: Rc<dyn TextControl>,
    pub offer_text: Rc<dyn RichTextWindow>,
    pub decline_button: Rc<dyn WireButtonControl>,
    pub decline_text: Rc<dyn TextControl>,
    pub bottom_close_button: Rc<dyn WireButtonControl>,
    pub bottom_close_text: Rc<dyn TextControl>,
}

impl NeuroNetOfferDialogControlSet {
    pub fn new(window: &Rc<NeuroNetOfferDialog>) -> Rc<Self> {
        let zero = Vector::new(0.0, 0.0, 0.0);
        window.create_static(
            Some("OfferDialogBackground"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp"),
                position: zero,
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let title = window.create_text(
            Some("OfferDialogTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.418, 0.253, 0.0),
                hardpoint: None,
                width: 0.839,
                height: 0.06,
                ids: NeuroNetOfferDialog::IDS_DIALOG_TITLE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let offer_text = window.create_rich_text(
            Some("OfferDialogOfferText"),
            0.785,
            0.34,
            Vector::new(-0.4, 0.181, 0.0),
            true,
        );
        let accept_button = window.create_button(
            Some("OfferDialogAcceptButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(-0.142, -0.21, 0.0),
                size: Vector::new(0.09, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetOfferDialog::IDS_ACCEPT_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let close_button = window.create_button_control(
            Some("OfferDialogCloseButton"),
            ButtonSpec {
                model: Some("Interface\\TextOffer\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.397, 0.231, 0.0),
                hardpoint: None,
                size: Vector::new(0.018, 0.018, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let decline_button = window.create_button(
            Some("OfferDialogDeclineButton"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(0.13, -0.21, 0.0),
                size: Vector::new(0.09, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetOfferDialog::IDS_DECLINE_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let accept_text = window.create_text(
            Some("OfferDialogAcceptText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(-0.23, -0.188, 0.0),
                hardpoint: None,
                width: 0.172,
                height: 0.06,
                ids: ResourceStrings::IDS_ACCEPT_BUTTON,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let decline_text = window.create_text(
            Some("OfferDialogDeclineText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(0.041, -0.188, 0.0),
                hardpoint: None,
                width: 0.177,
                height: 0.06,
                ids: NeuroNetOfferDialog::IDS_DECLINE,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let bottom_close_button = window.create_button(
            Some("OfferDialogClose2Button"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(0.0, -0.21, 0.0),
                size: Vector::new(0.09, 0.026, 0.0),
                white: false,
                tool_tip: NeuroNetOfferDialog::IDS_CLOSE_TIP,
                command: UserCommand::None,
                sides: None,
            },
        );
        let bottom_close_text = window.create_text(
            Some("OfferDialogCloseText"),
            TextSpec {
                font: Some("ButtonText"),
                position: Vector::new(-0.09, -0.19, 0.0),
                hardpoint: None,
                width: 0.179,
                height: 0.06,
                ids: ResourceStrings::IDS_CLOSE_BUTTON,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );

        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            accept_button,
            accept_text,
            close_button,
            title,
            offer_text,
            decline_button,
            decline_text,
            bottom_close_button,
            bottom_close_text,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
