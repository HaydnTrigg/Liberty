use crate::ClientConfig;
use crate::ClientMain;
use crate::LoginManager;
use crate::Modal;
use crate::ServerInfo;
use crate::common::FrameTiming;
use crate::common::Required;
use crate::common::ResourceStrings;
use crate::common::registry_store::RegistryStore;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RegistryKeyStack;
use crate::interface::RichText;
use crate::interface::RichTextAlignment;
use crate::interface::RichTextEditWindow;
use crate::interface::RichTextEditWindowBase;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWindowBase;
use crate::interface::RichTextWireButtonControl;
use crate::interface::ServerFilterBase;
use crate::interface::ServerFilterBaseBase;
use crate::interface::StaticSpec;
use crate::interface::ToggleButtonControl;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowKey;
use crate::interface::WindowManager;
use crate::interface::WireButtonSpec;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::Numbers;
use liberty_game::common::JustifyNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::StyleNode;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextStyle;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SERVER_FILTER_FILTERS: RefCell<Vec<Rc<ServerFilterFilterDescription>>> = RefCell::new(ServerFilter::initial_filters());
    static SERVER_FILTER_ITEM_COUNT: Cell<i32> = const { Cell::new(1) };
}

#[derive(Default)]
pub struct ServerFilter {
    pub this: Weak<Self>,
    pub base: ServerFilterBaseBase,
    pub filter_ping: Cell<bool>,
    pub filter_login: Cell<bool>,
    pub filter_version: Cell<bool>,
    pub filter_password: Cell<bool>,
    pub filter_lan: Cell<bool>,
    pub filter_experimental: Cell<bool>,
    pub max_ping: Cell<u32>,
}

