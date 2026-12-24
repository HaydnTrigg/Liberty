use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::bases::CharacterHotspot;
use crate::bases::CharacterObjectDescription;
use crate::bases::CharacterPart;
use crate::bases::CharacterVendor;
use crate::bases::DeformableModel;
use crate::bases::Hotspot;
use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::bases::RoomObject;
use crate::bases::ScriptBinding;
use crate::bases::ScriptSequence;
use crate::bases::ScriptSequenceController;
use crate::bases::ScriptedState;
use crate::bases::SequenceDoneCallback;
use crate::bases::SupportObject;
use crate::bases::SupportObjectBase;
use crate::bases::support_object_delete;
use crate::common::ArchetypeClientMaterialLibraryFile;
use crate::common::EngineCameraBase;
use crate::common::FrameTiming;
use crate::common::ModelLoader;
use crate::common::Mouse;
use crate::common::Required;
use crate::common::ResourceStrings;
use crate::interface::MouseRay;
use crate::interface::WindowControlBase;
use crate::interface::WindowManager;
use crate::screens::Player;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use glam::{Mat3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::PartName;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_game::GameRandom;
use liberty_game::common::AccessoryDescription;
use liberty_game::common::Bodypart;
use liberty_game::common::CharacterPlacementInfo;
use liberty_game::common::CharacterProperties;
use liberty_game::common::CompoundInstances;
use liberty_game::common::Costume;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::CostumePart;
use liberty_game::common::Csys;
use liberty_game::common::Gender;
use liberty_game::common::HardpointSummary;
use liberty_game::common::HotspotBehavior;
use liberty_game::common::IGameId;
use liberty_game::common::LoadingProgress;
use liberty_game::common::Occupancy;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::RtcSlider;
use liberty_game::common::SequenceScriptType;
use liberty_game::common::SetpointProperties;
use liberty_game::common::StringId;
use liberty_game::common::ThornRenderType;
use liberty_game::common::ThornScripts;
use liberty_game::common::UniqueCacheString;
use liberty_game::common::VisitState;
use liberty_platform::Log;
use liberty_platform::ends_with_ignore_case;
use liberty_platform::eq_ignore_case;
use liberty_rendering::characters::DeformableObject;
use liberty_rendering::characters::ScriptLinkRef;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CHARACTER_OBJECT_LINE_BUFFER: RefCell<String> = RefCell::new("".to_string());
}

pub struct CharacterObject {
    pub this: Weak<Self>,
    pub base: SupportObjectBase,
    pub model: Rc<DeformableModel>,
    pub properties: Rc<CharacterProperties>,
    pub place: RefCell<Option<Rc<CharacterPlacementInfo>>>,
    pub place_index: Cell<i32>,
    pub drawn_lods: RefCell<Vec<i32>>,
    pub accessories: RefCell<Vec<Option<Rc<EngineInstance>>>>,
    pub accessory_hardpoints: Vec<Rc<HardpointSummary>>,
    pub accessory_count: Cell<i32>,
    pub hotspot: RefCell<Option<Rc<CharacterHotspot>>>,
    pub hover: Cell<bool>,
    pub name: RefCell<Option<String>>,
    pub vendor: Cell<CharacterVendor>,
    pub hardpoints: Rc<HardpointSummary>,
    pub parts: Vec<Rc<CharacterPart>>,
    pub sequence: RefCell<Option<Rc<ScriptSequence>>>,
    pub script_name: RefCell<Option<String>>,
    pub started: Cell<bool>,
    pub scripted_state: Cell<ScriptedState>,
    pub motions: Cell<i32>,
    pub aims: Cell<i32>,
    pub dirty: Cell<bool>,
    pub last_position: Cell<Vec3>,
    pub last_orientation: Cell<Mat3>,
    pub has_last: Cell<bool>,
    pub uses_shared_model: Cell<bool>,
}

