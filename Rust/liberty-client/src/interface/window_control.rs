use crate::client_config::ClientConfig;
use crate::common::GlCapability;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::Rgba;
use crate::config_option::ConfigOption;
use crate::interface::BaseRichTextWindow;
use crate::interface::ButtonControl;
use crate::interface::ButtonControlBase;
use crate::interface::ButtonSpec;
use crate::interface::CargoBarControl;
use crate::interface::CargoBarSpec;
use crate::interface::ControlNotification;
use crate::interface::EditControl;
use crate::interface::FrameSides;
use crate::interface::IControlOwner;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::IniWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Object3D;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWindowBase;
use crate::interface::RichTextWireButtonControl;
use crate::interface::ScrollControl;
use crate::interface::ScrollControlSpec;
use crate::interface::ShipViewControl;
use crate::interface::ShipViewControlBase;
use crate::interface::ShipViewSpec;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextControlBase;
use crate::interface::TextSpec;
use crate::interface::ToggleButtonControl;
use crate::interface::UICycle;
use crate::interface::UIPageScrollParameters;
use crate::interface::UIPageTextParametersBase;
use crate::interface::UIScroll;
use crate::interface::UIScrollBase;
use crate::interface::UITextEdit;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCast;
use crate::interface::WindowCommand;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonControlBase;
use crate::interface::WireButtonSpec;
use crate::interface::WireStaticControl;
use crate::interface::WireStaticControlBase;
use crate::interface::window3_d_delete;
use crate::interface::window3_d_draw;
use crate::interface::window3_d_on_close;
use crate::interface::window3_d_turn_to;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::PartName;
use liberty_files::ini::IniReader;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct ScrollRange {
    pub first: i32,
    pub last: i32,
    pub page: i32,
}

type ToolTipNumber = (Weak<dyn Any>, Rc<Cell<i64>>);

thread_local! {
    static WINDOW_CONTROL_TOOL_TIP_NUMBERS: RefCell<Vec<ToolTipNumber>> = RefCell::new(Default::default());
    static WINDOW_CONTROL_TOOL_TIP_OBJECTS: Cell<i64> = Cell::new(Default::default());
}

pub struct WindowControlBase {
    pub this: Weak<Self>,
    pub base: Window3DBase,
    pub object: Rc<Object3D>,
    pub offset: Cell<Vector>,
    pub size: Cell<WindowSize>,
    pub mouse_area_offset: Cell<Vector>,
    pub tool_tip: Cell<StringId>,
    pub model_file: RefCell<String>,
    pub hardpoint: RefCell<String>,
    pub has_capture: Cell<bool>,
    pub z_enable: Cell<bool>,
    pub home_position: Cell<Vector>,
    pub user_object: RefCell<Option<Rc<dyn IControlOwner>>>,
    pub hardpoint_transform: Cell<Transform>,
    pub hardpoint_found: Cell<bool>,
}

