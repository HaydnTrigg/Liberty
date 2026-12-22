use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use crate::bases::BaseCamera;
use crate::bases::BaseSupport;
use crate::bases::CharacterObject;
use crate::bases::CharacterPlacements;
use crate::bases::CharacterVendor;
use crate::bases::ExitDoorButtonBase;
use crate::bases::HotspotMouse;
use crate::bases::LaunchButton;
use crate::bases::LightBulb;
use crate::bases::LocationController;
use crate::bases::MissionVendorButton;
use crate::bases::NewsVendorButton;
use crate::bases::PropDescription;
use crate::bases::PropObject;
use crate::bases::RoomButton;
use crate::bases::RoomButtonBase;
use crate::bases::RoomCamera;
use crate::bases::RoomCameraState;
use crate::bases::RoomScriptList;
use crate::bases::RoomShips;
use crate::bases::SceneLight;
use crate::bases::ScriptBinding;
use crate::bases::ScriptSequence;
use crate::bases::ScriptSequenceController;
use crate::bases::SequenceDoneCallback;
use crate::bases::ShipObject;
use crate::bases::SupportObject;
use crate::bases::SupportObjectBase;
use crate::bases::ThornLight;
use crate::bases::ThornScene;
use crate::bases::support_object_delete;
use crate::common::BatcherEventHandler;
use crate::common::GlCapability;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::Required;
use crate::common::ScreenFade;
use crate::flight::ModelAnimations;
use crate::interface::EventIHandler;
use crate::interface::UserCommand;
use crate::screens::NeuroNet;
use crate::screens::Player;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::AnimationOptions;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_engine::scene::animation::ScriptSet;
use liberty_engine::scene::animation::ScriptStart;
use liberty_game::common::AmbientScriptType;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterProperties;
use liberty_game::common::HotspotBehavior;
use liberty_game::common::Occupancy;
use liberty_game::common::RoomCameraInfo;
use liberty_game::common::RoomData;
use liberty_game::common::RoomId;
use liberty_game::common::RtcSlider;
use liberty_game::common::SequenceScriptType;
use liberty_game::common::SetpointProperties;
use liberty_game::common::ThornRenderType;
use liberty_game::common::Universe;
use liberty_game::common::UniverseBase;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::appearance::AppearanceInstance;
use liberty_rendering::materials::appearance::AppearanceMaterial;
use liberty_rendering::materials::appearance::AppearanceValue;
use liberty_rendering::meshes::LodMode;
use liberty_rendering::meshes::RenderOptions;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RoomObject {
    pub this: Weak<Self>,
    pub base: SupportObjectBase,
    pub base_2: Cell<BaseId>,
    pub room: Cell<RoomId>,
    pub room_data: RefCell<Option<Rc<RoomData>>>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub script_set: RefCell<Option<Rc<RefCell<ScriptSet>>>>,
    pub animations: Rc<ModelAnimations>,
    pub scripts: RefCell<Vec<Option<Rc<ScriptInstance>>>>,
    pub lights: RefCell<Vec<Option<Rc<SceneLight>>>>,
    pub light_count: Cell<i32>,
    pub active_lights: RefCell<Vec<Option<Rc<SceneLight>>>>,
    pub active_light_count: Cell<i32>,
    pub ambient_color: Cell<Vector>,
    pub single_light: i32,
    pub use_single_light: bool,
    pub camera: RefCell<Option<Rc<BaseCamera>>>,
    pub character_slots: Rc<CharacterPlacements>,
    pub behavior_started: Cell<bool>,
    pub scripts_started: Cell<bool>,
    pub sequence_ended: Cell<bool>,
    pub character_selected: Cell<bool>,
    pub characters: RefCell<Vec<Option<Rc<CharacterObject>>>>,
    pub props: RefCell<Vec<Rc<PropObject>>>,
    pub bulbs: RefCell<Vec<Rc<LightBulb>>>,
    pub ships: Rc<RoomShips>,
    pub ambient_scripts: Rc<RoomScriptList>,
    pub traffic_scripts: Rc<RoomScriptList>,
    pub one_shot_scripts: Rc<RoomScriptList>,
    pub buttons: RefCell<Vec<Rc<dyn RoomButton>>>,
    pub camera_moving: Cell<bool>,
    pub move_duration: Cell<f32>,
    pub skippable_move: Cell<bool>,
    pub move_time: Cell<f32>,
    pub camera_target: RefCell<Rc<RoomCameraState>>,
    pub camera_start: RefCell<Rc<RoomCameraState>>,
    pub move_callback: RefCell<Option<SequenceDoneCallback>>,
    pub camera_track: Cell<i32>,
}

