use crate::bases::CharacterBindings;
use crate::bases::CharacterObject;
use crate::bases::CharacterScripts;
use crate::bases::PropDescription;
use crate::bases::PropObject;
use crate::bases::RoomObject;
use crate::bases::ScriptBinding;
use crate::bases::ScriptEventSound;
use crate::bases::ScriptSequence;
use crate::bases::ScriptSequenceController;
use crate::bases::ScriptSound;
use crate::bases::ShipObject;
use crate::bases::SupportObject;
use crate::bases::ThornCamera;
use crate::bases::ThornComponent;
use crate::bases::ThornCompound;
use crate::bases::ThornDeformable;
use crate::bases::ThornLight;
use crate::bases::ThornMarker;
use crate::bases::ThornParticleSystem;
use crate::bases::ThornPlayerEngineEffect;
use crate::bases::ThornPlayerEngineSound;
use crate::bases::ThornReference;
use crate::bases::ThornScene;
use crate::bases::ThornSound;
use crate::common::PlayOptions;
use crate::common::Required;
use crate::common::ScreenFade;
use crate::common::Sound;
use crate::common::SoundSource;
use crate::common::SoundStreamedSource;
use crate::screens::NeuroNetArrivalText;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::ScriptSet;
use liberty_files::ini::Numbers;
use liberty_game::common::CharacterProperties;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::Csys;
use liberty_game::common::PetalCategory;
use liberty_game::common::PetalInterfaceDatabase;
use liberty_game::common::RtcSlider;
use liberty_game::common::SetpointProperties;
use liberty_game::common::StringId;
use liberty_game::common::ThornRenderType;
use liberty_game::common::ThornScripts;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_platform::starts_with_ignore_case;
use liberty_rendering::characters::DeformableObject;
use liberty_thorn::AudioPropertyIndex;
use liberty_thorn::PropertySet;
use liberty_thorn::ThornCameraEntity;
use liberty_thorn::ThornCameraProperties;
use liberty_thorn::ThornCompoundEntity;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEntityType;
use liberty_thorn::ThornEvent;
use liberty_thorn::ThornMotionEvent;
use liberty_thorn::ThornPlayer;
use liberty_thorn::ThornSoundEntity;
use liberty_thorn::ThornSoundEvent;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornScriptStart {
    pub binding_method: ScriptBinding,
    pub looping: bool,
    pub keep_script: bool,
    pub place_entities: bool,
    pub camera_priority: i32,
    pub fade_out: bool,
    pub trigger: Option<String>,
    pub room_props: bool,
    pub sequence_volume: bool,
}

pub struct ThornScript {
    pub this: Weak<Self>,
    pub scene_frame: Rc<Csys>,
    pub room: Rc<RoomObject>,
    pub sequence: Rc<ScriptSequence>,
    pub bindings: RefCell<Option<Rc<CharacterBindings>>>,
    pub engine: RefCell<Option<Rc<ThornPlayer>>>,
    pub duration: Cell<u32>,
    pub finished: Cell<bool>,
    pub stopped: Cell<bool>,
    pub components: RefCell<Vec<Option<Rc<dyn ThornComponent>>>>,
    pub component_count: Cell<i32>,
    pub binding_method: Cell<ScriptBinding>,
    pub looping: Cell<bool>,
    pub keep_script: Cell<bool>,
    pub place_entities: Cell<bool>,
    pub camera_priority: Cell<i32>,
    pub room_props: Cell<bool>,
    pub fade_out: Cell<bool>,
    pub faded: Cell<bool>,
    pub done: Cell<bool>,
    pub sequence_volume: Cell<bool>,
    pub player_bound: Cell<bool>,
    pub player_csys: Rc<Csys>,
    pub player_floor_height: Cell<f32>,
    pub deformable: RefCell<Option<Rc<DeformableObject>>>,
    pub player: RefCell<Option<Rc<dyn SupportObject>>>,
    pub trigger: RefCell<Option<String>>,
    pub name: RefCell<Option<String>>,
    pub sounds: RefCell<Vec<Rc<ScriptSound>>>,
}