impl ServerFilter {
    pub const DIALOG_TYPE: &str = "ServerFilterDialog";
    pub const ROW_HEIGHT: f32 = 0.03;
    pub const LABEL_WIDTH_SHORT: f32 = 0.28;
    pub const LABEL_WIDTH: f32 = 0.38;
    pub const TITLE_X: f32 = -0.15;
    pub const TITLE_Y: f32 = 0.19;
    pub const TITLE_WIDTH: f32 = 0.3;
    pub const TITLE_HEIGHT: f32 = 0.04;
    pub const CHECK_X: f32 = -0.2;
    pub const ROW_Z: f32 = 0.0;
    pub const EDIT_BOX_WIDTH: f32 = 0.1;
    pub const LABEL_X: f32 = -0.17;
    pub const EDIT_BOX_X: f32 = 0.14;
    pub const IDS_TITLE: StringId = StringId(393337);
    pub const IDS_ACCEPT: StringId = StringId(3035);
    pub const PING_LENGTH: i32 = 4;
    pub const REGISTRY_NAME: &str = "MP\\ServerFilter";
    pub fn with_filters<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ServerFilterFilterDescription>>>) -> R,
    ) -> R {
        SERVER_FILTER_FILTERS.with(f)
    }
    pub const FILTER_COUNT: i32 = 6;
    pub fn item_count() -> i32 {
        SERVER_FILTER_ITEM_COUNT.with(Cell::get)
    }
    pub fn set_item_count(value: i32) {
        SERVER_FILTER_ITEM_COUNT.with(|cell| cell.set(value));
    }
    fn initial_filters() -> Vec<Rc<ServerFilterFilterDescription>> {
        let row = |y: f32, edit_box_x: f32, has_edit_box: bool, label: u32, tool_tip: u32| {
            Rc::new_cyclic(|this| ServerFilterFilterDescription {
                this: this.clone(),
                y,
                z: Self::ROW_Z,
                check_x: Self::CHECK_X,
                label_x: Self::LABEL_X,
                edit_box_x,
                has_edit_box,
                label: StringId(label),
                tool_tip: StringId(tool_tip),
            })
        };
        vec![
            row(0.12, 0.12, true, 0x60078, 7000),
            row(0.072, Self::EDIT_BOX_X, false, 0x60074, 7001),
            row(0.024, Self::EDIT_BOX_X, false, 0x60073, 7002),
            row(-0.024, Self::EDIT_BOX_X, false, 0x60077, 7004),
            row(-0.072, Self::EDIT_BOX_X, false, 0x60075, 7005),
            row(-0.12, Self::EDIT_BOX_X, false, 0x601EF, 7003),
        ]
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFilterBaseBase::new(),
            filter_ping: Cell::new(false),
            filter_login: Cell::new(false),
            filter_version: Cell::new(true),
            filter_password: Cell::new(false),
            filter_lan: Cell::new(false),
            filter_experimental: Cell::new(true),
            max_ping: Cell::new(1000),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<ServerFilter>) {
        for ((_, flag), (_, other)) in self.flags().into_iter().zip(other.flags()) {
            flag.set(other.get());
        }
        self.max_ping.set(other.max_ping.get());
    }
    fn flags(&self) -> [(&'static str, &Cell<bool>); 6] {
        [
            ("Ping", &self.filter_ping),
            ("Login", &self.filter_login),
            ("Version", &self.filter_version),
            ("Password", &self.filter_password),
            ("Lan", &self.filter_lan),
            ("Experimental", &self.filter_experimental),
        ]
    }
    pub fn load(&self) {
        let keys = RegistryKeyStack::new();
        keys.set_root(Some(RegistryStore::CURRENT_USER));
        let registry_key = ClientConfig::with_registry_key(|cell| cell.borrow().clone());
        if keys.open(registry_key.as_deref()).is_some()
            && keys.open(Some(Self::REGISTRY_NAME)).is_some()
        {
            for (name, flag) in self.flags() {
                let mut value = flag.get() as i32;
                keys.get_int(Some(name), &mut value);
                flag.set(value != 0);
            }
            let mut max_ping = self.max_ping.get() as i32;
            keys.get_int(Some("MaxPing"), &mut max_ping);
            self.max_ping.set(max_ping as u32);
        }
        keys.close();
    }
    pub fn save(&self) {
        let keys = RegistryKeyStack::new();
        keys.set_root(Some(RegistryStore::CURRENT_USER));
        let registry_key = ClientConfig::with_registry_key(|cell| cell.borrow().clone());
        if keys.create(registry_key.as_deref()).is_some()
            && keys.create(Some(Self::REGISTRY_NAME)).is_some()
        {
            for (name, flag) in self.flags() {
                keys.set_int(Some(name), flag.get() as i32);
            }
            keys.set_int(Some("MaxPing"), self.max_ping.get() as i32);
        }
        keys.close();
    }
    pub async fn run_dialog(
        parent: Option<&Rc<dyn Window3D>>,
        filter: Option<&Rc<ServerFilter>>,
    ) -> bool {
        let setup = filter.map(|filter| filter.clone() as Rc<dyn IWindowSetup>);
        let dialog = WindowManager::create_window(
            Some(Self::DIALOG_TYPE.to_string()),
            Some(Self::DIALOG_TYPE.to_string()),
            parent,
            setup.as_ref(),
        );

        if let Some(dialog) = dialog.and_then(|window| window.as_control()) {
            dialog.capture_mouse();

            while WindowManager::find_by_type(Some(Self::DIALOG_TYPE)).is_some() {
                if !ClientMain::pump_messages() {
                    return false;
                }
                let elapsed = FrameTiming::get_delta();
                WindowManager::update(elapsed);
                let environment = ClientMain::with_current_environment(|environment| {
                    environment.borrow().clone()
                });
                if let Some(environment) = environment {
                    environment.update(elapsed as f32).await;
                }
                Modal::next_frame().await;
            }
        }
        true
    }
}

impl ServerFilterBase for ServerFilter {
    fn server_filter_base_base(&self) -> &ServerFilterBaseBase {
        &self.base
    }
    fn server_filter_base_rc(&self) -> Rc<dyn ServerFilterBase> {
        self.rc()
    }
    fn matches(&self, server: &Rc<ServerInfo>) -> bool {
        if self.filter_ping.get() && server.ping.get() > self.max_ping.get() {
            return false;
        }
        if self.filter_login.get() && !LoginManager::instance().has_login(Some(server)) {
            return false;
        }
        if self.filter_version.get() && server.version.get() != ClientMain::client_version() {
            return false;
        }
        if self.filter_password.get() && server.requires_password.get() {
            return false;
        }
        if self.filter_lan.get() && !server.lan.get() {
            return false;
        }
        if self.filter_experimental.get() && server.experimental.get() {
            return false;
        }
        true
    }
}

impl IWindowSetup for ServerFilter {}