impl WindowControlBase {
    pub const TOOL_TIP_ID_STRIDE: i32 = 4096;
    const OBJECT_TOOL_TIP_ID_FLAG: i32 = 1073741824;
    fn with_tool_tip_numbers<R>(f: impl FnOnce(&RefCell<Vec<ToolTipNumber>>) -> R) -> R {
        WINDOW_CONTROL_TOOL_TIP_NUMBERS.with(f)
    }
    fn tool_tip_objects() -> i64 {
        WINDOW_CONTROL_TOOL_TIP_OBJECTS.with(Cell::get)
    }
    fn set_tool_tip_objects(value: i64) {
        WINDOW_CONTROL_TOOL_TIP_OBJECTS.with(|cell| cell.set(value));
    }
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: Window3DBase::new(),
            object: Object3D::new(),
            offset: Cell::new(Vector::default()),
            size: Cell::new(WindowSize::new()),
            mouse_area_offset: Cell::new(Vector::default()),
            tool_tip: Cell::new(StringId::None),
            model_file: RefCell::new(String::new()),
            hardpoint: RefCell::new(String::new()),
            has_capture: Cell::new(false),
            z_enable: Cell::new(false),
            home_position: Cell::new(Vector::default()),
            user_object: RefCell::new(None),
            hardpoint_transform: Cell::new(Transform::identity()),
            hardpoint_found: Cell::new(false),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn tool_tip_object_id(item: &Rc<dyn Any>, offset: i32) -> i32 {
        debug_assert!((0..Self::TOOL_TIP_ID_STRIDE).contains(&offset));
        let number = Self::with_tool_tip_numbers(|numbers| {
            let mut numbers = numbers.borrow_mut();
            numbers.retain(|(object, _)| object.strong_count() != 0);
            if let Some((_, number)) = numbers
                .iter()
                .find(|(object, _)| std::ptr::addr_eq(object.as_ptr(), Rc::as_ptr(item)))
            {
                return number.get();
            }
            let number = Self::tool_tip_objects() + 1;
            Self::set_tool_tip_objects(number);
            numbers.push((Rc::downgrade(item), Rc::new(Cell::new(number))));
            number
        });
        (Self::OBJECT_TOOL_TIP_ID_FLAG as i64
            | (number * Self::TOOL_TIP_ID_STRIDE as i64 + offset as i64)
                & (Self::OBJECT_TOOL_TIP_ID_FLAG as i64 - 1)) as i32
    }
}

