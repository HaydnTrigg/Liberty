use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::flight::HudItemState;
use crate::flight::IHudItem;
use crate::flight::Space;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::window_control_delete;
use crate::interface::window3_d_update_disabled;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::EngineEquip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::Ship;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct HudCruiseProgress {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub text: OnceCell<Rc<dyn TextControl>>,
    pub charging_text: RefCell<String>,
    pub disrupted_text: RefCell<String>,
    pub charge_shown: Cell<bool>,
    pub item_state: Rc<HudItemState>,
}

impl HudCruiseProgress {
    pub const IDS_CRUISE_CHARGING: StringId = StringId(1413);
    pub const IDS_CRUISE_DISRUPTED: StringId = StringId(1615);
    pub fn new() -> Rc<Self> {
        let progress = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            text: OnceCell::new(),
            charging_text: RefCell::new(String::new()),
            disrupted_text: RefCell::new(String::new()),
            charge_shown: Cell::new(false),
            item_state: HudItemState::new(),
        });
        progress.setup(None, None);
        progress
            .base
            .base
            .set_name(Some("HUD_CruiseProgress".to_string()));
        progress.base.base.active.set(false);
        *progress.base.base.r#type.borrow_mut() = Some("HUD_CruiseProgress".to_string());
        progress.charge_shown.set(false);
        progress
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for HudCruiseProgress {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudCruiseProgress {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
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
        let text = self.create_text(
            Some("CruiseProgressText"),
            TextSpec {
                font: Some("SubHeader"),
                position: Vector::new(-0.243, -0.263, 0.0),
                hardpoint: None,
                width: 0.485,
                height: 0.04,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        text.block().set_wrap(true);
        let _ = self.text.set(text);
        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        *self.charging_text.borrow_mut() = ResourceStrings::load(Self::IDS_CRUISE_CHARGING, 48);
        *self.disrupted_text.borrow_mut() = ResourceStrings::load(Self::IDS_CRUISE_DISRUPTED, 48);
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
        self.update_own();
    }
    fn update_disabled(&self) {
        if Mouse::is_enabled() && Space::get_player().is_some() {
            self.set_hidden(false);
        }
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
        {
            return;
        }
        let Some(player) =
            Space::get_player().filter(|_| Mouse::is_enabled() && !Letterbox::is_on())
        else {
            return;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return;
        };
        let Some(engine) = EngineEquip::cast(
            ship.equipped_object_base()
                .equip_manager
                .find_first(EquipType::Engine)
                .as_ref(),
        ) else {
            return;
        };

        if !engine.cruise_engaged.get() {
            self.charge_shown.set(false);
            return;
        }

        let charge_time = engine.engine_archetype().cruise_charge_time.get();
        if charge_time == 0.0 {
            return;
        }
        let text = self.text.get().unwrap();
        let elapsed = engine.cruise_charge_time_elapsed.get();
        let charge = elapsed / charge_time;
        if charge < 0.0 {
            self.charge_shown.set(false);
            text.keep_place(false, false);
            text.set_custom_color(InterfaceColors::red(), true);
            let buffer = format!(
                "{} - {}",
                self.disrupted_text.borrow(),
                FloatConversion::float_to_int((-elapsed).ceil())
            );
            text.replace_text(Some(&buffer));
            text.draw();
        } else if charge < 1.0 {
            text.keep_place(true, !self.charge_shown.get());
            self.charge_shown.set(true);
            text.set_custom_color(InterfaceColors::light_blue(), true);
            let buffer = format!(
                "{} - {}%",
                self.charging_text.borrow(),
                FloatConversion::double_to_int((charge * 100.0) as f64 + 0.5)
            );
            text.replace_text(Some(&buffer));
            text.draw();
        }
    }
}

impl WindowControl for HudCruiseProgress {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for HudCruiseProgress {}

impl IHudItem for HudCruiseProgress {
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
