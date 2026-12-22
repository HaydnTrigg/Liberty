use crate::bases::ClientObjectsTrait;
use crate::bases::HardpointLights;
use crate::common::ArchetypeClientLight;
use crate::common::ArchetypeClientRoot;
use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use crate::common::ModelLoader;
use crate::screens::current;
use crate::screens::element;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::JointInfo;
use liberty_engine::scene::JointType;
use liberty_engine::scene::PartName;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeEquipment;
use liberty_game::common::ArchetypeLight;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodList;
use liberty_game::common::HardpointSummary;
use liberty_game::common::equipment_archetype_as;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipEquipmentModels {
    pub this: Weak<Self>,
    pub hardpoints: RefCell<Option<Rc<HardpointSummary>>>,
    pub hardpoint_count: Cell<i32>,
    pub mounted_instances: RefCell<Vec<Option<Rc<EngineInstance>>>>,
    pub material_libraries: RefCell<Vec<Option<Rc<ModelLibraries>>>>,
    pub lights: Rc<HardpointLights>,
}

impl ShipEquipmentModels {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hardpoints: RefCell::new(None),
            hardpoint_count: Cell::new(0),
            mounted_instances: RefCell::new(Vec::new()),
            material_libraries: RefCell::new(Vec::new()),
            lights: HardpointLights::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_hardpoints(&self) -> Rc<HardpointSummary> {
        current(&self.hardpoints).expect("No ship's hardpoints are loaded.")
    }
    pub fn delete(&self) {
        self.release();
        self.lights.delete();
    }
    pub fn initialize(&self) {
        *self.hardpoints.borrow_mut() = None;
        self.hardpoint_count.set(0);
        self.mounted_instances.borrow_mut().clear();
    }
    pub fn release(&self) {
        for mut material_library in self.material_libraries.take() {
            ModelLibraryRegister::release(&mut material_library);
        }

        for hardpoint_index in 0..self.hardpoint_count.get() {
            self.unmount(hardpoint_index);
        }

        self.lights.clear();
        if let Some(hardpoints) = current(&self.hardpoints) {
            hardpoints.delete();
        }
        self.initialize();
    }
    pub fn get_instance(&self, hardpoint_index: i32) -> Option<Rc<EngineInstance>> {
        element(&self.mounted_instances, hardpoint_index)
    }
    pub fn load(&self, ship_instance: Option<&Rc<EngineInstance>>) {
        let hardpoints = HardpointSummary::new();
        hardpoints.analyze_instance(ship_instance);
        self.hardpoint_count.set(hardpoints.get_count());
        *self.mounted_instances.borrow_mut() = vec![None; hardpoints.get_count() as usize];
        *self.hardpoints.borrow_mut() = Some(hardpoints);
    }
    pub fn mount(&self, hardpoint_index: i32, archetype: &Rc<dyn ArchetypeEquipment>) {
        if self.get_instance(hardpoint_index).is_some() {
            return;
        }

        let archetype_id = archetype.get_id();
        let Some(good) = GoodList::find_by_archetype(archetype_id) else {
            return;
        };
        if !good.has_visual_attachment() {
            return;
        }

        let client_object = (archetype.clone() as Rc<dyn ArchetypeRoot>)
            .require_client_object::<dyn ArchetypeClientRoot>();
        let libraries = current(
            &client_object
                .archetype_client_root_base()
                .material_libraries,
        );
        let mut loaded = self.material_libraries.take();
        let instance = ModelLoader::load_instance(
            Some(&good.attachment_archetype.borrow().value()),
            None,
            Some(&libraries),
            Some(&mut loaded),
        );
        *self.material_libraries.borrow_mut() = loaded;
        self.mounted_instances.borrow_mut()[hardpoint_index as usize] = instance.clone();
        let hardpoints = self.required_hardpoints();
        let child_hardpoint = good.child_hardpoint.borrow().value();
        if !child_hardpoint.is_empty() {
            EngineHost::engine().hardpoints().connect(
                hardpoints.get_instance(hardpoint_index).as_ref(),
                &PartName::from_name(&hardpoints.get_name(hardpoint_index).unwrap_or_default()),
                instance.as_ref(),
                &PartName::from_name(&child_hardpoint),
            );
        } else {
            let hardpoint_info = hardpoints.get_info(hardpoint_index);
            let joint = JointInfo {
                r#type: JointType::Fixed,
                child_point: hardpoint_info.point,
                relative_orientation: hardpoint_info.orientation,
                ..Default::default()
            };
            if let Some(parent) = hardpoints.get_instance(hardpoint_index) {
                parent.attach(instance.as_ref(), &joint);
            }
        }
    }
    pub fn unmount(&self, hardpoint_index: i32) {
        if let Some(instance) = self.get_instance(hardpoint_index) {
            instance.destroy();
            self.mounted_instances.borrow_mut()[hardpoint_index as usize] = None;
        }
    }
    pub fn attach(&self, list: &Rc<EquipmentItemList>) {
        for item in &current(&list.equip) {
            let Some(archetype) = Archetype::get_equipment(item.get_archetype_id()) else {
                continue;
            };
            if item.is_internal() {
                continue;
            }

            let hardpoint_index = self
                .required_hardpoints()
                .find_name(Some(&item.get_hardpoint().value));
            if hardpoint_index != -1 {
                self.mount(hardpoint_index, &archetype);
            }
        }
    }
    pub fn attach_lights(&self, list: &Rc<EquipmentItemList>) {
        for item in &current(&list.equip) {
            let Some(archetype) = Archetype::get_equipment(item.get_archetype_id()) else {
                continue;
            };
            if item.is_internal() {
                continue;
            }

            let hardpoint_index = self
                .required_hardpoints()
                .find_name(Some(&item.get_hardpoint().value));
            if hardpoint_index == -1 {
                continue;
            }

            if archetype.get_class_type() == ArchetypeClassType::Light
                && equipment_archetype_as::<ArchetypeLight>(&archetype)
                    .always_on
                    .get()
            {
                self.lights.add(
                    &(archetype as Rc<dyn ArchetypeRoot>)
                        .require_client_object::<ArchetypeClientLight>(),
                    hardpoint_index,
                );
            }
        }
    }
    pub fn draw_lights(&self, camera: &Rc<dyn IRenderCamera>) {
        self.lights.draw(camera);
    }
    pub fn update_lights(&self, delta_time: f32) {
        self.lights
            .update(current(&self.hardpoints).as_ref(), delta_time);
    }
}