#[derive(Default)]
pub struct ServerFilterFilterDescription {
    pub this: Weak<Self>,
    pub y: f32,
    pub z: f32,
    pub check_x: f32,
    pub label_x: f32,
    pub edit_box_x: f32,
    pub has_edit_box: bool,
    pub label: StringId,
    pub tool_tip: StringId,
}

impl ServerFilterFilterDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            y: Default::default(),
            z: Default::default(),
            check_x: Default::default(),
            label_x: Default::default(),
            edit_box_x: Default::default(),
            has_edit_box: Default::default(),
            label: Default::default(),
            tool_tip: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

fn add_node(list: &Rc<dyn RenderDisplayList>, node: Rc<dyn RdlNode>) {
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
}

fn same_control(first: Option<*const ()>, second: Option<*const ()>) -> bool {
    first == second
}

fn control_address<T: ?Sized>(control: &Rc<T>) -> *const () {
    Rc::as_ptr(control) as *const ()
}

pub struct ServerFilterFilterItem {
    pub this: Weak<Self>,
    pub check: RefCell<Option<Rc<ToggleButtonControl>>>,
    pub label: RefCell<Option<Rc<dyn RichTextWindow>>>,
    pub edit_box: RefCell<Option<Rc<dyn RichTextEditWindow>>>,
}

impl ServerFilterFilterItem {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            check: RefCell::new(None),
            label: RefCell::new(None),
            edit_box: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn focus(&self) {
        let edit_box = self.edit_box.borrow().clone();
        if let Some(edit_box) = edit_box {
            edit_box.focus();
        }
    }
    pub fn unfocus(&self) {
        let edit_box = self.edit_box.borrow().clone();
        if let Some(edit_box) = edit_box {
            edit_box.unfocus(false);
        }
    }
    pub fn click(&self) -> bool {
        let edit_box = self.edit_box.borrow().clone();
        if let Some(edit_box) = edit_box {
            edit_box.unfocus(false);
            if edit_box.hit_test(WindowManager::mouse_position())
                || self.label().hit_test(WindowManager::mouse_position())
            {
                edit_box.focus();
                return true;
            }
        }
        false
    }
    pub fn check(&self) -> Rc<ToggleButtonControl> {
        self.check
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The row is not initialized."))
    }
    pub fn set_check(&self, value: Rc<ToggleButtonControl>) {
        *self.check.borrow_mut() = Some(value);
    }
    pub fn label(&self) -> Rc<dyn RichTextWindow> {
        self.label
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The row is not initialized."))
    }
    pub fn set_label(&self, value: Rc<dyn RichTextWindow>) {
        *self.label.borrow_mut() = Some(value);
    }
    pub fn initialize(
        &self,
        parent: &Rc<dyn WindowControl>,
        description: &Rc<ServerFilterFilterDescription>,
    ) {
        let count = ServerFilter::item_count();
        let check = parent.create_toggle_button(
            Some(&format!("FilterCheck{count}")),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\check.3db"),
                toggled_model: Some("Interface\\NeuroNet\\Inventory\\repairblackbox.3db"),
                sound: Some("ui_shipview_select"),
                event_name: None,
                offset: Vector::new(description.check_x, description.y, description.z),
                hardpoint: None,
                size: Vector::new(0.012, 0.012, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: description.tool_tip,
                toggled_tool_tip: description.tool_tip,
            },
        );
        self.set_check(check.clone());
        check.set_draw_wire(true);

        let parent_window = parent.window3_d_rc();
        let label: Rc<dyn RichTextWindow> = WindowManager::require_new_window::<RichTextWindowBase>(
            Some(&format!("FilterLabel{count}")),
            "RichTextWin",
            Some(&parent_window),
            None,
        );
        self.set_label(label.clone());
        {
            let text: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
            RichText::read_infocard(description.label, &text);
            label.clear();
            label.append_node(&(StyleNode::new_new_style_id(TextStyle::Label) as Rc<dyn RdlNode>));
            label.append(&text);
        }
        let offset = parent.window_control_base().offset.get();
        label.set_position(
            Vector::new(
                description.label_x,
                ServerFilter::ROW_HEIGHT * 0.5 + description.y,
                description.z,
            ) + offset,
        );
        label.set_size(
            if description.has_edit_box {
                ServerFilter::LABEL_WIDTH_SHORT
            } else {
                ServerFilter::LABEL_WIDTH
            },
            ServerFilter::ROW_HEIGHT,
        );
        label
            .base_rich_text_window_base()
            .tip
            .text_id
            .set(description.tool_tip);
        label.base_rich_text_window_base().has_tip.set(true);
        label.set_vertical_align(RichTextAlignment::Center);

        if description.has_edit_box {
            let edit_box: Rc<dyn RichTextEditWindow> =
                WindowManager::require_new_window::<RichTextEditWindowBase>(
                    Some(&format!("FilterData{count}")),
                    "RichTextEditWin",
                    Some(&parent_window),
                    None,
                );
            *self.edit_box.borrow_mut() = Some(edit_box.clone());
            let offset = parent.window_control_base().offset.get();
            edit_box.set_position(
                Vector::new(
                    description.edit_box_x,
                    ServerFilter::ROW_HEIGHT * 0.5 + description.y,
                    description.z,
                ) + offset,
            );
            edit_box.set_size(ServerFilter::EDIT_BOX_WIDTH, ServerFilter::ROW_HEIGHT);
            edit_box.set_use_style(true);
            edit_box.set_ime(false);
            let edit = edit_box.rich_text_edit_window_base();
            add_node(&edit.style, StyleNode::new_new_style_id(TextStyle::Text));
            add_node(&edit.prefix, JustifyNode::new(TextJustify::Center));
            add_node(&edit.prefix, TextNode::new_new_text_length(" ", -1));
            edit_box.set_max_length(ServerFilter::PING_LENGTH);
            edit_box.base_rich_text_window_base().outline.set(true);
            edit_box.set_outline_color(InterfaceColors::light_blue_alpha());
            edit_box.set_vertical_align(RichTextAlignment::Center);
        } else {
            *self.edit_box.borrow_mut() = None;
        }
        ServerFilter::set_item_count(count + 1);
    }
}

