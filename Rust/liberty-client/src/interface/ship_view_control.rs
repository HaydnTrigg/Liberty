use crate::bases::ShipObject;
use crate::common::ArchetypeClientRoot;
use crate::common::ArchetypeClientShip;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::EngineLight;
use crate::common::EngineLightBase;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::ModelLibraryRegister;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::Rgb;
use crate::common::Rgba;
use crate::flight::InstanceBox;
use crate::interface::HardpointTypes;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::IniWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Object3D;
use crate::interface::ShipViewHardpoint;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::parent_control;
use crate::interface::window_control_delete;
use crate::interface::window3_d_setup;
use crate::screens::ShipEquipmentModels;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_files::ini::IniReader;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::HardpointType;
use liberty_game::common::IdString;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_graphics::CompareFunction;
use liberty_graphics::PixelRectangle;
use liberty_platform::FloatConversion;
use liberty_platform::LightType;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::meshes::RenderOptions;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct ShipViewSpec<'a> {
    pub rotation_speed: Vector,
    pub offset: Vector,
    pub ypr: Vector,
    pub view_size: Vector,
    pub hardpoint: Option<&'a str>,
    pub rectangle_color: Rgba,
    pub wire_color: Rgba,
}

pub struct ShipViewControlBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub ship_id: Cell<IdString>,
    pub model: Rc<Object3D>,
    pub orientation: Cell<Matrix3>,
    pub ypr: Cell<Vector>,
    pub camera: Rc<dyn EngineCamera>,
    pub ambient: Rgba,
    pub lights: Vec<Option<Rc<dyn EngineLight>>>,
    pub view_size: Cell<Vector>,
    pub hardpoint_position: Cell<Vector>,
    pub view_offset: Cell<Vector>,
    pub screen_pane: Cell<ViewPane>,
    pub radius: Cell<f32>,
    pub center: Cell<Vector>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub wire_color: Cell<Rgba>,
    pub rectangle_color: Cell<Rgba>,
    pub equipment: Rc<EquipmentItemList>,
    pub models: RefCell<Option<Rc<ShipEquipmentModels>>>,
    pub rotation: Cell<Vector>,
    pub rotation_speed: Cell<Vector>,
    pub selected: RefCell<Option<Rc<EngineInstance>>>,
    pub drag_ypr: Cell<Vector>,
    pub last_mouse: Cell<Vector>,
    pub icons: RefCell<Vec<Rc<Object3D>>>,
    pub types: RefCell<Vec<HardpointType>>,
    pub hardpoints: RefCell<Vec<Rc<ShipViewHardpoint>>>,
}

