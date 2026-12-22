use crate::ClientConfig;
use crate::ConfigOption;
use crate::bases::ClientObjectsTrait;
use crate::bases::HardpointLights;
use crate::bases::PropDescription;
use crate::bases::RoomObject;
use crate::bases::SupportObject;
use crate::bases::SupportObjectBase;
use crate::bases::support_object_delete;
use crate::common::ArchetypeClientLight;
use crate::common::ArchetypeClientMaterialLibraryFile;
use crate::common::ArchetypeClientRoot;
use crate::common::ModelLoader;
use crate::flight::ModelAnimations;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::PartName;
use liberty_engine::scene::animation::ScriptSet;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeLight;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::EquipmentItem;
use liberty_game::common::HardpointSummary;
use liberty_game::common::Loadout;
use liberty_game::common::NicknameId;
use liberty_game::common::PetalCategory;
use liberty_game::common::PetalDatabase;
use liberty_game::common::PetalInterfaceDatabasePetalRecord;
use liberty_game::common::RtcSlider;
use liberty_game::common::archetype_as_attached_equipment;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PropObject {
    pub this: Weak<Self>,
    pub base: SupportObjectBase,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub category: Cell<PetalCategory>,
    pub name: RefCell<Option<String>>,
    pub connected: Cell<bool>,
    pub room_set: Cell<bool>,
    pub animations: Rc<ModelAnimations>,
    pub hardpoints: RefCell<Option<Rc<HardpointSummary>>>,
    pub parts: RefCell<Vec<Option<Rc<EngineInstance>>>>,
    pub lights: Rc<HardpointLights>,
}