pub struct ServerFilterServerFilterDialog {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub accept_button: RefCell<Option<Rc<RichTextWireButtonControl>>>,
    pub cancel_button: RefCell<Option<Rc<dyn ButtonControl>>>,
    pub title: RefCell<Option<Rc<dyn RichTextWindow>>>,
    pub items: Vec<Rc<ServerFilterFilterItem>>,
    pub filter: RefCell<Option<Rc<ServerFilter>>>,
    pub saved: Rc<ServerFilter>,
}

impl ServerFilterServerFilterDialog {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            accept_button: RefCell::new(None),
            cancel_button: RefCell::new(None),
            title: RefCell::new(None),
            items: (0..ServerFilter::FILTER_COUNT)
                .map(|_| ServerFilterFilterItem::new())
                .collect(),
            filter: RefCell::new(None),
            saved: ServerFilter::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn close(&self) {
        self.release_mouse();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    pub fn restore(&self) {
        let filter = self.filter.borrow().clone();
        Required::require(filter.as_ref()).copy_from(&self.saved);
    }
    pub fn read(&self) {
        let filter = self.filter.borrow().clone();
        if let Some(filter) = filter {
            for ((_, flag), item) in filter.flags().into_iter().zip(&self.items) {
                flag.set(!item.check().state.get());
            }

            let mut text = String::new();
            let edit_box = self.items[0].edit_box.borrow().clone();
            Required::require(edit_box.as_ref()).get_text(&mut text, 16);
            filter
                .max_ping
                .set(Numbers::parse_clamped_int(&text) as u32);
        }
    }
    pub fn write(&self) {
        let filter = self.filter.borrow().clone();
        if let Some(filter) = filter {
            for ((_, flag), item) in filter.flags().into_iter().zip(&self.items) {
                item.check().state.set(!flag.get());
            }

            let text = filter.max_ping.get().to_string();
            let edit_box = self.items[0].edit_box.borrow().clone();
            Required::require(edit_box.as_ref()).set_text(&text);
        }
    }
    fn sender_address(sender: Option<&Rc<dyn WindowControl>>) -> Option<*const ()> {
        sender.map(control_address)
    }
}

impl LinkTree<dyn Window3D> for ServerFilterServerFilterDialog {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ServerFilterServerFilterDialog {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_control_delete(self)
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
        if !crate::interface::window3_d_setup(self, parent, None) {
            return false;
        }

