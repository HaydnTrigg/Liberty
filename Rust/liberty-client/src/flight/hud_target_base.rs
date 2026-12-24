use crate::common::CachedWire;
use crate::common::InstanceLods;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::RayPick;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::Hud;
use crate::flight::HudItemState;
use crate::flight::IHudItem;
use crate::flight::InstanceBox;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::flight::same_client_object;
use crate::interface::ButtonMoverState;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IButtonMover;
use crate::interface::InterfaceColors;
use crate::interface::MouseRay;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window_control_hit_test;
use crate::screens::NeuroNet;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use glam::{Affine3, Mat3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::BaseWatcher;
use liberty_game::common::CollisionGroupTraverser;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::GunEquip;
use liberty_game::common::LauncherEquipBase;
use liberty_game::common::Loot;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::Watcher;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static HUD_TARGET_BASE_VIEW_DISTANCE_SCALE: Cell<f32> = Cell::new((1.0 / (HudTargetBaseBase::VIEW_FOV * MathConstants::DEGREES_TO_RADIANS).tan() as f64) as f32);
}

pub struct HudTargetBaseBase {
    pub base: WindowControlBase,
    pub model_radius: Cell<f32>,
    pub model_center: Cell<Vec3>,
    pub shown_object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub wire: Rc<CachedWire>,
    pub picked_sub_object: Cell<u16>,
    pub camera: Rc<dyn GameCamera>,
    pub view_set: Cell<bool>,
    pub view_center: Cell<Vec3>,
    pub view_half_width: Cell<f32>,
    pub view_half_height: Cell<f32>,
    open_button: RefCell<Option<Rc<dyn WindowControl>>>,
    frame_window: RefCell<Option<Rc<dyn WindowControl>>>,
    pub is_open: Cell<bool>,
    pub open_position: Cell<Vec3>,
    pub item_state: Rc<HudItemState>,
    pub button_mover_state: Rc<ButtonMoverState>,
}

impl HudTargetBaseBase {
    fn view_distance_scale() -> f32 {
        HUD_TARGET_BASE_VIEW_DISTANCE_SCALE.with(Cell::get)
    }
    pub const VIEW_FOV: f32 = 35.0;
    pub const PICK_DISTANCE: f32 = 0.4;
    pub const WIRE_COLOR_SCALE: f32 = 0.7;
    pub const WINDOW_MOVE_TIME: f32 = 0.3;
    pub fn new() -> Self {
        Self {
            base: WindowControlBase::new(),
            model_radius: Cell::new(0.0),
            model_center: Cell::new(Vec3::default()),
            shown_object: Watcher::new(None),
            wire: CachedWire::new(),
            picked_sub_object: Cell::new(0),
            camera: GameCameraBase::new_rc(),
            view_set: Cell::new(false),
            view_center: Cell::new(Vec3::default()),
            view_half_width: Cell::new(0.0),
            view_half_height: Cell::new(0.0),
            open_button: RefCell::new(None),
            frame_window: RefCell::new(None),
            is_open: Cell::new(false),
            open_position: Cell::new(Vec3::default()),
            item_state: HudItemState::new(),
            button_mover_state: ButtonMoverState::new(),
        }
    }
    pub fn set_control_offset(control: &Rc<dyn WindowControl>, offset: Vec3) {
        control.set_model_offset(offset);
    }
}

impl Default for HudTargetBaseBase {
    fn default() -> Self {
        Self::new()
    }
}

pub(crate) fn is_sender<W: WindowControl + ?Sized>(
    sender: Option<&Rc<dyn WindowControl>>,
    control: &Rc<W>,
) -> bool {
    sender.is_some_and(|sender| std::ptr::addr_eq(Rc::as_ptr(sender), Rc::as_ptr(control)))
}