impl ShipViewControlBase {
    pub const FOV_Y: f32 = 25.0;
    pub const LIGHT_COUNT: i32 = 3;
    pub const MOUNT_POINT_MODEL: &str = "Interface\\NeuroNet\\Inventory\\mountpoint.3db";
    pub fn new() -> Self {
        let directions = [
            Vector::new(1.0, 1.0, -1.0),
            Vector::new(-0.965, 0.259, 0.965),
            Vector::new(-1.0, -1.0, 1.0),
        ];
        let colors = [
            Rgba {
                r: 255,
                g: 255,
                b: 255,
                a: 255,
            },
            Rgba {
                r: 50,
                g: 70,
                b: 100,
                a: 255,
            },
            Rgba {
                r: 50,
                g: 70,
                b: 100,
                a: 255,
            },
        ];
        let mut lights: Vec<Option<Rc<dyn EngineLight>>> = vec![None; 8];
        for ((slot, mut direction), color) in lights.iter_mut().zip(directions).zip(colors) {
            let light = EngineLightBase::new_rc(LightType::Invalid);
            light.set_type(LightType::Directional, false);
            direction.normalize();
            light.set_direction(-direction);
            light.set_color(color);
            light.enable();
            *slot = Some(light);
        }
        Self {
            this: Weak::new(),
            base: WindowControlBase::new(),
            ship_id: Cell::new(IdString::new()),
            model: Object3D::new(),
            orientation: Cell::new(Matrix3::identity()),
            ypr: Cell::new(Vector::default()),
            camera: EngineCameraBase::new_rc(),
            ambient: Rgba {
                r: 0,
                g: 0,
                b: 0,
                a: 255,
            },
            lights,
            view_size: Cell::new(Vector::default()),
            hardpoint_position: Cell::new(Vector::default()),
            view_offset: Cell::new(Vector::default()),
            screen_pane: Cell::new(ViewPane::default()),
            radius: Cell::new(0.0),
            center: Cell::new(Vector::default()),
            instance: RefCell::new(None),
            wire_color: Cell::new(InterfaceColors::light_blue_alpha()),
            rectangle_color: Cell::new(InterfaceColors::light_blue_alpha()),
            equipment: EquipmentItemList::new(),
            models: RefCell::new(None),
            rotation: Cell::new(Vector::default()),
            rotation_speed: Cell::new(Vector::default()),
            selected: RefCell::new(None),
            drag_ypr: Cell::new(Vector::default()),
            last_mouse: Cell::new(Vector::default()),
            icons: RefCell::new(Vec::new()),
            types: RefCell::new(Vec::new()),
            hardpoints: RefCell::new(Vec::new()),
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
    pub fn set_color(color: &mut Rgba, red: f64, green: f64, blue: f64, alpha: f64) {
        let channel = |value: f64| FloatConversion::double_to_int(value * 255.0) as u8;
        *color = Rgba {
            r: channel(red),
            g: channel(green),
            b: channel(blue),
            a: channel(alpha),
        };
    }
    pub fn find_hardpoint(view: &Rc<dyn ShipViewControl>, name: Option<&str>) {
        let base = view.window_control_base();
        base.hardpoint_transform.set(Transform::identity());
        if let Some(control) = parent_control(view.as_ref()) {
            let mut transform = Transform::identity();
            control.get_hardpoint_transform(name, &mut transform);
            base.hardpoint_transform.set(transform);
            view.ship_view_control_base()
                .hardpoint_position
                .set(transform.translation);
        }
    }
}

impl Default for ShipViewControlBase {
    fn default() -> Self {
        Self::new()
    }
}

fn set_color_cell(cell: &Cell<Rgba>, color: &[f32]) {
    let mut value = cell.get();
    ShipViewControlBase::set_color(
        &mut value,
        color[0] as f64,
        color[1] as f64,
        color[2] as f64,
        color[3] as f64,
    );
    cell.set(value);
}

fn read_color(cell: &Cell<Rgba>, ini: &IniReader) {
    let mut value = cell.get();
    ShipViewControlBase::set_color(
        &mut value,
        ini.get_number(0),
        ini.get_number(1),
        ini.get_number(2),
        ini.get_number(3),
    );
    cell.set(value);
}

pub trait ShipViewControl: WindowControl {
    fn ship_view_control_base(&self) -> &ShipViewControlBase;
    fn ship_view_control_rc(&self) -> Rc<dyn ShipViewControl>;
    fn reset(&self) {
        let base = self.ship_view_control_base();
        base.selected.take();
        base.instance.take();
        base.last_mouse.set(Vector::default());
        base.drag_ypr.set(Vector::default());
    }
    fn release_icons(&self) {
        for icon in self.ship_view_control_base().icons.take() {
            if icon.instance().is_some() {
                icon.release();
            }
            icon.delete();
        }
    }
    fn initialize(&self, spec: ShipViewSpec<'_>) {
        let ShipViewSpec {
            rotation_speed,
            offset,
            ypr,
            view_size,
            hardpoint,
            rectangle_color,
            wire_color,
        } = spec;
        let base = self.ship_view_control_base();
        base.rotation_speed.set(rotation_speed);
        base.view_offset.set(offset);
        self.set_ypr(ypr);
        base.view_size.set(view_size);
        if hardpoint.is_some() {
            ShipViewControlBase::find_hardpoint(&self.ship_view_control_rc(), hardpoint);
        }
        base.rectangle_color.set(rectangle_color);
        base.wire_color.set(wire_color);
    }
    fn get_long_axis(&self, axis: &mut Vector) -> bool {
        let base = self.ship_view_control_base();
        let Some(instance) = base.model.instance() else {
            return false;
        };
        if base.models.borrow().is_some() {
            return false;
        }
        let mut bounds = [0.0; 6];
        RenderHost::renderer().get_bounding_box(Some(instance.archetype()), 1.0, &mut bounds);
        let length_x = bounds[0] - bounds[1];
        let length_y = bounds[2] - bounds[3];
        let length_z = bounds[4] - bounds[5];
        if length_x > length_y
            && length_x > length_z
            && (length_z + length_y) / (length_z + length_y + length_x) < 0.5
        {
            axis.x = 1.0;
        } else if length_y > length_x
            && length_y > length_z
            && (length_z + length_x) / (length_z + length_y + length_x) < 0.5
        {
            axis.y = 1.0;
        } else if length_z > length_x
            && length_z > length_y
            && (length_y + length_x) / (length_z + length_y + length_x) < 0.5
        {
            axis.z = 1.0;
        } else {
            return false;
        }
        true
    }
    fn drag(&self, start: bool) {
        let base = self.ship_view_control_base();
        let mut screen = Vector::default();
        WindowManager::camera().point_to_screen(
            &mut screen.x,
            &mut screen.y,
            &mut screen.z,
            WindowManager::mouse_position() * 1000.0,
        );
        let pane = base.screen_pane.get();
        if !(screen.x > pane.left as f32
            && pane.right as f32 > screen.x
            && screen.y > pane.top as f32
            && pane.bottom as f32 > screen.y)
        {
            return;
        }

        let half_width = (pane.right - pane.left) as f32 * 0.5;
        let half_height = (pane.bottom - pane.top) as f32 * 0.5;
        let across = (pane.left as f32 + half_width - screen.x) / half_width.abs();
        let down = (pane.top as f32 + half_height - screen.y) / half_height.abs();
        let angles = Vector::new(180.0 - across * 90.0, -90.0 - down * 90.0, 0.0);
        if start {
            base.last_mouse.set(angles);
            return;
        }

        let mut delta = angles - base.last_mouse.get();
        let mut drag_ypr = base.drag_ypr.get();
        if drag_ypr.y > 180.0 || drag_ypr.y < -180.0 {
            delta.x = -delta.x;
        }
        drag_ypr += delta;
        base.last_mouse.set(angles);
        while drag_ypr.x < -360.0 {
            drag_ypr.x += 360.0;
        }
        while drag_ypr.y < -360.0 {
            drag_ypr.y += 360.0;
        }
        while drag_ypr.x > 360.0 {
            drag_ypr.x -= 360.0;
        }
        while drag_ypr.y > 360.0 {
            drag_ypr.y -= 360.0;
        }

        base.drag_ypr.set(drag_ypr);
        self.set_ypr(drag_ypr);
    }
    fn set_drag_ypr(&self, ypr: Vector) {
        self.ship_view_control_base().drag_ypr.set(ypr);
    }
    fn set_equipment(&self, list: Option<&Rc<EquipmentItemList>>) {
        let base = self.ship_view_control_base();
        if let Some(models) = base.models.take() {
            models.release();
            models.delete();
        }
        let Some(list) = list else {
            return;
        };

        base.equipment.equip.borrow_mut().clear();
        base.equipment.copy_from(list);
        let models = ShipEquipmentModels::new();
        *base.models.borrow_mut() = Some(models.clone());
        let instance = base.instance.borrow().clone();
        models.load(instance.as_ref());

        let summary = models.hardpoints.borrow().clone();
        base.equipment.equip.borrow_mut().retain(|item| {
            !(item.is_internal()
                || summary
                    .as_ref()
                    .expect("The ship has no hardpoints.")
                    .find_name(Some(&item.get_hardpoint().get_string()))
                    == -1)
        });
        models.attach(&base.equipment);
        self.release_icons();

        for _ in 0..models.hardpoint_count.get() {
            let icon = Object3D::new();
            icon.load(Some(ShipViewControlBase::MOUNT_POINT_MODEL), None, true);
            base.icons.borrow_mut().push(icon);
        }
    }
    fn set_instance(&self, instance: Option<Rc<EngineInstance>>, fixed: bool) {
        let base = self.ship_view_control_base();
        let Some(instance) = instance else {
            base.instance.take();
            if base.model.is_valid() {
                base.model.release();
            }
            return;
        };

        *base.instance.borrow_mut() = Some(instance.clone());
        let instance_box = InstanceBox::new();
        instance_box.set(Some(&instance), instance.transform(), true);
        let mut center = base.center.get();
        instance_box.get_sphere(&mut center);
        base.center.set(center);
        let width = instance_box.get_max().x - instance_box.get_min().x;
        let depth = instance_box.get_max().z - instance_box.get_min().z;
        let mut radius = (if width > depth { width } else { depth }) * 0.5;
        let (_, sphere_center) = instance.get_bounding_sphere(true);
        radius += sphere_center.magnitude();
        if fixed {
            radius = 14.0;
        }
        base.radius.set(radius);
        self.place_camera();
        base.screen_pane.set(ViewPane::default());
    }
    fn place_camera(&self) {
        let base = self.ship_view_control_base();
        let Some(instance) = base.instance.borrow().clone() else {
            return;
        };

        let radius = base.radius.get();
        let scale =
            (1.0 / ((ShipViewControlBase::FOV_Y * MathConstants::PI) as f64 / 180.0).tan()) as f32;
        let distance = if radius < 1.0 {
            radius * 2.0
        } else if scale * radius < 2.0 {
            2.0
        } else {
            scale * radius
        };

        let mut camera_transform = instance.transform();
        camera_transform
            .orientation
            .x_rotate_right(-MathConstants::PI / 2.0);
        let position = instance.transform().rotate_translate(base.center.get());
        camera_transform.translation = position + camera_transform.orientation.get_k() * distance;
        base.camera.set_transform(camera_transform);
    }
    fn load(&self, file: Option<&str>, materials: Option<&str>, fixed: bool, damaged: bool) {
        if file.is_none_or(str::is_empty) {
            return;
        }

        let base = self.ship_view_control_base();
        base.model.release();
        base.model.load(file, materials, false);
        if damaged {
            ShipObject::apply_damage(base.model.instance().as_ref());
        }

        self.set_instance(base.model.instance(), fixed);
        let instance = base.instance.borrow().clone();
        let (sphere_center, world) = instance
            .map_or((Vector::default(), Transform::identity()), |instance| {
                (instance.get_bounding_sphere(true).1, instance.transform())
            });
        let translation =
            Matrix3::transpose_multiply(world.orientation, sphere_center - world.translation);
        if let Some(model) = base.model.instance() {
            model.set_transform(Transform::from_translation(translation));
            model.update_joints();
        }
    }
    fn set_ship(&self, ship_archetype_id: ArchetypeId, fixed: bool, damaged: bool) {
        self.set_equipment(None);
        self.ship_view_control_base().ship_id.set(IdString {
            id: ship_archetype_id.value,
        });
        let ship = Archetype::require_ship(ship_archetype_id);
        let client_object: Rc<dyn Any> = ship.required_client_object();
        let client_root = client_object
            .downcast::<ArchetypeClientShip>()
            .unwrap_or_else(|_| {
                panic!("Unable to cast the client object to ArchetypeClient.Root.")
            });
        let mut libraries = vec![None; 4];
        let count = ModelLibraryRegister::load_list(
            Some(
                &client_root
                    .archetype_client_root_base()
                    .material_libraries
                    .borrow(),
            ),
            &mut libraries,
            4,
        );
        let file = ship
            .archetype_root_base()
            .archetype_file
            .borrow()
            .get_string();
        self.load(Some(&file), None, fixed, damaged);
        for library in libraries.iter_mut().take(count as usize) {
            ModelLibraryRegister::release(library);
        }
    }
    fn select(&self, instance: Option<Rc<EngineInstance>>) {
        if instance.is_some() {
            *self.ship_view_control_base().selected.borrow_mut() = instance;
        }
    }
    fn deselect(&self) {
        self.ship_view_control_base().selected.take();
    }
    fn find_instance(&self, hardpoint: Option<&str>) -> Option<Rc<EngineInstance>> {
        let models = self.ship_view_control_base().models.borrow().clone()?;
        let summary = models.hardpoints.borrow().clone()?;
        let hardpoint = hardpoint?;
        (0..summary.get_count())
            .find(|&hardpoint_index| {
                summary
                    .get_name(hardpoint_index)
                    .is_some_and(|name| eq_ignore_case(&name, hardpoint))
            })
            .and_then(|hardpoint_index| models.get_instance(hardpoint_index))
    }
    fn find_free_hardpoint(&self, item: Option<&Rc<EquipmentItem>>, any: bool) -> Option<String> {
        self.find_free_hardpoint_good(GoodList::get_good_id(item?.get_archetype_id()), any)
    }
    fn find_free_hardpoint_good(&self, good: GoodId, any: bool) -> Option<String> {
        let base = self.ship_view_control_base();
        let models = base.models.borrow().clone()?;
        if good == GoodId::none() {
            return None;
        }

        let mut found: Vec<String> = Vec::new();
        let mut gun = None;
        let mut shield = None;
        let r#type = HardpointTypes::of_good(good, &mut gun, &mut shield);

        let ship = Archetype::get_ship_by_name(base.ship_id.get());
        let summary = models.hardpoints.borrow().clone();
        for hardpoint_type in ship
            .expect("There is no such ship archetype.")
            .hardpoint_types
            .borrow()
            .iter()
        {
            let allowed = hardpoint_type.r#type.get();
            let gun_fits = r#type == HardpointType::Gun
                && gun
                    .as_ref()
                    .is_some_and(|gun| HardpointTypes::fits(gun, allowed));
            let shield_fits = shield.as_ref().is_some_and(|shield| {
                HardpointTypes::is_shield_generator(r#type)
                    && HardpointTypes::fits_shield_generator(shield, allowed)
            });
            if allowed != r#type && !gun_fits && !shield_fits {
                continue;
            }

            for name in hardpoint_type.hardpoints.borrow().iter() {
                let Some(summary) = &summary else {
                    continue;
                };
                for hardpoint_index in 0..summary.get_count() {
                    let Some(hardpoint) = summary
                        .get_name(hardpoint_index)
                        .filter(|hardpoint| eq_ignore_case(hardpoint, &name.get_string()))
                    else {
                        continue;
                    };
                    if any {
                        return Some(hardpoint);
                    }
                    if models.get_instance(hardpoint_index).is_none() {
                        if !gun_fits {
                            return Some(hardpoint);
                        }
                        found.push(hardpoint);
                    }
                }
            }
            if !gun_fits && !shield_fits {
                break;
            }
        }

        if found.len() <= 1 {
            return found.pop();
        }

        let mut best = 0;
        let mut best_index = 9999;
        let listed = base.hardpoints.borrow();
        for (found_index, name) in found.iter().enumerate() {
            if let Some(listed_index) = listed
                .iter()
                .position(|listed| eq_ignore_case(&listed.name, name))
                && listed_index < best_index
            {
                best_index = listed_index;
                best = found_index;
            }
        }
        Some(found.swap_remove(best))
    }
    fn update_pane(&self, position: Vector, camera: bool) {
        let base = self.ship_view_control_base();
        let window_camera = WindowManager::camera();
        let box_center = base.hardpoint_position.get() + base.view_offset.get() + position;
        let view_size = base.view_size.get();
        let mut screen = Vector::default();
        let mut pane = ViewPane::default();
        window_camera.point_to_screen(
            &mut screen.x,
            &mut screen.y,
            &mut screen.z,
            box_center - view_size,
        );
        pane.left = FloatConversion::float_to_int(screen.x);
        pane.top = FloatConversion::float_to_int(screen.y);
        window_camera.point_to_screen(
            &mut screen.x,
            &mut screen.y,
            &mut screen.z,
            box_center + view_size,
        );
        pane.right = FloatConversion::float_to_int(screen.x);
        pane.bottom = FloatConversion::float_to_int(screen.y);

        if pane.left < 0 || pane.top < 0 || pane.right < 0 || pane.bottom < 0 {
            base.screen_pane.set(ViewPane::default());
            return;
        }
        base.screen_pane.set(pane);
        if camera {
            base.camera.set_pane(pane);
            base.camera.set_clip(0.1, 10000.0);
        }
    }
    fn get_types(&self, hardpoint: Option<&str>) {
        let base = self.ship_view_control_base();
        base.types.borrow_mut().clear();
        let Some(hardpoint) = hardpoint.filter(|_| !base.ship_id.get().is_empty()) else {
            return;
        };

        let ship = Archetype::get_ship_by_name(base.ship_id.get())
            .expect("There is no such ship archetype.");
        for hardpoint_type in ship.hardpoint_types.borrow().iter() {
            for name in hardpoint_type.hardpoints.borrow().iter() {
                if eq_ignore_case(hardpoint, &name.get_string()) {
                    base.types.borrow_mut().push(hardpoint_type.r#type.get());
                }
            }
        }
    }
    fn set_view_size(&self, size: Vector) {
        self.ship_view_control_base().view_size.set(size);
    }
    fn set_rotation_speed(&self, speed: Vector) {
        self.ship_view_control_base().rotation_speed.set(speed);
    }
    fn set_ypr(&self, ypr: Vector) {
        let base = self.ship_view_control_base();
        base.ypr.set(ypr);
        let mut orientation = base.orientation.get();
        orientation.set_orientation(ypr.y, ypr.z, ypr.x);
        base.orientation.set(orientation);
    }
    fn set_hardpoint_position(&self, position: Vector) {
        self.ship_view_control_base()
            .hardpoint_position
            .set(position);
    }
    fn set_rectangle_color(&self, color: &[f32]) {
        set_color_cell(&self.ship_view_control_base().rectangle_color, color);
    }
    fn set_wire_color(&self, color: &[f32]) {
        set_color_cell(&self.ship_view_control_base().wire_color, color);
    }
    fn list_hardpoints(&self) {
        let base = self.ship_view_control_base();
        base.hardpoints.borrow_mut().clear();
        let Some(models) = base.models.borrow().clone() else {
            return;
        };
        let Some(summary) = models.hardpoints.borrow().clone() else {
            return;
        };

        let mut typed_hardpoints: Vec<Rc<ShipViewHardpoint>> = Vec::new();
        for hardpoint_index in 0..summary.get_count() {
            let name = summary.get_name(hardpoint_index);
            self.get_types(name.as_deref());
            let types = base.types.borrow().clone();
            let Some(name) = name.filter(|_| !types.is_empty()) else {
                continue;
            };

            let mut best = None;
            let mut best_type = HardpointType::None;
            for (type_name_index, type_name) in HardpointTypes::names().iter().enumerate() {
                if types.contains(&type_name.r#type) && type_name.r#type > best_type {
                    best_type = type_name.r#type;
                    best = Some((type_name_index, type_name.ids));
                }
            }
            if let Some((order, ids)) = best {
                typed_hardpoints.push(ShipViewHardpoint::new(
                    ids,
                    name,
                    HardpointTypes::get_kind(best_type),
                    HardpointTypes::get_group(best_type),
                    order as i32,
                ));
            }
        }

        typed_hardpoints.sort_by(|left, right| {
            right
                .order
                .cmp(&left.order)
                .then_with(|| AsciiLowerCaseComparer::compare(&right.name, &left.name).cmp(&0))
        });
        let listed = typed_hardpoints
            .iter()
            .rev()
            .map(|entry| {
                ShipViewHardpoint::new(entry.ids, entry.name.clone(), entry.kind, entry.group, 0)
            })
            .collect();
        *base.hardpoints.borrow_mut() = listed;
    }
    fn get_hardpoint_count(&self) -> i32 {
        self.ship_view_control_base().hardpoints.borrow().len() as i32
    }
    fn get_hardpoint(&self, index: i32) -> Option<Rc<ShipViewHardpoint>> {
        self.ship_view_control_base()
            .hardpoints
            .borrow()
            .get(index as usize)
            .cloned()
    }
}

pub fn ship_view_control_move_to<This: ShipViewControl + ?Sized>(this: &This, position: Vector) {
    this.move_to_own(position);
}

pub fn ship_view_control_delete<This: ShipViewControl + ?Sized>(this: &This) {
    this.release_icons();

    let base = this.ship_view_control_base();
    for light in base.lights.iter().flatten() {
        light.delete();
    }

    if let Some(models) = base.models.take() {
        models.delete();
    }
    base.model.release();

    base.equipment.delete();
    base.model.delete();
    window_control_delete(this);
}

pub fn ship_view_control_setup<This: ShipViewControl + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    window3_d_setup(this, parent, setup);

    if let Some(setup) = IniWindowSetup::from_setup(setup) {
        let base = this.ship_view_control_base();
        let mut ini = setup.reader();
        while ini.read_value() {
            if ini.is_value("rot_speed") {
                base.rotation_speed.set(ini.get_vector());
            } else if ini.is_value("offset") {
                base.view_offset.set(ini.get_vector());
            } else if ini.is_value("object_ypr") {
                this.set_ypr(ini.get_vector());
            } else if ini.is_value("viewSize") {
                base.view_size.set(ini.get_vector());
            } else if ini.is_value("hardpoint") {
                ShipViewControlBase::find_hardpoint(
                    &this.ship_view_control_rc(),
                    Some(&ini.value()),
                );
            } else if ini.is_value("rect_color") {
                read_color(&base.rectangle_color, &ini);
            } else if ini.is_value("wire_color") {
                read_color(&base.wire_color, &ini);
            }
        }
    }
    true
}

pub fn ship_view_control_draw<This: ShipViewControl + ?Sized>(this: &This) {
    this.draw_own();
    let base = this.ship_view_control_base();
    let Some(instance) = base.instance.borrow().clone() else {
        return;
    };
    let screen_pane = base.screen_pane.get();
    if screen_pane.left == 0
        && screen_pane.top == 0
        && screen_pane.right == 0
        && screen_pane.bottom == 0
    {
        return;
    }

    EngineLightBase::disable_all();
    EngineLightBase::set_ambient(Rgb {
        r: base.ambient.r,
        g: base.ambient.g,
        b: base.ambient.b,
    });
    let view: Rc<dyn IRenderCamera> = base.camera.clone();
    EngineLightBase::update_all(
        &mut base.lights.clone(),
        ShipViewControlBase::LIGHT_COUNT as u32,
        Some(&view),
        None,
    );

    base.camera.set_fov_y(ShipViewControlBase::FOV_Y);
    base.camera.set_pane(screen_pane);
    let mut viewport = [0; 4];
    OpenGl::get_viewport(&mut viewport);
    OpenGl::set_viewport_to_camera(Some(&view));

    let pane = view.pane();
    let pipeline = RenderHost::pipeline();
    pipeline.borrow_mut().clear(
        false,
        true,
        Some(PixelRectangle {
            left: 0,
            top: 0,
            right: pane.right - pane.left - 1,
            bottom: pane.bottom - pane.top - 1,
        }),
    );
    OpenGl::perspective_camera(Some(&view));

    pipeline.borrow_mut().states().z_enable = true;
    pipeline.borrow_mut().states().z_function = CompareFunction::LessEqual;
    pipeline.borrow_mut().states().z_write_enable = true;
    RenderHost::renderer().render_instance(
        view.as_ref(),
        Some(&instance),
        1.0,
        RenderOptions {
            skip_culling: true,
            ..Default::default()
        },
        None,
        None,
    );
    OpenGl::disable(GlCapability::DepthTest);
    pipeline.borrow_mut().states().z_enable = false;
    pipeline.borrow_mut().states().z_function = CompareFunction::Always;
    pipeline.borrow_mut().states().z_write_enable = false;
    OpenGl::disable(GlCapability::DepthTest);

    OpenGl::set_camera(Some(&(WindowManager::camera() as Rc<dyn IRenderCamera>)));
    OpenGl::set_viewport(viewport[0], viewport[1], viewport[2], viewport[3]);

    EngineLightBase::disable_all();
    EngineLightBase::set_ambient(Rgb {
        r: 255,
        g: 255,
        b: 255,
    });
}

pub fn ship_view_control_on_mouse_button<This: ShipViewControl + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    this.on_mouse_button_own(mouse_event)
}

pub fn ship_view_control_update<This: ShipViewControl + ?Sized>(this: &This) {
    let base = this.ship_view_control_base();
    let model = &base.model;
    if model.is_valid() {
        if !base.rotation_speed.get().equal(Vector::default(), 0.0) {
            base.rotation.set(
                base.rotation.get() + base.rotation_speed.get() * FrameTiming::get_delta() as f32,
            );

            let rotation = base.rotation.get();
            let ypr = base.ypr.get();
            let mut turned_orientation = Matrix3::default();
            turned_orientation.set_orientation(
                rotation.y + ypr.y,
                rotation.z + ypr.z,
                ypr.x + rotation.x,
            );
            model.set_orientation(turned_orientation);
            model.update_instance();

            let mut axis = Vector::default();
            if this.get_long_axis(&mut axis) {
                let instance = base.instance.borrow().clone();
                let (sphere_radius, sphere_center) = instance
                    .map_or((-1.0, Vector::default()), |instance| {
                        instance.get_bounding_sphere(true)
                    });
                let turned = Transform::new(turned_orientation, sphere_center)
                    .rotate_translate(axis * sphere_radius);
                let half = (turned - sphere_center) * 0.5;
                if let Some(instance) = model.instance() {
                    instance.set_transform(Transform::new(turned_orientation, half));
                    instance.update_joints();
                }
            }
        } else {
            model.set_orientation(base.orientation.get());
            model.update_instance();
        }
    }
    this.update_pane(this.window3_d_base().transform.get().translation, true);
}

pub fn ship_view_control_hit_test<This: ShipViewControl + ?Sized>(
    this: &This,
    mouse: Vector,
) -> bool {
    let mut screen = Vector::default();
    WindowManager::camera().point_to_screen(
        &mut screen.x,
        &mut screen.y,
        &mut screen.z,
        mouse * 1000.0,
    );
    let pane = this.ship_view_control_base().screen_pane.get();
    (pane.left as f32) < screen.x
        && pane.right as f32 > screen.x
        && (pane.top as f32) < screen.y
        && pane.bottom as f32 > screen.y
}

impl LinkTree<dyn Window3D> for ShipViewControlBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ShipViewControlBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        ship_view_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        ship_view_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        ship_view_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        ship_view_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        ship_view_control_update(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        ship_view_control_on_mouse_button(self, mouse_event)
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
        ship_view_control_draw(self)
    }
}

impl WindowControl for ShipViewControlBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl ShipViewControl for ShipViewControlBase {
    fn ship_view_control_base(&self) -> &ShipViewControlBase {
        self
    }
    fn ship_view_control_rc(&self) -> Rc<dyn ShipViewControl> {
        self.rc()
    }
}

impl IDataViewOwner for ShipViewControlBase {}
