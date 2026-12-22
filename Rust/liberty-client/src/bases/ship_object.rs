use crate::ClientConfig;
use crate::ConfigOption;
use crate::bases::BaseSupport;
use crate::bases::ClientObjectsTrait;
use crate::bases::EngineEffect;
use crate::bases::EngineSound;
use crate::bases::RoomObject;
use crate::bases::RoomShips;
use crate::bases::ScriptBinding;
use crate::bases::ScriptSequenceController;
use crate::bases::SequenceDoneCallback;
use crate::bases::ShipDescription;
use crate::bases::SupportObject;
use crate::bases::SupportObjectBase;
use crate::bases::support_object_delete;
use crate::common::ArchetypeClientEngine;
use crate::common::ArchetypeClientRoot;
use crate::common::ModelLoader;
use crate::common::ScreenFade;
use crate::screens::Player;
use crate::screens::ShipEquipmentModels;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::PartName;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeEquippedObject;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::ArchetypeShip;
use liberty_game::common::CacheString;
use liberty_game::common::CompoundInstances;
use liberty_game::common::Csys;

use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::HardpointSummary;
use liberty_game::common::ItemRemoval;
use liberty_game::common::RtcSlider;
use liberty_game::common::SequenceScriptType;
use liberty_game::common::ThornRenderType;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SHIP_OBJECT_PLAYER: RefCell<Option<Rc<ShipObject>>> = RefCell::new(Default::default());
}

pub struct ShipObject {
    pub this: Weak<Self>,
    pub base: SupportObjectBase,
    pub ship: RefCell<Rc<ArchetypeShip>>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub launch_script: RefCell<Option<String>>,
    pub casts_shadow: Cell<bool>,
    pub equipment_list: RefCell<Rc<EquipmentItemList>>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub equipment: Rc<ShipEquipmentModels>,
    pub engines: RefCell<Vec<Rc<EngineEffect>>>,
    pub engine_sounds: RefCell<Vec<Rc<EngineSound>>>,
    pub rumble_sounds: RefCell<Vec<Rc<EngineSound>>>,
    pub active_script: Cell<ShipObjectScriptState>,
}