pub trait HudTargetBase: WindowControl + IHudItem + IButtonMover + EventIHandler {
    fn hud_target_base_base(&self) -> &HudTargetBaseBase;
    fn hud_target_base_rc(&self) -> Rc<dyn HudTargetBase>;
    fn view_object(&self) -> Option<Rc<dyn ClientGameObject>> {
        self.hud_target_base_base()
            .shown_object
            .get()
            .map(|object| object.require_client_game_object())
    }
    fn required_shown_object(&self) -> Rc<dyn SpaceObject> {
        self.hud_target_base_base()
            .shown_object
            .get()
            .expect("The HUD view shows no object.")
    }
    fn watched_object(&self) -> Option<Rc<dyn ClientGameObject>> {
        self.item_state()
            .target
            .get()
            .map(|object| object.require_client_game_object())
    }
    fn frame_ship(&self) {
        let base = self.hud_target_base_base();
        if base.shown_object.get().is_some() {
            let r#box = InstanceBox::new();
            let object = self.required_shown_object();
            r#box.set(
                object.get_instance().as_ref(),
                object.get_transform(),
                false,
            );
            let mut center = base.model_center.get();
            r#box.get_sphere(&mut center);
            base.model_center.set(center);
            let width = r#box.max.get().x - r#box.min.get().x;
            let depth = r#box.max.get().z - r#box.min.get().z;
            base.model_radius
                .set((if width > depth { width } else { depth }) * 0.5);
        }
    }
    fn open_button(&self) -> Rc<dyn WindowControl> {
        self.hud_target_base_base()
            .open_button
            .borrow()
            .clone()
            .expect("The HUD window has no open button.")
    }
    fn set_open_button(&self, value: Rc<dyn WindowControl>) {
        *self.hud_target_base_base().open_button.borrow_mut() = Some(value);
    }
    fn frame_window(&self) -> Rc<dyn WindowControl> {
        self.hud_target_base_base()
            .frame_window
            .borrow()
            .clone()
            .expect("The HUD window has no frame.")
    }
    fn set_frame_window(&self, value: Rc<dyn WindowControl>) {
        *self.hud_target_base_base().frame_window.borrow_mut() = Some(value);
    }
    fn set_object(&self, object: Option<&Rc<dyn SpaceObject>>) {
        hud_target_base_set_object(self, object)
    }
    fn toggle(&self) {
        hud_target_base_toggle(self)
    }
    fn set_buttons(&self, collapsed: bool) {
        hud_target_base_set_buttons(self, collapsed)
    }
    fn draw_view(&self) {
        hud_target_base_draw_view(self)
    }
    fn show_names(&self) {
        hud_target_base_show_names(self)
    }
    fn object_changed(&self) {
        hud_target_base_object_changed(self)
    }
    fn mark_wire_parts(&self) {
        let Some(object) = EquippedObjectBase::cast_game_object(
            self.view_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        ) else {
            return;
        };
        let wire = &self.hud_target_base_base().wire;

        let groups = CollisionGroupTraverser::new();
        while let Some(group) = object
            .equipped_object_base()
            .collision_group_manager
            .traverse(&groups)
        {
            wire.mark(group.get_root_instance().as_ref(), false);
        }

        for equipment in object
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Attached, false)
        {
            if let Some(root) = equipment
                .as_attached_equip()
                .expect("Specified cast is not valid.")
                .get_root_instance()
            {
                wire.mark(Some(&root), true);
            }
        }
    }
    fn show_group_parts(&self) {
        let Some(object) = EquippedObjectBase::cast_game_object(
            self.view_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        ) else {
            return;
        };
        let base = self.hud_target_base_base();

        let groups = CollisionGroupTraverser::new();
        while let Some(group) = object
            .equipped_object_base()
            .collision_group_manager
            .traverse(&groups)
        {
            let mut color = InterfaceColors::light_blue_alpha();
            let damage = 1.0 - group.get_relative_health();
            if damage > 0.0 {
                color = NeuroNet::get_gauge_color(damage);
            }
            color = Rgba::scale(color, HudTargetBaseBase::WIRE_COLOR_SCALE);
            if base.picked_sub_object.get() == group.get_id() && !NeuroNet::is_unavailable() {
                color = InterfaceColors::blink_color(color);
            }
            base.wire.show(
                group.get_root_instance().as_ref(),
                false,
                Rgba::to_argb(color),
            );
        }
    }
    fn show_equipment_parts(&self) {
        let Some(object) = EquippedObjectBase::cast_game_object(
            self.view_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        ) else {
            return;
        };
        let base = self.hud_target_base_base();

        for equipment in object
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Attached, false)
        {
            let mut color = InterfaceColors::blue();
            let damage = 1.0 - equipment.get_relative_health();
            if damage > 0.0 {
                color = NeuroNet::get_gauge_color(damage);
            }

            if LauncherEquipBase::cast_equip_2(Some(&equipment)).is_some()
                && let Some(gun) = GunEquip::cast_equip_3(Some(&equipment))
                && !gun.gun_archetype().auto_turret.get()
            {
                color = if equipment.is_active() {
                    InterfaceColors::yellow()
                } else {
                    InterfaceColors::light_blue_alpha()
                };
            }

            if base.picked_sub_object.get() == equipment.get_id() && !NeuroNet::is_unavailable() {
                color = InterfaceColors::blink_color(color);
            }
            if let Some(root) = equipment
                .as_attached_equip()
                .expect("Specified cast is not valid.")
                .get_root_instance()
            {
                base.wire.show(Some(&root), true, Rgba::to_argb(color));
            }
        }
    }
    fn show_wire_parts(&self) {
        self.hud_target_base_base().wire.hide_marked();
        self.show_group_parts();
        self.show_equipment_parts();
    }
    fn look_from_target(&self, distance: f32) {
        let Some(ship) = Ship::cast_game_object_2(
            self.watched_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        ) else {
            return;
        };
        let object = self.required_shown_object();
        let mut view = Affine3::from_mat3_translation(
            OrientationMatrices::look_at(ship.get_transform(), object.get_position()),
            Vec3::default(),
        );
        let point = object
            .get_transform()
            .transform_point3(self.hud_target_base_base().model_center.get());
        let mut offset = view.matrix3.z_axis * distance;

        if Loot::cast_game_object(
            self.view_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        )
        .is_some()
        {
            offset *= 4.0;
        }

        view.translation = point + offset;
        self.hud_target_base_base().camera.set_transform(view);
    }
    fn place_view(&self, view: &mut Affine3, distance: f32) {
        let point = self
            .required_shown_object()
            .get_transform()
            .transform_point3(self.hud_target_base_base().model_center.get());
        view.translation = point + view.matrix3.z_axis * distance;
        self.hud_target_base_base().camera.set_transform(*view);
    }
    fn set_view(&self, turned: bool, shift: f32) {
        let base = self.hud_target_base_base();
        let mut top_left = base.view_center.get();
        top_left.x -= base.view_half_width.get();
        top_left.y += base.view_half_height.get();
        let mut bottom_right = base.view_center.get();
        bottom_right.x += base.view_half_width.get();
        bottom_right.y -= base.view_half_height.get();
        let mut pane = Hud::get_screen_rect(top_left, bottom_right);

        let width = (pane.right - pane.left) as f32;
        let screen = WindowManager::camera()
            .engine_camera_base()
            .screen_pane
            .get();
        pane.left += FloatConversion::float_to_int((screen.right - screen.left + 1) as f32 * shift);
        pane.right +=
            FloatConversion::float_to_int((screen.right - screen.left + 1) as f32 * shift);
        let border = width * 0.125;
        pane.left += FloatConversion::float_to_int(border);
        pane.top += FloatConversion::float_to_int((pane.bottom - pane.top) as f32 * 0.125);
        pane.right -= FloatConversion::float_to_int(border);
        pane.bottom -= FloatConversion::float_to_int(border);
        base.camera.set_pane(pane);

        base.camera.set_fov_x(HudTargetBaseBase::VIEW_FOV);

        if !turned {
            self.look_from_target(
                HudTargetBaseBase::view_distance_scale() * base.model_radius.get() * 1.1,
            );
        } else {
            let mut view = Affine3::from_mat3_translation(
                self.required_shown_object().get_orientation(),
                Vec3::default(),
            );
            view.matrix3 *= Mat3::from_rotation_x(-MathConstants::PI / 2.0);
            self.place_view(
                &mut view,
                HudTargetBaseBase::view_distance_scale() * base.model_radius.get() * 1.1,
            );
        }

        let camera = base.camera.clone() as Rc<dyn IRenderCamera>;
        OpenGl::set_viewport_to_camera(Some(&camera));
        OpenGl::perspective_camera(Some(&camera));
        base.view_set.set(true);
    }
    fn pick_under_mouse(&self) {
        let picked = &self.hud_target_base_base().picked_sub_object;
        if NeuroNet::is_unavailable() {
            picked.set(SubObjectIds::NONE);
            return;
        }

        let mut id = 0;
        let mut count = 0;
        let ids = self.pick_sub_object(
            Mouse::position().x,
            Mouse::position().y,
            &mut id,
            &mut count,
        );
        if ids == StringId::None {
            picked.set(SubObjectIds::NONE);
            return;
        }

        picked.set(id);
        let tip = ToolTipInfo::new();
        tip.id.set(id as i32);
        if count > 1 {
            let name = ResourceStrings::load(ids, 64);
            tip.text.copy_from_text(Some(&format!("({count}) {name}")));
        } else {
            tip.text_id.set(ids);
        }
        ToolTip::request_tip(&tip);
        tip.dispose();
    }
    fn pick_sub_object(&self, x: i32, y: i32, id: &mut u16, count: &mut i32) -> StringId {
        *id = 0;
        *count = 0;
        let base = self.hud_target_base_base();
        if !base.view_set.get() {
            return StringId::None;
        }
        let Some(object) = EquippedObjectBase::cast_game_object(
            self.view_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        ) else {
            return StringId::None;
        };

        let mut point = Vec3::default();
        base.camera.screen_to_point(&mut point, x as f32, y as f32);
        let end = point + base.camera.position();

        if !self.hit_test(MouseRay::screen_to_world(
            &WindowManager::camera(),
            x as f32,
            y as f32,
        )) {
            return StringId::None;
        }

        let pick = RayPick::new();
        pick.set_ray(base.camera.position(), end);
        let mut ids = StringId::None;
        for equipment in object
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Attached & !EquipType::Shield, false)
        {
            let attached = equipment
                .as_attached_equip()
                .expect("Specified cast is not valid.");
            if attached.is_connected()
                && pick.pick(
                    attached.get_root_instance().as_ref(),
                    HudTargetBaseBase::PICK_DISTANCE,
                )
            {
                *id = equipment.get_id();
                ids = equipment
                    .get_archetype()
                    .archetype_root_base()
                    .ids_name
                    .get();
                *count = LauncherEquipBase::cast_equip_2(Some(&equipment))
                    .map_or(1, |launcher| launcher.get_ammo_count());
            }
        }

        let groups = CollisionGroupTraverser::new();
        while let Some(group) = object
            .equipped_object_base()
            .collision_group_manager
            .traverse(&groups)
        {
            if group.get_root_instance().is_some()
                && pick.pick(
                    group.get_root_instance().as_ref(),
                    HudTargetBaseBase::PICK_DISTANCE,
                )
            {
                *id = group.get_id();
                ids = NeuroNet::get_part_name(group.get_collision_group_type());
                *count = 1;
            }
        }
        ids
    }
    fn get_equipment(&self, id: u16) -> Option<Rc<dyn Equip>> {
        if id == SubObjectIds::NONE {
            return None;
        }
        let ship = Ship::cast_game_object_2(
            self.watched_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        )?;
        ship.equipped_object_base().equip_manager.find_by_id(id)
    }
}

