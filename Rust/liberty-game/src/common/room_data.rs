use crate::common::AmbientScriptInfo;
use crate::common::AmbientScriptType;
use crate::common::ArchetypeNameValue;
use crate::common::BaseId;
use crate::common::CharacterPlacementInfo;
use crate::common::Csys;
use crate::common::FlashLightSetInfo;
use crate::common::HardpointSummary;
use crate::common::HotspotBehavior;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::OwnerVector;
use crate::common::PetalCategory;
use crate::common::PetalInterfaceDatabase;
use crate::common::RoomButtonInfo;
use crate::common::RoomCameraInfo;
use crate::common::RoomId;
use crate::common::RoomLightInfo;
use crate::common::RoomPropInfo;
use crate::common::SetpointInfo;
use crate::common::ShipPlacementInfo;
use crate::common::TextConversions;
use crate::common::ThornScripts;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::LightType;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_thorn::ThornCameraEntity;
use liberty_thorn::ThornCameraProperties;
use liberty_thorn::ThornEntityType;
use liberty_thorn::ThornLightEntity;
use liberty_thorn::ThornLightProperties;
use liberty_thorn::ThornSceneEntity;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ROOM_DATA_ROOM_INFO_FIELDS: Rc<IniFields<Rc<RoomData>>> = RoomData::initial_room_info_fields();
    static ROOM_DATA_HOTSPOT_BEHAVIORS: RefCell<Vec<Rc<ArchetypeNameValue<HotspotBehavior>>>> = RefCell::new(RoomData::initial_hotspot_behaviors());
    static ROOM_DATA_HOTSPOT_FIELDS: Rc<IniFields<Rc<RoomButtonInfo>>> = RoomData::initial_hotspot_fields();
    static ROOM_DATA_FLASH_LIGHT_SET_FIELDS: Rc<IniFields<Rc<FlashLightSetInfo>>> = RoomData::initial_flash_light_set_fields();
    static ROOM_DATA_FLASH_LIGHT_LINE_FIELDS: Rc<IniFields<Rc<FlashLightSetInfo>>> = RoomData::initial_flash_light_line_fields();
}

pub struct RoomData {
    pub this: Weak<Self>,
    pub base_id: Cell<BaseId>,
    pub room_id: Cell<RoomId>,
    pub loaded: Cell<bool>,
    pub nickname: RefCell<Option<String>>,
    pub ini_file: RefCell<Option<String>>,
    pub animation_scripts: RefCell<Vec<Option<String>>>,
    pub animation_loops: RefCell<Vec<bool>>,
    pub animation_script_count: Cell<i32>,
    pub goodscart_script: RefCell<Option<String>>,
    pub goodscart_priority: Cell<u32>,
    pub music: Cell<IdString>,
    pub ambient_sound: Cell<IdString>,
    pub music_looped: Cell<bool>,
    pub ambient_sound_looped: Cell<bool>,
    pub ambient_color: Cell<Vector>,
    pub has_shadow_source: Cell<bool>,
    pub has_glare_source: Cell<bool>,
    pub glare_source_directional: Cell<bool>,
    pub glare_source_position: Cell<Vector>,
    pub glare_source_direction: Cell<Vector>,
    pub cameras: Rc<OwnerVector<RoomCameraInfo>>,
    pub lights: Rc<OwnerVector<RoomLightInfo>>,
    pub props: Rc<OwnerVector<RoomPropInfo>>,
    pub setpoints: Rc<OwnerVector<SetpointInfo>>,
    pub placements: Rc<OwnerVector<CharacterPlacementInfo>>,
    pub ship_placements: Rc<OwnerVector<ShipPlacementInfo>>,
    pub hotspots: Rc<OwnerVector<RoomButtonInfo>>,
    pub flashlight_sets: Rc<OwnerVector<FlashLightSetInfo>>,
    pub ambient_scripts: Rc<OwnerVector<AmbientScriptInfo>>,
    pub camera_name: RefCell<Option<String>>,
    pub camera: Rc<RoomCameraInfo>,
}

fn add_animation(room: &Rc<RoomData>, ini: &mut IniReader) {
    let count = room.animation_script_count.get();
    if count < RoomData::MAX_ANIMATION_SCRIPTS {
        room.animation_scripts.borrow_mut()[count as usize] = Some(ini.value());
        room.animation_loops.borrow_mut()[count as usize] = ini.is_value("animation");
        room.animation_script_count.set(count + 1);
    } else {
        Log::warning(&format!("more than 32 animations in {}", ini.file_name()));
    }
}

