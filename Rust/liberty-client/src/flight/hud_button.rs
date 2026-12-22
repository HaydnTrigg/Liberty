use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::flight::Hud;
use crate::flight::HudItemState;
use crate::flight::IHudItem;
use crate::flight::ShipKeyCommand;
use crate::flight::Space;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowButton;
use crate::interface::WindowButtonBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowObject;
use crate::interface::WindowObjectBase;
use crate::interface::window_button_draw;
use crate::interface::window_button_update;
use crate::interface::window_object_delete;
use crate::interface::window_object_on_close;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct HudButton {
    pub this: Weak<Self>,
    pub base: WindowButtonBase,
    pub action: RefCell<String>,
    pub action_event: Cell<UserCommand>,
    pub item_state: Rc<HudItemState>,
}

impl HudButton {
    pub fn new(ini: &mut IniReader) -> Rc<Self> {
        let button = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowButtonBase::new(),
            action: RefCell::new(String::new()),
            action_event: Cell::new(UserCommand::None),
            item_state: HudItemState::new(),
        });
        let transform = &button.base.base.base.transform;
        let mut placement = transform.get();
        placement.translation = Vector::new(0.0, 0.0, -5.0);
        transform.set(placement);
        while ini.read_value() {
            if ini.is_value("action") {
                button.set_action(Some(&ini.value()));
            } else if ini.is_value("object") {
                button.create(None, Some(&ini.value()), None);
            } else if ini.is_value("object_pos") {
                let position = ini.get_vector();
                let mut placement = transform.get();
                placement.translation = position;
                transform.set(placement);
                let mut base = button.base.base_2.get();
                base.translation = position;
                button.base.base_2.set(base);
                button.set_transform(base);
            } else if ini.is_value("tool_tip_id") {
                button
                    .item_state
                    .tool_tip_ids
                    .set(StringId(
                        FloatConversion::float_to_int(ini.get_float(0)) as _
                    ));
            }
        }
        button
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_action(&self, value: Option<&str>) {
        let action = value.unwrap_or("");
        *self.action.borrow_mut() = action.to_string();
        self.action_event.set(match action {
            "radio" => UserCommand::Radio,
            "status" => UserCommand::Status,
            "zoom" => UserCommand::RadarZoom,
            "navmap" => UserCommand::NavMap,
            "toggle_manuevers" => UserCommand::ManeuverWindow,
            _ => UserCommand::None,
        });
    }
}

impl LinkTree<dyn Window3D> for HudButton {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudButton {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        window_object_on_close(self);
        self.item_state.delete();
        window_object_delete(self);
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_button_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_button_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_button_turn_to(self, orientation)
    }
    fn on_close(&self) {
        crate::interface::window_object_on_close(self)
    }
    fn update(&self) {
        self.base.base.base.visible.set(
            Hud::static_buttons_shown()
                && ClientConfig::is_option_on(ConfigOption::Interface)
                && ClientConfig::is_option_on(ConfigOption::Hud),
        );
        if self.base.mouse_over.get() {
            self.request_tool_tip();
        }
        window_button_update(self);
    }
    fn on_mouse_over(&self, mouse: Vector) {
        crate::interface::window_button_on_mouse_over(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        crate::interface::window_button_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.key.get() == KeyMap::KEY_BUTTON0
            && mouse_event.r#type.get() == WindowEventType::Pressed
        {
            let command = ShipKeyCommand::new();
            command.event.set(self.action_event.get());
            if command.event.get() != UserCommand::None {
                return Space::handle_key_command(&command);
            }
        }
        false
    }
    fn draw(&self) {
        OpenGl::disable(GlCapability::DepthTest);
        window_button_draw(self);
    }
}

impl WindowObject for HudButton {
    fn window_object_base(&self) -> &WindowObjectBase {
        &self.base.base
    }
    fn window_object_rc(&self) -> Rc<dyn WindowObject> {
        self.rc()
    }
}

impl WindowButton for HudButton {
    fn window_button_base(&self) -> &WindowButtonBase {
        &self.base
    }
    fn window_button_rc(&self) -> Rc<dyn WindowButton> {
        self.rc()
    }
}

impl IHudItem for HudButton {
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
}