pub fn hud_target_base_item_state<This: HudTargetBase + ?Sized>(this: &This) -> Rc<HudItemState> {
    this.hud_target_base_base().item_state.clone()
}

pub fn hud_target_base_button_mover_state<This: HudTargetBase + ?Sized>(
    this: &This,
) -> Rc<ButtonMoverState> {
    this.hud_target_base_base().button_mover_state.clone()
}

pub fn hud_target_base_delete<This: HudTargetBase + ?Sized>(this: &This) {
    let base = this.hud_target_base_base();
    base.camera.delete();
    base.wire.delete();
    base.shown_object.delete();
    <dyn EventIHandler>::destruct(&this.event_handler_rc());
    window_control_delete(this);
    base.item_state.delete();
}

pub fn hud_target_base_set_object<This: HudTargetBase + ?Sized>(
    this: &This,
    object: Option<&Rc<dyn SpaceObject>>,
) {
    let mut ship = object.and_then(|object| {
        ObjectDatabase::find_object_kind(Some(&object.read_only_space_object_rc()), ObjectKind::Any)
    });
    if ship
        .as_ref()
        .is_some_and(|ship| SimpleObjectBase::cast(ship.common_object().as_ref()).is_none())
    {
        ship = None;
    }
    if same_client_object(this.view_object().as_ref(), ship.as_ref()) {
        return;
    }

    let base = this.hud_target_base_base();
    base.shown_object
        .copy_from(ship.map(|ship| ship.space_object_rc()).as_ref());
    this.object_changed();
    if base.shown_object.get().is_some() {
        this.frame_ship();

        let color = Rgba::scale(
            InterfaceColors::light_blue_alpha(),
            HudTargetBaseBase::WIRE_COLOR_SCALE,
        );
        let instance = this.required_shown_object().get_instance();
        let mut lods = Vec::new();
        InstanceLods::force(instance.as_ref(), 3, Some(&mut lods));
        base.wire.init(instance.as_ref(), Rgba::to_argb(color));
        InstanceLods::restore(&lods);
        this.mark_wire_parts();
    } else {
        base.wire.clear();
    }
}