impl CharacterObject {
    const BEHAVIOR_CURSORS: [&str; 6] = [
        "talk_blowoff",
        "talk_bribe",
        "talk_rumor",
        "talk_mission",
        "talk_info",
        "talk_story",
    ];
    pub const MY_FACTION_MALE_LINE: &str = "$BGCS_My_Faction_ML";
    pub const MY_FACTION_FEMALE_LINE: &str = "$BGCS_My_Faction_FM";
    pub const FACTION_REBUFF_MALE_LINE: &str = "$BGCS_Faction_Rebuff_ML";
    pub const FACTION_REBUFF_FEMALE_LINE: &str = "$BGCS_Faction_Rebuff_FM";
    pub const BASE_NAME_LINE: &str = "$BGCS_Base_Name";
    pub const BASE_RUN_BY_LINE: &str = "$BGCS_Base_Run_By";
    pub const MAX_FOUND_PARTS: i32 = 5;
    pub const MAX_ACCESSORIES: i32 = 8;
    pub fn with_line_buffer<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        CHARACTER_OBJECT_LINE_BUFFER.with(f)
    }
    pub fn hotspot(&self) -> Rc<CharacterHotspot> {
        self.hotspot
            .borrow()
            .clone()
            .expect("The character has no hotspot.")
    }
    fn is_line(line: Option<&str>, name: &str) -> bool {
        line.is_some_and(|line| eq_ignore_case(line, name))
    }
    pub fn new(
        room: Option<&Rc<RoomObject>>,
        description: &Rc<CharacterObjectDescription>,
    ) -> Rc<Self> {
        let accessory_hardpoints: Vec<Rc<HardpointSummary>> = (0..Self::MAX_ACCESSORIES)
            .map(|_| HardpointSummary::new())
            .collect();
        for summary in &accessory_hardpoints {
            summary.clear();
        }
        let hardpoints = HardpointSummary::new();
        hardpoints.clear();
        let character = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SupportObjectBase::new(room.cloned()),
            model: DeformableModel::new(),
            properties: CharacterProperties::new(),
            place: RefCell::new(None),
            place_index: Cell::new(0),
            drawn_lods: RefCell::new(vec![-1; DeformableModel::PART_COUNT as usize]),
            accessories: RefCell::new(vec![None; Self::MAX_ACCESSORIES as usize]),
            accessory_hardpoints,
            accessory_count: Cell::new(0),
            hotspot: RefCell::new(None),
            hover: Cell::new(false),
            name: RefCell::new(None),
            vendor: Cell::new(CharacterVendor::None),
            hardpoints,
            parts: (0..Self::MAX_FOUND_PARTS)
                .map(|_| CharacterPart::new())
                .collect(),
            sequence: RefCell::new(None),
            script_name: RefCell::new(None),
            started: Cell::new(false),
            scripted_state: Cell::new(ScriptedState::Own),
            motions: Cell::new(0),
            aims: Cell::new(0),
            dirty: Cell::new(false),
            last_position: Cell::new(Vec3::default()),
            last_orientation: Cell::new(Mat3::default()),
            has_last: Cell::new(false),
            uses_shared_model: Cell::new(false),
        });
        SupportObjectBase::register(character.clone());
        character.init(description);
        character
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_deformable(&self) -> Option<Rc<DeformableObject>> {
        self.model.deformable.borrow().clone()
    }
    pub fn has_costume(costume: &Costume) -> bool {
        costume.head != 0
            || costume.body != 0
            || costume.left_hand != 0
            || costume.right_hand != 0
            || costume.accessory_count() > 0
    }
    pub fn create(
        properties: &Rc<CharacterProperties>,
        place: Option<Rc<CharacterPlacementInfo>>,
        index: i32,
        room: Option<&Rc<RoomObject>>,
        unplaced: bool,
        csys: &Rc<Csys>,
    ) -> Rc<CharacterObject> {
        let description = CharacterObjectDescription::new();
        description.properties.copy_from(properties);
        *description.place.borrow_mut() = place;
        description.index.set(index);
        description.unplaced.set(unplaced);
        description
            .csys
            .initialize(csys.position.get(), csys.orientation.get());
        CharacterObject::new(room, &description)
    }
    pub fn relative_csys(viewpoint: &Rc<Csys>, frame: &Rc<Csys>) -> Rc<Csys> {
        Csys::multiply(frame, &viewpoint.get_inverse())
    }
    pub fn start_behavior(
        character: &Rc<CharacterObject>,
        room: &Rc<RoomObject>,
        place: Option<&Rc<CharacterPlacementInfo>>,
        behavior_id: u32,
        callback: Option<SequenceDoneCallback>,
    ) {
        let name = place.and_then(|place| place.name.borrow().clone());

        let behaviors = LocationController::instance().get_script_behaviors(room.room.get());
        let Some(behavior) = behaviors.and_then(|behaviors| behaviors.find(behavior_id)) else {
            return;
        };

        let sequence = ScriptSequenceController::instance().create(room, false);
        let csys = Csys::new();
        csys.set_identity();
        for script_index in 0..behavior.script_line_count.get() as usize {
            let line = behavior.script_lines.borrow()[script_index].clone();
            if !line.is_empty() {
                let r#type = behavior.script_line_types.borrow()[script_index];
                sequence.add_script_csys_engine(Some(line), r#type, &csys, None);
            }
        }
        sequence.set_offer(
            behavior.offer_kind.get(),
            behavior.user.get(),
            behavior.response_type.get(),
            &behavior.offer_text,
            &behavior.offer_information,
        );

        let binding;
        if behavior.bind_character.get() {
            binding = ScriptBinding::FirstCharacter;
            sequence.bindings.add(Some(character.clone()), None);
        } else {
            binding = ScriptBinding::ByName;
            for actor_index in 0..behavior.character_count.get() as usize {
                let actor = room.find_character(behavior.characters.borrow()[actor_index]);
                sequence
                    .bindings
                    .add(actor, Some(&behavior.fixtures.borrow()[actor_index]));
            }
        }

        sequence.binding_method.set(binding);
        sequence.uses_letterbox.set(true);
        sequence.place_entities.set(behavior.place_entities.get());
        sequence.set_name(name);
        sequence.camera_priority.set(0);
        sequence.fade_ambience.set(true);
        sequence.fade_music.set(true);
        *sequence.callback.borrow_mut() = callback;
        sequence.location.set(behavior.relocate_location.get());
        sequence.skippable.set(behavior.skippable.get());
        sequence.rtc.set(behavior.rtc.get());
        let vendor = character.vendor.get();
        sequence.transition.set(
            vendor == CharacterVendor::Trader
                || vendor == CharacterVendor::ShipDealer
                || vendor == CharacterVendor::EquipmentDealer,
        );
        sequence.start();
    }
    pub fn same_bits(first: f32, second: f32) -> bool {
        first.to_bits() == second.to_bits()
    }
    pub fn same_bits_vector_vector(first: Vec3, second: Vec3) -> bool {
        Self::same_bits(first.x, second.x)
            && Self::same_bits(first.y, second.y)
            && Self::same_bits(first.z, second.z)
    }
    pub fn same_bits_matrix3_matrix3(first: Mat3, second: Mat3) -> bool {
        Self::same_bits(first.x_axis.x, second.x_axis.x)
            && Self::same_bits(first.y_axis.x, second.y_axis.x)
            && Self::same_bits(first.z_axis.x, second.z_axis.x)
            && Self::same_bits(first.x_axis.y, second.x_axis.y)
            && Self::same_bits(first.y_axis.y, second.y_axis.y)
            && Self::same_bits(first.z_axis.y, second.z_axis.y)
            && Self::same_bits(first.x_axis.z, second.x_axis.z)
            && Self::same_bits(first.y_axis.z, second.y_axis.z)
            && Self::same_bits(first.z_axis.z, second.z_axis.z)
    }
    pub fn on_behavior_ended(character: &Rc<CharacterObject>, _aborted: bool) {
        character.open_vendor_window();
    }
    fn forget_sequence(&self) {
        *self.sequence.borrow_mut() = None;
        self.started.set(false);
        *self.script_name.borrow_mut() = None;
    }
    pub fn stop_script(&self) {
        let sequence = self.sequence.borrow().clone();
        if sequence.is_some() {
            ScriptSequenceController::instance().destroy(sequence.as_ref());
            self.forget_sequence();
        }
    }
    pub fn set_script(&self, script: Option<String>, place_entities: bool) {
        if let Some(script) = &script
            && self
                .script_name
                .borrow()
                .as_ref()
                .is_some_and(|script_name| eq_ignore_case(script, script_name))
        {
            return;
        }

        self.stop_script();
        *self.script_name.borrow_mut() = script.clone();
        let sequence = self.create_sequence(script.as_deref(), place_entities);
        *self.sequence.borrow_mut() = sequence.clone();
        if self.scripted_state.get() == ScriptedState::Own
            && let Some(sequence) = sequence
        {
            sequence.start();
            self.started.set(true);
        }
    }
    pub fn init(&self, description: &Rc<CharacterObjectDescription>) {
        LoadingProgress::refresh();

        self.properties.copy_from(&description.properties);
        let place = description.place.borrow().clone();
        *self.place.borrow_mut() = place.clone();
        self.place_index.set(description.index.get());
        self.uses_shared_model
            .set(self.properties.occupancy.get() == Occupancy::Player);

        self.vendor.set(CharacterVendor::None);
        if let Some(place) = place {
            let setpoint = SetpointProperties::new();
            setpoint.extract_from_name(&place.required_name());
            let role = setpoint.role.borrow().clone();
            if eq_ignore_case(&role, "bartender") {
                self.vendor.set(CharacterVendor::Bartender);
            } else if eq_ignore_case(&role, "trader") {
                self.vendor.set(CharacterVendor::Trader);
            } else if eq_ignore_case(&role, "shipdealer") {
                self.vendor.set(CharacterVendor::ShipDealer);
            } else if eq_ignore_case(&role, "equipment") {
                self.vendor.set(CharacterVendor::EquipmentDealer);
            }
        }

        let costumes = CostumeDescriptions::required();
        let costume = self.properties.costume.borrow().clone();
        let mut parts: Vec<Option<Rc<Bodypart>>> = vec![None; DeformableModel::PART_COUNT as usize];
        parts[CostumePart::Body as usize] = costumes.find_bodypart(CostumePart::Body, costume.body);
        parts[CostumePart::Head as usize] = costumes.find_bodypart(CostumePart::Head, costume.head);
        parts[CostumePart::LeftHand as usize] =
            costumes.find_bodypart(CostumePart::LeftHand, costume.left_hand);
        parts[CostumePart::RightHand as usize] =
            costumes.find_bodypart(CostumePart::RightHand, costume.right_hand);

        let accessory_ids = costume.accessories();
        let accessory_count = costume.accessory_count() as usize;
        let accessory_list: Vec<Option<Rc<AccessoryDescription>>> = accessory_ids
            [..accessory_count]
            .iter()
            .map(|id| costumes.find_accessory(*id))
            .collect();

        if !self.uses_shared_model.get() {
            self.model.load(&parts);
        } else {
            let shared = DeformableModel::shared();
            let loaded = shared.deformable.borrow().is_some();
            if !loaded {
                shared.load(&parts);
            }
            self.model.copy_from(&shared);
        }

        let root = self.get_instance();
        if root.is_some() {
            if let Some(deformable) = self.get_deformable() {
                deformable.set_position(description.csys.position.get());
            }
            self.set_floor_height(description.csys.position.get().y);
            if let Some(deformable) = self.get_deformable() {
                deformable.set_orientation(description.csys.orientation.get());
            }
        }

        self.hardpoints.analyze_instance(root.as_ref());
        LoadingProgress::refresh();

        for (accessory_index, item) in accessory_list.iter().enumerate() {
            let Some(item) = item.as_ref().filter(|item| !item.mesh.borrow().is_empty()) else {
                continue;
            };

            let material_libraries: Vec<Rc<ArchetypeClientMaterialLibraryFile>> = item
                .materials
                .borrow()
                .iter()
                .map(|material| {
                    ArchetypeClientMaterialLibraryFile::new(
                        UniqueCacheString::new_text(Some(material)),
                        -1,
                    )
                })
                .collect();
            let accessory = ModelLoader::load_instance(
                item.get_mesh().as_deref(),
                None,
                Some(&material_libraries),
                Some(&mut self.base.materials.borrow_mut()),
            );
            self.accessories.borrow_mut()[accessory_index] = accessory.clone();
            let accessory_hardpoints = &self.accessory_hardpoints[accessory_index];
            accessory_hardpoints.analyze_instance(accessory.as_ref());

            if accessory.is_some() {
                let character_hardpoint = item.character_hardpoint.borrow().clone();
                let accessory_hardpoint = item.accessory_hardpoint.borrow().clone();
                let parent = self.hardpoints.find_name(Some(&character_hardpoint));
                let child = accessory_hardpoints.find_name(Some(&accessory_hardpoint));
                if parent != -1 && child != -1 {
                    EngineHost::engine().hardpoints().connect(
                        self.hardpoints.get_instance(parent).as_ref(),
                        &PartName::from_name(&character_hardpoint),
                        accessory_hardpoints.get_instance(child).as_ref(),
                        &PartName::from_name(&accessory_hardpoint),
                    );
                }
            }
        }
        self.accessory_count.set(accessory_count as i32);

        LoadingProgress::refresh();
        let hotspot = CharacterHotspot::new(self.rc());
        *self.hotspot.borrow_mut() = Some(hotspot.clone());
        hotspot.set_owner(Some(self.rc()));
        self.update_hotspot();

        *self.name.borrow_mut() = None;
        if self.properties.individual_name.get() != StringId::None {
            *self.name.borrow_mut() = Some(ResourceStrings::load_copy(
                self.properties.individual_name.get(),
            ));
        } else if !self.properties.name.borrow().is_empty() {
            *self.name.borrow_mut() = Some(self.properties.name.borrow().clone());
        }

        self.base.skip_update.set(true);
        let script = self.properties.script.borrow().clone();
        self.set_script(Some(script), description.unplaced.get());
        let sequence = self.sequence.borrow().clone();
        if let Some(sequence) = sequence {
            sequence.advance(1.0);
        }

        let start = GameRandom::next_single();
        let sequence = self.sequence.borrow().clone();
        if let Some(sequence) = sequence
            && start > 0.0
        {
            sequence.advance(start);
        }

        self.base.render_type.set(ThornRenderType::Model);
        self.base.light_group.set(0);
        self.base.sort_group.set(0);
    }
    pub fn update_lods(&self, camera: &Rc<dyn IRenderCamera>) {
        let mut distance = 1.0;
        if let Some(root) = self.get_instance() {
            distance = (root.position() - camera.position()).length();
        }

        let fov = camera.fov_x();
        let lods = self.model.lods.borrow();
        let distances = self.model.distances.borrow();
        let tables = self.model.tables.borrow();
        let mut drawn_lods = self.drawn_lods.borrow_mut();
        let mut count = 0;
        for part_index in 0..DeformableModel::PART_COUNT as usize {
            if lods[part_index] <= 0 {
                continue;
            }

            let table = Required::require(tables[part_index].as_ref());
            let adjusted_distance = table.adjust_distance(distance, fov);
            let mut lod = -1;
            for lod_index in 0..lods[part_index] {
                if distances[part_index][lod_index as usize] >= adjusted_distance {
                    lod = lod_index;
                    break;
                }
            }

            if lod != -1
                && RtcSlider::is_enabled(Some("low_character_lod"))
                && table.get_switch_distance(100.0) < adjusted_distance
            {
                if lod + 1 < lods[part_index] {
                    lod += 1;
                } else if part_index == 0 {
                    lod = lods[0] - 1;
                } else {
                    lod = -1;
                }
            }
            drawn_lods[count] = lod;
            count += 1;
        }
        drawn_lods[count..].fill(-1);
    }
    pub fn resume_script(&self) {
        let sequence = self.sequence.borrow().clone();
        if let Some(sequence) = sequence {
            if self.started.get() {
                sequence.restart();
            } else {
                sequence.start();
                self.started.set(true);
            }
        } else {
            let script = self.properties.script.borrow().clone();
            self.set_script(Some(script), false);
        }
    }
    pub fn create_sequence(
        &self,
        script: Option<&str>,
        place_entities: bool,
    ) -> Option<Rc<ScriptSequence>> {
        let script = script.filter(|script| !script.is_empty())?;

        let created =
            ScriptSequenceController::instance().create(&self.required_owner_room(), false);
        let engine = ThornScripts::load(Some(script));
        let script_csys = ThornScripts::get_actor_csys(engine.as_ref(), None);

        let frame = Csys::new();
        frame.set_identity();
        let mut place_name = None;
        let place = self.place.borrow().clone();
        if let Some(place) = place {
            place_name = place.name.borrow().clone();
            frame.copy_from(&Self::relative_csys(&script_csys, &place.csys));
        }
        created.add_script_csys_engine(
            Some(script.to_string()),
            SequenceScriptType::Next,
            &frame,
            engine.as_ref(),
        );
        created.bindings.add(Some(self.rc()), None);
        created.binding_method.set(ScriptBinding::FirstCharacter);
        created.keep_script.set(true);
        created.looping.set(true);
        created.uses_letterbox.set(false);
        created.place_entities.set(place_entities);
        created.restore_camera.set(false);
        created.freeze_time.set(false);
        created.camera_priority.set(0);
        *created.callback.borrow_mut() = None;
        if place_name.is_some() {
            created.set_name(place_name);
        }
        Some(created)
    }
    pub fn begin_scripted(&self, keep_script: bool) {
        if !keep_script {
            self.stop_script();
            self.scripted_state.set(ScriptedState::Taken);
        }
        self.base.skip_update.set(true);
    }
    pub fn end_scripted(&self, keep_script: bool) {
        self.base.skip_update.set(false);
        if keep_script {
            self.forget_sequence();
        } else {
            self.scripted_state.set(ScriptedState::Released);
        }
    }
    pub fn play_script(&self, script: Option<&str>, place_entities: bool) {
        self.set_script(script.map(str::to_string), place_entities);
    }
    pub fn find_part(&self, name: Option<String>) -> Option<Rc<EngineInstance>> {
        for part in &self.parts {
            if part.used.get()
                && part
                    .name
                    .borrow()
                    .as_deref()
                    .is_some_and(|part_name| Self::is_line(name.as_deref(), part_name))
            {
                let instance = part.instance.borrow().clone();
                if instance.is_some() {
                    return instance;
                }
            }
        }
        let slot = self
            .parts
            .iter()
            .position(|part| !part.used.get())
            .unwrap_or(0);

        let instance = self
            .get_instance()
            .and_then(|root| CompoundInstances::find_first_name(&root, name.as_deref()));
        if instance.is_some() {
            let part = &self.parts[slot];
            *part.instance.borrow_mut() = instance.clone();
            *part.name.borrow_mut() = name;
            part.used.set(true);
        }
        instance
    }
    pub fn add_motion(&self, motion: Option<&Rc<ScriptInstance>>) {
        if motion.is_some() {
            self.motions.set(self.motions.get() + 1);
        }
    }
    pub fn remove_motion(&self, motion: Option<&Rc<ScriptInstance>>) {
        if motion.is_some() {
            self.motions.set(self.motions.get() - 1);
        }
    }
    pub fn add_aim(&self, aim: Option<&ScriptLinkRef>) {
        if aim.is_some() {
            self.aims.set(self.aims.get() + 1);
        }
    }
    pub fn remove_aim(&self, aim: Option<&ScriptLinkRef>) {
        if aim.is_some() {
            self.aims.set(self.aims.get() - 1);
        }
    }
    pub fn get_line(&self, line: Option<&str>) -> String {
        let gender =
            CostumeDescriptions::required().get_costume_gender(&self.properties.costume.borrow());
        let mut buffer = match gender {
            Gender::Male => "gcs_ml_".to_string(),
            Gender::Female => "gcs_fm_".to_string(),
            _ => {
                Log::error(
                    "Invalid gender for character, cannot find GCS voice profile message name",
                );
                String::new()
            }
        };

        if Self::is_line(line, Self::BASE_NAME_LINE) {
            buffer += "W02aF_";
            buffer += &self
                .required_owner_room()
                .universe_base()
                .get_nickname()
                .unwrap_or_default();
            let suffix = "_base";
            if buffer.len() > suffix.len() && ends_with_ignore_case(&buffer, suffix) {
                buffer.truncate(buffer.len() - suffix.len());
            }
        } else if Self::is_line(line, Self::BASE_RUN_BY_LINE) {
            let base = self.required_owner_room().universe_base();
            let run_by = base.get_base_run_by();
            buffer += &run_by;
            if run_by.is_empty() {
                Log::error(&format!(
                    "No BGCS_base_run_by specified for base {}, cannot resolve voice profile message {}",
                    base.get_nickname().unwrap_or_default(),
                    line.unwrap_or("")
                ));
            }
        } else {
            let mut prefix = None;
            if Self::is_line(line, Self::MY_FACTION_MALE_LINE)
                || Self::is_line(line, Self::MY_FACTION_FEMALE_LINE)
            {
                prefix = Some("D06aG_");
            } else if Self::is_line(line, Self::FACTION_REBUFF_MALE_LINE)
                || Self::is_line(line, Self::FACTION_REBUFF_FEMALE_LINE)
            {
                prefix = Some("A03aG_");
            }
            if let Some(prefix) = prefix {
                buffer += prefix;
                let mut nickname = String::new();
                Reputation::get_nickname(&mut nickname, self.properties.affiliation.get());
                buffer += &nickname;
            } else {
                Log::error(&format!(
                    "Unknown GCS generic voice profile message {}",
                    line.unwrap_or("")
                ));
            }
        }
        Self::with_line_buffer(|line_buffer| line_buffer.replace(buffer.clone()));
        buffer
    }
    pub fn update_hotspot(&self) {
        self.hotspot().base.enabled.set(
            self.properties.behavior.get() != -1 || self.vendor.get() != CharacterVendor::None,
        );
    }
    pub fn open_vendor_window(&self) {
        match self.vendor.get() {
            CharacterVendor::Trader => {
                NavBar::select_entry_of_behavior(HotspotBehavior::StartDealer)
            }
            CharacterVendor::ShipDealer => {
                NavBar::select_entry_of_behavior(HotspotBehavior::StartShipDealer)
            }
            CharacterVendor::EquipmentDealer => {
                NavBar::select_entry_of_behavior(HotspotBehavior::StartEquipDealer)
            }
            _ => {}
        }
    }
}