impl PropObject {
    pub const SMALL_SHIP1: &str = "$ship_sml_01";
    pub const SMALL_SHIP2: &str = "$ship_sml_02";
    pub const SMALL_SHIP3: &str = "$ship_sml_03";
    pub const MEDIUM_SHIP1: &str = "$ship_mdm_01";
    pub const MEDIUM_SHIP2: &str = "$ship_mdm_02";
    pub const MEDIUM_SHIP3: &str = "$ship_mdm_03";
    pub const LARGE_SHIP1: &str = "$ship_lrg_01";
    pub const LARGE_SHIP2: &str = "$ship_lrg_02";
    pub const LARGE_SHIP3: &str = "$ship_lrg_03";
    pub const TINY_TERRAIN: &str = "$terrain_tiny";
    pub const SMALL_TERRAIN: &str = "$terrain_sml";
    pub const MEDIUM_TERRAIN: &str = "$terrain_mdm";
    pub const LARGE_TERRAIN: &str = "$terrain_lrg";
    pub const DYNAMIC_TERRAIN1: &str = "$terrain_dyna_01";
    pub const DYNAMIC_TERRAIN2: &str = "$terrain_dyna_02";
    pub fn new(room: Option<&Rc<RoomObject>>, description: &Rc<PropDescription>) -> Rc<Self> {
        let prop = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SupportObjectBase::new(room.cloned()),
            instance: RefCell::new(None),
            category: Cell::new(PetalCategory::default()),
            name: RefCell::new(Some(String::new())),
            connected: Cell::new(false),
            room_set: Cell::new(false),
            animations: ModelAnimations::new(),
            hardpoints: RefCell::new(None),
            parts: RefCell::new(Vec::new()),
            lights: HardpointLights::new(),
        });
        SupportObjectBase::register(prop.clone());
        prop.animations.initialize();
        prop.init(description);
        prop
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_script_set(&self) -> Option<Rc<RefCell<ScriptSet>>> {
        self.animations.scripts.borrow().clone()
    }
    pub fn is_category_drawn(category: PetalCategory) -> bool {
        match category {
            PetalCategory::Room => ClientConfig::get_option(ConfigOption::Background) >= 1,
            PetalCategory::Ship => {
                ClientConfig::is_option_on(ConfigOption::Objects)
                    && ClientConfig::is_option_on(ConfigOption::Ships)
            }
            _ => ClientConfig::is_option_on(ConfigOption::Objects),
        }
    }
    pub fn load_model(&self, archetype: Option<&Rc<dyn ArchetypeRoot>>, name: Option<&str>) {
        let Some(archetype) = archetype else {
            Log::error(&format!(
                "No valid archetype for prop {}",
                name.unwrap_or("")
            ));
            return;
        };
        let root = archetype.require_client_object::<dyn ArchetypeClientRoot>();
        let root_base = root.archetype_client_root_base();
        self.base
            .envmap
            .set(!root_base.envmap_material.borrow().value().is_empty());
        let file = archetype
            .archetype_root_base()
            .archetype_file
            .borrow()
            .value();
        let libraries = root_base.material_libraries.borrow().clone();
        let (instance, engine_archetype) = ModelLoader::load_instance_archetype(
            Some(&file),
            Some(&self.animations),
            Some(&libraries),
            Some(&mut self.base.materials.borrow_mut()),
        );
        *self.instance.borrow_mut() = instance;
        SupportObjectBase::apply_lods(&root, engine_archetype.as_ref());
    }
    pub fn load_petal(
        &self,
        record: Option<&Rc<PetalInterfaceDatabasePetalRecord>>,
        name: Option<&str>,
    ) {
        let Some(record) = record else {
            Log::error(&format!(
                "No valid PetalDB archetype for prop {}",
                name.unwrap_or("")
            ));
            return;
        };
        let material_libraries: Vec<Rc<ArchetypeClientMaterialLibraryFile>> = record
            .hardpoints
            .borrow()
            .iter()
            .map(|file| ArchetypeClientMaterialLibraryFile::new(file.clone(), -1))
            .collect();
        let file = record.name.borrow().clone();
        let instance = ModelLoader::load_instance(
            Some(&file),
            Some(&self.animations),
            Some(&material_libraries),
            Some(&mut self.base.materials.borrow_mut()),
        );
        *self.instance.borrow_mut() = instance;
    }
    pub fn get_archetype_id(&self, name: &str) -> ArchetypeId {
        if !name.starts_with('$') {
            return ArchetypeId::from_nickname(Some(name));
        }

        let base = self.required_owner_room().universe_base();
        if eq_ignore_case(name, Self::SMALL_SHIP1) {
            return base.get_small_ship1();
        }
        if eq_ignore_case(name, Self::SMALL_SHIP2) {
            return base.get_small_ship2();
        }
        if eq_ignore_case(name, Self::SMALL_SHIP3) {
            return base.get_small_ship3();
        }
        if eq_ignore_case(name, Self::MEDIUM_SHIP1) {
            return base.get_medium_ship1();
        }
        if eq_ignore_case(name, Self::MEDIUM_SHIP2) {
            return base.get_medium_ship2();
        }
        if eq_ignore_case(name, Self::MEDIUM_SHIP3) {
            return base.get_medium_ship3();
        }
        if eq_ignore_case(name, Self::LARGE_SHIP1) {
            return base.get_large_ship1();
        }
        if eq_ignore_case(name, Self::LARGE_SHIP2) {
            return base.get_large_ship2();
        }
        if eq_ignore_case(name, Self::LARGE_SHIP3) {
            return base.get_large_ship3();
        }
        if eq_ignore_case(name, Self::TINY_TERRAIN) {
            return base.get_terrain_tiny();
        }
        if eq_ignore_case(name, Self::SMALL_TERRAIN) {
            return base.get_terrain_small();
        }
        if eq_ignore_case(name, Self::MEDIUM_TERRAIN) {
            return base.get_terrain_medium();
        }
        if eq_ignore_case(name, Self::LARGE_TERRAIN) {
            return base.get_terrain_large();
        }
        if eq_ignore_case(name, Self::DYNAMIC_TERRAIN1) {
            return base.get_terrain_dynamic1();
        }
        if eq_ignore_case(name, Self::DYNAMIC_TERRAIN2) {
            return base.get_terrain_dynamic2();
        }
        Log::error(&format!("Invalid indirection template name {name} in prop"));
        ArchetypeId::none()
    }
    pub fn init(&self, description: &Rc<PropDescription>) {
        let category = description.category.get();
        *self.name.borrow_mut() = description.name.borrow().clone();
        self.category.set(category);
        let archetype = description.archetype.borrow().clone();
        let archetype = archetype.as_deref();

        match category {
            PetalCategory::Room | PetalCategory::EquipmentCart | PetalCategory::Prop => {
                let id = self
                    .get_archetype_id(&description.required_archetype())
                    .value;
                self.load_petal(
                    PetalDatabase::get().find_record(category, id).as_ref(),
                    archetype,
                );
            }
            PetalCategory::Ship => {
                let ship =
                    Archetype::get_ship(self.get_archetype_id(&description.required_archetype()));
                self.load_model(
                    ship.map(|ship| ship as Rc<dyn ArchetypeRoot>).as_ref(),
                    archetype,
                );
            }
            PetalCategory::Solar => {
                let solar =
                    Archetype::get_solar(self.get_archetype_id(&description.required_archetype()));
                self.load_model(
                    solar.map(|solar| solar as Rc<dyn ArchetypeRoot>).as_ref(),
                    archetype,
                );
            }
            PetalCategory::Asteroid => {
                let asteroid = Archetype::get_asteroid(
                    self.get_archetype_id(&description.required_archetype()),
                );
                self.load_model(
                    asteroid
                        .map(|asteroid| asteroid as Rc<dyn ArchetypeRoot>)
                        .as_ref(),
                    archetype,
                );
            }
            PetalCategory::Equipment => {
                let equipment = Archetype::get_equipment(
                    self.get_archetype_id(&description.required_archetype()),
                );
                self.load_model(
                    equipment
                        .map(|equipment| equipment as Rc<dyn ArchetypeRoot>)
                        .as_ref(),
                    archetype,
                );
            }
            _ => {}
        }

        let loadout = description.loadout();
        if category == PetalCategory::Ship
            && !loadout.is_empty()
            && RtcSlider::is_enabled(Some("ship_loadouts"))
        {
            self.load_loadout(Some(&loadout));
        }

        let instance = self.instance.borrow().clone();
        if let Some(instance) = instance {
            instance.set_transform(description.csys.get_transform());
            instance.update_joints();
        }
    }
    pub fn load_loadout(&self, name: Option<&str>) {
        let Some(loadout) = Loadout::get(NicknameId::create(name)) else {
            Log::error(&format!("Failed to find loadout {}", name.unwrap_or("")));
            return;
        };

        let hardpoints = HardpointSummary::new();
        *self.hardpoints.borrow_mut() = Some(hardpoints.clone());
        let instance = self.instance.borrow().clone();
        hardpoints.analyze_instance(instance.as_ref());
        let items = loadout.equipment.equip.borrow().clone();
        for item in &items {
            self.load_equipment(item, &hardpoints);
        }
    }
    pub fn load_equipment(&self, item: &Rc<EquipmentItem>, hardpoints: &Rc<HardpointSummary>) {
        let equipment = Archetype::require_equipment(item.get_archetype_id());
        let equipment_root: Rc<dyn ArchetypeRoot> = equipment.clone();
        if equipment.get_class_type() == ArchetypeClassType::Light {
            let light: Rc<dyn Any> = equipment;
            let light = light
                .downcast::<ArchetypeLight>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."));
            if light.always_on.get() {
                let hardpoint = hardpoints.find_name(Some(&item.get_hardpoint().value()));
                if hardpoint != -1 {
                    self.lights.add(
                        &equipment_root.require_client_object::<ArchetypeClientLight>(),
                        hardpoint,
                    );
                }
            }
        } else if equipment.is_attached() {
            let root = equipment_root.require_client_object::<dyn ArchetypeClientRoot>();
            let file = equipment_root
                .archetype_root_base()
                .archetype_file
                .borrow()
                .value();
            let libraries = root
                .archetype_client_root_base()
                .material_libraries
                .borrow()
                .clone();
            let part = ModelLoader::load_instance(
                Some(&file),
                None,
                Some(&libraries),
                Some(&mut self.base.materials.borrow_mut()),
            );
            self.parts.borrow_mut().push(part.clone());
            root.apply_lods_to(part.as_ref().map(|part| part.archetype()), None);

            let parent_hardpoint = item.get_hardpoint().value();
            let attached = archetype_as_attached_equipment(&equipment_root)
                .expect("Specified cast is not valid.");
            let child_hardpoint = attached
                .archetype_attached_equipment_base()
                .child_hardpoint
                .borrow()
                .value();
            if let Some(parent) = hardpoints.find_name_instance(Some(&parent_hardpoint)) {
                EngineHost::engine().hardpoints().connect(
                    Some(&parent),
                    &PartName::from_name(&parent_hardpoint),
                    part.as_ref(),
                    &PartName::from_name(&child_hardpoint),
                );
            }
        }
    }
}