pub fn hud_target_base_toggle<This: HudTargetBase + ?Sized>(_this: &This) {}

pub fn hud_target_base_set_buttons<This: HudTargetBase + ?Sized>(_this: &This, _collapsed: bool) {}

pub fn hud_target_base_draw_view<This: HudTargetBase + ?Sized>(_this: &This) {}

pub fn hud_target_base_show_names<This: HudTargetBase + ?Sized>(_this: &This) {}

pub fn hud_target_base_object_changed<This: HudTargetBase + ?Sized>(_this: &This) {}

pub fn hud_target_base_draw<This: HudTargetBase + ?Sized>(this: &This) {
    if !Mouse::is_enabled() || Space::get_player().is_none() || Letterbox::is_on() {
        return;
    }

    let draw_view = this.hud_target_base_base().is_open.get() && !this.is_active();
    for window in this.window3_d_base().children() {
        if window.window3_d_base().visible.get() {
            WindowManager::draw_anchored(&window);
            if draw_view && is_sender(window.as_control().as_ref(), &this.frame_window()) {
                this.draw_view();
            }
        }
    }
}

pub fn hud_target_base_handle_message<This: HudTargetBase + ?Sized>(
    this: &This,
    message: ControlNotification,
    sender: Option<&Rc<dyn WindowControl>>,
    _value: i32,
) -> bool {
    if message == ControlNotification::Clicked && is_sender(sender, &this.open_button()) {
        this.toggle();
    }
    false
}