impl ThornScript {
    pub const SPECIAL_MARKER_PREFIX: &str = "special/";
    pub const SPECIAL_CAMERA_PREFIX: &str = "camera/";
    pub const BACKGROUND_AMBIENT: &str = "BackgroundAmbient";
    pub const BACKGROUND_MUSIC: &str = "BackgroundMusic";
    pub const PLAYER_SHIP: &str = "PlayerShip";
    pub const PLAYER_SHIP_SOUND: &str = "PlayerShipSound";
    pub const PLAYER_SHIP_ENGINES: &str = "PlayerShipEngines";
    pub const PLAYER_SHIP_HOVER: &str = "PlayerShipHover";
    pub const VOICE_PROFILE_PREFIX: &str = "VoiceProfile";
    pub fn new(room: Rc<RoomObject>, sequence: Rc<ScriptSequence>) -> Rc<Self> {
        let script = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            scene_frame: Csys::new(),
            room,
            sequence,
            bindings: RefCell::new(None),
            engine: RefCell::new(None),
            duration: Cell::new(0),
            finished: Cell::new(false),
            stopped: Cell::new(false),
            components: RefCell::new(Vec::new()),
            component_count: Cell::new(0),
            binding_method: Cell::new(ScriptBinding::None),
            looping: Cell::new(false),
            keep_script: Cell::new(false),
            place_entities: Cell::new(false),
            camera_priority: Cell::new(0),
            room_props: Cell::new(false),
            fade_out: Cell::new(false),
            faded: Cell::new(false),
            done: Cell::new(false),
            sequence_volume: Cell::new(false),
            player_bound: Cell::new(false),
            player_csys: Csys::new(),
            player_floor_height: Cell::new(0.0),
            deformable: RefCell::new(None),
            player: RefCell::new(None),
            trigger: RefCell::new(None),
            name: RefCell::new(None),
            sounds: RefCell::new(Vec::new()),
        });
        script.reset();
        script
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_trigger(&self) -> String {
        self.trigger
            .borrow()
            .clone()
            .expect("There is no String where one is needed.")
    }
    fn template_is(entity: &Rc<dyn ThornEntity>, name: &str) -> bool {
        entity
            .base()
            .template_name
            .borrow()
            .as_deref()
            .is_some_and(|template_name| eq_ignore_case(template_name, name))
    }
    fn required_engine(&self) -> Rc<ThornPlayer> {
        self.engine
            .borrow()
            .clone()
            .expect("The script has no player.")
    }
    pub fn find(
        &self,
        r#type: ThornEntityType,
        label: Option<&str>,
    ) -> Option<Rc<dyn ThornComponent>> {
        for entity_index in 0..self.component_count.get() as usize {
            let component = self.components.borrow()[entity_index].clone();
            if let Some(component) = component
                && component.matches(r#type, label)
            {
                return Some(component);
            }
        }
        None
    }
    pub fn bindings(&self) -> Rc<CharacterBindings> {
        self.bindings
            .borrow()
            .clone()
            .expect("The script has no character bindings.")
    }
    pub fn set_bindings(&self, value: Option<Rc<CharacterBindings>>) {
        *self.bindings.borrow_mut() = value;
    }
    pub fn delete(&self) {
        for entity_index in 0..self.component_count.get() as usize {
            let component = self.components.borrow()[entity_index].clone();
            if let Some(component) = component {
                component.delete();
            }
            self.components.borrow_mut()[entity_index] = None;
        }
        self.components.borrow_mut().clear();
        self.sounds.take();
    }
    pub fn reset(&self) {
        self.scene_frame.set_identity();
        self.set_bindings(None);
        *self.engine.borrow_mut() = None;
        self.duration.set(0);
        self.finished.set(false);
        self.stopped.set(false);
        self.components.borrow_mut().clear();
        self.component_count.set(0);
        self.done.set(false);
        self.player_bound.set(false);
        *self.player.borrow_mut() = None;
        self.player_csys.set_identity();
        self.player_floor_height.set(0.0);
        *self.deformable.borrow_mut() = None;
        self.binding_method.set(ScriptBinding::None);
        self.looping.set(false);
        self.keep_script.set(false);
        self.place_entities.set(true);
        self.camera_priority.set(0);
        self.fade_out.set(false);
        self.faded.set(false);
        *self.trigger.borrow_mut() = None;
        *self.name.borrow_mut() = None;
    }
    pub fn stop(&self) {
        if self.stopped.get() {
            return;
        }

        self.stop_sounds();
        for entity_index in 0..self.component_count.get() as usize {
            let component = self.components.borrow()[entity_index].clone();
            if let Some(component) = component {
                component.set_scene(None);
                component.stop();
                self.required_engine().entity(entity_index as i32).release();
            }
        }
        *self.engine.borrow_mut() = None;
        self.sequence.release_objects();
        self.set_bindings(None);
        *self.trigger.borrow_mut() = None;
        *self.name.borrow_mut() = None;
        self.stopped.set(true);
    }
    pub fn place_marker(&self, entity: &Rc<dyn ThornEntity>, marker: &Rc<dyn ThornComponent>) {
        let label = entity.base().label.borrow().clone();
        let Some(label) =
            label.filter(|label| Self::has_prefix(Some(label), Self::SPECIAL_MARKER_PREFIX))
        else {
            return;
        };

        let properties = SetpointProperties::new();
        let trigger = self.required_trigger();
        properties.extract_from_name(&trigger);
        properties.set_segment(&label[Self::SPECIAL_MARKER_PREFIX.len()..]);
        let setpoint_name = properties.required_combined_name();
        let name = self.name.borrow().clone();
        let Some(setpoint) = self
            .room
            .room_data()
            .find_setpoint_generic(&setpoint_name, name.as_deref())
        else {
            Log::error(&format!(
                "Generic script {} applied on trigger {trigger} uses special marker {label} mapping to {setpoint_name} which not exist in setpoint layer",
                name.unwrap_or_default()
            ));
            return;
        };

        let frame = self.scene_frame.transform_to_frame_frame(&setpoint.csys);
        marker.set_position(frame.position.get());
        marker.set_orientation(frame.orientation.get());
        if eq_ignore_case(&label, "special/p")
            && let Some(player) = self.room.find_player_character()
        {
            player.set_floor_height(frame.position.get().y);
        }
    }
    pub fn create_marker(&self, entity: &Rc<dyn ThornEntity>) -> Option<Rc<dyn ThornComponent>> {
        let base = entity.base();
        if !Self::is_reference(entity) {
            let marker = ThornMarker::new(&self.scene_frame, &self.rc(), entity);
            marker.set_position(base.position.get());
            marker.set_orientation(base.orientation.get());
            return Some(marker);
        }

        let label = base.label.borrow().clone();
        if let Some(found) =
            ScriptSequenceController::instance().find(ThornEntityType::Marker, label.as_deref())
        {
            return Some(ThornReference::new(
                &self.scene_frame,
                &self.rc(),
                entity,
                Some(&found),
            ));
        }

        let room_marker = ThornMarker::new(&self.scene_frame, &self.rc(), entity);
        let name = self.name.borrow().clone();
        if let Some(setpoint) = self
            .room
            .room_data()
            .find_setpoint(label.as_deref(), name.as_deref())
        {
            let frame = self.scene_frame.transform_to_frame_frame(&setpoint.csys);
            room_marker.set_position(frame.position.get());
            room_marker.set_orientation(frame.orientation.get());
        } else {
            room_marker.set_position(base.position.get());
            room_marker.set_orientation(base.orientation.get());
        }
        Some(room_marker)
    }
    pub fn create_monitor(&self, entity: &Rc<dyn ThornEntity>) -> Option<Rc<dyn ThornComponent>> {
        if Self::is_reference(entity) {
            return None;
        }

        let camera = ThornCamera::new(&self.scene_frame, &self.rc(), entity);
        let room_camera = self.room.camera.borrow().clone();
        camera.create(room_camera.as_ref(), self.camera_priority.get(), true);
        Some(camera)
    }
    pub fn place_camera(
        &self,
        entity: &Rc<dyn ThornEntity>,
        camera: &Rc<dyn ThornComponent>,
        camera_properties: ThornCameraProperties,
    ) {
        let label = entity.base().label.borrow().clone();
        let Some(label) =
            label.filter(|label| Self::has_prefix(Some(label), Self::SPECIAL_CAMERA_PREFIX))
        else {
            return;
        };

        let properties = SetpointProperties::new();
        let trigger = self.required_trigger();
        properties.extract_from_name(&trigger);
        properties.set_segment(&label[Self::SPECIAL_CAMERA_PREFIX.len()..]);
        let remapped = properties.required_combined_name();
        let name = self.name.borrow().clone();
        let Some(room_camera) = self
            .room
            .room_data()
            .find_camera_generic(&remapped, name.as_deref())
        else {
            Log::error(&format!(
                "Cannot find remapped special camera {remapped} implied by special camera name {label} and character hardpoint name {trigger}"
            ));
            return;
        };

        let frame = self.scene_frame.transform_to_frame_frame(&room_camera.csys);
        camera.set_position(frame.position.get());
        camera.set_orientation(frame.orientation.get());
        camera.set_horizontal_fov(camera_properties.horizontal_fov);
        camera.set_near_plane_distance(camera_properties.near_plane);
        camera.set_far_plane_distance(camera_properties.far_plane);
    }
    pub fn create_camera(&self, entity: &Rc<dyn ThornEntity>) -> Option<Rc<dyn ThornComponent>> {
        let camera = ThornCamera::new(&self.scene_frame, &self.rc(), entity);
        let room_camera = self.room.camera.borrow().clone();
        camera.create(room_camera.as_ref(), self.camera_priority.get(), false);
        Some(camera)
    }
    pub fn create_camera_reference(
        &self,
        entity: &Rc<dyn ThornEntity>,
    ) -> Option<Rc<dyn ThornComponent>> {
        let label = entity.base().label.borrow().clone();
        if let Some(found) =
            ScriptSequenceController::instance().find(ThornEntityType::Camera, label.as_deref())
        {
            return Some(ThornReference::new(
                &self.scene_frame,
                &self.rc(),
                entity,
                Some(&found),
            ));
        }

        let name = self.name.borrow().clone();
        if let Some(room_camera) = self
            .room
            .room_data()
            .find_camera(label.as_deref(), name.as_deref())
        {
            let placed_camera = ThornCamera::new(&self.scene_frame, &self.rc(), entity);
            let camera = self.room.camera.borrow().clone();
            placed_camera.create(camera.as_ref(), self.camera_priority.get(), false);
            let camera_properties = entity
                .downcast_ref::<ThornCameraEntity>()
                .expect("Specified cast is not valid.")
                .properties
                .get();
            let frame = self.scene_frame.transform_to_frame_frame(&room_camera.csys);
            placed_camera.set_position(frame.position.get());
            placed_camera.set_orientation(frame.orientation.get());
            placed_camera.set_horizontal_fov(camera_properties.horizontal_fov);
            placed_camera.set_near_plane_distance(camera_properties.near_plane);
            placed_camera.set_far_plane_distance(camera_properties.far_plane);
            return Some(placed_camera);
        }

        Some(ThornReference::new(
            &self.scene_frame,
            &self.rc(),
            entity,
            None,
        ))
    }
    pub fn create_compound(&self, entity: &Rc<dyn ThornEntity>) -> Option<Rc<dyn ThornComponent>> {
        let base = entity.base();
        let category =
            PetalInterfaceDatabase::get_category(base.user_string("category").as_deref());
        if category == PetalCategory::Ship
            && Self::template_is(entity, Self::PLAYER_SHIP)
            && ShipObject::get_player().is_none()
        {
            return None;
        }

        let mut model = None;
        let mut instance = None;
        let mut scripts = None;
        let origin = Csys::new();
        let mut owned = false;
        self.load_compound(
            entity,
            &mut model,
            &mut instance,
            &mut scripts,
            &origin,
            &mut owned,
        );

        let compound = ThornCompound::new(&self.scene_frame, &origin, &self.rc(), entity);
        *compound.model.borrow_mut() = model.clone();
        compound.set_instance(instance);
        *compound.scripts.borrow_mut() = scripts;
        compound.owned.set(owned);
        if let Some(model) = model {
            let model = model.support_object_base();
            model.light_group.set(base.light_group.get());
            model.sort_group.set(base.sort_group.get());
            model.render_type.set(ThornScripts::get_render_type(entity));
        }
        Some(compound)
    }
    pub fn create_deformable(
        &self,
        entity: &Rc<dyn ThornEntity>,
    ) -> Option<Rc<dyn ThornComponent>> {
        if Self::is_reference(entity) {
            return None;
        }

        let base = entity.base();
        let actor = base.user_string("Actor").map(|value| value.to_lowercase());
        let character = self.load_character(entity, actor.as_deref())?;

        let actor_entity =
            ThornDeformable::new(&self.scene_frame, &self.rc(), entity, character.clone());
        let character_base = character.support_object_base();
        character_base.light_group.set(base.light_group.get());
        character_base.sort_group.set(base.sort_group.get());
        character_base.render_type.set(ThornRenderType::Model);
        *actor_entity.speaker_name.borrow_mut() = base.label.borrow().clone();
        if actor
            .as_deref()
            .is_some_and(|actor| eq_ignore_case(actor, "player"))
        {
            self.player_bound.set(true);
            *self.player.borrow_mut() = Some(character.clone());
            self.player_csys.copy_from(&actor_entity.get_frame());
            self.player_floor_height.set(character.get_floor_height());
            *self.deformable.borrow_mut() = actor_entity.get_deformable();
        }
        Some(actor_entity)
    }
    pub fn create_sound(&self, entity: &Rc<dyn ThornEntity>) -> Option<Rc<dyn ThornComponent>> {
        if Self::is_reference(entity) {
            return None;
        }

        let base = entity.base();
        let sound = ThornSound::new(&self.scene_frame, &self.rc(), entity);
        let spatial = base.is_3d_sound.get();

        let mut template_name = base.template_name.borrow().clone();
        let mut voice = false;
        if Self::has_prefix(template_name.as_deref(), Self::VOICE_PROFILE_PREFIX) {
            voice = true;
            template_name = template_name.map(|template_name| {
                let mut rest = template_name[Self::VOICE_PROFILE_PREFIX.len()..].chars();
                rest.next();
                rest.as_str().to_string()
            });
        }
        sound.init(template_name, voice);

        if voice {
            let speaker = base.user_string("speaker");
            if speaker.is_none() {
                Log::error(&format!(
                    "Voice profile sound {} in script {} needs a speaker property",
                    base.template_name.borrow().as_deref().unwrap_or(""),
                    self.name.borrow().as_deref().unwrap_or("")
                ));
            }
            sound.set_speaker(speaker);
        }
        sound.sequence_volume.set(self.sequence_volume.get());
        sound.spatial.set(spatial);
        Some(sound)
    }
    pub fn create_particle_system(
        &self,
        entity: &Rc<dyn ThornEntity>,
    ) -> Option<Rc<dyn ThornComponent>> {
        if Self::is_reference(entity) {
            return None;
        }

        let particle_system = ThornParticleSystem::new(&self.scene_frame, &self.rc(), entity);
        let template_name = entity.base().template_name.borrow().clone();
        particle_system.set_effect(template_name.as_deref());
        Some(particle_system)
    }
    pub fn load_compound(
        &self,
        entity: &Rc<dyn ThornEntity>,
        model: &mut Option<Rc<dyn SupportObject>>,
        instance: &mut Option<Rc<EngineInstance>>,
        scripts: &mut Option<Rc<RefCell<ScriptSet>>>,
        origin: &Rc<Csys>,
        owned: &mut bool,
    ) {
        *model = None;
        *instance = None;
        *scripts = None;
        origin.set_identity();
        *owned = false;

        let base = entity.base();
        let label = base.label.borrow().clone();
        if Self::is_reference(entity) {
            let Some(prop) = self.room.find_prop(label.as_deref()) else {
                Log::error(&format!(
                    "Cannot find referenced prop {} in the set layer",
                    label.unwrap_or_default()
                ));
                return;
            };
            *instance = prop.get_instance();
            *scripts = prop.get_script_set();
            *model = Some(prop);
            return;
        }

        let category =
            PetalInterfaceDatabase::get_category(base.user_string("category").as_deref());
        if category == PetalCategory::Ship && Self::template_is(entity, Self::PLAYER_SHIP) {
            if ShipObject::get_player().is_none() {
                Log::error("No player ship");
            }
            let ship = ShipObject::required_player();
            *instance = ship.get_instance();
            *scripts = None;
            let ship_instance = ship.get_instance();
            let ship_hardpoints = ship.get_hardpoints();
            origin.copy_from(&ShipObject::get_hardpoint_csys(
                &ship_hardpoints,
                "HpMount",
                ship_instance.as_ref(),
            ));
            *model = Some(ship);
            return;
        }

        let description = PropDescription::new();
        *description.archetype.borrow_mut() = base.template_name.borrow().clone();
        *description.name.borrow_mut() = label.clone();
        description.category.set(category);
        description.csys.position.set(base.position.get());
        description.csys.orientation.set(base.orientation.get());
        description.set_loadout(base.user_string("loadout").unwrap_or_default());

        let new_prop = PropObject::new(Some(&self.room), &description);
        *model = Some(new_prop.clone());
        *instance = new_prop.get_instance();
        *scripts = new_prop.get_script_set();
        *owned = true;
        if !self.room_props.get() {
            self.sequence.add_object(new_prop, label.as_deref());
        } else {
            self.room.add_prop(&new_prop);
        }
    }
    pub fn load_character(
        &self,
        entity: &Rc<dyn ThornEntity>,
        actor: Option<&str>,
    ) -> Option<Rc<CharacterObject>> {
        let mut is_player = false;
        let mut is_vendor = false;
        if let Some(actor) = actor {
            is_player = eq_ignore_case(actor, "player");
            is_vendor = eq_ignore_case(actor, "bartender")
                || eq_ignore_case(actor, "trader")
                || eq_ignore_case(actor, "shipdealer")
                || eq_ignore_case(actor, "equipment");
        }

        let character;
        if is_player {
            character = self.room.find_player_character();
            if character.is_none() {
                Log::error("Player hardpoint is missing, so script cannot connect to the player.");
            }
        } else if is_vendor {
            character = self.room.find_character_at(actor);
        } else {
            let bound = match self.binding_method.get() {
                ScriptBinding::FirstCharacter => self.bindings().first(),
                ScriptBinding::ByName => actor.and_then(|actor| self.bindings().find(Some(actor))),
                ScriptBinding::None => None,
            };
            let bound = bound.or_else(|| {
                self.sequence.find_character(actor).map(|found| {
                    let found: Rc<dyn Any> = found;
                    found
                        .downcast::<CharacterObject>()
                        .unwrap_or_else(|_| panic!("Specified cast is not valid."))
                })
            });
            character = Some(bound.unwrap_or_else(|| {
                let base = entity.base();
                let properties = CharacterProperties::new();
                CostumeDescriptions::required().get_costume(
                    base.template_name.borrow().as_deref(),
                    &mut properties.costume.borrow_mut(),
                );
                let frame = Csys::new();
                frame.position.set(base.position.get());
                frame.orientation.set(base.orientation.get());
                let created =
                    CharacterObject::create(&properties, None, -1, Some(&self.room), true, &frame);
                self.sequence.add_character(created.clone(), actor);
                created
            }));
        }

        if let Some(character) = &character {
            character.begin_scripted(self.keep_script.get());
        }
        character
    }
    pub fn create_components(&self) {
        let entities = self.required_engine().entities();
        let count = entities.len();
        *self.components.borrow_mut() = vec![None; count];
        self.component_count.set(count as i32);
        let mut scene: Option<Rc<ThornScene>> = None;
        for (entity_index, entity) in entities.iter().enumerate() {
            let base = entity.base();
            let reference = Self::is_reference(entity);
            let lit_ambient = base.lit_ambient.get();
            let lit_dynamic = base.lit_dynamic.get();
            let fog = base.user_string("nofog").is_none();
            let running_lights = base.user_string("running_lights").is_some();
            let priority = base.user_string("priority");
            if priority.is_some() && !RtcSlider::is_enabled(priority.as_deref()) {
                continue;
            }

            let component: Option<Rc<dyn ThornComponent>> = match base.entity_type.get() {
                ThornEntityType::Scene => {
                    let mut start = 0.0;
                    let mut string_id = 0;
                    let has_start = ThornScripts::get_user_float(entity, "TextStart", &mut start);
                    let has_string =
                        ThornScripts::get_user_int(entity, "TextString", &mut string_id);
                    if has_start && has_string {
                        NeuroNetArrivalText::show_string(start, StringId(string_id as u32));
                    }
                    if let Some(priority) = &priority {
                        self.camera_priority
                            .set(Numbers::parse_clamped_int(priority));
                    }
                    let thorn_scene = ThornScene::new(&self.scene_frame, &self.rc(), entity);
                    scene = Some(thorn_scene.clone());
                    Some(thorn_scene)
                }
                ThornEntityType::Marker => self.create_marker(entity),
                ThornEntityType::Sound => {
                    if reference {
                        Some(ThornReference::new(
                            &self.scene_frame,
                            &self.rc(),
                            entity,
                            Self::find_referenced(entity, "sound").as_ref(),
                        ))
                    } else if !Self::template_is(entity, Self::PLAYER_SHIP_SOUND) {
                        self.create_sound(entity)
                    } else {
                        Some(ThornPlayerEngineSound::new(
                            &self.scene_frame,
                            &self.rc(),
                            entity,
                        ))
                    }
                }
                ThornEntityType::Deformable => self.create_deformable(entity),
                ThornEntityType::Compound => self.create_compound(entity),
                ThornEntityType::Monitor => self.create_monitor(entity),
                ThornEntityType::Camera if reference => self.create_camera_reference(entity),
                ThornEntityType::Camera => self.create_camera(entity),
                ThornEntityType::Light if reference => Some(ThornReference::new(
                    &self.scene_frame,
                    &self.rc(),
                    entity,
                    Self::find_referenced(entity, "light").as_ref(),
                )),
                ThornEntityType::Light => {
                    Some(ThornLight::new(&self.scene_frame, &self.rc(), entity))
                }
                ThornEntityType::ParticleSystem => {
                    if priority.is_none() && !RtcSlider::is_enabled(Some("script_particles")) {
                        None
                    } else if Self::template_is(entity, Self::PLAYER_SHIP_ENGINES) {
                        Some(ThornPlayerEngineEffect::new(
                            &self.scene_frame,
                            &self.rc(),
                            entity,
                        ))
                    } else if !Self::template_is(entity, Self::PLAYER_SHIP_HOVER)
                        || ShipObject::get_player().is_some()
                    {
                        self.create_particle_system(entity)
                    } else {
                        None
                    }
                }
                _ => None,
            };

            if let Some(component) = &component {
                component.set_lighting(lit_ambient, lit_dynamic, fog, running_lights);
            }
            self.components.borrow_mut()[entity_index] = component;
        }

        let mut components = self.components.borrow().clone();
        for component in components.clone().into_iter().flatten() {
            component.set_scene(scene.clone());
            component.link(&mut components, count as i32);
        }

        for (component, entity) in components.iter().zip(&entities) {
            if let Some(component) = component {
                let control: Rc<dyn ThornControl> = component.clone();
                entity.bind(control);
            }
        }

        for (component, entity) in components.iter().zip(&entities) {
            let Some(component) = component else {
                continue;
            };

            if component.is_background() || Self::is_reference(entity) {
                continue;
            }

            let base = entity.base();
            let r#type = base.entity_type.get();
            if r#type == ThornEntityType::Camera {
                let camera_properties = entity
                    .downcast_ref::<ThornCameraEntity>()
                    .expect("Specified cast is not valid.")
                    .properties
                    .get();
                component.set_horizontal_fov(camera_properties.horizontal_fov);
                component.set_near_plane_distance(camera_properties.near_plane);
                component.set_far_plane_distance(camera_properties.far_plane);
            } else if r#type == ThornEntityType::Sound {
                let sound_properties = entity
                    .downcast_ref::<ThornSoundEntity>()
                    .expect("Specified cast is not valid.")
                    .properties
                    .get();
                component
                    .set_properties(sound_properties, PropertySet::<AudioPropertyIndex>::all());
            }

            if self.place_entities.get() {
                if r#type == ThornEntityType::Compound
                    || r#type == ThornEntityType::Deformable
                    || r#type == ThornEntityType::Camera
                    || r#type == ThornEntityType::Sound
                    || r#type == ThornEntityType::ParticleSystem
                {
                    component.set_position(base.position.get());
                    component.set_orientation(base.orientation.get());
                }
                if r#type == ThornEntityType::Deformable {
                    component.set_floor_height(
                        entity
                            .downcast_ref::<ThornCompoundEntity>()
                            .expect("Specified cast is not valid.")
                            .floor_height
                            .get(),
                    );
                }
            }

            if r#type == ThornEntityType::Marker {
                self.place_marker(entity, component);
            } else if r#type == ThornEntityType::Camera {
                let camera_properties = entity
                    .downcast_ref::<ThornCameraEntity>()
                    .expect("Specified cast is not valid.")
                    .properties
                    .get();
                self.place_camera(entity, component, camera_properties);
            }
        }
    }
    pub fn get_event_sound(
        &self,
        sound_event: &Rc<ThornSoundEvent>,
        event_sound: &Rc<ScriptEventSound>,
    ) -> bool {
        let event_base = sound_event.base();
        event_sound.end.set(
            event_base
                .event_time
                .get()
                .wrapping_add(event_base.duration.get() as u32),
        );
        event_sound.r#loop.set(sound_event.r#loop.get());

        let entity = event_base.entity();
        let base = entity.base();
        if base.entity_type.get() != ThornEntityType::Sound || Self::is_reference(entity) {
            return false;
        }

        event_sound.spatial.set(base.is_3d_sound.get());
        if Self::template_is(entity, Self::PLAYER_SHIP_SOUND) {
            return false;
        }

        let Some(sound) = self.components.borrow()[base.index() as usize].clone() else {
            return false;
        };
        let sound: Rc<dyn Any> = sound;
        let sound = sound
            .downcast::<ThornSound>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        *event_sound.archetype.borrow_mut() = sound.archetype.borrow().clone();
        *event_sound.entity.borrow_mut() = Some(sound);
        true
    }
    pub fn load_sounds(&self) {
        let Some(engine) = self.engine.borrow().clone() else {
            return;
        };

        for event in engine.events() {
            let event_sound = ScriptEventSound::new();
            if let Some(sound_event) = event.downcast_rc::<ThornSoundEvent>()
                && self.get_event_sound(&sound_event, &event_sound)
            {
                let sound = ScriptSound::new(sound_event);
                sound.event_sound.copy_from(&event_sound);
                self.sounds.borrow_mut().push(sound);
            }
        }
    }
    pub fn start_sounds(&self) {
        let sounds = self.sounds.borrow().clone();
        for sound in sounds {
            if sound.loaded.get() {
                continue;
            }

            let archetype = sound.event_sound.archetype.borrow().clone();
            if let Some(archetype) = archetype {
                if !archetype.is_streamed() {
                    archetype.add_ref();
                } else {
                    let parameters = Self::get_play_options(&sound.event_sound, 0);
                    let mut instance = None;
                    Sound::play_instance(Some(&archetype), Some(&parameters), &mut instance, true);
                    *sound.instance.borrow_mut() = instance;
                }
            }
            sound.loaded.set(true);
        }
    }
    pub fn get_sound_overrun(&self) -> i32 {
        let mut overrun = 0;
        let time = self.required_engine().current_time();
        let sounds = self.sounds.borrow().clone();
        for sound in sounds {
            let entity = sound.event_sound.entity.borrow().clone();
            if entity.is_some_and(|entity| entity.is_finished()) {
                let left = sound.event_sound.end.get().wrapping_sub(time) as i32;
                if left > overrun {
                    overrun = left;
                }
            }
        }
        overrun
    }
    pub fn stop_sounds(&self) {
        let sounds = self.sounds.borrow().clone();
        for sound in sounds {
            if !sound.loaded.get() {
                continue;
            }

            let archetype = sound.event_sound.archetype.borrow().clone();
            if let Some(archetype) = archetype {
                if !archetype.is_streamed() {
                    archetype.release();
                } else {
                    let instance = sound.instance.borrow().clone();
                    if let Some(instance) = instance {
                        instance.stop();
                        instance.release();
                        *sound.instance.borrow_mut() = None;
                    }
                }
            }
            sound.loaded.set(false);
        }
    }
    pub fn remove_sound(&self, sound: Option<&Rc<dyn SoundSource>>) {
        let Some(sound) = sound else {
            return;
        };

        let index = self.sounds.borrow().iter().position(|entry| {
            entry
                .instance
                .borrow()
                .as_ref()
                .is_some_and(|instance| Rc::ptr_eq(instance, sound))
        });
        if let Some(index) = index {
            self.sounds.borrow_mut().remove(index);
        }
    }
    pub fn play_sound(
        &self,
        sound_event: &Rc<ThornSoundEvent>,
        offset: i32,
    ) -> Option<Rc<dyn SoundSource>> {
        let sounds = self.sounds.borrow().clone();
        for sound in sounds {
            if Rc::ptr_eq(&sound.event, sound_event) {
                let Some(instance) = sound.instance.borrow().clone() else {
                    break;
                };
                let streamed: Rc<dyn Any> = instance.clone();
                let streamed = streamed
                    .downcast::<SoundStreamedSource>()
                    .unwrap_or_else(|_| panic!("Specified cast is not valid."));
                let archetype = sound.event_sound.archetype.borrow().clone();
                streamed.start_stream(archetype.as_ref(), offset);
                sound.loaded.set(false);
                return sound.instance.borrow().clone();
            }
        }

        let mut instance = None;
        let event_sound = ScriptEventSound::new();
        if self.get_event_sound(sound_event, &event_sound) {
            let parameters = Self::get_play_options(&event_sound, offset);
            let archetype = event_sound.archetype.borrow().clone();
            Sound::play_instance(archetype.as_ref(), Some(&parameters), &mut instance, false);
        }
        instance
    }
    pub fn start(
        &self,
        engine: Option<Rc<ThornPlayer>>,
        name: Option<String>,
        options: ThornScriptStart,
    ) {
        let ThornScriptStart {
            binding_method,
            looping,
            keep_script,
            place_entities,
            camera_priority,
            fade_out,
            trigger,
            room_props,
            sequence_volume,
        } = options;
        *self.engine.borrow_mut() = engine.clone();
        self.binding_method.set(binding_method);
        self.looping.set(looping);
        self.keep_script.set(keep_script);
        self.place_entities.set(place_entities);
        self.camera_priority.set(camera_priority);
        self.room_props.set(room_props);
        self.fade_out.set(fade_out);
        self.faded.set(false);
        self.sequence_volume.set(sequence_volume);
        *self.trigger.borrow_mut() = trigger;
        *self.name.borrow_mut() = name;

        if let Some(engine) = engine {
            self.duration.set(engine.duration());
            self.create_components();
            self.load_sounds();
            self.start_sounds();
            engine.set_looping(looping);
            engine.start(0);
            engine.update(0);
        }
    }
    pub fn update(&self, milliseconds: i32) -> bool {
        let Some(engine) = self.engine.borrow().clone() else {
            self.done.set(true);
            return self.done.get();
        };

        if !self.done.get() {
            if !self.finished.get() {
                engine.update(milliseconds + self.get_sound_overrun());
                let time = engine.current_time();
                if !self.looping.get() && time >= self.duration.get() {
                    self.done.set(true);
                }
                if self.fade_out.get() && !self.faded.get() {
                    let seconds = (self.duration.get().wrapping_sub(time) as f64 * 0.001) as f32;
                    if seconds <= ScreenFade::duration() {
                        if seconds > 0.0 {
                            ScreenFade::fade(1.0, (1.0 / seconds as f64) as f32);
                        } else {
                            ScreenFade::set_alpha_f32(1.0);
                        }
                        self.faded.set(true);
                    }
                }
            } else {
                engine.update(self.duration.get().wrapping_sub(engine.current_time()) as i32);
                if self.fade_out.get() {
                    ScreenFade::set_alpha_f32(1.0);
                    self.faded.set(true);
                }
                self.done.set(true);
                self.finished.set(false);
            }
        }

        if self.done.get() {
            engine.update(100);
            if self.fade_out.get() {
                ScreenFade::set_alpha_f32(1.0);
                self.faded.set(true);
            }
        }
        self.done.get()
    }
    pub fn restart(&self) {
        let engine = self.engine.borrow().clone();
        if let Some(engine) = engine {
            engine.stop();
            engine.start(0);
        }
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        for entity_index in 0..self.component_count.get() as usize {
            let component = self.components.borrow()[entity_index].clone();
            if let Some(component) = component {
                component.draw(camera);
            }
        }
    }
    pub fn set_connected(&self, entity_index: i32, connected: bool) {
        let component = self.components.borrow()[entity_index as usize].clone();
        let instance = Required::require(component.as_ref()).get_instance();
        self.sequence
            .set_object_connected(instance.as_ref(), connected);
    }
    pub fn finish(&self) {
        self.finished.set(true);
    }
    pub fn advance(&self, fraction: f32) {
        let left = self
            .duration
            .get()
            .wrapping_sub(self.required_engine().current_time());
        if left != 0 {
            let mut milliseconds =
                FloatConversion::double_to_int(((left as f32 * fraction) as f64 + 0.5).floor());
            if fraction >= 1.0 {
                milliseconds += 1;
            }
            self.update(milliseconds);
        }
    }
    pub fn request_motion_scripts(engine: Option<&Rc<ThornPlayer>>, request: bool) {
        let Some(engine) = engine else {
            return;
        };

        for event in engine.events() {
            if let Some(motion) = event.downcast_ref::<ThornMotionEvent>() {
                let script_name = motion.script_name.borrow().clone();
                if request {
                    CharacterScripts::get().request_scripts(script_name.as_deref());
                } else {
                    CharacterScripts::get().release_scripts_name(script_name.as_deref());
                }
            }
        }
    }
    pub fn find_background_sounds(engine: Option<&Rc<ThornPlayer>>) -> (bool, bool) {
        let mut ambient = false;
        let mut music = false;
        let Some(engine) = engine else {
            return (ambient, music);
        };

        for entity in engine.entities() {
            if entity.base().entity_type.get() != ThornEntityType::Sound {
                continue;
            }
            if Self::template_is(&entity, Self::BACKGROUND_AMBIENT) {
                ambient = true;
            } else if Self::template_is(&entity, Self::BACKGROUND_MUSIC) {
                music = true;
            }
        }
        (ambient, music)
    }
    fn find_referenced(entity: &Rc<dyn ThornEntity>, kind: &str) -> Option<Rc<dyn ThornComponent>> {
        let base = entity.base();
        let label = base.label.borrow().clone();
        let found =
            ScriptSequenceController::instance().find(base.entity_type.get(), label.as_deref());
        if found.is_none() {
            Log::warning(&format!(
                "invalid {kind} reference to name {}",
                label.unwrap_or_default()
            ));
        }
        found
    }
    pub fn is_reference(entity: &Rc<dyn ThornEntity>) -> bool {
        entity.base().is_reference.get()
    }
    pub fn has_prefix(text: Option<&str>, prefix: &str) -> bool {
        starts_with_ignore_case(text.unwrap_or(""), prefix)
    }
    pub fn get_play_options(event_sound: &Rc<ScriptEventSound>, offset: i32) -> Rc<PlayOptions> {
        let parameters = PlayOptions::new();
        parameters
            .streamed
            .set(event_sound.required_archetype().is_streamed());
        parameters.is3d.set(event_sound.spatial.get());
        parameters.r#loop.set(event_sound.r#loop.get());
        parameters.offset_milliseconds.set(offset);
        parameters
    }
}