        let mut offset = self.window_control_base().offset.get();
        offset.z = -1.0;
        self.window_control_base().offset.set(offset);
        self.set_model(WindowManager::BLACK_PLANE.to_string(), None);
        let offset = self.window_control_base().offset.get();
        self.create_static(
            Some("Filter_BG"),
            StaticSpec {
                model: Some("Interface\\intro\\objects\\MULTI_attentionreq'd.cmp"),
                position: offset + Vector::new(0.0, 0.0, 0.01),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );

        let filter = Window3DBase::require_setup::<ServerFilter>(setup);
        *self.filter.borrow_mut() = Some(filter.clone());
        self.saved.copy_from(&filter);

        let this = self.window3_d_rc();
        let title: Rc<dyn RichTextWindow> = WindowManager::require_new_window::<RichTextWindowBase>(
            Some("FilterTitle"),
            "RichTextWin",
            Some(&this),
            None,
        );
        *self.title.borrow_mut() = Some(title.clone());
        let offset = self.window_control_base().offset.get();
        title.set_position(Vector::new(ServerFilter::TITLE_X, ServerFilter::TITLE_Y, 0.0) + offset);
        title.set_size(ServerFilter::TITLE_WIDTH, ServerFilter::TITLE_HEIGHT);
        {
            let text: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
            RichText::read_infocard(ServerFilter::IDS_TITLE, &text);
            title.clear();
            title.append_node(&(StyleNode::new_new_style_id(TextStyle::Text) as Rc<dyn RdlNode>));
            title.append_node(&(StyleNode::new_new_style_id(TextStyle::Title) as Rc<dyn RdlNode>));
            title.append(&text);
        }

        let cancel_button = self.create_button_control(
            Some("FilterCancel"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\X.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.225, 0.175, -1.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        *self.cancel_button.borrow_mut() = Some(cancel_button);
        let accept_button = self.create_rich_text_button(
            Some("FilterOk"),
            WireButtonSpec {
                sound: Some("ui_select_item"),
                position: Vector::new(0.0, -0.17, -1.0),
                size: Vector::new(0.05, 0.017, 0.0),
                white: false,
                tool_tip: ServerFilter::IDS_ACCEPT,
                command: UserCommand::None,
                sides: None,
            },
            ResourceStrings::IDS_OK,
        );
        *self.accept_button.borrow_mut() = Some(accept_button);

        let parent_control = self.window_control_rc();
        let filters = ServerFilter::with_filters(|cell| cell.borrow().clone());
        let count = ServerFilter::FILTER_COUNT as usize;
        for (item, filter) in self.items[..count].iter().zip(&filters[..count]) {
            item.initialize(&parent_control, filter);
        }

        self.write();
        self.capture_mouse();
        self.items[0].focus();
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.r#type.get() == WindowEventType::Pressed {
            for item in &self.items[..ServerFilter::FILTER_COUNT as usize] {
                if item.click() {
                    break;
                }
            }
        }
        true
    }
    fn on_key(&self, key: VirtualKey, state: WindowKey) -> bool {
        if !state.down && key == VirtualKey::Escape {
            self.restore();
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
        if command == WindowCommand::EditEntered {
            let edit_box = self.items[0].edit_box.borrow().clone();
            if same_control(
                edit_box.as_ref().map(control_address),
                Self::sender_address(sender),
            ) {
                self.items[0].unfocus();
                self.read();
                return true;
            }
        } else if command == WindowCommand::EditCancelled {
            self.restore();
            self.close();
            return true;
        }
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for ServerFilterServerFilterDialog {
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
        value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked {
            let accept_button = self.accept_button.borrow().clone();
            if same_control(
                Self::sender_address(sender),
                accept_button.as_ref().map(control_address),
            ) {
                self.read();
                self.close();
                return false;
            }
            let cancel_button = self.cancel_button.borrow().clone();
            if same_control(
                Self::sender_address(sender),
                cancel_button.as_ref().map(control_address),
            ) {
                self.restore();
                self.close();
                return false;
            }
        } else if message == ControlNotification::ToggleChanged {
            self.read();
            return false;
        }
        crate::interface::window_control_handle_message(self, message, sender, value)
    }
}

impl IDataViewOwner for ServerFilterServerFilterDialog {}