pub fn hud_target_base_update<This: HudTargetBase + ?Sized>(this: &This) {
    this.update_own();
    this.update_moves();
    if this.hud_target_base_base().is_open.get() {
        this.pick_under_mouse();
    }
}

pub fn hud_target_base_move_done<This: HudTargetBase + ?Sized>(this: &This) {
    let is_open = &this.hud_target_base_base().is_open;
    if !is_open.get() {
        this.set_buttons(false);
    }
    is_open.set(!is_open.get());
}

pub fn hud_target_base_hit_test<This: HudTargetBase + ?Sized>(this: &This, mouse: Vec3) -> bool {
    if !Mouse::is_enabled() || Space::get_player().is_none() || Letterbox::is_on() {
        return false;
    }

    let base = this.hud_target_base_base();
    if base.is_open.get() {
        let center = base.view_center.get();
        let half_width = base.view_half_width.get();
        let half_height = base.view_half_height.get();
        let point = mouse * (center.z / mouse.z);
        let from_left = point.x - (center.x - half_width);
        let from_top = (center.y + half_height) - point.y;
        if from_left > 0.0
            && from_left < half_width + half_width
            && from_top > 0.0
            && from_top < half_height + half_height
        {
            return true;
        }
    }
    window_control_hit_test(this, mouse)
}
