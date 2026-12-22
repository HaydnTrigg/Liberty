use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::flight::DamageArrow;
use crate::flight::HudItemState;
use crate::flight::IHudItem;
use crate::flight::Space;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::window_control_delete;
use crate::interface::window3_d_update_disabled;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_DAMAGE_INDICATOR_INSTANCE: RefCell<Option<Rc<HudDamageIndicator>>> = RefCell::new(Default::default());
    static HUD_DAMAGE_INDICATOR_ARROW_MODEL: RefCell<Option<String>> = RefCell::new(Some("interface\\hud\\HUD_damagebottom.3db".to_string()));
}

pub struct HudDamageIndicator {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub top: Rc<DamageArrow>,
    pub bottom: Rc<DamageArrow>,
    pub left: Rc<DamageArrow>,
    pub right: Rc<DamageArrow>,
    pub item_state: Rc<HudItemState>,
}

impl HudDamageIndicator {
    pub fn instance() -> Option<Rc<HudDamageIndicator>> {
        Self::with_instance(|cell| cell.borrow().clone())
    }
    pub fn with_instance<R>(f: impl FnOnce(&RefCell<Option<Rc<HudDamageIndicator>>>) -> R) -> R {
        HUD_DAMAGE_INDICATOR_INSTANCE.with(f)
    }
    pub const BEHIND_NOSE_LIGHT: f32 = 0.35;
    pub fn with_arrow_model<R>(f: impl FnOnce(&RefCell<Option<String>>) -> R) -> R {
        HUD_DAMAGE_INDICATOR_ARROW_MODEL.with(f)
    }
    pub fn new() -> Rc<Self> {
        let model = Self::with_arrow_model(|model| model.borrow().clone());
        let arrow = |angle| DamageArrow::new(model.as_deref(), angle);
        let top = arrow(180.0);
        let bottom = arrow(0.0);
        let left = arrow(-90.0);
        let right = arrow(90.0);
        let indicator = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            top,
            bottom,
            left,
            right,
            item_state: HudItemState::new(),
        });
        Self::with_instance(|cell| *cell.borrow_mut() = Some(indicator.clone()));
        indicator.setup(None, None);
        indicator
            .base
            .base
            .set_name(Some("HUD_DamageIndicator".to_string()));
        *indicator.base.base.r#type.borrow_mut() = Some("HUD_DamageIndicator".to_string());
        indicator
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add_munition_hit(&self, position: Vector, velocity: Vector) {
        self.add_hit(position + velocity * -1000.0);
    }
    pub fn add_collision(&self, position: Vector) {
        let Some(player) = Space::get_player() else {
            return;
        };
        Self::light_side(
            &self.rc(),
            player.get_transform().inverse_rotate_translate(position),
        );
    }
    pub fn add_explosion(&self, position: Vector) {
        self.add_hit(position);
    }
    pub fn add_hit(&self, position: Vector) {
        let Some(player) = Space::get_player() else {
            return;
        };

        let mut radius = 0.0;
        let mut center = Vector::default();
        player.get_physical_radius(&mut radius, &mut center);
        let mut nose = Transform::new(player.get_orientation(), center);
        nose.translation += nose.rotate(Vector::new(0.0, 0.0, -radius));
        let local = nose.inverse_rotate_translate(position);

        let z = local.z.abs();
        if z > local.x.abs() && z > local.y.abs() {
            if local.z < 0.0 {
                return;
            }
            DamageArrow::add_light(&self.top, Self::BEHIND_NOSE_LIGHT);
            DamageArrow::add_light(&self.bottom, Self::BEHIND_NOSE_LIGHT);
            DamageArrow::add_light(&self.left, Self::BEHIND_NOSE_LIGHT);
            DamageArrow::add_light(&self.right, Self::BEHIND_NOSE_LIGHT);
        }
        Self::light_side(&self.rc(), local);
    }
    pub fn light_side(indicator: &Rc<HudDamageIndicator>, local: Vector) {
        let mut turn = Matrix3::default();
        turn.set_z_rotation(MathConstants::PI / 8.0);
        let side = Matrix3::transpose_multiply(turn, local);
        let arrow = if side.y > 0.0 {
            if side.x > 0.0 {
                &indicator.top
            } else {
                &indicator.left
            }
        } else if side.x > 0.0 {
            &indicator.right
        } else {
            &indicator.bottom
        };
        DamageArrow::add_light(arrow, DamageArrow::HIT_LIGHT);
    }
}

impl LinkTree<dyn Window3D> for HudDamageIndicator {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudDamageIndicator {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_instance(|cell| cell.take());
        self.right.delete();
        self.left.delete();
        self.bottom.delete();
        self.top.delete();
        window_control_delete(self);
        self.item_state.delete();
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
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        self.move_to(self.base.base.transform.get().translation);
        self.setup_own(parent)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if Mouse::is_enabled() && Space::get_player().is_some() {
            self.set_hidden(false);
            self.base.base.active.set(true);
        } else {
            self.set_hidden(true);
        }

        let delta = FrameTiming::get_delta();
        DamageArrow::fade(&self.bottom, delta);
        DamageArrow::fade(&self.top, delta);
        DamageArrow::fade(&self.left, delta);
        DamageArrow::fade(&self.right, delta);
        self.update_own();
    }
    fn update_disabled(&self) {
        if Mouse::is_enabled() && Space::get_player().is_some() {
            self.set_hidden(false);
        }

        let delta = FrameTiming::get_delta();
        DamageArrow::fade(&self.bottom, delta);
        DamageArrow::fade(&self.top, delta);
        DamageArrow::fade(&self.left, delta);
        DamageArrow::fade(&self.right, delta);
        window3_d_update_disabled(self);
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
        if !ClientConfig::is_option_on(ConfigOption::Interface)
            || !ClientConfig::is_option_on(ConfigOption::Hud)
            || Space::get_player().is_none()
        {
            return;
        }
        self.bottom.draw(InterfaceColors::red());
        self.top.draw(InterfaceColors::red());
        self.left.draw(InterfaceColors::red());
        self.right.draw(InterfaceColors::red());
    }
}

impl WindowControl for HudDamageIndicator {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for HudDamageIndicator {}

impl IHudItem for HudDamageIndicator {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
}
