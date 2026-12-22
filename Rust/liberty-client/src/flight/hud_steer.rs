use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ObjectHandle;
use crate::flight::Hud;
use crate::flight::HudItemState;
use crate::flight::HudStatus;
use crate::flight::IHudItem;
use crate::flight::Space;
use crate::flight::SpaceMath;
use crate::interface::InterfaceColors;
use crate::interface::Object3D;
use crate::interface::WindowManager;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::EquippedObject;
use liberty_game::common::Ship;
use liberty_platform::FloatConversion;
use std::rc::Rc;
use std::rc::Weak;

pub struct HudSteer {
    pub this: Weak<Self>,
    pub radius: f32,
    pub range: f32,
    pub arrow: Rc<Object3D>,
    pub item_state: Rc<HudItemState>,
}

impl HudSteer {
    pub fn new(ini: &mut IniReader) -> Rc<Self> {
        let mut radius = 40.0;
        let mut range = 200.0;
        let arrow = Object3D::new();
        arrow.load(Some("interface\\hud\\HUD_steeringarrow.3db"), None, true);
        while ini.read_value() {
            if ini.is_value("radius") {
                radius = ini.get_float(0);
            } else if ini.is_value("range") {
                range = ini.get_float(0);
            }
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            radius,
            range,
            arrow,
            item_state: HudItemState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_length(&self) -> f32 {
        let y = Hud::mouse_y();
        let x = Mouse::position().x;
        let center = Vector::new(
            (DisplayManager::screen_width() / 2) as f32,
            (DisplayManager::screen_height() / 2) as f32,
            0.0,
        );
        let scaled_range = self.range * DisplayManager::layout_width() as f32 / 800.0;
        let direction = (Vector::new(x as f32, FloatConversion::float_to_int(y) as f32, 0.0)
            - center)
            / -scaled_range;
        let inner = self.radius / self.range;
        let mut length = direction.magnitude();
        if length > 1.0 {
            length = 1.0;
        }
        if length <= inner {
            length = 0.0;
        }
        length
    }
}

impl IHudItem for HudSteer {
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn delete(&self) {
        self.arrow.delete();
        self.item_state.delete();
    }
    fn render(&self, _delta: f32) {
        let mut show = true;
        if let Some(ship) = Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        ) {
            if let Some(behavior) = ship.get_behavior_interface() {
                show = behavior.port.get().steerable;
            }
            if ship.is_using_tradelane() || Letterbox::is_on() {
                show = false;
            }
        }
        if !Hud::is_mouse_steering() && Hud::is_shown() {
            return;
        }
        if HudStatus::instance()
            .is_some_and(|status| status.turret_view.get() || status.rear_view.get())
        {
            return;
        }
        if FrameTiming::is_game_suspended() {
            return;
        }
        if !show {
            return;
        }

        let length = self.get_length();
        let x = Mouse::position().x;
        let angle = -SpaceMath::heading_angle(
            (x - DisplayManager::screen_width() / 2) as f32,
            (DisplayManager::screen_height() / 2 - FloatConversion::float_to_int(Hud::mouse_y()))
                as f32,
        );

        WindowManager::begin_draw();
        self.arrow.set_color(InterfaceColors::light_blue_alpha());
        let mut rotation = Matrix3::default();
        rotation.set_orientation(0.0, -angle * (180.0 / std::f32::consts::PI), 0.0);
        let camera = WindowManager::get_camera();
        let mut along = 0.15f32;
        while along < length {
            let mut position = rotation * Vector::new(0.0, along * 0.265, 0.0);
            position.z = -1.0;
            let mut transform = Transform::new(rotation, position);
            transform.orientation.scale(along * 0.5 + 0.1);
            self.arrow.set_transform(transform);
            self.arrow.update_instance();
            self.arrow.draw_instance(&camera, false);
            along += 0.15;
        }
        WindowManager::end_draw();
    }
}