impl Default for WindowControlBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait WindowControl: Window3D + IDataViewOwner {
    fn window_control_base(&self) -> &WindowControlBase;
    fn window_control_rc(&self) -> Rc<dyn WindowControl>;
    fn get_position(&self) -> Vector {
        self.window3_d_base().transform.get().translation + self.window_control_base().offset.get()
    }
    fn get_parent_hardpoint(&self, name: Option<&str>, hardpoint: &mut Transform) {
        *hardpoint = Transform::identity();
        if let Some(parent) = parent_control(self) {
            parent.get_hardpoint_transform(name, hardpoint);
        }
    }
    fn notify_parent(&self, message: ControlNotification, value: i32) {
        if let Some(parent) = parent_control(self) {
            parent.handle_message(message, self.as_control().as_ref(), value);
        }
    }
    fn set_model(&self, file: String, materials: Option<&str>) {
        window_control_set_model(self, file, materials)
    }
    fn read_ini(&self, file: &str) {
        window_control_read_ini(self, file)
    }
    fn set_offset(&self, offset: Vector) {
        window_control_set_offset(self, offset)
    }
    fn capture_mouse(&self) {
        window_control_capture_mouse(self)
    }
    fn release_mouse(&self) {
        window_control_release_mouse(self)
    }
    fn mouse_area_transform(&self) -> Transform {
        let base = self.window_control_base();
        let mut mouse_area = match base.object.instance() {
            Some(instance) if base.object.is_valid() => instance.transform(),
            _ => Transform::from_translation(
                self.window3_d_base().transform.get().translation + base.offset.get(),
            ),
        };
        mouse_area.translation += base.mouse_area_offset.get();
        mouse_area.orientation = Matrix3::identity();
        mouse_area
    }
    fn hit_test_own(&self, mouse: Vector) -> bool {
        let base = self.window_control_base();
        let hit = base.size.get().hit(self.mouse_area_transform(), mouse);
        if hit {
            if let Some(control) = parent_control(self) {
                control.handle_message(
                    ControlNotification::MouseOver,
                    self.as_control().as_ref(),
                    0,
                );
                if base.tool_tip.get() == StringId::None
                    || control.handle_message(
                        ControlNotification::HandlesToolTip,
                        self.as_control().as_ref(),
                        0,
                    )
                {
                    return hit;
                }
            }
            let window = self.window3_d_base();
            if base.tool_tip.get() != StringId::None && window.active.get() && window.visible.get()
            {
                self.show_tool_tip();
            }
        }
        hit
    }
    fn show_tool_tip(&self) {
        window_control_show_tool_tip(self)
    }
    fn on_mouse_button_own(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if self.window_control_base().has_capture.get()
            && mouse_event.key.get() == KeyMap::KEY_BUTTON0
        {
            return true;
        }
        self.hit_test(WindowManager::mouse_position())
    }
    fn draw_model(&self) {
        let object = &self.window_control_base().object;
        if ClientConfig::is_option_on(ConfigOption::DrawStaticControls) && object.is_valid() {
            OpenGl::disable(GlCapability::DepthTest);
            object.set_color(InterfaceColors::light_blue_alpha());
            object.draw(
                &(WindowManager::camera() as Rc<dyn IRenderCamera>),
                false,
                1.0,
            );
            OpenGl::disable(GlCapability::DepthTest);
        }
    }
    fn update_hardpoint(&self) {
        window_control_update_hardpoint(self)
    }
    fn get_hardpoint_transform(
        &self,
        hardpoint: Option<&str>,
        hardpoint_transform: &mut Transform,
    ) -> bool {
        window_control_get_hardpoint_transform(self, hardpoint, hardpoint_transform)
    }
    fn find_child(&self, name: Option<&str>) -> Option<Rc<dyn WindowControl>> {
        window_control_find_child(self, name)
    }
    fn set_hidden(&self, hidden: bool) {
        for window in self.window3_d_base().children() {
            if let Some(control) = window.as_control() {
                control.set_shown(!hidden);
            }
        }

        if hidden {
            self.hide();
        } else {
            self.show();
        }
    }
    fn make_child<T: WindowCast + ?Sized>(
        &self,
        name: Option<&str>,
        r#type: &str,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> Rc<T>
    where
        Self: Sized,
    {
        WindowManager::require_new_window(name, r#type, Some(&self.window3_d_rc()), setup)
    }
    fn create_button_control(
        &self,
        name: Option<&str>,
        spec: ButtonSpec<'_>,
        event: UserCommand,
    ) -> Rc<dyn ButtonControl> {
        let control: Rc<ButtonControlBase> = new_child(self, name, "ButtonControl", None);
        control.initialize(spec, event);
        control
    }
    fn create_button(
        &self,
        name: Option<&str>,
        spec: WireButtonSpec<'_>,
    ) -> Rc<dyn WireButtonControl> {
        let control: Rc<WireButtonControlBase> = new_child(self, name, "WireButtonControl", None);
        control.initialize_wire_button(spec);
        control
    }
    fn create_wire_static(
        &self,
        name: Option<&str>,
        position: Vector,
        size: Vector,
        white: bool,
        tool_tip: StringId,
        sides: Option<FrameSides>,
    ) -> Rc<dyn WireStaticControl> {
        let control: Rc<WireStaticControlBase> = new_child(self, name, "WireStaticControl", None);
        control.initialize(position, size, white, tool_tip, sides);
        control
    }
    fn create_static(&self, name: Option<&str>, spec: StaticSpec<'_>) -> Rc<StaticControl> {
        let control: Rc<StaticControl> = new_child(self, name, "StaticControl", None);
        control.initialize(spec);
        control
    }
    fn create_text(
        &self,
        name: Option<&str>,
        spec: TextSpec<'_>,
        top_left: bool,
    ) -> Rc<dyn TextControl> {
        let control: Rc<TextControlBase> = new_child(self, name, "TextControl", None);
        control.initialize(spec, top_left);
        control
    }
    fn create_edit(&self, name: Option<&str>, spec: TextSpec<'_>) -> Rc<EditControl> {
        let control: Rc<EditControl> = new_child(self, name, "EditControl", None);
        control.initialize(spec, false);
        control
    }
    fn create_scroll_control(
        &self,
        name: Option<&str>,
        spec: ScrollControlSpec<'_>,
    ) -> Rc<ScrollControl> {
        let control: Rc<ScrollControl> = new_child(self, name, "ScrollControl", None);
        control.initialize(spec);
        control
    }
    fn create_toggle_button(
        &self,
        name: Option<&str>,
        spec: ButtonSpec<'_>,
    ) -> Rc<ToggleButtonControl> {
        let control: Rc<ToggleButtonControl> = new_child(self, name, "ToggleButtonControl", None);
        control.initialize_toggle_button(spec);
        control
    }
    fn create_ship_view(
        &self,
        name: Option<&str>,
        spec: ShipViewSpec<'_>,
    ) -> Rc<dyn ShipViewControl> {
        let control: Rc<ShipViewControlBase> = new_child(self, name, "ShipViewControl", None);
        control.initialize(spec);
        control
    }
    fn create_cargobar(&self, name: Option<&str>, spec: CargoBarSpec<'_>) -> Rc<CargoBarControl> {
        let control: Rc<CargoBarControl> = new_child(self, name, "CargoBarControl", None);
        control.initialize(spec);
        control
    }
    fn create_rich_text(
        &self,
        name: Option<&str>,
        width: f32,
        height: f32,
        position: Vector,
        auto_scroll_bar: bool,
    ) -> Rc<dyn RichTextWindow> {
        let window: Rc<RichTextWindowBase> = new_child(self, name, "RichTextWin", None);
        window.set_size(width, height);
        window.set_position(position);
        window.set_auto_scroll_bar(auto_scroll_bar);
        window
    }
    fn set_model_offset(&self, offset: Vector) {
        window_control_set_model_offset(self, offset)
    }
    fn on_edit_changed(&self, text: Option<&str>) {
        window_control_on_edit_changed(self, text)
    }
    fn show_at(&self, offset: Vector) {
        window_control_show_at(self, offset)
    }
    fn close_vendor_window(&self) {
        window_control_close_vendor_window(self)
    }
    fn set_scroll_range(&self, first: i32, last: i32) {
        window_control_set_scroll_range(self, first, last)
    }
    fn set_scroll_position(&self, position: i32) {
        window_control_set_scroll_position(self, position)
    }
    fn get_scroll_position(&self) -> i32 {
        window_control_get_scroll_position(self)
    }
    fn replace_text(&self, text: Option<&str>) {
        window_control_replace_text(self, text)
    }
    fn replace_text_ids(&self, ids: StringId) {
        window_control_replace_text_ids(self, ids)
    }
    fn set_clickable(&self, clickable: bool) {
        window_control_set_clickable(self, clickable)
    }
    fn set_draw_disabled(&self, draw_disabled: bool) {
        window_control_set_draw_disabled(self, draw_disabled)
    }
    fn set_rotate(&self, rotate: bool) {
        window_control_set_rotate(self, rotate)
    }
    fn set_draw_wire(&self, draw_wire: bool) {
        window_control_set_draw_wire(self, draw_wire)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        window_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        window_control_set_selected(self, selected)
    }
    fn set_tool_tip(&self, ids: StringId) {
        window_control_set_tool_tip(self, ids)
    }
    fn move_hardpoint(&self, delta: Vector) {
        window_control_move_hardpoint(self, delta)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        window_control_handle_message(self, message, sender, value)
    }
    fn get_hardpoint_orientation(&self) -> Matrix3 {
        window_control_get_hardpoint_orientation(self)
    }
    fn get_hardpoint_position(&self) -> Vector {
        window_control_get_hardpoint_position(self)
    }
    fn create_scroll(
        &self,
        name: Option<&str>,
        position: Vector,
        width: f32,
        height: f32,
        range: ScrollRange,
        horizontal: bool,
    ) -> Rc<dyn UIScroll> {
        let scroll: Rc<UIScrollBase> = new_child(
            self,
            name,
            "UIScroll",
            Some(&scroll_parameters(width, height, range, horizontal)),
        );
        scroll.set_origin(position);
        scroll.set_scroll_value(0.0);
        scroll.horizontal.set(horizontal);
        scroll
    }
    fn create_cycle(
        &self,
        name: Option<&str>,
        position: Vector,
        width: f32,
        height: f32,
        range: ScrollRange,
        horizontal: bool,
    ) -> Rc<UICycle> {
        let cycle: Rc<UICycle> = new_child(
            self,
            name,
            "UICycle",
            Some(&scroll_parameters(width, height, range, horizontal)),
        );
        cycle.set_origin(position);
        cycle.set_scroll_value(0.0);
        cycle.ui_scroll_base().horizontal.set(horizontal);
        cycle
    }
    fn create_text_edit(
        &self,
        name: Option<&str>,
        position: Vector,
        width: f32,
        height: f32,
        text: String,
    ) -> Rc<UITextEdit> {
        let description = UIPageTextParametersBase::new_rc();
        description.base.height.set(height);
        description.base.width.set(width);
        *description.text.borrow_mut() = text;
        let edit: Rc<UITextEdit> = new_child(
            self,
            name,
            "UITextEdit",
            Some(&(description as Rc<dyn IWindowSetup>)),
        );
        edit.set_position(position);
        edit
    }
    fn create_rich_text_button(
        &self,
        name: Option<&str>,
        spec: WireButtonSpec<'_>,
        infocard: StringId,
    ) -> Rc<RichTextWireButtonControl> {
        let control: Rc<RichTextWireButtonControl> =
            new_child(self, name, "RichTextWireButtonControl", None);
        control.initialize_rich_text_button(spec, infocard);
        control
    }
}

pub(crate) fn parent_control<This: Window3D + ?Sized>(
    this: &This,
) -> Option<Rc<dyn WindowControl>> {
    this.window3_d_base()
        .parent()
        .and_then(|parent| parent.as_control())
}

pub(crate) fn move_to_parent<This: Window3D + ?Sized>(this: &This) {
    if let Some(parent) = this.window3_d_base().parent() {
        parent.move_to(parent.window3_d_base().transform.get().translation);
    }
}

pub(crate) fn parent_hardpoint<This: WindowControl + ?Sized>(
    this: &This,
    name: Option<&str>,
) -> Transform {
    let mut hardpoint = Transform::identity();
    this.get_parent_hardpoint(name, &mut hardpoint);
    hardpoint
}

pub(crate) fn move_children<This: Window3D + ?Sized>(this: &This) {
    let mut window = this.window3_d_base().child();
    while let Some(current) = window {
        current.move_to(this.window3_d_base().transform.get().translation);
        window = current.window3_d_base().next();
    }
}

pub(crate) fn request_text_tip(
    ids: StringId,
    command: UserCommand,
    position: Vector,
    offset: Vector,
) {
    let tip = ToolTipInfo::new();
    tip.text_id.set(ids);
    tip.id.set(ids.0 as i32);
    tip.command.set(command);
    tip.position.set(WindowManager::unanchored(position));
    tip.offset.set(offset);
    tip.has_position.set(true);
    ToolTip::request_tip(&tip);
    tip.dispose();
}

fn new_child<T: WindowCast, This: Window3D + ?Sized>(
    this: &This,
    name: Option<&str>,
    r#type: &str,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> Rc<T> {
    WindowManager::require_new_window(name, r#type, Some(&this.window3_d_rc()), setup)
}

fn scroll_parameters(
    width: f32,
    height: f32,
    range: ScrollRange,
    horizontal: bool,
) -> Rc<dyn IWindowSetup> {
    let ScrollRange { first, last, page } = range;
    let description = UIPageScrollParameters::new();
    description.base.height.set(height);
    description.base.width.set(width);
    description.first.set(first as f32);
    description.last.set(last as f32);
    description.page.set(page as f32);
    description.step.set(1.0);
    description.horizontal.set(horizontal);
    description
}

fn delete_children<This: Window3D + ?Sized>(this: &This) {
    while let Some(window) = this.window3_d_base().child() {
        window.on_close();
        window.delete();
    }
}

pub fn window_control_as_control<This: WindowControl + ?Sized>(
    this: &This,
) -> Option<Rc<dyn WindowControl>> {
    Some(this.window_control_rc())
}

pub fn window_control_delete<This: WindowControl + ?Sized>(this: &This) {
    let base = this.window_control_base();
    if base.has_capture.get() {
        base.has_capture.set(false);
        WindowManager::release_capture(Some(&this.window3_d_rc()));
    }

    base.object.release();
    delete_children(this);
    window3_d_on_close(this);
    base.object.delete();
    window3_d_delete(this);
}

pub fn window_control_on_close<This: WindowControl + ?Sized>(this: &This) {
    this.window_control_base().object.release();
    delete_children(this);
    window3_d_on_close(this);
}

pub fn window_control_set_model<This: WindowControl + ?Sized>(
    this: &This,
    file: String,
    materials: Option<&str>,
) {
    let base = this.window_control_base();
    if base.object.instance().is_some() && eq_ignore_case(&base.model_file.borrow(), &file) {
        return;
    }

    *base.model_file.borrow_mut() = file.clone();
    base.object.release();
    if !file.is_empty() {
        base.object.load(Some(&file), materials, false);
    }
    if let Some(instance) = base.object.instance() {
        instance.set_transform(Transform::from_translation(
            base.offset.get() + this.window3_d_base().transform.get().translation,
        ));
        instance.update_joints();
    }
    this.update_hardpoint();
}

pub fn window_control_read_ini<This: WindowControl + ?Sized>(this: &This, file: &str) {
    let mut ini = IniReader::new();
    if !ini.open(file) || !ini.find_header("BaseFrame") || !ini.is_header("BaseFrame") {
        return;
    }

    let base = this.window_control_base();
    while ini.read_value() {
        if ini.is_value("mesh") {
            this.set_model(ini.value(), None);
        } else if ini.is_value("offset") {
            base.offset.set(ini.get_vector());
            if base.object.is_valid()
                && let Some(instance) = base.object.instance()
            {
                instance.set_position(
                    base.offset.get() + this.window3_d_base().transform.get().translation,
                );
                instance.update_joints();
            }
        } else if ini.is_value("mouse_size") {
            base.size.set(ini.get_vector().into());
        } else if ini.is_value("no_z_enable") {
            base.z_enable.set(ini.get_number(0) != 0.0);
        } else if ini.is_value("z_order") {
            this.window3_d_base()
                .z_order
                .set(FloatConversion::double_to_int(ini.get_number(0)) as u32);
        } else if ini.is_value("tooltip") {
            base.tool_tip.set(StringId(
                FloatConversion::double_to_int(ini.get_number(0)) as u32
            ));
        }
    }

    while ini.read_header() {
        let name = ini.header().to_string();
        while ini.read_value() {
            if ini.is_value("class_name") {
                let class_name = ini.value();
                let setup = IniWindowSetup::new(std::mem::take(&mut ini));
                WindowManager::create_window(
                    Some(name),
                    Some(class_name),
                    Some(&this.window3_d_rc()),
                    Some(&(setup.clone() as Rc<dyn IWindowSetup>)),
                );
                ini = setup.take_reader();
                break;
            }
        }
    }
}

pub fn window_control_set_offset<This: WindowControl + ?Sized>(this: &This, offset: Vector) {
    let base = this.window_control_base();
    let delta = offset - base.offset.get();
    base.offset.set(offset);
    let mut window = this.window3_d_base().child();
    while let Some(current) = window {
        if let Some(control) = current.as_control() {
            control.move_hardpoint(delta);
        }
        window = current.window3_d_base().next();
    }

    let position = match this.window3_d_base().parent() {
        Some(parent) => parent.window3_d_base().transform.get().translation,
        None => this.window3_d_base().transform.get().translation,
    };
    this.move_to(position);
}

pub fn window_control_capture_mouse<This: WindowControl + ?Sized>(this: &This) {
    let base = this.window_control_base();
    if !base.has_capture.get() {
        base.has_capture.set(true);
        WindowManager::set_capture_window3_d(this.window3_d_rc());
    }
}

pub fn window_control_release_mouse<This: WindowControl + ?Sized>(this: &This) {
    let base = this.window_control_base();
    if base.has_capture.get() {
        base.has_capture.set(false);
        WindowManager::release_capture(Some(&this.window3_d_rc()));
    }
}

pub fn window_control_hit_test<This: WindowControl + ?Sized>(this: &This, mouse: Vector) -> bool {
    this.hit_test_own(mouse)
}

pub fn window_control_show_tool_tip<This: WindowControl + ?Sized>(this: &This) {
    let tip = ToolTipInfo::new();
    tip.id.set(WindowControlBase::tool_tip_object_id(
        &(this.window3_d_rc() as Rc<dyn Any>),
        0,
    ));
    tip.text_id.set(this.window_control_base().tool_tip.get());
    ToolTip::request_tip(&tip);
    tip.dispose();
}

pub fn window_control_on_mouse_button<This: WindowControl + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    this.on_mouse_button_own(mouse_event)
}

pub fn window_control_draw<This: WindowControl + ?Sized>(this: &This) {
    this.draw_model();
    window3_d_draw(this);
}

pub fn window_control_handle_command<This: WindowControl + ?Sized>(
    this: &This,
    command: WindowCommand,
    _sender: Option<&Rc<dyn WindowControl>>,
    _value: i32,
) -> bool {
    if command == WindowCommand::Show {
        if let Some(parent) = this.window3_d_base().parent() {
            this.move_to(parent.window3_d_base().transform.get().translation);
        }
        this.show();
        return true;
    }
    if command == WindowCommand::Hide {
        this.hide();
        return true;
    }
    false
}

pub fn window_control_move_to<This: WindowControl + ?Sized>(this: &This, position: Vector) {
    this.move_to_own(position);
    let base = this.window_control_base();
    if let Some(instance) = base.object.instance() {
        instance.set_position(position + base.offset.get());
        instance.update_joints();
    }
    move_children(this);
}

pub fn window_control_turn_to<This: WindowControl + ?Sized>(this: &This, orientation: Matrix3) {
    window3_d_turn_to(this, orientation);
    if let Some(instance) = this.window_control_base().object.instance() {
        instance.set_orientation(orientation);
        instance.update_joints();
    }
    let mut window = this.window3_d_base().child();
    while let Some(current) = window {
        current.turn_to(orientation);
        window = current.window3_d_base().next();
    }
}

pub fn window_control_update_hardpoint<This: WindowControl + ?Sized>(this: &This) {
    let mut window = this.window3_d_base().child();
    while let Some(current) = window {
        if let Some(control) = current.as_control() {
            control.update_hardpoint();
        }
        window = current.window3_d_base().next();
    }

    if let Some(parent) = this.window3_d_base().parent() {
        let base = this.window_control_base();
        let mut transform = Transform::identity();
        if let Some(control) = parent.as_control() {
            let hardpoint = base.hardpoint.borrow().clone();
            base.hardpoint_found
                .set(control.get_hardpoint_transform(Some(&hardpoint), &mut transform));
        }
        base.hardpoint_transform.set(transform);
        move_to_parent(this);
    }
}

pub fn window_control_get_hardpoint_transform<This: WindowControl + ?Sized>(
    this: &This,
    hardpoint: Option<&str>,
    hardpoint_transform: &mut Transform,
) -> bool {
    let base = this.window_control_base();
    let found = base
        .object
        .instance()
        .filter(|_| base.object.is_valid())
        .and_then(|instance| {
            instance
                .archetype()
                .try_get_hardpoint(&PartName::from_optional_name(hardpoint))
        });
    if let Some(found) = found {
        *hardpoint_transform = Transform::new(found.orientation, found.point);
        hardpoint_transform.translation += base.offset.get();
        return true;
    }
    *hardpoint_transform = Transform::identity();
    hardpoint_transform.translation += base.offset.get();
    false
}

pub fn window_control_find_child<This: WindowControl + ?Sized>(
    this: &This,
    name: Option<&str>,
) -> Option<Rc<dyn WindowControl>> {
    let mut window = this.window3_d_base().child();
    while let Some(current) = window {
        if current.window3_d_base().name.borrow().as_deref() == name {
            return current.as_control();
        }
        window = current.window3_d_base().next();
    }
    None
}

pub fn window_control_set_model_offset<This: WindowControl + ?Sized>(this: &This, offset: Vector) {
    let base = this.window_control_base();
    base.offset.set(offset);
    if let Some(instance) = base.object.instance() {
        instance.set_position(offset + this.window3_d_base().transform.get().translation);
        instance.update_joints();
    }
}

pub fn window_control_on_edit_changed<This: WindowControl + ?Sized>(
    _this: &This,
    _text: Option<&str>,
) {
}

pub fn window_control_show_at<This: WindowControl + ?Sized>(_this: &This, _offset: Vector) {}

pub fn window_control_close_vendor_window<This: WindowControl + ?Sized>(_this: &This) {}

pub fn window_control_set_scroll_range<This: WindowControl + ?Sized>(
    _this: &This,
    _first: i32,
    _last: i32,
) {
}

pub fn window_control_set_scroll_position<This: WindowControl + ?Sized>(
    _this: &This,
    _position: i32,
) {
}

pub fn window_control_get_scroll_position<This: WindowControl + ?Sized>(_this: &This) -> i32 {
    0
}

pub fn window_control_replace_text<This: WindowControl + ?Sized>(
    _this: &This,
    _text: Option<&str>,
) {
}

pub fn window_control_replace_text_ids<This: WindowControl + ?Sized>(_this: &This, _ids: StringId) {
}

pub fn window_control_set_clickable<This: WindowControl + ?Sized>(_this: &This, _clickable: bool) {}

pub fn window_control_set_draw_disabled<This: WindowControl + ?Sized>(
    _this: &This,
    _draw_disabled: bool,
) {
}

pub fn window_control_set_rotate<This: WindowControl + ?Sized>(_this: &This, _rotate: bool) {}

pub fn window_control_set_draw_wire<This: WindowControl + ?Sized>(_this: &This, _draw_wire: bool) {}

pub fn window_control_set_custom_color<This: WindowControl + ?Sized>(
    _this: &This,
    _color: Rgba,
    _use: bool,
) {
}

pub fn window_control_set_selected<This: WindowControl + ?Sized>(_this: &This, _selected: bool) {}

pub fn window_control_set_tool_tip<This: WindowControl + ?Sized>(this: &This, ids: StringId) {
    this.window_control_base().tool_tip.set(ids);
}

pub fn window_control_move_hardpoint<This: WindowControl + ?Sized>(this: &This, delta: Vector) {
    let transform = &this.window_control_base().hardpoint_transform;
    let mut moved = transform.get();
    moved.translation += delta;
    transform.set(moved);
}

pub fn window_control_handle_message<This: WindowControl + ?Sized>(
    _this: &This,
    _message: ControlNotification,
    _sender: Option<&Rc<dyn WindowControl>>,
    _value: i32,
) -> bool {
    false
}

pub fn window_control_get_hardpoint_orientation<This: WindowControl + ?Sized>(
    this: &This,
) -> Matrix3 {
    if this.window_control_base().hardpoint_found.get() && parent_control(this).is_some() {
        return this
            .window_control_base()
            .hardpoint_transform
            .get()
            .orientation;
    }
    Matrix3::identity()
}

pub fn window_control_get_hardpoint_position<This: WindowControl + ?Sized>(this: &This) -> Vector {
    if this.window_control_base().hardpoint_found.get() && parent_control(this).is_some() {
        return this
            .window_control_base()
            .hardpoint_transform
            .get()
            .translation;
    }
    Vector::default()
}

impl LinkTree<dyn Window3D> for WindowControlBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for WindowControlBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        window_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        window_control_as_control(self)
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
        window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        window_control_draw(self)
    }
}

impl WindowControl for WindowControlBase {
    fn window_control_base(&self) -> &WindowControlBase {
        self
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for WindowControlBase {}