impl SupportObject for CharacterObject {
    fn support_object_base(&self) -> &SupportObjectBase {
        &self.base
    }
    fn support_object_rc(&self) -> Rc<dyn SupportObject> {
        self.rc()
    }
    fn set_floor_height(&self, height: f32) {
        if let Some(deformable) = self.get_deformable() {
            deformable.set_floor_height(height);
        }
        self.base.floor_height.set(height);
        self.dirty.set(true);
    }
    fn update(&self, elapsed: f64) {
        if !ClientConfig::is_option_on(ConfigOption::Objects)
            || !ClientConfig::is_option_on(ConfigOption::Characters)
        {
            return;
        }

        if self.scripted_state.get() == ScriptedState::Released {
            self.scripted_state.set(ScriptedState::Own);
            self.resume_script();
            self.base.skip_update.set(true);
        }

        let instance = self.get_instance();
        let position = instance
            .as_ref()
            .map(|instance| instance.position())
            .unwrap_or_default();
        let orientation = instance
            .as_ref()
            .map_or(Mat3::IDENTITY, |instance| instance.orientation());
        if !self.has_last.get()
            || !Self::same_bits_vector_vector(position, self.last_position.get())
            || !Self::same_bits_matrix3_matrix3(orientation, self.last_orientation.get())
        {
            self.dirty.set(true);
        }
        self.last_position.set(position);
        self.last_orientation.set(orientation);
        self.has_last.set(true);

        if self.motions.get() != 0 || self.aims.get() != 0 || self.dirty.get() {
            EngineHost::engine()
                .animation()
                .update_instance(self.get_instance().as_ref(), elapsed as f32);
            if let Some(instance) = self.get_instance() {
                instance.update_joints();
            }
        }

        if WindowManager::mouse_over().is_some() {
            Mouse::set_cursor(Some("arrow"), false);
            self.hover.set(false);
        }
        let name = self.name.borrow().clone();
        if self.hover.get()
            && let Some(name) = name
        {
            let tip = ToolTipInfo::new();
            let item: Rc<dyn Any> = self.rc();
            tip.id.set(WindowControlBase::tool_tip_object_id(&item, 0));
            tip.text.copy_from_text(Some(&name));

            let rect = self.hotspot().base.rect.get();
            let mut tip_position = MouseRay::screen_to_world(
                &WindowManager::camera(),
                rect.x as f32,
                (rect.y - 30) as f32,
            );
            tip_position = tip_position.normalize();
            tip.position.set(tip_position);
            tip.offset.set(Vec3::new(0.0, 0.0, 0.0));
            tip.has_position.set(true);
            ToolTip::request_tip(&tip);
            tip.dispose();
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.get_deformable()
            .and_then(|deformable| deformable.root())
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        if !ClientConfig::is_option_on(ConfigOption::Objects)
            || !ClientConfig::is_option_on(ConfigOption::Characters)
            || ClientConfig::is_option_on(ConfigOption::LikePetal)
        {
            return;
        }

        let room_camera: Rc<dyn IRenderCamera> = self.required_owner_room().required_camera();
        self.hotspot().update_rect(&room_camera);

        let (radius, center) = self
            .get_deformable()
            .and_then(|deformable| deformable.get_bounding_sphere())
            .unwrap_or_default();
        if !EngineCameraBase::is_sphere_visible(Some(&room_camera), center, radius) {
            return;
        }

        if let Some(root) = self.get_instance() {
            self.update_lods(camera);
            let delta_time = FrameTiming::get_delta() as f32;
            let drawn_lods = self.drawn_lods.borrow().clone();
            if let Some(deformable) = self.get_deformable() {
                deformable.deform(&drawn_lods, delta_time);
            }
            self.required_owner_room()
                .draw_shadow(Some(&root), self.get_floor_height(), true);
            self.required_owner_room()
                .light_object(&self.support_object_rc());
            if let Some(deformable) = self.get_deformable() {
                deformable.render(camera.as_ref(), None);
            }
        }
    }
    fn on_hotspot_enter(&self) {
        if WindowManager::has_capture() {
            return;
        }

        self.hover.set(true);
        let mut cursor = match self.vendor.get() {
            CharacterVendor::Trader => "talk_commodity_dealer",
            CharacterVendor::ShipDealer => "talk_ship_dealer",
            CharacterVendor::EquipmentDealer => "talk_equip_dealer",
            _ => "talk_blowoff",
        };
        let behavior = self.properties.behavior.get();
        if behavior != -1
            && let Some(behavior) = LocationController::instance()
                .require_room_state(self.required_owner_room().room.get())
                .behaviors
                .find(behavior as u32)
        {
            if !behavior.skippable.get() {
                cursor = "talk_story";
            } else if let Some(behavior_cursor) =
                Self::BEHAVIOR_CURSORS.get(behavior.offer_kind.get() as usize)
            {
                cursor = behavior_cursor;
            }
        }
        Mouse::set_cursor(Some(cursor), false);
    }
    fn on_hotspot_leave(&self) {
        if !WindowManager::has_capture() {
            Mouse::set_cursor(Some("arrow"), false);
            self.hover.set(false);
            ToolTip::hide_window();
        }
    }
    fn on_hotspot_click(&self) {
        if WindowManager::has_capture() {
            return;
        }

        self.on_hotspot_leave();
        let faction = self.properties.affiliation.get();
        if faction != ReputationGroupId::none() {
            let mut state = VisitState::default();
            Player::get_visited_state(faction.value(), &mut state);
            if !state.contains(VisitState::Seen) {
                state = state | VisitState::Seen | VisitState::Faction;
                Player::set_visited_state(faction.value(), state, true);
            }
        }

        if NavBar::open_dealer_for(Some(&self.rc()), self.vendor.get())
            || self.scripted_state.get() != ScriptedState::Own
        {
            return;
        }

        let behavior = self.properties.behavior.get();
        if behavior != -1 {
            let character = self.rc();
            let place = self.place.borrow().clone();
            Self::start_behavior(
                &self.rc(),
                &self.required_owner_room(),
                place.as_ref(),
                behavior as u32,
                Some(Rc::new(move |aborted| {
                    Self::on_behavior_ended(&character, aborted)
                })),
            );
            ClientMain::server()
                .select_gameflow_object(self.properties.get_key(), Player::client_id());
        } else {
            self.open_vendor_window();
        }
    }
    fn delete(&self) {
        if self.scripted_state.get() == ScriptedState::Taken {
            Log::error(
                "Character is being destroyed while still scripted, GAME IS ABOUT TO CRASH!!!",
            );
        }
        if self.sequence.borrow().is_some() {
            self.forget_sequence();
        }

        for accessory_index in 0..self.accessory_count.get() as usize {
            let accessory = self.accessories.borrow_mut()[accessory_index].take();
            if let Some(accessory) = accessory {
                accessory.destroy();
            }
            self.accessory_hardpoints[accessory_index].destroy();
        }
        self.accessory_count.set(0);
        *self.name.borrow_mut() = None;
        self.hardpoints.destroy();
        if !self.uses_shared_model.get() {
            self.model.release();
        }

        let hotspot = self.hotspot.borrow_mut().take();
        if let Some(hotspot) = hotspot {
            hotspot.delete();
        }
        for part in self.parts.iter().rev() {
            part.delete();
        }
        self.hardpoints.delete();
        for summary in self.accessory_hardpoints.iter().rev() {
            summary.delete();
        }
        support_object_delete(self);
    }
}