impl SupportObject for PropObject {
    fn support_object_base(&self) -> &SupportObjectBase {
        &self.base
    }
    fn support_object_rc(&self) -> Rc<dyn SupportObject> {
        self.rc()
    }
    fn update(&self, elapsed: f64) {
        let instance = self.instance.borrow().clone();
        if self.base.running_lights.get() {
            let hardpoints = self.hardpoints.borrow().clone();
            self.lights.update(hardpoints.as_ref(), elapsed as f32);
        }
        EngineHost::engine()
            .animation()
            .update_instance(instance.as_ref(), elapsed as f32);
        EngineHost::engine().update_components(instance.as_ref(), elapsed as f32);
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
    fn draw(&self, _camera: &Rc<dyn IRenderCamera>) {
        let category = self.category.get();
        if !Self::is_category_drawn(category) || self.connected.get() {
            return;
        }

        if category == PetalCategory::EquipmentCart {
            self.required_owner_room()
                .draw_shadow(self.get_instance().as_ref(), 0.0, false);
        }
        self.required_owner_room()
            .draw_object(&self.support_object_rc());
    }
    fn draw_lights(&self, camera: &Rc<dyn IRenderCamera>) {
        if !Self::is_category_drawn(self.category.get()) {
            return;
        }

        if !self.connected.get() && self.base.running_lights.get() {
            self.lights.draw(camera);
        }
    }
    fn delete(&self) {
        let instance = self.instance.borrow().clone();
        if !self.connected.get()
            && let Some(instance) = instance
        {
            let parts = self.parts.borrow().clone();
            for part in parts.iter().flatten() {
                part.destroy();
            }
            instance.destroy();
        }
        self.animations.release();
        let hardpoints = self.hardpoints.borrow_mut().take();
        if let Some(hardpoints) = hardpoints {
            hardpoints.delete();
        }
        self.lights.delete();
        self.animations.delete();
        support_object_delete(self);
    }
}
