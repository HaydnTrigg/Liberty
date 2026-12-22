use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::QuadBlend;
use crate::common::QuadCache;
use crate::common::QuadGroup;
use crate::common::QuadRect;
use crate::common::TextAlignment;
use crate::flight::HudItemState;
use crate::flight::HudObjectInfo;
use crate::flight::HudStatus;
use crate::flight::HudTarget;
use crate::flight::HudTargetBase;
use crate::flight::IHudItem;
use crate::flight::Space;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::StaticControl;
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
use crate::interface::window_control_delete;
use crate::screens::NeuroNet;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::GameObject;
use liberty_game::common::Ship;
use liberty_game::common::StringId;
use liberty_graphics::CompareFunction;
use liberty_graphics::ScopedState;
use liberty_platform::FloatConversion;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::OnceCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct HudCore {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub hull_bar: OnceCell<Rc<StaticControl>>,
    pub shield_bar: OnceCell<Rc<StaticControl>>,
    pub power_bar: OnceCell<Rc<StaticControl>>,
    pub velocity_text: OnceCell<Rc<dyn TextControl>>,
    pub thrust_text: OnceCell<Rc<dyn TextControl>>,
    pub shown_speed: Cell<i32>,
    pub shown_thrust_percent: Cell<i32>,
    pub number_boxes: OnceCell<Rc<StaticControl>>,
    pub item_state: Rc<HudItemState>,
}

impl HudCore {
    pub const POWER_BAR_COLOR: u32 = 4289175902;
    pub const SHIELD_BAR_COLOR: u32 = 4282269109;
    pub const HULL_BAR_COLOR: u32 = 4286065203;
    pub const IDS_HULL_GAUGE: StringId = StringId(1136);
    pub const IDS_SHIELD_GAUGE: StringId = StringId(1137);
    pub const IDS_POWER_GAUGE: StringId = StringId(1010);
    pub const IDS_VELOCITY_HIGH: StringId = StringId(1318);
    pub fn new() -> Rc<Self> {
        let core = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            hull_bar: OnceCell::new(),
            shield_bar: OnceCell::new(),
            power_bar: OnceCell::new(),
            velocity_text: OnceCell::new(),
            thrust_text: OnceCell::new(),
            shown_speed: Cell::new(0),
            shown_thrust_percent: Cell::new(0),
            number_boxes: OnceCell::new(),
            item_state: HudItemState::new(),
        });
        core.setup(None, None);
        core.base.base.set_name(Some("HUD_Core".to_string()));
        *core.base.base.r#type.borrow_mut() = Some("HUD_Core".to_string());
        core.shown_speed.set(-999);
        core.shown_thrust_percent.set(-1);
        core
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn draw_bar(&self, y: f32, color: u32, ratio: f32) {
        let (left, top) = WindowManager::layout_origin();
        let height = (DisplayManager::layout_height() as f64 * (1.0 / 192.0)) as f32;
        let eight_segments_span = (DisplayManager::layout_width() as f64 * 0.08544921875) as f32;
        let segment_spacing = FloatConversion::double_to_int(eight_segments_span as f64 / 8.0);
        let segment_width = (segment_spacing as f64 * 0.8) as f32;
        let bar_length = (segment_spacing * 16) as f32;
        let half_bar_length = (bar_length as f64 * 0.5) as f32;

        QuadCache::set_group(QuadGroup::new_name("core_bars"));
        let image = QuadCache::default_image();
        let batch = QuadCache::get_batch(&image, QuadBlend::None, false);
        let mut rectangle = QuadRect::default();
        rectangle.x0 = ((left + (DisplayManager::layout_width() / 2) as f32 - half_bar_length)
            as f64
            + segment_spacing as f64 * 0.5) as f32;
        rectangle.y0 = top + (DisplayManager::layout_height() as f64 * (y as f64 / 768.0)) as f32;
        rectangle.x1 = rectangle.x0 + segment_width;
        rectangle.y1 = rectangle.y0 + height * 2.0;
        let end = rectangle.x0 + bar_length * ratio;
        if rectangle.x1 > end {
            rectangle.x1 = end;
        }
        for _ in 0..16 {
            batch.add_quad_rect_uv_color(rectangle, image.uv.get(), color);
            rectangle.x0 += segment_spacing as f32;
            if rectangle.x0 > end {
                break;
            }
            rectangle.x1 += segment_spacing as f32;
            if rectangle.x1 > end {
                rectangle.x1 = end;
            }
        }

        let pipeline = RenderHost::pipeline();
        let _depth_function = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::Always,
        );
        QuadCache::flush(&pipeline, QuadCache::current_group_key());
    }
}

impl LinkTree<dyn Window3D> for HudCore {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudCore {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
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
        let none = Vector::new(0.0, 0.0, 0.0);
        let bar_size = Vector::new(0.085, 0.0055, 0.0);