impl ShipObject {
    pub fn with_player<R>(f: impl FnOnce(&RefCell<Option<Rc<ShipObject>>>) -> R) -> R {
        SHIP_OBJECT_PLAYER.with(f)
    }
    pub fn new(room: Option<&Rc<RoomObject>>, description: &Rc<ShipDescription>) -> Rc<Self> {
        let ship = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SupportObjectBase::new(room.cloned()),
            ship: RefCell::new(description.ship.clone()),
            position: Cell::new(Vector::default()),
            orientation: Cell::new(Matrix3::default()),
            launch_script: RefCell::new(None),
            casts_shadow: Cell::new(false),
            equipment_list: RefCell::new(EquipmentItemList::new()),
            instance: RefCell::new(None),
            equipment: ShipEquipmentModels::new(),
            engines: RefCell::new(Vec::new()),
            engine_sounds: RefCell::new(Vec::new()),
            rumble_sounds: RefCell::new(Vec::new()),
            active_script: Cell::new(ShipObjectScriptState::None),
        });
        SupportObjectBase::register(ship.support_object_rc());
        ship.equipment.initialize();
        ship.init(description);
        ship
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn set_player(value: Option<Rc<ShipObject>>) {
        let previous = Self::with_player(|player| player.replace(value));
        drop(previous);
    }
    fn engine_at(&self, index: i32) -> Rc<EngineEffect> {
        self.engines.borrow()[index as usize].clone()
    }
    fn engine_sound_at(&self, index: i32) -> Rc<EngineSound> {
        self.engine_sounds.borrow()[index as usize].clone()
    }
    fn rumble_sound_at(&self, index: i32) -> Rc<EngineSound> {
        self.rumble_sounds.borrow()[index as usize].clone()
    }
    fn engine_hardpoints(&self) -> Vec<i32> {
        let nozzle_count = self.ship.borrow().exhaust_nozzle_count.get();
        (1..=nozzle_count)
            .map(|nozzle| {
                self.equipment
                    .required_hardpoints()
                    .find_name(Some(&format!("HpEngine{nozzle:02}")))
            })
            .filter(|index| *index != -1)
            .collect()
    }
    fn find_mount(&self, hardpoint: &CacheString) -> Option<i32> {
        if hardpoint.value
            == EquipmentItem::with_cargo_bay_hardpoint_name(|name| name.borrow().get_string())
        {
            return None;
        }
        let index = self
            .equipment
            .required_hardpoints()
            .find_name(Some(&hardpoint.value));
        if index == -1 {
            Log::error(&format!("missing hardpoint ({})", hardpoint.value));
            return None;
        }
        Some(index)
    }
    fn script_done_callback(&self) -> SequenceDoneCallback {
        let ship = self.rc();
        Rc::new(move |aborted| Self::script_done(&ship, aborted))
    }
    pub fn init(&self, description: &Rc<ShipDescription>) {
        *self.ship.borrow_mut() = description.ship.clone();
        self.position.set(description.position);
        self.orientation.set(description.orientation);
        *self.launch_script.borrow_mut() = description.launch_script.borrow().clone();
        self.casts_shadow.set(description.casts_shadow);
        self.set_floor_height(description.floor_height);
        let list = EquipmentItemList::new();
        list.copy_from(&description.equipment);
        *self.equipment_list.borrow_mut() = list;
        self.active_script.set(ShipObjectScriptState::None);
        self.load();
        self.base.render_type.set(ThornRenderType::Model);
        self.base.light_group.set(3);
        self.base.sort_group.set(0);
        self.base.running_lights.set(false);
    }
    pub fn unload(&self) {
        for hardpoint_index in 0..self.equipment.hardpoint_count.get() {
            self.equipment.unmount(hardpoint_index);
        }
        let engines = self.engines.borrow().clone();
        for engine in engines.iter().rev() {
            engine.delete();
        }
        let engine_sounds = self.engine_sounds.borrow().clone();
        for sound in engine_sounds.iter().rev() {
            sound.delete();
        }
        let rumble_sounds = self.rumble_sounds.borrow().clone();
        for sound in rumble_sounds.iter().rev() {
            sound.delete();
        }
        *self.engines.borrow_mut() = Vec::new();
        *self.engine_sounds.borrow_mut() = Vec::new();
        *self.rumble_sounds.borrow_mut() = Vec::new();
        self.equipment.release();
    }
    pub fn load(&self) {
        Self::set_player(Some(self.rc()));
        self.unload();
        if let Some(instance) = self.get_instance() {
            instance.destroy();
            *self.instance.borrow_mut() = None;
        }
        let ship: Rc<dyn ArchetypeRoot> = self.ship.borrow().clone();
        let root = ship.require_client_object::<dyn ArchetypeClientRoot>();
        let libraries = root
            .archetype_client_root_base()
            .material_libraries
            .borrow()
            .clone();
        let mut materials = self.base.materials.take();
        let (instance, engine_archetype) = ModelLoader::load_instance_archetype(
            Some(
                &ship
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .get_string(),
            ),
            None,
            Some(&libraries),
            Some(&mut materials),
        );
        *self.base.materials.borrow_mut() = materials;
        *self.instance.borrow_mut() = instance.clone();
        if let Some(instance) = instance {
            Self::apply_damage(Some(&instance));
            let csys = Csys::new();
            csys.initialize(self.position.get(), self.orientation.get());
            RoomShips::mount_instance(&instance, &csys);
            self.base.envmap.set(
                !root
                    .archetype_client_root_base()
                    .envmap_material
                    .borrow()
                    .value
                    .is_empty(),
            );
            self.equipment.load(Some(&instance));
            if RtcSlider::is_enabled(Some("ship_loadouts")) {
                let list = self.equipment_list.borrow().clone();
                self.equipment.attach(&list);
                self.equipment.attach_lights(&list);
            }
            self.create_engines();
        }
        SupportObjectBase::apply_lods(&root, engine_archetype.as_ref());
    }
    pub fn create_engines(&self) {
        let count = self.equipment.hardpoint_count.get();
        *self.engines.borrow_mut() = (0..count).map(|_| EngineEffect::new()).collect();
        let engine_sounds: Vec<Rc<EngineSound>> = (0..count).map(|_| EngineSound::new()).collect();
        let rumble_sounds: Vec<Rc<EngineSound>> = (0..count).map(|_| EngineSound::new()).collect();
        *self.engine_sounds.borrow_mut() = engine_sounds.clone();
        *self.rumble_sounds.borrow_mut() = rumble_sounds.clone();
        for hardpoint_index in 0..count {
            engine_sounds[hardpoint_index as usize].set_instance(
                self.equipment
                    .required_hardpoints()
                    .get_instance(hardpoint_index),
            );
            rumble_sounds[hardpoint_index as usize].set_instance(
                self.equipment
                    .required_hardpoints()
                    .get_instance(hardpoint_index),
            );
        }
    }
    pub fn add_item(&self, combined: bool, archetype_id: ArchetypeId, hardpoint: &CacheString) {
        let Some(index) = self.find_mount(hardpoint) else {
            return;
        };
        if !combined {
            self.equipment
                .mount(index, &Archetype::require_equipment(archetype_id));
        }
    }
    pub fn remove_item(&self, result: ItemRemoval, hardpoint: &CacheString) {
        let Some(index) = self.find_mount(hardpoint) else {
            return;
        };
        if result == ItemRemoval::Removed {
            self.equipment.unmount(index);
        }
    }
    pub fn play_landing_script(&self, script: Option<&str>) {
        ScreenFade::set_alpha_f32(1.0);
        ScreenFade::fade(0.0, (1.0 / ScreenFade::duration() as f64) as f32);

        let sequence =
            ScriptSequenceController::instance().create(&self.required_owner_room(), false);
        sequence.add_script(script, SequenceScriptType::Next);
        sequence.binding_method.set(ScriptBinding::None);
        sequence.uses_letterbox.set(true);
        sequence.place_entities.set(true);
        sequence.restore_camera.set(true);
        sequence.camera_priority.set(1);
        *sequence.callback.borrow_mut() = Some(self.script_done_callback());
        sequence.room_props.set(true);
        sequence.start();
        self.active_script.set(ShipObjectScriptState::Landing);
    }
    pub fn launch(&self) {
        let launch_script = self.launch_script.borrow().clone();
        let Some(launch_script) = launch_script else {
            BaseSupport::end_in_spaceflight();
            return;
        };

        let sequence =
            ScriptSequenceController::instance().create(&self.required_owner_room(), false);
        sequence.add_script(Some(&launch_script), SequenceScriptType::Next);
        sequence.binding_method.set(ScriptBinding::None);
        sequence.uses_letterbox.set(true);
        sequence.fade_out.set(true);
        sequence.place_entities.set(true);
        sequence.restore_camera.set(false);
        sequence.camera_priority.set(1);
        sequence.transition.set(true);
        *sequence.callback.borrow_mut() = Some(self.script_done_callback());
        sequence.start();

        self.active_script.set(ShipObjectScriptState::Launch);
        BaseSupport::launch_ship();
    }
    pub fn start_engines(&self) {
        let Some(engine) = Self::find_engine(&Player::equipment()) else {
            return;
        };
        for index in self.engine_hardpoints() {
            let hardpoints = self.equipment.required_hardpoints();
            let hardpoint = hardpoints.get_info(index);
            self.engine_at(index).start(
                engine.get_archetype_id(),
                -1.0,
                hardpoints.get_instance(index),
                hardpoint.point,
                hardpoint.orientation,
            );
        }
    }
    pub fn stop_engines(&self) {
        for hardpoint_index in 0..self.equipment.hardpoint_count.get() {
            self.engine_at(hardpoint_index).finish();
        }
    }
    pub fn set_engine_sparam(&self, sparam: f32) {
        for hardpoint_index in 0..self.equipment.hardpoint_count.get() {
            self.engine_at(hardpoint_index).set_sparam(sparam);
        }
    }
    pub fn start_engine_sounds(&self) {
        let Some(item) = Self::find_engine(&Player::equipment()) else {
            return;
        };
        let equipment: Rc<dyn ArchetypeRoot> =
            Archetype::require_equipment(item.get_archetype_id());
        for index in self.engine_hardpoints() {
            let engine = equipment.require_client_object::<ArchetypeClientEngine>();
            self.engine_sound_at(index)
                .play(engine.character_loop_sound.get());
            self.rumble_sound_at(index).play(engine.rumble_sound.get());
        }
    }
    pub fn stop_engine_sounds(&self) {
        for hardpoint_index in 0..self.equipment.hardpoint_count.get() {
            self.engine_sound_at(hardpoint_index).stop();
            self.rumble_sound_at(hardpoint_index).stop();
        }
    }
    pub fn set_engine_sound_volume(&self, volume: f32) {
        for hardpoint_index in 0..self.equipment.hardpoint_count.get() {
            self.engine_sound_at(hardpoint_index).set_volume(volume);
            self.rumble_sound_at(hardpoint_index).set_volume(volume);
        }
    }
    pub fn reload(&self) {
        self.load();
    }
    pub fn set_equipment(&self, list: &Rc<EquipmentItemList>) {
        let previous = self.equipment_list.borrow().clone();
        previous.delete();
        let copy = EquipmentItemList::new();
        copy.copy_from(list);
        *self.equipment_list.borrow_mut() = copy;
    }
    pub fn set_ship(&self, id: ArchetypeId) {
        *self.ship.borrow_mut() = Archetype::require_ship(id);
    }
    pub fn get_hardpoints(&self) -> Rc<HardpointSummary> {
        self.equipment.required_hardpoints()
    }
    pub fn get_player() -> Option<Rc<ShipObject>> {
        Self::with_player(|player| player.borrow().clone())
    }
    pub fn required_player() -> Rc<ShipObject> {
        Self::get_player().expect("The room has no player ship.")
    }
    pub fn get_hardpoint_csys(
        hardpoints: &Rc<HardpointSummary>,
        name: &str,
        instance: Option<&Rc<EngineInstance>>,
    ) -> Rc<Csys> {
        let csys = Csys::new();
        let index = hardpoints.find_name(Some(name));
        if index == -1 {
            csys.set_identity();
            return csys;
        }

        let part = hardpoints.get_instance(index);
        let hardpoint = hardpoints.get_info(index);
        let hardpoint_transform = Transform::new(hardpoint.orientation, hardpoint.point);
        let part_transform = part.map_or(Transform::identity(), |part| part.transform());
        let transform = instance.map_or(Transform::identity(), |instance| instance.transform());
        csys.set_transform(hardpoint_transform.inverse() * (part_transform.inverse() * transform));
        csys
    }
    pub fn apply_damage(instance: Option<&Rc<EngineInstance>>) {
        let ship_id = Player::ship_archetype();
        let groups = Player::collision_groups();

        let mut count = 0;
        let mut instances = Vec::new();
        if let Some(compound) = instance {
            CompoundInstances::collect(compound, &mut count, &mut instances);
        }
        for player_group in &groups {
            if player_group.health != 0.0 {
                continue;
            }
            for part in &instances[..count as usize] {
                let name = part.part_name().safe_name().to_string();
                let group = Archetype::require_ship(ship_id).get_group_by_id(player_group.id);
                if group.is_some_and(|group| eq_ignore_case(&name, &group.part.borrow().value)) {
                    part.destroy();
                }
            }
        }

        let hardpoints = HardpointSummary::new();
        hardpoints.analyze_instance(instance);
        for player_group in &groups {
            if player_group.health != 0.0 {
                continue;
            }
            let Some(group) = Archetype::require_ship(ship_id).get_group_by_id(player_group.id)
            else {
                continue;
            };
            let damage_objects = group.parent_damage_objects.base.borrow().clone();
            for damage in damage_objects {
                let hardpoint = damage.hardpoint.borrow().get_string();
                let Some(root) =
                    Archetype::get_simple(ArchetypeId::new(damage.archetype_nickname.get().id))
                else {
                    continue;
                };
                if root.archetype_root_base().client_object.borrow().is_none() {
                    continue;
                }
                let client_archetype = root.require_client_object::<dyn ArchetypeClientRoot>();
                let libraries = client_archetype
                    .archetype_client_root_base()
                    .material_libraries
                    .borrow()
                    .clone();
                let file = root
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .get_string();
                let child = ModelLoader::load_instance(Some(&file), None, Some(&libraries), None);
                EngineHost::engine().hardpoints().connect(
                    hardpoints.find_name_instance(Some(&hardpoint)).as_ref(),
                    &PartName::from_name(&hardpoint),
                    child.as_ref(),
                    &PartName::from_name("DpConnect"),
                );
            }
        }
        hardpoints.destroy();
        hardpoints.delete();
    }
    pub fn script_done(ship: &Rc<ShipObject>, _aborted: bool) {
        if ship.active_script.get() == ShipObjectScriptState::Launch {
            BaseSupport::end_in_spaceflight();
        } else if ship.active_script.get() == ShipObjectScriptState::Landing {
            ship.active_script.set(ShipObjectScriptState::None);
        }
    }
    pub fn is_drawn() -> bool {
        ClientConfig::is_option_on(ConfigOption::Objects)
            && ClientConfig::is_option_on(ConfigOption::Ships)
    }
    pub fn find_engine(list: &Rc<EquipmentItemList>) -> Option<Rc<EquipmentItem>> {
        let items = list.equip.borrow().clone();
        items.into_iter().find(|item| {
            Archetype::get_equipment(item.get_archetype_id())
                .is_some_and(|equipment| equipment.get_class_type() == ArchetypeClassType::Engine)
        })
    }
}