impl RoomObject {
    pub const MAX_SCRIPTS: i32 = 32;
    pub const MAX_LIGHTS: i32 = 128;
    pub const MAX_CHARACTERS: i32 = 64;
    pub const MAX_PROPS: i32 = 128;
    pub const MAX_BULBS: i32 = 512;
    pub const MAX_BUTTONS: i32 = 128;
    pub fn new() -> Rc<Self> {
        let room = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SupportObjectBase::new(None),
            base_2: Cell::new(BaseId::default()),
            room: Cell::new(RoomId::default()),
            room_data: RefCell::new(None),
            instance: RefCell::new(None),
            script_set: RefCell::new(None),
            animations: ModelAnimations::new(),
            scripts: RefCell::new(vec![None; Self::MAX_SCRIPTS as usize]),
            lights: RefCell::new(vec![None; Self::MAX_LIGHTS as usize]),
            light_count: Cell::new(0),
            active_lights: RefCell::new(vec![None; Self::MAX_LIGHTS as usize]),
            active_light_count: Cell::new(0),
            ambient_color: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            single_light: 0,
            use_single_light: false,
            camera: RefCell::new(None),
            character_slots: CharacterPlacements::new(),
            behavior_started: Cell::new(false),
            scripts_started: Cell::new(false),
            sequence_ended: Cell::new(false),
            character_selected: Cell::new(false),
            characters: RefCell::new(vec![None; Self::MAX_CHARACTERS as usize]),
            props: RefCell::new(Vec::new()),
            bulbs: RefCell::new(Vec::new()),
            ships: RoomShips::new(),
            ambient_scripts: RoomScriptList::new(),
            traffic_scripts: RoomScriptList::new(),
            one_shot_scripts: RoomScriptList::new(),
            buttons: RefCell::new(Vec::new()),
            camera_moving: Cell::new(false),
            move_duration: Cell::new(0.0),
            skippable_move: Cell::new(false),
            move_time: Cell::new(0.0),
            camera_target: RefCell::new(RoomCameraState::new()),
            camera_start: RefCell::new(RoomCameraState::new()),
            move_callback: RefCell::new(None),
            camera_track: Cell::new(0),
        });
        SupportObjectBase::register(room.support_object_rc());
        ThornScene::reset_fog();
        for list in [
            &room.ambient_scripts,
            &room.traffic_scripts,
            &room.one_shot_scripts,
        ] {
            for script_index in 0..RoomScriptList::CAPACITY as usize {
                list.names.borrow_mut()[script_index] = None;
                list.r#loop.borrow_mut()[script_index] = true;
            }
            list.count.set(0);
        }
        room
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_camera(&self) -> Rc<BaseCamera> {
        self.camera
            .borrow()
            .clone()
            .expect("The room has no camera.")
    }
    pub fn universe_base(&self) -> Rc<dyn UniverseBase> {
        Universe::get_base(self.base_2.get()).expect("The universe has no such base.")
    }
    pub fn find_camera(&self, name: Option<&str>) -> Option<Rc<RoomCameraInfo>> {
        let cameras = self.room_data().cameras.clone();
        let name = name?;
        (0..cameras.count())
            .map(|camera_index| cameras.get(camera_index))
            .find(|camera| eq_ignore_case(name, &camera.name.borrow()))
    }
    pub fn find_character_index(&self, key: u32) -> i32 {
        self.characters
            .borrow()
            .iter()
            .position(|character| {
                character
                    .as_ref()
                    .is_some_and(|character| character.properties.get_key() == key)
            })
            .map_or(-1, |slot| slot as i32)
    }
    pub fn find_character_index_properties(&self, properties: &Rc<CharacterProperties>) -> i32 {
        self.find_character_index(properties.get_key())
    }
    pub fn find_free_character_index(&self) -> i32 {
        self.characters
            .borrow()
            .iter()
            .position(|character| character.is_none())
            .map_or(-1, |slot| slot as i32)
    }
    pub fn room_data(&self) -> Rc<RoomData> {
        self.room_data
            .borrow()
            .clone()
            .expect("The room has no data.")
    }
    pub fn set_room_data(&self, value: Rc<RoomData>) {
        *self.room_data.borrow_mut() = Some(value);
    }
    pub fn add_ambient_script(
        room: &Rc<RoomObject>,
        r#type: AmbientScriptType,
        name: Option<&str>,
        r#loop: bool,
    ) {
        let list = match r#type {
            AmbientScriptType::Ambient => &room.ambient_scripts,
            AmbientScriptType::Traffic => &room.traffic_scripts,
            AmbientScriptType::OneShot => &room.one_shot_scripts,
            _ => return,
        };
        if list.count.get() == list.names.borrow().len() as i32 {
            Log::warning(&format!(
                "too many ambient scripts, {} ignored",
                name.unwrap_or("")
            ));
            return;
        }
        list.names.borrow_mut()[list.count.get() as usize] = name.map(str::to_string);
        list.r#loop.borrow_mut()[list.count.get() as usize] = r#loop;
        list.count.set(list.count.get() + 1);
    }
    pub fn start_ambient_scripts(
        room: &Rc<RoomObject>,
        list: &Rc<RoomScriptList>,
        referable: bool,
        r#type: SequenceScriptType,
        looping: bool,
    ) {
        for script_index in 0..list.count.get() {
            let sequence = ScriptSequenceController::instance().create(room, referable);
            let name = list.names.borrow()[script_index as usize].clone();
            sequence.add_script(name.as_deref(), r#type);
            sequence.binding_method.set(ScriptBinding::None);
            sequence.looping.set(looping);
            sequence.uses_letterbox.set(false);
            sequence.place_entities.set(true);
            sequence.restore_camera.set(false);
            sequence.camera_priority.set(0);
            let sequence_volume = list.r#loop.borrow()[script_index as usize];
            sequence.sequence_volume.set(sequence_volume);
            sequence.start();
        }
    }
    pub fn free_ambient_scripts(list: &Rc<RoomScriptList>) {
        for script_index in 0..list.count.get() {
            list.names.borrow_mut()[script_index as usize] = None;
        }
    }
    pub fn set_default_states() {
        OpenGl::depth_function(CompareFunction::Less);
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_mask(true);
        OpenGl::enable(GlCapability::CullFace);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
    }
    pub fn are_bulbs_drawn() -> bool {
        ClientConfig::is_option_on(ConfigOption::Effects)
            && ClientConfig::get_option(ConfigOption::FlashLights) > 0
    }
    pub fn init(&self, base_id: BaseId, room_id: RoomId) {
        self.base_2.set(base_id);
        self.room.set(room_id);
        *self.room_data.borrow_mut() = LocationController::instance().get_room_data(room_id);
        *self.instance.borrow_mut() = None;
        *self.script_set.borrow_mut() = None;
        self.create_props();
        let room_data = self.room_data();
        let instance = self.instance.borrow().clone();
        room_data.fixup(instance.as_ref());
        let script_set = self.script_set.borrow().clone();
        if script_set.is_some() {
            self.animations.set_scripts(script_set);
        }
        self.create_scripts();

        self.light_count.set(room_data.lights.count());
        if self.light_count.get() > Self::MAX_LIGHTS {
            Log::warning(&format!(
                "too many room lights, {} ignored",
                self.light_count.get() - Self::MAX_LIGHTS
            ));
            self.light_count.set(Self::MAX_LIGHTS);
        }
        for light_index in 0..self.light_count.get() {
            let light = room_data.lights.get(light_index);
            let scene_light = SceneLight::create(
                &light.csys,
                light.d3d_light.get(),
                light.direction.get(),
                light.light_group.get(),
            );
            self.lights.borrow_mut()[light_index as usize] = Some(scene_light);
        }

        let room_camera = room_data.get_camera_info();
        let camera = RoomCamera::create_default();
        *self.camera.borrow_mut() = Some(camera.clone());
        RoomCamera::set_transform(&camera, room_camera.csys.get_transform());
        RoomCamera::set_fov(&camera, room_camera.fov.get());
        RoomCamera::set_z_near(&camera, room_camera.near_plane.get());
        RoomCamera::set_z_far(&camera, room_camera.far_plane.get());

        self.character_slots.init(&room_data.placements);
        self.create_light_bulbs();
        self.ships.init(
            &self.rc(),
            &LocationController::instance().require_market(self.base_2.get()),
        );
        self.create_buttons();

        ScreenFade::fade(0.0, (1.0 / ScreenFade::duration() as f64) as f32);
        Letterbox::set(0.0, 3.0);
        Mouse::set_is_enabled(true);
        self.add(UserCommand::Cancel);
        Mouse::set_cursor(Some("arrow"), false);
        BaseSupport::freeze_time();
        HotspotMouse::reset_hotspot();
        HotspotMouse::resume();
    }
    pub fn create_scripts(&self) {
        let room_data = self.room_data();
        for script_index in 0..room_data.animation_script_count.get() as usize {
            let name = room_data.animation_scripts.borrow()[script_index].clone();
            let index = self.animations.find(name.as_deref());
            if index == -1 {
                Log::error(&format!(
                    "animation name {} is not present in room mesh",
                    name.unwrap_or_default()
                ));
                continue;
            }

            let instance = self.instance.borrow().clone();
            let script = self
                .animations
                .create_script_instance(instance.as_ref(), index);
            self.scripts.borrow_mut()[script_index] = script.clone();
            let options = AnimationOptions {
                r#loop: room_data.animation_loops.borrow()[script_index],
                ..Default::default()
            };
            if let Some(script) = script {
                script.start(ScriptStart::new(options, -2.0));
            }
        }
    }
    pub fn update_camera(&self, delta_time: f32) {
        if !self.camera_moving.get() {
            return;
        }

        self.move_time.set(self.move_time.get() + delta_time);
        if (ScriptSequence::transition_scripts_skipped() && self.skippable_move.get())
            || self.move_time.get() > self.move_duration.get()
        {
            self.finish_camera_move();
            return;
        }

        let target = self.camera_target.borrow().clone();
        let start = self.camera_start.borrow().clone();
        let progress = 1.0
            - ((self.move_time.get() / self.move_duration.get() * MathConstants::PI).cos() + 1.0)
                * 0.5;
        let state = RoomCameraState::new();
        state
            .position
            .set((target.position.get() - start.position.get()) * progress + start.position.get());
        state.orientation.set(Quaternion::slerp(
            start.orientation.get(),
            target.orientation.get(),
            progress,
        ));
        state
            .fov
            .set((target.fov.get() - start.fov.get()) * progress + start.fov.get());
        state.near_clip.set(
            (target.near_clip.get() - start.near_clip.get()) * progress + start.near_clip.get(),
        );
        state
            .far_clip
            .set((target.far_clip.get() - start.far_clip.get()) * progress + start.far_clip.get());
        RoomCameraState::apply(&self.required_camera(), &state);
    }
    fn character_list(&self) -> Vec<Rc<CharacterObject>> {
        self.characters.borrow().iter().flatten().cloned().collect()
    }
    fn button_list(&self) -> Vec<Rc<dyn RoomButton>> {
        self.buttons.borrow().clone()
    }
    fn finish_camera_move(&self) {
        self.stop_camera();
        let target = self.camera_target.borrow().clone();
        RoomCameraState::apply(&self.required_camera(), &target);
        let callback = self.move_callback.borrow().clone();
        if let Some(callback) = callback {
            callback(false);
        }
    }
    fn start_found_behavior(&self) {
        let mut key = 0;
        let mut behavior = u32::MAX;
        if self.find_behavior(&mut key, &mut behavior)
            && let Some(character) = self.find_character(key)
        {
            let place = character.place.borrow().clone();
            CharacterObject::start_behavior(&character, &self.rc(), place.as_ref(), behavior, None);
            ClientMain::server().select_gameflow_object(key, Player::client_id());
            self.character_selected.set(true);
        }
        self.behavior_started.set(true);
    }
    fn activate_light(&self, light: Option<Rc<SceneLight>>) {
        if light
            .as_ref()
            .is_some_and(|light| light.light.borrow().is_some())
            && self.active_light_count.get() < Self::MAX_LIGHTS
        {
            self.active_lights.borrow_mut()[self.active_light_count.get() as usize] = light;
            self.active_light_count
                .set(self.active_light_count.get() + 1);
        }
    }
    pub fn find_character(&self, key: u32) -> Option<Rc<CharacterObject>> {
        let index = self.find_character_index(key);
        if index != -1 {
            self.characters.borrow()[index as usize].clone()
        } else {
            None
        }
    }
    pub fn find_player_character(&self) -> Option<Rc<CharacterObject>> {
        self.character_list().into_iter().find(|character| {
            character
                .place
                .borrow()
                .as_ref()
                .is_some_and(|place| place.occupancy.get() == Occupancy::Player)
        })
    }
    pub fn find_character_by_type(&self, r#type: CharacterVendor) -> Option<Rc<CharacterObject>> {
        self.character_list()
            .into_iter()
            .find(|character| character.vendor.get() == r#type)
    }
    pub fn find_character_at(&self, name: Option<&str>) -> Option<Rc<CharacterObject>> {
        self.character_list().into_iter().find(|character| {
            let place = character.place.borrow().clone();
            place.is_some_and(|place| {
                let setpoint = SetpointProperties::new();
                setpoint.extract_from_name(&place.required_name());
                name.is_some_and(|name| eq_ignore_case(&setpoint.role.borrow(), name))
            })
        })
    }
    pub fn delete_character(&self, index: i32) {
        let character = self.characters.borrow()[index as usize].clone();
        let Some(character) = character else {
            return;
        };

        if character.place_index.get() != -1 {
            self.character_slots.release(character.place_index.get());
        }
        character.delete();
        self.characters.borrow_mut()[index as usize] = None;
    }
    pub fn update_character(&self, properties: &Rc<CharacterProperties>) {
        if properties.room.get() != self.room.get()
            || !CharacterObject::has_costume(&properties.costume.borrow())
        {
            return;
        }

        let index = self.find_character_index_properties(properties);
        if index == -1 {
            let free = self.find_free_character_index();
            if free != -1 {
                let character = self.character_slots.create(properties, Some(&self.rc()));
                self.characters.borrow_mut()[free as usize] = character;
            }
        } else {
            let character = self.characters.borrow()[index as usize].clone();
            let character = Required::require(character.as_ref());
            character.properties.copy_from(properties);
            character.update_hotspot();
            let script = properties.script.borrow().clone();
            character.play_script(Some(&script), false);
        }
    }
    pub fn find_behavior(&self, character: &mut u32, behavior: &mut u32) -> bool {
        *character = 0;
        *behavior = u32::MAX;
        let mut found = false;
        let state = LocationController::instance().require_room_state(self.room.get());
        let properties = state.characters.clone();
        let behaviors = state.behaviors.clone();
        let count = properties.count();
        for character_index in 0..count {
            let character_properties = properties.require_record_at(character_index);
            if character_properties.behavior.get() == -1 {
                continue;
            }

            if let Some(script) = behaviors.find(character_properties.behavior.get() as u32)
                && script.autoplay.get()
            {
                *character = character_properties.get_key();
                *behavior = script.get_key();
                found = true;
            }
        }
        found
    }
    pub fn create_props(&self) {
        self.props.borrow_mut().clear();
        let room_props = self.room_data().props.clone();
        for prop_index in 0..room_props.count() {
            let room_prop = room_props.get(prop_index);
            if !RtcSlider::is_enabled_name_crc(room_prop.priority.get()) {
                continue;
            }
            if self.props.borrow().len() as i32 == Self::MAX_PROPS {
                Log::warning(&format!(
                    "too many room props, {} ignored",
                    room_prop.name.borrow().as_deref().unwrap_or("")
                ));
                continue;
            }

            let description = PropDescription::new();
            *description.archetype.borrow_mut() = room_prop.template_name.borrow().clone();
            *description.name.borrow_mut() = room_prop.name.borrow().clone();
            description.category.set(room_prop.category.get());
            description.csys.copy_from(&room_prop.csys);
            description.set_loadout(room_prop.loadout.borrow().clone().unwrap_or_default());
            let prop = PropObject::new(Some(&self.rc()), &description);
            prop.base.ambient_lit.set(room_prop.lit_ambient.get());
            prop.base.lit.set(room_prop.lit_dynamic.get());
            prop.base.fog.set(room_prop.fog.get());
            prop.room_set.set(room_prop.hardpoint.get());
            prop.base.light_group.set(room_prop.light_group.get());
            prop.base.sort_group.set(room_prop.sort_group.get());
            prop.base.render_type.set(room_prop.render_type.get());
            prop.base.running_lights.set(room_prop.running_lights.get());
            self.props.borrow_mut().push(prop.clone());

            if room_prop.hardpoint.get() {
                let instance = prop.get_instance();
                *self.instance.borrow_mut() = instance;
                let script_set = prop.get_script_set();
                *self.script_set.borrow_mut() = script_set;
            }
        }
    }
    pub fn find_prop(&self, name: Option<&str>) -> Option<Rc<PropObject>> {
        self.props
            .borrow()
            .iter()
            .find(|prop| prop.name.borrow().as_deref().unwrap_or("") == name.unwrap_or(""))
            .cloned()
    }
    pub fn add_prop(&self, prop: &Rc<PropObject>) {
        self.props.borrow_mut().push(prop.clone());
    }
    pub fn create_light_bulbs(&self) {
        let sets = self.room_data().flashlight_sets.clone();
        for set_index in 0..sets.count() {
            let set = sets.get(set_index);
            let light_count = set.light_count.get();
            if light_count <= 0 {
                continue;
            }

            let period = (light_count - 1) as f32 * set.gap.get() + set.end_pause.get();
            let mut step = 0.0f32;
            if period > 0.0 {
                step = set.gap.get() / period;
            }
            for light_index in 0..light_count {
                if self.bulbs.borrow().len() as i32 == Self::MAX_BULBS {
                    Log::warning("too many flash lights");
                    return;
                }
                let bulb = LightBulb::new_vector_vector_f32_f32_f32_f32_f32(
                    set.color.get(),
                    Vector::new(0.0, 0.0, 0.0),
                    period,
                    -(light_index as f32 * step),
                    set.blink.get(),
                    set.scale.get() * 0.25,
                    set.scale.get(),
                );
                bulb.set_frame(&set.light_csys[light_index as usize]);
                self.bulbs.borrow_mut().push(bulb);
            }
        }
    }
    pub fn start_scripts(&self) {
        let room = self.rc();
        let room_data = self.room_data();
        for script_index in 0..room_data.ambient_scripts.count() {
            let ambient_script = room_data.ambient_scripts.get(script_index);
            if RtcSlider::is_enabled_name_crc(ambient_script.priority.get()) {
                Self::add_ambient_script(
                    &room,
                    ambient_script.r#type.get(),
                    ambient_script.name.borrow().as_deref(),
                    true,
                );
            }
        }

        let list = LocationController::instance()
            .require_room_state(self.room.get())
            .ambients
            .clone();
        let count = list.count();
        for script_index in 0..count {
            let script = list.require_record_at(script_index);
            Self::add_ambient_script(
                &room,
                script.r#type.get(),
                Some(&script.name.borrow()),
                script.r#loop.get(),
            );
        }

        Self::start_ambient_scripts(
            &room,
            &self.ambient_scripts,
            true,
            SequenceScriptType::Next,
            true,
        );
        Self::start_ambient_scripts(
            &room,
            &self.traffic_scripts,
            false,
            SequenceScriptType::Stay,
            false,
        );
        Self::start_ambient_scripts(
            &room,
            &self.one_shot_scripts,
            false,
            SequenceScriptType::Next,
            false,
        );

        let mut character = 0;
        let mut behavior = 0;
        if !self.find_behavior(&mut character, &mut behavior) {
            if self.ships.play_landing_script() {
                self.scripts_started.set(true);
            }

            if ShipObject::get_player().is_some() {
                let script = room_data.goodscart_script.borrow().clone();
                if script.is_some()
                    && RtcSlider::is_enabled_name_crc(room_data.goodscart_priority.get())
                {
                    let sequence = ScriptSequenceController::instance().create(&room, false);
                    sequence.add_script(script.as_deref(), SequenceScriptType::Next);
                    sequence.room_props.set(true);
                    sequence.binding_method.set(ScriptBinding::None);
                    sequence.uses_letterbox.set(true);
                    sequence.place_entities.set(true);
                    sequence.restore_camera.set(true);
                    sequence.camera_priority.set(0);
                    sequence.transition.set(true);
                    sequence.start();
                    self.scripts_started.set(true);
                }
            }

            for entry in self.character_list() {
                if entry.place_index.get() == -1 {
                    continue;
                }

                let placement = self.character_slots.placements.borrow()
                    [entry.place_index.get() as usize]
                    .clone();
                let script = placement.place.start_script.borrow().clone();
                let Some(script) = script.filter(|script| !script.is_empty()) else {
                    continue;
                };

                let sequence = ScriptSequenceController::instance().create(&room, false);
                sequence.add_script(Some(&script), SequenceScriptType::Next);
                sequence.bindings.add(Some(entry), None);
                sequence.binding_method.set(ScriptBinding::FirstCharacter);
                sequence.uses_letterbox.set(true);
                sequence.place_entities.set(true);
                sequence.restore_player.set(false);
                sequence.restore_camera.set(true);
                sequence.camera_priority.set(0);
                sequence.fade_ambience.set(false);
                sequence.fade_music.set(false);
                sequence.transition.set(true);
                sequence.start();
                self.scripts_started.set(true);
            }
        }
        RoomShips::set_landing(false);
    }
    pub fn has_landing_script(&self) -> bool {
        self.ships.has_landing_script()
    }
    pub fn enter(&self) {
        self.start_scripts();

        if !self.scripts_started.get() && !self.behavior_started.get() {
            self.start_found_behavior();
        }
    }
    pub fn on_sequence_ended(&self) {
        self.sequence_ended.set(true);
    }
    pub fn light_object(&self, object: &Rc<dyn SupportObject>) {
        let fog = ThornScene::is_fog_on() && object.support_object_base().fog.get();
        RenderHost::pipeline().borrow_mut().states().fog_enable = fog;

        if object.is_ambient_lit() {
            if let Some(color) = object.get_ambient_color() {
                SceneLight::set_ambient(
                    color.r as f32 * (1.0 / 255.0),
                    color.g as f32 * (1.0 / 255.0),
                    color.b as f32 * (1.0 / 255.0),
                );
            } else {
                let color = self.ambient_color.get();
                SceneLight::set_ambient(color.x, color.y, color.z);
            }
        } else {
            SceneLight::set_ambient(0.0, 0.0, 0.0);
        }

        if object.support_object_base().lit.get() {
            let instance = object.get_instance();
            let camera = self
                .camera
                .borrow()
                .clone()
                .map(|camera| camera as Rc<dyn IRenderCamera>);
            SceneLight::light_instance(
                &mut self.active_lights.borrow_mut(),
                self.active_light_count.get(),
                instance.as_ref(),
                object.support_object_base().light_group.get(),
                camera.as_ref(),
            );
        } else {
            SceneLight::lights_off();
        }
    }
    pub fn draw_object(&self, object: &Rc<dyn SupportObject>) {
        let instance = object.get_instance();
        if instance.is_none() {
            return;
        }

        self.light_object(object);

        let appearance = RenderHost::appearance();
        let camera = self.required_camera();
        match object.support_object_base().render_type.get() {
            ThornRenderType::Model => {
                let mut material = None;
                if object.support_object_base().envmap.get()
                    && PerformanceOptions::get_enum_option(
                        PerformanceOptionsEnumOptionType::UseEnvironmentMaps,
                    ) > 0.0
                {
                    material = appearance.get_material(AppearanceMaterial::EnvironmentMap);
                    if material.is_some() {
                        appearance.set_value(
                            object.get_instance().as_ref(),
                            AppearanceValue::new(0, Some("envmapbasic".to_string())),
                        );
                    }
                }
                RenderHost::renderer().render_instance(
                    &*camera,
                    instance.as_ref(),
                    1.0,
                    RenderOptions {
                        lod: LodMode::Relative,
                        ..Default::default()
                    },
                    None,
                    material.as_ref(),
                );
            }
            ThornRenderType::StarSphere => {
                appearance.render_starsphere(&*camera, instance.as_ref())
            }
            ThornRenderType::Backdrop => appearance.render_backdrop(&*camera, instance.as_ref()),
        }
    }
    pub fn draw_shadow(
        &self,
        shadow_instance: Option<&Rc<EngineInstance>>,
        floor_height: f32,
        character: bool,
    ) {
        if !ClientConfig::is_option_on(ConfigOption::Shadows)
            || !RtcSlider::is_enabled(Some("shadow_glare"))
            || !self.room_data().has_shadow_source.get()
        {
            return;
        }

        let appearance = RenderHost::appearance();
        let camera = self.required_camera();
        let items = [AppearanceInstance::new(
            shadow_instance.cloned(),
            floor_height,
        )];
        if character {
            appearance.render_character_shadows(&*camera, &items);
        } else {
            appearance.render_object_shadows(&*camera, &items);
        }
    }
    pub fn setup_lights(&self) {
        if !ClientConfig::is_option_on(ConfigOption::Lighting) {
            return;
        }

        if self.use_single_light {
            self.ambient_color.set(Vector::new(0.0, 0.0, 0.0));
            let light = self.lights.borrow()[self.single_light as usize].clone();
            self.active_lights.borrow_mut()[0] = light;
            self.active_light_count.set(1);
            return;
        }

        self.ambient_color.set(self.room_data().ambient_color.get());
        self.active_light_count.set(0);
        for light_index in 0..self.light_count.get() as usize {
            let light = self.lights.borrow()[light_index].clone();
            self.activate_light(light);
        }
        for light_index in 0..ThornLight::MAX_SCENE_LIGHTS {
            self.activate_light(ThornLight::get_scene_light(light_index));
        }
    }
    pub fn draw_room(&self) {
        BatcherEventHandler::enable();
        let camera: Rc<dyn IRenderCamera> = self.required_camera();
        OpenGl::set_viewport_to_camera(Some(&camera));
        OpenGl::set_camera(Some(&camera));
        Self::set_default_states();
        self.setup_lights();
        ThornScene::apply_fog();

        let room = self.rc();
        let mut objects = SupportObjectBase::objects().values();
        objects.retain(|object| {
            object
                .support_object_base()
                .owner_room
                .as_ref()
                .is_some_and(|owner| Rc::ptr_eq(owner, &room))
        });
        objects.sort_by_key(|object| object.support_object_base().sort_group.get());

        for object in &objects {
            BatcherEventHandler::set_object(&room, Some(object));
            object.draw(&camera);
            BatcherEventHandler::clear_object();
        }
        BatcherEventHandler::disable();

        for object in &objects {
            object.draw_lights(&camera);
        }

        if Self::are_bulbs_drawn() {
            let bulbs = self.bulbs.borrow().clone();
            LightBulb::draw_all(&bulbs, &camera);
        }

        Self::set_default_states();
        SceneLight::set_ambient(1.0, 1.0, 1.0);
        SceneLight::lights_off();

        let pipeline = RenderHost::pipeline();
        let dither = std::mem::replace(&mut pipeline.borrow_mut().states().dither_enable, false);
        let alchemy = RenderHost::alchemy();
        if alchemy.begin() {
            for object in &objects {
                object.draw_effects(&camera);
            }
            ScriptSequenceController::instance().draw(&room, &camera);
            alchemy.end();
        }
        pipeline.borrow_mut().states().dither_enable = dither;
    }
    pub fn move_camera(&self, name: Option<&str>, function: Option<SequenceDoneCallback>) -> bool {
        if self.camera_moving.get() {
            return false;
        }

        let Some(room_camera) = self.find_camera(name) else {
            return false;
        };

        self.camera_moving.set(true);
        NeuroNet::set_interface_moving(true);
        self.move_time.set(0.0);
        self.move_duration.set(2.0);
        let target = RoomCameraState::from_room_camera(&room_camera);
        let start = RoomCameraState::from(&self.required_camera());
        *self.camera_target.borrow_mut() = target.clone();
        *self.camera_start.borrow_mut() = start.clone();
        *self.move_callback.borrow_mut() = function;

        if RoomCameraState::are_same(&start, &target) {
            self.camera_moving.set(false);
            NeuroNet::set_interface_moving(false);
        }
        self.camera_moving.get()
    }
    pub fn is_camera_at(&self, name: Option<&str>) -> bool {
        let Some(room_camera) = self.find_camera(name) else {
            return false;
        };
        let wanted = RoomCameraState::from_room_camera(&room_camera);
        let current = RoomCameraState::from(&self.required_camera());
        RoomCameraState::are_same(&current, &wanted)
    }
    pub fn next_camera_track(
        &self,
        forward: bool,
        function: Option<SequenceDoneCallback>,
        skip: bool,
    ) -> bool {
        if self.camera_track.get() == 0 {
            self.camera_track.set(1);
        } else if forward {
            self.camera_track.set(self.camera_track.get() + 1);
            let name = format!("Camera_Track_{}", self.camera_track.get());
            if skip && self.is_camera_at(Some(&name)) {
                return self.next_camera_track(forward, function, false);
            }
            if self.move_camera(Some(&name), function.clone()) {
                return true;
            }
            self.camera_track.set(1);
        } else {
            self.camera_track.set(self.camera_track.get() - 1);
            if self.camera_track.get() == 0 {
                loop {
                    self.camera_track.set(self.camera_track.get() + 1);
                    if self
                        .find_camera(Some(&format!("Camera_Track_{}", self.camera_track.get())))
                        .is_none()
                    {
                        break;
                    }
                }
                self.camera_track.set(self.camera_track.get() - 1);
            }
        }

        let name = format!("Camera_Track_{}", self.camera_track.get());
        if skip && self.is_camera_at(Some(&name)) {
            return self.next_camera_track(forward, function, false);
        }
        self.move_camera(Some(&name), function)
    }
    pub fn set_camera(&self, name: Option<&str>) {
        self.stop_camera();
        let Some(room_camera) = self.find_camera(name) else {
            return;
        };

        let target = RoomCameraState::from_room_camera(&room_camera);
        let start = RoomCameraState::from(&self.required_camera());
        *self.camera_target.borrow_mut() = target.clone();
        *self.camera_start.borrow_mut() = start;
        RoomCameraState::apply(&self.required_camera(), &target);
    }
    pub fn stop_camera(&self) {
        self.camera_moving.set(false);
        NeuroNet::set_interface_moving(false);
    }
    pub fn clear_buttons(&self) {
        self.buttons.borrow_mut().clear();
    }
    pub fn create_buttons(&self) {
        self.clear_buttons();
        let hotspots = self.room_data().hotspots.clone();
        for hotspot_index in 0..hotspots.count() {
            if self.buttons.borrow().len() as i32 == Self::MAX_BUTTONS {
                Log::warning("too many room hotspots");
                break;
            }

            let hotspot = hotspots.get(hotspot_index);
            let behavior = hotspot.behavior.get();
            let button: Rc<dyn RoomButton> = match behavior {
                HotspotBehavior::ExitDoor => ExitDoorButtonBase::new_rc(),
                HotspotBehavior::NewsVendor => NewsVendorButton::new(),
                HotspotBehavior::MissionVendor => MissionVendorButton::new(),
                HotspotBehavior::Launch => LaunchButton::new(),
                HotspotBehavior::StartDealer | HotspotBehavior::FrontDesk => {
                    RoomButtonBase::new_rc()
                }
                HotspotBehavior::None => {
                    Log::warning(&format!(
                        "Unknown button behavior type [{}]",
                        behavior as i32
                    ));
                    continue;
                }
                _ => continue,
            };

            let mut location = RoomId::none();
            if let Some(room_switch) = hotspot.room_switch.borrow().as_deref() {
                location = LocationController::instance()
                    .location_id(self.base_2.get(), Some(room_switch));
            }
            button.set(location, behavior);
            self.buttons.borrow_mut().push(button);
        }
    }
    pub fn delete_buttons(&self) {
        for button in self.button_list() {
            button.delete();
        }
        self.clear_buttons();
    }
    pub fn update_buttons(&self, delta_time: f32) {
        for button in self.button_list() {
            button.update(delta_time);
        }
    }
    pub fn activate_buttons(&self, location: RoomId) {
        for button in self.button_list() {
            if button.room_button_base().location.get() == location {
                button.activate();
            }
        }
    }
    pub fn activate_buttons_behavior(&self, behavior: HotspotBehavior) {
        for button in self.button_list() {
            if button.room_button_base().behavior.get() == behavior {
                button.activate();
            }
        }
    }
}

impl SupportObject for RoomObject {
    fn support_object_base(&self) -> &SupportObjectBase {
        &self.base
    }
    fn support_object_rc(&self) -> Rc<dyn SupportObject> {
        self.rc()
    }
    fn update(&self, elapsed: f64) {
        let delta = elapsed as f32;
        self.update_camera(delta);

        if self.sequence_ended.get() {
            if !self.behavior_started.get() {
                self.start_found_behavior();
            }
            self.sequence_ended.set(false);
        }

        if Self::are_bulbs_drawn() {
            let bulbs = self.bulbs.borrow().clone();
            for bulb in bulbs {
                bulb.update(delta);
            }
        }
        self.update_buttons(delta);
    }
    fn delete(&self) {
        ScriptSequenceController::instance().clear();

        Self::free_ambient_scripts(&self.ambient_scripts);
        Self::free_ambient_scripts(&self.traffic_scripts);
        Self::free_ambient_scripts(&self.one_shot_scripts);

        self.delete_buttons();

        self.bulbs.borrow_mut().clear();

        let props = self.props.borrow().clone();
        for prop in props {
            if prop.room_set.get() {
                *self.animations.scripts.borrow_mut() = None;
                *self.script_set.borrow_mut() = None;
            }
            prop.delete();
        }
        self.props.borrow_mut().clear();

        for character_index in 0..Self::MAX_CHARACTERS {
            self.delete_character(character_index);
        }

        let camera = self.camera.borrow().clone();
        RoomCamera::destroy(camera.as_ref());
        *self.camera.borrow_mut() = None;

        for light_index in 0..self.light_count.get() as usize {
            let mut light = self.lights.borrow_mut()[light_index].take();
            SceneLight::destroy(&mut light);
            self.lights.borrow_mut()[light_index] = light;
        }
        self.light_count.set(0);
        self.active_light_count.set(0);

        for script_index in 0..self.room_data().animation_script_count.get() as usize {
            let mut script = self.scripts.borrow_mut()[script_index].take();
            self.animations.release_script(&mut script);
            self.scripts.borrow_mut()[script_index] = script;
        }
        self.animations.release();
        *self.instance.borrow_mut() = None;
        *self.script_set.borrow_mut() = None;
        self.room_data().unfixup();

        ScreenFade::set_alpha_f32(1.0);

        let ships = self.ships.ships.borrow().clone();
        for ship in ships {
            ship.delete();
        }
        self.animations.delete();
        let handler: Rc<dyn EventIHandler> = self.rc();
        <dyn EventIHandler>::destruct(&handler);
        support_object_delete(self);
    }
}

impl EventIHandler for RoomObject {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Cancel || !self.camera_moving.get() {
            return false;
        }

        self.finish_camera_move();
        true
    }
}