        self.set_model("Interface\\hud\\HUD_guagewindow.cmp".to_string(), None);
        let number_boxes = self.create_static(
            Some("Background2"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_numberboxes.cmp"),
                position: Vector::new(0.005, -0.365, -1.0),
                hardpoint: None,
                size: none,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let _ = self.number_boxes.set(number_boxes);
        let hull_bar = self.create_static(
            Some("HealthBar"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_hullgauge.3db"),
                position: Vector::new(0.005, -0.376, -1.0),
                hardpoint: None,
                size: bar_size,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        hull_bar.set_tool_tip(Self::IDS_HULL_GAUGE);
        let _ = self.hull_bar.set(hull_bar);
        let shield_bar = self.create_static(
            Some("ShieldBar"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_shieldgauge.3db"),
                position: Vector::new(0.005, -0.366, -1.0),
                hardpoint: None,
                size: bar_size,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        shield_bar.set_tool_tip(Self::IDS_SHIELD_GAUGE);
        let _ = self.shield_bar.set(shield_bar);
        let power_bar = self.create_static(
            Some("PowerBar"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_energygauge.3db"),
                position: Vector::new(0.005, -0.355, -1.0),
                hardpoint: None,
                size: bar_size,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        power_bar.set_tool_tip(Self::IDS_POWER_GAUGE);
        let _ = self.power_bar.set(power_bar);
        let velocity_text = self.create_text(
            Some("VelocityText"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(0.108, 0.008, 0.0),
                hardpoint: None,
                width: 0.056,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let _ = self.velocity_text.set(velocity_text);
        let thrust_text = self.create_text(
            Some("ThrustText"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(-0.16, 0.008, 0.0),
                hardpoint: None,
                width: 0.056,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let _ = self.thrust_text.set(thrust_text);
        self.base.size.set(Vector::new(0.1, 0.02, 0.0).into());
        self.base
            .mouse_area_offset
            .set(Vector::new(0.005, 0.0, 0.0));
        self.add(UserCommand::MinimizeHud);
        self.set_offset(Vector::new(0.005, -0.365, -1.0));
        self.move_to(self.base.base.transform.get().translation);
        self.setup_own(parent)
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
        if Space::is_loading()
            || !ClientConfig::is_option_on(ConfigOption::Interface)
            || !ClientConfig::is_option_on(ConfigOption::Hud)
            || !Mouse::is_enabled()
            || Space::get_player().is_none()
            || Letterbox::is_on()
        {
            return;
        }
        self.number_boxes.get().unwrap().draw();
        self.draw_model();

        let Some(player) = Space::get_player() else {
            return;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return;
        };

        self.draw_bar(735.0, Self::POWER_BAR_COLOR, ship.get_power_ratio());

        let mut capacity = 0.0;
        let mut strength = 0.0;
        let object = EquippedObjectBase::cast_game_object(player.common_object().as_ref());
        if let Some(object) = &object {
            (capacity, strength, _) = HudObjectInfo::get_shield_points(object);
        }
        let mut shields = 0.0;
        if capacity > 0.0 {
            shields = strength / capacity;
            if shields > 1.0 {
                shields = 1.0;
            }
        }
        self.draw_bar(745.0, Self::SHIELD_BAR_COLOR, shields);

        let Some(object) = object else {
            return;
        };
        self.draw_bar(755.0, Self::HULL_BAR_COLOR, object.get_relative_health());

        let mut speed;
        if ship.is_using_tradelane() {
            speed = ship.get_tradelane_speed();
        } else {
            speed = -Vector::dot(ship.get_orientation().get_k(), ship.get_velocity());
            if ship.is_cruise_active() && speed > 300.0 {
                speed = 300.0;
            }
        }
        if speed > 0.00001 && speed < 1.0 {
            speed = 1.0;
        } else if speed < -0.00001 && speed > -1.0 {
            speed = -1.0;
        }

        let velocity_text = self.velocity_text.get().unwrap();
        let thrust_text = self.thrust_text.get().unwrap();
        let mut value = FloatConversion::float_to_int(speed);
        if self.shown_speed.get() != value {
            self.shown_speed.set(value);
            if value > 999 {
                velocity_text.replace_text_ids(Self::IDS_VELOCITY_HIGH);
            } else {
                velocity_text.set_text_ascii(&value.to_string());
            }
        }

        value = FloatConversion::float_to_int(ship.get_thrust_power_ratio() * 100.0);
        if self.shown_thrust_percent.get() != value {
            self.shown_thrust_percent.set(value);
            let color = if value < 25 {
                InterfaceColors::red()
            } else {
                InterfaceColors::light_blue()
            };
            thrust_text.set_custom_color(color, true);
            thrust_text.set_text_ascii(&format!("{value}%"));
        }

        velocity_text.draw();
        thrust_text.draw();
    }
}

impl WindowControl for HudCore {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for HudCore {}

impl IHudItem for HudCore {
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

impl EventIHandler for HudCore {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if NeuroNet::is_unavailable() || event != UserCommand::MinimizeHud {
            return false;
        }
        let (Some(status), Some(target)) = (HudStatus::instance(), HudTarget::current()) else {
            return false;
        };

        if !status.hud_target_base_base().is_open.get()
            && !target.hud_target_base_base().is_open.get()
        {
            status.handle(UserCommand::MinimizeHud);
            target.handle(UserCommand::MinimizeHud);
        } else {
            if status.hud_target_base_base().is_open.get() {
                status.handle(UserCommand::MinimizeHud);
            }
            if target.hud_target_base_base().is_open.get() {
                target.handle(UserCommand::MinimizeHud);
            }
        }
        NeuroNet::close_window();
        true
    }
}