impl SupportObject for ShipObject {
    fn support_object_base(&self) -> &SupportObjectBase {
        &self.base
    }
    fn support_object_rc(&self) -> Rc<dyn SupportObject> {
        self.rc()
    }
    fn is_ambient_lit(&self) -> bool {
        false
    }
    fn update(&self, elapsed: f64) {
        if !Self::is_drawn() {
            return;
        }

        for hardpoint_index in 0..self.equipment.hardpoint_count.get() {
            self.engine_sound_at(hardpoint_index).update();
            self.rumble_sound_at(hardpoint_index).update();
            self.engine_at(hardpoint_index).update(elapsed as f32);
        }
        let instance = self.get_instance();
        EngineHost::engine()
            .animation()
            .update_instance(instance.as_ref(), elapsed as f32);
        if let Some(instance) = self.get_instance() {
            instance.update_joints();
        }
        if self.base.running_lights.get() {
            self.equipment.update_lights(elapsed as f32);
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
    fn draw(&self, _camera: &Rc<dyn IRenderCamera>) {
        let instance = self.get_instance();
        if Self::is_drawn()
            && !ClientConfig::is_option_on(ConfigOption::LikePetal)
            && instance.is_some()
        {
            if self.casts_shadow.get() {
                self.required_owner_room().draw_shadow(
                    instance.as_ref(),
                    self.get_floor_height(),
                    false,
                );
            }
            self.required_owner_room()
                .draw_object(&self.support_object_rc());
        }
    }
    fn draw_lights(&self, camera: &Rc<dyn IRenderCamera>) {
        if Self::is_drawn() && self.base.running_lights.get() {
            self.equipment.draw_lights(camera);
        }
    }
    fn draw_effects(&self, camera: &Rc<dyn IRenderCamera>) {
        if Self::is_drawn()
            && ClientConfig::is_option_on(ConfigOption::Effects)
            && ClientConfig::is_option_on(ConfigOption::Particles)
        {
            for hardpoint_index in 0..self.equipment.hardpoint_count.get() {
                self.engine_at(hardpoint_index).effect.draw(camera);
            }
        }
    }
    fn delete(&self) {
        let list = self.equipment_list.borrow().clone();
        list.delete();
        *self.launch_script.borrow_mut() = None;
        self.unload();
        if let Some(instance) = self.get_instance() {
            instance.destroy();
        }
        Self::set_player(None);

        self.equipment.delete();
        support_object_delete(self);
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipObjectScriptState {
    #[default]
    None = 0,
    Launch = 1,
    Landing = 2,
}