impl RoomData {
    pub const MAX_ANIMATION_SCRIPTS: i32 = 32;
    fn initial_room_info_fields() -> Rc<IniFields<Rc<RoomData>>> {
        type Room = Rc<RoomData>;
        IniFields::new()
            .with("set_script", |room: &Room, ini| {
                room.read_set_script(Some(&ini.value()))
            })
            .with("mesh", |_room: &Room, ini| {
                Log::warning(&format!(
                    "mesh is obsolete in {}, use the setscript to specify the room mesh",
                    ini.file_name()
                ))
            })
            .with("animation", add_animation)
            .with("animation_oneshot", add_animation)
            .with("background_script", |_room: &Room, ini| {
                Log::warning(&format!(
                    "background_script is obsolete in {}, use scene",
                    ini.file_name()
                ))
            })
            .with("background_script_oneshot", |_room: &Room, ini| {
                Log::warning(&format!(
                    "background_script_oneshot is obsolete in {}, use scene",
                    ini.file_name()
                ))
            })
            .with("mission_vendor_type", |_room: &Room, ini| {
                Log::warning(&format!(
                    "mission_vendor_type is obsolete in {}",
                    ini.file_name()
                ))
            })
            .with("goodscart_script", |room: &Room, ini| {
                *room.goodscart_script.borrow_mut() = Some(ini.value());
                room.goodscart_priority.set(0);
                if !ini.is_empty(1) {
                    let priority_name = ini.get_string(1);
                    room.goodscart_priority
                        .set(NicknameId::create(Some(&priority_name)));
                }
            })
            .with("goodscart_script_fighter", |_room: &Room, ini| {
                Log::warning(&format!(
                    "goodscart_script_fighter is obsolete in {}, use goodscart_script",
                    ini.file_name()
                ))
            })
            .with("goodscart_script_elite", |_room: &Room, ini| {
                Log::warning(&format!(
                    "goodscart_script_elite is obsolete in {}, use goodscart_script",
                    ini.file_name()
                ))
            })
            .with("goodscart_script_freighter", |_room: &Room, ini| {
                Log::warning(&format!(
                    "goodscart_script_freighter is obsolete in {}, use goodscart_script",
                    ini.file_name()
                ))
            })
            .with("news_material", |_room: &Room, ini| {
                Log::error(&format!("news_material is obsolete in {}", ini.file_name()))
            })
            .with("is_outside", |_room: &Room, ini| {
                Log::warning(&format!("is_outside is obsolete in {}", ini.file_name()))
            })
            .with("scene", |room: &Room, ini| room.read_ambient_script(ini))
    }
    fn room_info_fields() -> Rc<IniFields<Rc<RoomData>>> {
        ROOM_DATA_ROOM_INFO_FIELDS.with(Clone::clone)
    }
    fn initial_hotspot_behaviors() -> Vec<Rc<ArchetypeNameValue<HotspotBehavior>>> {
        [
            ("ExitDoor", HotspotBehavior::ExitDoor),
            ("NewsVendor", HotspotBehavior::NewsVendor),
            ("MissionVendor", HotspotBehavior::MissionVendor),
            ("Launch", HotspotBehavior::Launch),
            ("StartDealer", HotspotBehavior::StartDealer),
            ("StartShipDealer", HotspotBehavior::StartShipDealer),
            ("FrontDesk", HotspotBehavior::FrontDesk),
            ("StartEquipDealer", HotspotBehavior::StartEquipDealer),
            ("MoveRight", HotspotBehavior::MoveRight),
            ("MoveLeft", HotspotBehavior::MoveLeft),
            ("VirtualRoom", HotspotBehavior::VirtualRoom),
            ("Repair", HotspotBehavior::Repair),
        ]
        .into_iter()
        .map(|(name, value)| ArchetypeNameValue::new_value(Some(name), value))
        .collect()
    }
    fn with_hotspot_behaviors<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<HotspotBehavior>>>>) -> R,
    ) -> R {
        ROOM_DATA_HOTSPOT_BEHAVIORS.with(f)
    }
    fn initial_hotspot_fields() -> Rc<IniFields<Rc<RoomButtonInfo>>> {
        type Hotspot = Rc<RoomButtonInfo>;
        IniFields::new()
            .with("name", |hotspot: &Hotspot, ini| {
                *hotspot.name.borrow_mut() = Some(ini.value())
            })
            .with("behavior", |hotspot: &Hotspot, ini| {
                let behaviors =
                    RoomData::with_hotspot_behaviors(|behaviors| behaviors.borrow().clone());
                hotspot.behavior.set(TextConversions::select_option(
                    &ini.value(),
                    &behaviors,
                    &HotspotBehavior::None,
                ));
            })
            .with("zoom_in", |_hotspot: &Hotspot, ini| {
                Log::error(&format!(
                    "zoom_in is obsolete in ini file {}",
                    ini.file_name()
                ))
            })
            .with("zoom_out", |_hotspot: &Hotspot, ini| {
                Log::error(&format!(
                    "zoom_out is obsolete in ini file {}",
                    ini.file_name()
                ))
            })
            .with("room_switch", |hotspot: &Hotspot, ini| {
                *hotspot.room_switch.borrow_mut() = Some(ini.value())
            })
            .with("virtual_room", |hotspot: &Hotspot, ini| {
                *hotspot.virtual_room.borrow_mut() = Some(ini.value())
            })
            .with("set_virtual_room", |hotspot: &Hotspot, ini| {
                *hotspot.set_virtual_room.borrow_mut() = Some(ini.value())
            })
            .with("state_read", |hotspot: &Hotspot, ini| {
                hotspot.state_read.set(
                    hotspot.state_read.get()
                        | FloatConversion::float_to_int(ini.get_float(0)) as u32,
                )
            })
    }
    fn hotspot_fields() -> Rc<IniFields<Rc<RoomButtonInfo>>> {
        ROOM_DATA_HOTSPOT_FIELDS.with(Clone::clone)
    }
    fn initial_flash_light_set_fields() -> Rc<IniFields<Rc<FlashLightSetInfo>>> {
        type Set = Rc<FlashLightSetInfo>;
        IniFields::new()
            .with("color", |set: &Set, ini| set.color.set(ini.get_vector()))
            .with("icolor", |set: &Set, ini| {
                set.color.set(ini.get_vector() / 255.0)
            })
            .with("scale", |set: &Set, ini| set.scale.set(ini.get_float(0)))
            .with("gap", |set: &Set, ini| set.gap.set(ini.get_float(0)))
            .with("blink", |set: &Set, ini| set.blink.set(ini.get_float(0)))
            .with("endpause", |set: &Set, ini| {
                set.end_pause.set(ini.get_float(0))
            })
            .with("hardpoint", |set: &Set, ini| {
                set.hardpoints.borrow_mut()[set.point_count.get() as usize] = Some(ini.value());
                set.point_count.set(set.point_count.get() + 1);
            })
            .with("setpoint", |set: &Set, ini| {
                set.setpoints.borrow_mut()[set.point_count.get() as usize] = Some(ini.value());
                set.point_count.set(set.point_count.get() + 1);
            })
    }
    fn flash_light_set_fields() -> Rc<IniFields<Rc<FlashLightSetInfo>>> {
        ROOM_DATA_FLASH_LIGHT_SET_FIELDS.with(Clone::clone)
    }
    fn initial_flash_light_line_fields() -> Rc<IniFields<Rc<FlashLightSetInfo>>> {
        IniFields::new_inherited(&Self::flash_light_set_fields()).with(
            "numlights",
            |set: &Rc<FlashLightSetInfo>, ini| {
                set.line_lights
                    .set(FloatConversion::float_to_int(ini.get_float(0)))
            },
        )
    }
    fn flash_light_line_fields() -> Rc<IniFields<Rc<FlashLightSetInfo>>> {
        ROOM_DATA_FLASH_LIGHT_LINE_FIELDS.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        let room = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_id: Cell::new(BaseId::default()),
            room_id: Cell::new(RoomId::default()),
            loaded: Cell::new(false),
            nickname: RefCell::new(None),
            ini_file: RefCell::new(None),
            animation_scripts: RefCell::new(vec![None; Self::MAX_ANIMATION_SCRIPTS as usize]),
            animation_loops: RefCell::new(vec![false; Self::MAX_ANIMATION_SCRIPTS as usize]),
            animation_script_count: Cell::new(0),
            goodscart_script: RefCell::new(None),
            goodscart_priority: Cell::new(0),
            music: Cell::new(IdString::default()),
            ambient_sound: Cell::new(IdString::default()),
            music_looped: Cell::new(false),
            ambient_sound_looped: Cell::new(false),
            ambient_color: Cell::new(Vector::default()),
            has_shadow_source: Cell::new(false),
            has_glare_source: Cell::new(false),
            glare_source_directional: Cell::new(false),
            glare_source_position: Cell::new(Vector::default()),
            glare_source_direction: Cell::new(Vector::default()),
            cameras: OwnerVector::new(),
            lights: OwnerVector::new(),
            props: OwnerVector::new(),
            setpoints: OwnerVector::new(),
            placements: OwnerVector::new(),
            ship_placements: OwnerVector::new(),
            hotspots: OwnerVector::new(),
            flashlight_sets: OwnerVector::new(),
            ambient_scripts: OwnerVector::new(),
            camera_name: RefCell::new(None),
            camera: RoomCameraInfo::new(),
        });
        room.clear();
        room
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_camera_info(&self) -> Rc<RoomCameraInfo> {
        self.camera.clone()
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear(&self) {
        self.base_id.set(BaseId::none());
        self.room_id.set(RoomId::none());
        *self.nickname.borrow_mut() = None;
        *self.ini_file.borrow_mut() = None;
        self.loaded.set(false);
        for script_index in 0..Self::MAX_ANIMATION_SCRIPTS as usize {
            self.animation_scripts.borrow_mut()[script_index] = None;
            self.animation_loops.borrow_mut()[script_index] = false;
        }
        self.animation_script_count.set(0);
        *self.goodscart_script.borrow_mut() = None;
        self.goodscart_priority.set(0);
        let mut music = self.music.get();
        music.clear();
        self.music.set(music);
        self.music_looped.set(true);
        let mut ambient_sound = self.ambient_sound.get();
        ambient_sound.clear();
        self.ambient_sound.set(ambient_sound);
        self.ambient_color.set(Vector::new(1.0, 1.0, 1.0));
        self.glare_source_position.set(Vector::new(0.0, 0.0, 0.0));
        self.glare_source_direction.set(Vector::new(0.0, 1.0, 0.0));
        self.ambient_sound_looped.set(true);
        self.has_shadow_source.set(false);
        self.has_glare_source.set(false);
        self.glare_source_directional.set(true);
        *self.camera_name.borrow_mut() = None;
        self.camera.clear();
        self.cameras.clear();
        self.lights.clear();
        self.props.clear();
        self.setpoints.clear();
        self.placements.clear();
        self.ship_placements.clear();
        self.hotspots.clear();
        self.flashlight_sets.clear();
        self.ambient_scripts.clear();
    }
    pub fn destroy(&self) {
        *self.nickname.borrow_mut() = None;
        *self.ini_file.borrow_mut() = None;
        for script_index in 0..self.animation_script_count.get().max(0) as usize {
            self.animation_scripts.borrow_mut()[script_index] = None;
        }
        *self.goodscart_script.borrow_mut() = None;
        let mut music = self.music.get();
        music.clear();
        self.music.set(music);
        let mut ambient_sound = self.ambient_sound.get();
        ambient_sound.clear();
        self.ambient_sound.set(ambient_sound);
        *self.camera_name.borrow_mut() = None;
        self.camera.clear();
        self.cameras.destroy();
        self.lights.destroy();
        self.props.destroy();
        self.setpoints.destroy();
        self.placements.destroy();
        self.ship_placements.destroy();
        self.hotspots.destroy();
        self.flashlight_sets.destroy();
        self.ambient_scripts.destroy();
        self.clear();
    }
    pub fn initialize(
        &self,
        base_id: BaseId,
        room_id: RoomId,
        nickname: Option<String>,
        ini_file: Option<String>,
    ) {
        self.base_id.set(base_id);
        self.room_id.set(room_id);
        *self.nickname.borrow_mut() = nickname;
        *self.ini_file.borrow_mut() = ini_file;
        self.loaded.set(false);
    }
    pub fn load(&self) {
        if !self.loaded.get() {
            let file = self.ini_file.borrow().clone();
            self.read_from_ini(file.as_deref());
        }
        self.loaded.set(true);
    }
    pub fn fixup(&self, instance: Option<&Rc<EngineInstance>>) {
        self.setup_camera();

        let summary = HardpointSummary::new();
        if instance.is_some() {
            summary.analyze_instance(instance);
        }
        self.fixup_flash_light_list(&summary);
        summary.destroy();
        summary.delete();
    }
    pub fn unfixup(&self) {
        self.unsetup_camera();
        self.unfixup_flash_light_list();
    }
    fn read_set_script(&self, script: Option<&str>) {
        let Some(engine) = ThornScripts::load(script) else {
            return;
        };
        for entity in engine.entities() {
            let entity_base = entity.base();
            let csys = Csys::new();
            csys.initialize(entity_base.position.get(), entity_base.orientation.get());
            let name = entity_base.label.borrow().clone();

            let entity_type = entity_base.entity_type.get();
            if entity_type == ThornEntityType::Compound {
                let fog = entity_base.user_string("nofog").is_none();
                let hardpoint = entity_base.user_string("hardpoint").is_some();
                let Some(category_name) = entity_base.user_string("category") else {
                    Log::error(&format!(
                        "Entity {} in hardpoint script {} does not have a category.\nIt might be incorrectly marked as a reference.",
                        name.as_deref().unwrap_or(""),
                        script.unwrap_or("")
                    ));
                    continue;
                };

                let category = PetalInterfaceDatabase::get_category(Some(&category_name));
                let loadout = entity_base.user_string("loadout").unwrap_or_default();
                let mut priority = 0;
                if let Some(priority_name) = entity_base.user_string("priority") {
                    priority = NicknameId::create(Some(&priority_name));
                }
                let running_lights = entity_base.user_string("running_lights").is_some();
                let template_name = entity_base.template_name.borrow().clone();
                let prop = self.props.add();
                *prop.template_name.borrow_mut() = template_name;
                *prop.name.borrow_mut() = name;
                prop.category.set(category);
                prop.csys.copy_from(&csys);
                prop.lit_ambient.set(entity_base.lit_ambient.get());
                prop.lit_dynamic.set(entity_base.lit_dynamic.get());
                prop.fog.set(fog);
                prop.hardpoint
                    .set(hardpoint || category == PetalCategory::Room);
                prop.light_group.set(entity_base.light_group.get());
                prop.sort_group.set(entity_base.sort_group.get());
                prop.render_type.set(ThornScripts::get_render_type(&entity));
                *prop.loadout.borrow_mut() = Some(loadout);
                prop.priority.set(priority);
                prop.running_lights.set(running_lights);
            } else if entity_type == ThornEntityType::Camera {
                let properties = entity
                    .downcast_rc::<ThornCameraEntity>()
                    .unwrap_or_else(|| panic!("Specified cast is not valid."))
                    .properties
                    .get();
                self.add_set_script_camera(&csys, name.as_deref(), properties);
                self.add_set_script_setpoint(&csys, ThornScripts::require_label(&entity));
            } else if entity_type == ThornEntityType::Light {
                let properties = entity
                    .downcast_rc::<ThornLightEntity>()
                    .unwrap_or_else(|| panic!("Specified cast is not valid."))
                    .properties
                    .get();
                let label = name.clone();
                if label
                    .as_deref()
                    .is_some_and(|label| eq_ignore_case(label, "LtShadowSource"))
                {
                    self.has_shadow_source.set(true);
                } else if label
                    .as_deref()
                    .is_some_and(|label| eq_ignore_case(label, "LtGlareSource"))
                {
                    self.has_glare_source.set(true);
                    if properties.d3d_light.r#type == LightType::Directional {
                        let mut direction = csys.orientation.get() * properties.direction;
                        let scale = 1.0
                            / ((direction.x * direction.x
                                + (direction.y * direction.y + direction.z * direction.z))
                                as f64)
                                .sqrt() as f32;
                        direction.x *= scale;
                        direction.y *= scale;
                        direction.z *= scale;
                        self.glare_source_directional.set(true);
                        self.glare_source_direction.set(direction);
                    } else {
                        self.glare_source_directional.set(false);
                        self.glare_source_position.set(csys.position.get());
                    }
                } else if properties.is_on {
                    self.add_set_script_light(&csys, properties, entity_base.light_group.get());
                }
            } else if entity_type == ThornEntityType::Marker {
                self.add_set_script_setpoint(&csys, ThornScripts::require_label(&entity));
            } else if entity_type == ThornEntityType::Scene {
                let ambient = entity
                    .downcast_rc::<ThornSceneEntity>()
                    .unwrap_or_else(|| panic!("Specified cast is not valid."))
                    .properties
                    .get()
                    .ambient;
                let mut color = self.ambient_color.get();
                color.x = (ambient.r as f64 * (1.0 / 255.0)) as f32;
                color.y = (ambient.g as f64 * (1.0 / 255.0)) as f32;
                color.z = (ambient.b as f64 * (1.0 / 255.0)) as f32;
                self.ambient_color.set(color);
            }
        }

        let mut setpoint_index = 0;
        while setpoint_index < self.setpoints.count() {
            let setpoint = self.setpoints.get(setpoint_index);
            if setpoint.properties.valid.get() {
                let place = self.placements.add();
                *place.name.borrow_mut() = setpoint.name.borrow().clone();
                place.csys.copy_from(&setpoint.csys);
                place.occupancy.set(setpoint.properties.occupancy.get());
                place.posture.set(setpoint.properties.posture.get());
            }
            setpoint_index += 1;
        }
    }
    fn read_ambient_script(&self, ini: &mut IniReader) {
        let mut values = vec![String::new(); 4];
        let mut count: i32 = 0;
        while count < 4 && !ini.is_empty(count as u32) {
            values[count as usize] = ini.get_string(count as u32);
            count += 1;
        }

        let first = if count >= 1 && eq_ignore_case(&values[0], "all") {
            1
        } else {
            0
        };
        count -= first;
        if count != 2 && count != 3 {
            Log::error(&format!(
                "Invalid scene = specification in [Room] block in file {}\nExpecting: scene = ambient|traffic|once, script.thn, [priority]",
                ini.file_name()
            ));
            return;
        }

        let first = first as usize;
        let kind = values[first].clone();
        let script = values[first + 1].clone();
        let priority_name = if count == 3 {
            Some(values[first + 2].clone())
        } else {
            None
        };

        let r#type = if eq_ignore_case(&kind, "ambient") {
            AmbientScriptType::Ambient
        } else if eq_ignore_case(&kind, "traffic") {
            Log::warning(&format!(
                "traffic ambient is obsolete in room .ini {}",
                ini.file_name()
            ));
            AmbientScriptType::Traffic
        } else if eq_ignore_case(&kind, "once") {
            AmbientScriptType::OneShot
        } else {
            Log::error(&format!(
                "Invalid scene = specification in [Room] block in file {}\nExpecting: scene = ambient|traffic|once, script.thn",
                ini.file_name()
            ));
            return;
        };

        let mut priority = 0;
        if let Some(priority_name) = priority_name {
            priority = NicknameId::create(Some(&priority_name));
        }

        let ambient = self.ambient_scripts.add();
        ambient.r#type.set(r#type);
        *ambient.name.borrow_mut() = Some(script);
        ambient.priority.set(priority);
    }
    fn read_room_info_block(&self, ini: &mut IniReader) {
        let room = self.rc();
        let fields = Self::room_info_fields();
        while ini.read_value() {
            fields.read(ini, &room);
        }
    }
    fn read_sound_block(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("music") {
                let mut music = self.music.get();
                music.copy_from(Some(&ini.get_string(0)));
                self.music.set(music);
                self.music_looped
                    .set(ini.is_empty(1) || !eq_ignore_case(&ini.get_string(1), "oneshot"));
            } else if ini.is_value("ambient") {
                let mut ambient_sound = self.ambient_sound.get();
                ambient_sound.copy_from(Some(&ini.get_string(0)));
                self.ambient_sound.set(ambient_sound);
                self.ambient_sound_looped
                    .set(ini.is_empty(1) || !eq_ignore_case(&ini.get_string(1), "oneshot"));
            }
        }
    }
    fn add_set_script_light(
        &self,
        csys: &Rc<Csys>,
        properties: ThornLightProperties,
        light_group: u8,
    ) {
        let light = self.lights.add();
        light.csys.copy_from(csys);
        light.direction.set(properties.direction);
        light.d3d_light.set(properties.d3d_light);
        light.light_group.set(light_group);
    }
    fn add_set_script_camera(
        &self,
        csys: &Rc<Csys>,
        name: Option<&str>,
        properties: ThornCameraProperties,
    ) {
        let camera = self.cameras.add();
        *camera.name.borrow_mut() = name.unwrap_or("").to_string();
        camera.csys.copy_from(csys);
        camera.fov.set(properties.horizontal_fov);
        camera.near_plane.set(properties.near_plane);
        camera.far_plane.set(properties.far_plane);
    }
    fn add_set_script_setpoint(&self, csys: &Rc<Csys>, name: String) {
        let setpoint = self.setpoints.add();
        *setpoint.name.borrow_mut() = Some(name.clone());
        setpoint.csys.copy_from(csys);
        setpoint.properties.extract_from_name(&name);
    }
    fn read_camera_block(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("name") {
                *self.camera_name.borrow_mut() = Some(ini.value());
            } else if ini.is_value("index") {
                Log::warning(&format!(
                    "index is obsolete in {}, use a camera name",
                    ini.file_name()
                ));
            } else if ini.is_value("near_plane") {
                Log::warning(&format!(
                    "near_plane is obsolete in {}, use a camera name",
                    ini.file_name()
                ));
            } else if ini.is_value("far_plane") {
                Log::warning(&format!(
                    "far_plane is obsolete in {}, use a camera name",
                    ini.file_name()
                ));
            }
        }
    }
    fn set_debug_camera(&self, position: Vector, i: Vector, j: Vector, k: Vector) {
        self.camera.csys.position.set(position);
        let mut orientation = Matrix3::default();
        orientation.set_i(i);
        orientation.set_j(j);
        orientation.set_k(k);
        self.camera.csys.orientation.set(orientation);
    }
    fn setup_camera(&self) {
        self.camera.clear();
        let Some(camera_name) = self.camera_name.borrow().clone() else {
            return;
        };

        if eq_ignore_case(&camera_name, "debug_detailtest") {
            self.set_debug_camera(
                Vector::new(-1.002, 1.418, 2.807),
                Vector::new(0.985, -0.0013, -0.1724),
                Vector::new(-0.0308, 0.9826, -0.1828),
                Vector::new(0.1696, 0.1853, 0.9679),
            );
        } else if eq_ignore_case(&camera_name, "debug_straight_up") {
            self.set_debug_camera(
                Vector::new(0.0, 0.0, 0.0),
                Vector::new(1.0, 0.0, 0.0),
                Vector::new(0.0, 0.0, 1.0),
                Vector::new(0.0, -1.0, 0.0),
            );
        } else if eq_ignore_case(&camera_name, "debug_anim") {
            self.set_debug_camera(
                Vector::new(-2.816, 1.19, 4.999),
                Vector::new(0.040315, -0.10296, -0.99387),
                Vector::new(-0.17504, 0.97857, -0.10848),
                Vector::new(0.98374, 0.17834, 0.021429),
            );
        } else {
            let mut camera_index = 0;
            while camera_index < self.cameras.count() {
                let camera = self.cameras.get(camera_index);
                if eq_ignore_case(&camera_name, &camera.name.borrow()) {
                    self.camera.copy_from(&camera);
                    break;
                }
                camera_index += 1;
            }
        }
    }
    fn unsetup_camera(&self) {
        self.camera.clear();
    }
    pub fn find_camera(
        &self,
        name: Option<&str>,
        script: Option<&str>,
    ) -> Option<Rc<RoomCameraInfo>> {
        let mut found: Option<Rc<RoomCameraInfo>> = None;
        let mut camera_index = 0;
        while camera_index < self.cameras.count() {
            let camera = self.cameras.get(camera_index);
            if name.is_some_and(|name| eq_ignore_case(name, &camera.name.borrow())) {
                found = Some(camera);
            }
            camera_index += 1;
        }
        if found.is_none() {
            Log::warning(&format!(
                "script {} calls for camera {} which does not exist in room .ini = {}",
                script.unwrap_or(""),
                name.unwrap_or(""),
                self.ini_file.borrow().as_deref().unwrap_or("")
            ));
        }
        found
    }
    pub fn find_camera_generic(
        &self,
        name: &str,
        script: Option<&str>,
    ) -> Option<Rc<RoomCameraInfo>> {
        let mut generic = String::new();
        Self::make_setpoint_name_generic(name, &mut generic);

        let mut found: Option<Rc<RoomCameraInfo>> = None;
        let mut camera_index = 0;
        while camera_index < self.cameras.count() {
            let camera = self.cameras.get(camera_index);
            let mut camera_generic = String::new();
            Self::make_setpoint_name_generic(&camera.name.borrow(), &mut camera_generic);
            if eq_ignore_case(&generic, &camera_generic) {
                found = Some(camera);
            }
            camera_index += 1;
        }
        if found.is_none() {
            Log::error(&format!(
                "script {} calls for a camera name matching */{generic}/*, but none exist in room .ini = {}",
                script.unwrap_or(""),
                self.ini_file.borrow().as_deref().unwrap_or("")
            ));
        }
        found
    }
    pub fn find_setpoint(
        &self,
        name: Option<&str>,
        script: Option<&str>,
    ) -> Option<Rc<SetpointInfo>> {
        let mut found: Option<Rc<SetpointInfo>> = None;
        let mut setpoint_index = 0;
        while setpoint_index < self.setpoints.count() {
            let setpoint = self.setpoints.get(setpoint_index);
            let matches = match (name, setpoint.name.borrow().as_deref()) {
                (Some(name), Some(setpoint_name)) => eq_ignore_case(name, setpoint_name),
                (None, None) => true,
                _ => false,
            };
            if matches {
                found = Some(setpoint);
            }
            setpoint_index += 1;
        }
        if found.is_none() {
            Log::error(&format!(
                "script {} calls for setpoint {} which does not exist in room .ini = {}",
                script.unwrap_or(""),
                name.unwrap_or(""),
                self.ini_file.borrow().as_deref().unwrap_or("")
            ));
        }
        found
    }
    pub fn find_setpoint_generic(
        &self,
        name: &str,
        script: Option<&str>,
    ) -> Option<Rc<SetpointInfo>> {
        let mut generic = String::new();
        Self::make_setpoint_name_generic(name, &mut generic);

        let mut found: Option<Rc<SetpointInfo>> = None;
        let mut setpoint_index = 0;
        while setpoint_index < self.setpoints.count() {
            let setpoint = self.setpoints.get(setpoint_index);
            let mut setpoint_generic = String::new();
            let setpoint_name = setpoint
                .name
                .borrow()
                .clone()
                .expect("The setpoint has no name.");
            Self::make_setpoint_name_generic(&setpoint_name, &mut setpoint_generic);
            if eq_ignore_case(&generic, &setpoint_generic) {
                found = Some(setpoint);
            }
            setpoint_index += 1;
        }
        if found.is_none() {
            Log::error(&format!(
                "script {} calls for setpoint {name} which does not exist in room .ini = {}",
                script.unwrap_or(""),
                self.ini_file.borrow().as_deref().unwrap_or("")
            ));
        }
        found
    }
    fn find_character_placement(&self, name: Option<&str>) -> Option<Rc<CharacterPlacementInfo>> {
        let mut found: Option<Rc<CharacterPlacementInfo>> = None;
        let mut placement_index = 0;
        while placement_index < self.placements.count() {
            let placement = self.placements.get(placement_index);
            let matches = match (name, placement.name.borrow().as_deref()) {
                (Some(name), Some(placement_name)) => eq_ignore_case(name, placement_name),
                (None, None) => true,
                _ => false,
            };
            if matches {
                found = Some(placement);
            }
            placement_index += 1;
        }
        found
    }
    fn apply_setpoint(
        &self,
        name: Option<&str>,
        setpoint_name: &mut Option<String>,
        csys: &Rc<Csys>,
        script: Option<&str>,
    ) {
        let Some(setpoint) = self.find_setpoint(name, script) else {
            return;
        };
        if setpoint_name.is_none() {
            *setpoint_name = setpoint.name.borrow().clone();
        }
        csys.copy_from(&setpoint.csys);
    }
    fn make_setpoint_name_generic(name: &str, generic: &mut String) {
        if let Some(first) = name.find('/') {
            *generic = name[first + 1..].to_string();
            if let Some(last) = generic.rfind('/') {
                generic.truncate(last);
                return;
            }
        }
        *generic = String::new();
    }
    fn read_character_placement_block(&self, ini: &mut IniReader) {
        let mut name: Option<String> = None;
        let mut start_script: Option<String> = None;
        while ini.read_value() {
            if ini.is_value("name") {
                name = Some(ini.value());
            } else if ini.is_value("start_script") {
                start_script = Some(ini.value());
            } else if ini.is_value("zoom_in") {
                Log::error(&format!("zoom_in in file {} is obsolete", ini.file_name()));
            } else if ini.is_value("zoom_out") {
                Log::error(&format!("zoom_out in file {} is obsolete", ini.file_name()));
            }
        }

        let Some(name) = name else {
            Log::error(&format!(
                "[CharacterPlacement] in file {} did not supply name",
                ini.file_name()
            ));
            return;
        };

        match self.find_character_placement(Some(&name)) {
            Some(place) => *place.start_script.borrow_mut() = start_script,
            None => Log::error(&format!(
                "[CharacterPlacement] in file {} refers to setpoint {name} which does not exist",
                ini.file_name()
            )),
        }
    }
    fn read_player_ship_placement_block(&self, ini: &mut IniReader) {
        let place = self.ship_placements.add();
        place.player.set(true);
        place.for_sale.set(false);
        while ini.read_value() {
            if ini.is_value("name") {
                let mut setpoint_name = place.setpoint_name.borrow().clone();
                let file_name = ini.file_name().to_string();
                self.apply_setpoint(
                    Some(&ini.value()),
                    &mut setpoint_name,
                    &place.csys,
                    Some(&file_name),
                );
                *place.setpoint_name.borrow_mut() = setpoint_name;
            } else if ini.is_value("landing_script") {
                *place.landing_script.borrow_mut() = Some(ini.value());
            } else if ini.is_value("launching_script") {
                *place.launching_script.borrow_mut() = Some(ini.value());
            }
        }
    }
    fn read_for_sale_ship_placement_block(&self, ini: &mut IniReader) {
        let place = self.ship_placements.add();
        place.player.set(false);
        place.for_sale.set(true);
        while ini.read_value() {
            if ini.is_value("name") {
                let mut setpoint_name = place.setpoint_name.borrow().clone();
                let file_name = ini.file_name().to_string();
                self.apply_setpoint(
                    Some(&ini.value()),
                    &mut setpoint_name,
                    &place.csys,
                    Some(&file_name),
                );
                *place.setpoint_name.borrow_mut() = setpoint_name;
            }
        }
    }
    fn read_hotspot_block(&self, ini: &mut IniReader) {
        let hotspot = self.hotspots.add();
        let fields = Self::hotspot_fields();
        while ini.read_value() {
            if ini.is_value("state_transition") {
                let value = ini.value();
                let mut transitions = hotspot.state_transitions.borrow_mut();
                for transition in transitions.iter_mut() {
                    if transition.is_none() {
                        *transition = Some(value);
                        break;
                    }
                }
            } else {
                fields.read(ini, &hotspot);
            }
        }
    }
    fn read_flash_light_set_block(&self, ini: &mut IniReader) {
        let set = self.flashlight_sets.add();
        set.kind.set(FlashLightSetInfo::AT_POINTS);
        let fields = Self::flash_light_set_fields();
        while ini.read_value() {
            if (ini.is_value("hardpoint") || ini.is_value("setpoint"))
                && set.point_count.get() == FlashLightSetInfo::MAX_POINTS
            {
                Log::warning(&format!(
                    "more than 64 points in a [FlashlightSet] in {}",
                    ini.file_name()
                ));
            } else {
                fields.read(ini, &set);
            }
        }
    }
    fn read_flash_light_line_block(&self, ini: &mut IniReader) {
        let set = self.flashlight_sets.add();
        set.kind.set(FlashLightSetInfo::ALONG_LINE);
        let fields = Self::flash_light_line_fields();
        while ini.read_value() {
            if (ini.is_value("hardpoint") || ini.is_value("setpoint"))
                && set.point_count.get() == FlashLightSetInfo::MAX_POINTS
            {
                Log::warning(&format!(
                    "more than 64 points in a [FlashlightLine] in {}",
                    ini.file_name()
                ));
            } else {
                fields.read(ini, &set);
            }
        }

        if set.point_count.get() < 2 || set.line_lights.get() < 2 {
            Log::warning(&format!(
                "a [FlashlightLine] in {} needs two points and numlights of 2 or more",
                ini.file_name()
            ));
            set.line_lights.set(0);
        } else if set.line_lights.get() > FlashLightSetInfo::MAX_LINE_LIGHTS {
            Log::warning(&format!(
                "more than 64 lights in a [FlashlightLine] in {}",
                ini.file_name()
            ));
            set.line_lights.set(FlashLightSetInfo::MAX_LINE_LIGHTS);
        }
    }
    fn fixup_flash_light_list(&self, summary: &Rc<HardpointSummary>) {
        let room = self.rc();
        let mut set_index = 0;
        while set_index < self.flashlight_sets.count() {
            self.flashlight_sets.get(set_index).fixup(summary, &room);
            set_index += 1;
        }
    }
    fn unfixup_flash_light_list(&self) {
        let mut set_index = 0;
        while set_index < self.flashlight_sets.count() {
            self.flashlight_sets.get(set_index).unfixup();
            set_index += 1;
        }
    }
    fn read_from_ini(&self, file: Option<&str>) {
        let path = DataFolder::path(file.unwrap_or(""));

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if ini.is_header("Room") || ini.is_header("Room_Info") {
                self.read_room_info_block(&mut ini);
            } else if ini.is_header("Cloud") {
                Log::warning(&format!("[Cloud] is obsolete in {path}"));
            } else if ini.is_header("Room_Sound") || ini.is_header("Sound") {
                self.read_sound_block(&mut ini);
            } else if ini.is_header("Fog") {
                Log::warning(&format!(
                    "[Fog] is obsolete in {path}, fog settings should be in scripts"
                ));
            } else if ini.is_header("Camera") {
                self.read_camera_block(&mut ini);
            } else if ini.is_header("CharacterPlacement") {
                self.read_character_placement_block(&mut ini);
            } else if ini.is_header("GoodsCartPlacement") {
                Log::warning(&format!("[GoodsCartPlacement] is obsolete in {path}"));
            } else if ini.is_header("RepairRobotPlacement") {
                Log::warning(&format!("[RepairRobotPlacement] is obsolete in {path}"));
            } else if ini.is_header("GoodsPilePlacement") {
                Log::warning(&format!("[GoodsPilePlacement] is obsolete in {path}"));
            } else if ini.is_header("ShipPlacement") {
                Log::warning("[ShipPlacement] is obsolete");
            } else if ini.is_header("PlayerShipPlacement") {
                self.read_player_ship_placement_block(&mut ini);
            } else if ini.is_header("ForSaleShipPlacement") {
                self.read_for_sale_ship_placement_block(&mut ini);
            } else if ini.is_header("MonitorPlacement") {
                Log::warning("[MonitorPlacement] is obsolete");
            } else if ini.is_header("Effect") {
                Log::warning("[Effect] is obsolete");
            } else if ini.is_header("AvailableShip") {
                Log::warning("[AvailableShip] is obsolete");
            } else if ini.is_header("Hotspot") {
                self.read_hotspot_block(&mut ini);
            } else if ini.is_header("FlashlightSet") {
                self.read_flash_light_set_block(&mut ini);
            } else if ini.is_header("FlashlightLine") {
                self.read_flash_light_line_block(&mut ini);
            } else if ini.is_header("Billboard") {
                Log::warning("[Billboard] is obsolete");
            } else if ini.is_header("Light") {
                Log::warning("[Light] is obsolete");
            } else if ini.is_header("Lighting") {
                Log::warning("[Lighting] is obsolete");
            }
        }
        ini.close();
    }
}
