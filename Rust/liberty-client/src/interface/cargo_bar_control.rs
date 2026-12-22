use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::parent_control;
use crate::interface::parent_hardpoint;
use crate::interface::window_control_draw;
use crate::interface::window_control_move_to;
use crate::interface::window_control_turn_to;
use crate::interface::window3_d_update;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct CargoBarSpec<'a> {
    pub model: &'a str,
    pub offset: Vector,
    pub hardpoint_name: Option<&'a str>,
    pub mouse_size: Vector,
    pub label_ids: StringId,
    pub color: Rgba,
}

pub struct CargoBarControl {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub label_ids: Cell<StringId>,
    pub capacity: Cell<f32>,
    pub used: Cell<f32>,
    pub color: Cell<Rgba>,
    pub mouse_over: Cell<bool>,
    pub has_tip: Cell<bool>,
    pub frame: Cell<bool>,
}

impl CargoBarControl {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            label_ids: Cell::new(StringId::None),
            capacity: Cell::new(0.0),
            used: Cell::new(0.0),
            color: Cell::new(Rgba::new()),
            mouse_over: Cell::new(false),
            has_tip: Cell::new(false),
            frame: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn world(&self) -> Transform {
        Transform::new(
            self.window3_d_base().transform.get().orientation,
            self.get_position(),
        )
    }
    pub fn initialize(&self, spec: CargoBarSpec<'_>) {
        let CargoBarSpec {
            model,
            offset,
            hardpoint_name,
            mouse_size,
            label_ids,
            color,
        } = spec;
        self.set_model(model.to_string(), None);
        self.base.offset.set(offset);
        if hardpoint_name.is_some() {
            self.base
                .hardpoint_transform
                .set(parent_hardpoint(self, hardpoint_name));
        }
        self.base.size.set(mouse_size.into());
        self.has_tip.set(label_ids != StringId::None);
        self.label_ids.set(label_ids);
        self.color.set(color);
    }
    pub fn set_amount(&self, capacity: i32, used: i32) {
        self.capacity.set(capacity as i64 as u64 as f32);
        self.used.set(used as i64 as u64 as f32);
    }
    pub fn draw_quad(left: f32, bottom: f32, right: f32, top: f32, color: Rgba, alpha: u8) {
        OpenGl::color4ub(color.r, color.g, color.b, alpha);
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::vertex3f(left, bottom, 0.0);
        OpenGl::vertex3f(right, bottom, 0.0);
        OpenGl::vertex3f(right, top, 0.0);
        OpenGl::vertex3f(left, top, 0.0);
        OpenGl::end();
    }
    pub fn request_tip(text: Option<&str>, control: &Rc<CargoBarControl>) {
        let tip = ToolTipInfo::new();
        tip.text.copy_from_text(text);
        tip.id.set(WindowControlBase::tool_tip_object_id(
            &(control.clone() as Rc<dyn Any>),
            0,
        ));
        tip.text_id.set(StringId::None);
        ToolTip::request_tip(&tip);
        tip.dispose();
    }
}

impl LinkTree<dyn Window3D> for CargoBarControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for CargoBarControl {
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
        self.base.size.get().hit(self.world(), mouse)
    }
    fn move_to(&self, position: Vector) {
        window_control_move_to(self, self.get_hardpoint_position() + position);
    }
    fn turn_to(&self, orientation: Matrix3) {
        window_control_turn_to(self, orientation * self.get_hardpoint_orientation());
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if self.has_tip.get() && self.mouse_over.get() {
            let amount = FloatConversion::float_to_int(self.used.get());
            let total = FloatConversion::float_to_int(self.capacity.get());
            if self.label_ids.get() != StringId::None {
                let label = ResourceStrings::load(self.label_ids.get(), 255);
                Self::request_tip(Some(&format!("{label} {amount}/{total}")), &self.rc());
            } else if self.base.tool_tip.get() != StringId::None {
                let tip = ToolTipInfo::new();
                tip.text_id.set(self.base.tool_tip.get());
                tip.id.set(self.base.tool_tip.get().0 as i32);
                ToolTip::request_tip(&tip);
                tip.dispose();
            } else {
                Self::request_tip(Some(&format!("{amount}/{total}")), &self.rc());
            }
        }
        window3_d_update(self);
    }
    fn on_mouse_enter(&self, _mouse: Vector) {
        self.mouse_over.set(true);
        self.notify_parent(ControlNotification::MouseEnter, 0);
    }
    fn on_mouse_leave(&self, _mouse: Vector) {
        self.mouse_over.set(false);
        self.notify_parent(ControlNotification::MouseLeave, 0);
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
    fn get_pick_order(&self) -> i32 {
        100
    }
    fn draw(&self) {
        window_control_draw(self);

        OpenGl::world_transform(None, self.world());
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::disable(GlCapability::DepthTest);

        let size = self.base.size.get();
        if self.capacity.get() != 0.0 {
            let width = size.x * 2.0;
            let height = size.y * 2.0;
            let left = -size.x;
            let bottom = -size.y;
            if width != 0.0 {
                let scale = 1.0 / self.capacity.get();
                let filled = scale * self.used.get() * width;
                Self::draw_quad(
                    left,
                    bottom,
                    left + filled,
                    bottom + height,
                    self.color.get(),
                    self.color.get().a,
                );
            }
        }

        if self.frame.get() {
            let color = InterfaceColors::light_blue_alpha();
            OpenGl::color4ub(color.r, color.g, color.b, color.a);
            OpenGl::begin(PrimitiveMode::LineLoop);
            OpenGl::vertex3f(-size.x, -size.y, 0.0);
            OpenGl::vertex3f(size.x, -size.y, 0.0);
            OpenGl::vertex3f(size.x, size.y, 0.0);
            OpenGl::vertex3f(-size.x, size.y, 0.0);
            OpenGl::end();
        }
    }
}

impl WindowControl for CargoBarControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn update_hardpoint(&self) {}
    fn set_tool_tip(&self, ids: StringId) {
        self.base.tool_tip.set(ids);
        self.has_tip.set(ids != StringId::None);
    }
    fn get_hardpoint_orientation(&self) -> Matrix3 {
        if parent_control(self).is_some() {
            self.base.hardpoint_transform.get().orientation
        } else {
            Matrix3::identity()
        }
    }
    fn get_hardpoint_position(&self) -> Vector {
        if parent_control(self).is_some() {
            self.base.hardpoint_transform.get().translation
        } else {
            Vector::default()
        }
    }
}

impl IDataViewOwner for CargoBarControl {}
