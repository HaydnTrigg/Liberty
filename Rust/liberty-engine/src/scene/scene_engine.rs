use std::cell::{Cell, RefCell};
use std::collections::BTreeMap;
use std::rc::{Rc, Weak};

use indexmap::IndexMap;
use liberty_files::utf::{UtfArchive, UtfEntry};
use liberty_platform::{Log, starts_with_ignore_case};

use super::animation::AnimationComponent;
use super::{
    ArchetypeJoint, ArchetypeLease, ArchetypePart, EngineArchetype, EngineArchetypeRef,
    EngineInstance, EngineInstanceRef, Hardpoints, IEngineComponent, IInstanceHandler, JointInfo,
    JointType, LocalInstanceHandler, PartName,
};
use crate::mathematics::{Matrix3, Vector};

const PART_NAME_MAX: i32 = 64;

const FIX_SIZE: i32 = PART_NAME_MAX * 2 + 12 + 36;
const REV_SIZE: i32 = PART_NAME_MAX * 2 + 12 + 12 + 36 + 12 + 8;
const CYL_SIZE: i32 = PART_NAME_MAX * 2 + 12 + 12 + 36 + 12 + 16;
const SPHERE_SIZE: i32 = PART_NAME_MAX * 2 + 12 + 12 + 36 + 24;

thread_local! {
    static ANONYMOUS_NAME_COUNTER: Cell<i32> = const { Cell::new(0) };
}

pub struct SceneEngine {
    this: Weak<SceneEngine>,
    archetype_names: RefCell<IndexMap<u32, EngineArchetypeRef>>,
    components: RefCell<Vec<Rc<dyn IEngineComponent>>>,
    next_archetype_id: Cell<i32>,
    next_instance_id: Cell<i32>,
    animation: Rc<AnimationComponent>,
    hardpoints: Rc<Hardpoints>,
    search_path: RefCell<Option<UtfEntry>>,
}

impl SceneEngine {
    pub fn new() -> Rc<SceneEngine> {
        Rc::new_cyclic(|this| {
            let hardpoints = Rc::new(Hardpoints::new());
            let components: Vec<Rc<dyn IEngineComponent>> = vec![hardpoints.clone()];
            SceneEngine {
                this: this.clone(),
                archetype_names: RefCell::new(IndexMap::new()),
                components: RefCell::new(components),
                next_archetype_id: Cell::new(1),
                next_instance_id: Cell::new(1),
                animation: Rc::new(AnimationComponent::new()),
                hardpoints,
                search_path: RefCell::new(None),
            }
        })
    }

    fn this(&self) -> Rc<SceneEngine> {
        self.this
            .upgrade()
            .unwrap_or_else(|| panic!("The engine has been dropped."))
    }

    pub fn animation(&self) -> &Rc<AnimationComponent> {
        &self.animation
    }

    pub fn hardpoints(&self) -> &Rc<Hardpoints> {
        &self.hardpoints
    }

    pub fn search_path(&self) -> Option<UtfEntry> {
        self.search_path.borrow().clone()
    }

    pub fn set_search_path(&self, value: Option<UtfEntry>) {
        *self.search_path.borrow_mut() = value;
    }

    pub fn add_component(&self, component: Rc<dyn IEngineComponent>) {
        self.components.borrow_mut().push(component);
    }

    fn components(&self) -> Vec<Rc<dyn IEngineComponent>> {
        self.components.borrow().clone()
    }

    fn find_loaded(&self, name: &PartName) -> Option<EngineArchetypeRef> {
        if name.crc != 0 {
            self.archetype_names.borrow().get(&name.crc).cloned()
        } else {
            None
        }
    }

    pub fn allocate_archetype(&self, name: &PartName) -> ArchetypeLease {
        ArchetypeLease::new(self.this(), self.allocate(name))
    }

    fn allocate(&self, name: &PartName) -> EngineArchetypeRef {
        let mut name = name.clone();
        if name.crc == 0 {
            let mut anonymous;
            loop {
                let counter = ANONYMOUS_NAME_COUNTER.get();
                ANONYMOUS_NAME_COUNTER.set(counter.wrapping_add(1));
                anonymous = format!("anonymous-{counter}");
                if self.find_loaded(&PartName::from_name(&anonymous)).is_none() {
                    break;
                }
            }

            name = PartName::from_name(&anonymous);
        }

        let id = self.next_archetype_id.get();
        self.next_archetype_id.set(id.wrapping_add(1));
        let archetype = Rc::new(EngineArchetype::new(id, &name));

        self.archetype_names
            .borrow_mut()
            .entry(name.crc)
            .or_insert_with(|| archetype.clone());

        archetype.add_reference();

        archetype
    }

    pub fn create_archetype(
        &self,
        name: &PartName,
        root: Option<&UtfEntry>,
    ) -> Option<ArchetypeLease> {
        self.load(name, root)
            .map(|loaded| ArchetypeLease::new(self.this(), loaded))
    }

    fn load(&self, name: &PartName, root: Option<&UtfEntry>) -> Option<EngineArchetypeRef> {
        if name.crc == 0 {
            return None;
        }

        if let Some(existing) = self.find_loaded(name) {
            existing.add_reference();
            return Some(existing);
        }

        let files = root?;

        let archetype = self.allocate(name);

        if let Some(compound) = files.directory("Cmpnd") {
            self.create_compound_archetype(&archetype, &compound, files);
        } else {
            for component in self.components() {
                component.create_archetype(&archetype, files);
            }
        }

        Some(archetype)
    }

    pub fn lease(&self, archetype: &EngineArchetypeRef) -> ArchetypeLease {
        archetype.add_reference();
        ArchetypeLease::new(self.this(), archetype.clone())
    }

    pub(crate) fn release_archetype(&self, archetype: &EngineArchetypeRef) {
        if archetype.is_freed() || archetype.release_reference(self) != 0 {
            return;
        }

        for component in self.components() {
            component.destroy_archetype(archetype);
        }

        if self
            .archetype_names
            .borrow_mut()
            .shift_remove(&archetype.crc())
            .is_none()
        {
            Log::error(&format!(
                "Failed to find {} in archetype name map",
                archetype.name()
            ));
        }

        archetype.set_is_freed(true);
    }

    pub fn find_archetype(&self, name: &PartName) -> Option<ArchetypeLease> {
        self.find_loaded(name).map(|found| self.lease(&found))
    }

    fn add_compound_archetype_part(
        &self,
        compound: &EngineArchetypeRef,
        names: Option<&UtfEntry>,
        part_files: &UtfEntry,
    ) {
        if let Some(part) = self.create_compound_archetype_part(names, part_files) {
            compound.parts_mut().push(part);
        } else {
            Log::warning(
                "SceneEngine.CreateCompoundArchetype: unable to create part archetype, ignoring...",
            );
        }
    }

    fn create_compound_archetype_part(
        &self,
        names: Option<&UtfEntry>,
        part_files: &UtfEntry,
    ) -> Option<Rc<ArchetypePart>> {
        let part_name = names.and_then(|names| names.read_string("Object name", PART_NAME_MAX));
        let file_name = names.and_then(|names| names.read_string("File name", PART_NAME_MAX));
        let (Some(part_name), Some(file_name)) = (part_name, file_name) else {
            return None;
        };

        let loaded;
        let full_path = (file_name.chars().count() > 1 && file_name.chars().nth(1) == Some(':'))
            || file_name.starts_with("\\\\");
        if let Some(embedded) = part_files.child(&file_name) {
            loaded = self.load(
                &PartName::from_name(&file_name),
                embedded.open_directory().as_ref(),
            );
        } else if let Some(search) = self.search_path().filter(|_| !full_path) {
            loaded = match search.child(&file_name) {
                Some(found) => self.load(
                    &PartName::from_name(&file_name),
                    found.open_directory().as_ref(),
                ),
                None => None,
            };
        } else {
            let archive = UtfArchive::open(&file_name);
            loaded = match &archive {
                Some(archive) => self.load(&PartName::from_name(&file_name), Some(&archive.root())),
                None => None,
            };
        }
        loaded.map(|loaded| Rc::new(ArchetypePart::new(&part_name, loaded)))
    }

    fn create_compound_archetype(
        &self,
        compound: &EngineArchetypeRef,
        compound_directory: &UtfEntry,
        part_files: &UtfEntry,
    ) {
        self.add_compound_archetype_part(
            compound,
            compound_directory.directory("Root").as_ref(),
            part_files,
        );
        for entry in compound_directory.children() {
            if starts_with_ignore_case(&entry.name(), "Part") {
                self.add_compound_archetype_part(compound, Some(&entry), part_files);
            }
        }

        let Some(constraints) = compound_directory.directory("Cons") else {
            return;
        };

        let mut record = vec![0u8; CYL_SIZE as usize];
        for file in constraints.children() {
            let file_name = file.name();
            if file_name.starts_with('.') || file.is_directory() {
                continue;
            }

            let file_size = file.size();

            let r#type = JointInfo::get_type_from_name(&file_name);
            let record_size = match r#type {
                JointType::Fixed | JointType::Translational | JointType::Loose => FIX_SIZE,
                JointType::Prismatic | JointType::Revolute => REV_SIZE,
                JointType::Cylindrical => CYL_SIZE,
                JointType::Spherical => SPHERE_SIZE,
                _ => 0,
            };
            if record_size == 0 {
                Log::warning("Engine: unknown joint type, probably random garbage");
            }

            let joint_count = if record_size != 0 {
                file_size / record_size as u32
            } else {
                0
            };

            for joint in 0..joint_count {
                let bytes = &mut record[..record_size as usize];
                if file.read(bytes, joint as i64 * record_size as i64) != record_size {
                    continue;
                }

                let parent_name = UtfEntry::c_string(&record);
                let child_name = UtfEntry::c_string(&record[PART_NAME_MAX as usize..]);

                let parent = compound.get_part(&PartName::from_name(&parent_name));
                let child = compound.get_part(&PartName::from_name(&child_name));

                let (Some(parent), Some(child)) = (parent, child) else {
                    Log::warning(&format!("Joint {parent_name}<->{child_name} not found!"));
                    continue;
                };

                let info = Self::read_joint(
                    r#type,
                    &record[(PART_NAME_MAX * 2) as usize..record_size as usize],
                );
                compound
                    .joints_mut()
                    .push(Rc::new(ArchetypeJoint::new(parent, child, info)));
            }
        }
    }

    fn read_joint(r#type: JointType, record: &[u8]) -> JointInfo {
        let mut info = JointInfo {
            r#type,
            ..JointInfo::default()
        };

        match r#type {
            JointType::Loose | JointType::Translational | JointType::Fixed => {
                info.child_point = Self::read_vector(record, 0);
                info.relative_orientation = Self::read_matrix(record, 12);
            }
            JointType::Prismatic | JointType::Revolute => {
                info.parent_point = Self::read_vector(record, 0);
                info.child_point = Self::read_vector(record, 12);
                info.relative_orientation = Self::read_matrix(record, 24);
                info.axis = Self::read_vector(record, 60);
                info.min0 = Self::read_float(record, 72);
                info.max0 = Self::read_float(record, 76);
            }
            JointType::Cylindrical => {
                info.parent_point = Self::read_vector(record, 0);
                info.child_point = Self::read_vector(record, 12);
                info.relative_orientation = Self::read_matrix(record, 24);
                info.axis = Self::read_vector(record, 60);
                info.min0 = Self::read_float(record, 72);
                info.max0 = Self::read_float(record, 76);
                info.min1 = Self::read_float(record, 80);
                info.max1 = Self::read_float(record, 84);
            }
            JointType::Spherical => {
                info.parent_point = Self::read_vector(record, 0);
                info.child_point = Self::read_vector(record, 12);
                info.relative_orientation = Self::read_matrix(record, 24);
                info.min0 = Self::read_float(record, 60);
                info.max0 = Self::read_float(record, 64);
                info.min1 = Self::read_float(record, 68);
                info.max1 = Self::read_float(record, 72);
                info.set_min2(Self::read_float(record, 76));
                info.set_max2(Self::read_float(record, 80));
            }
            _ => {}
        }
        info
    }

    fn read_float(bytes: &[u8], offset: usize) -> f32 {
        let slice = &bytes[offset..];
        f32::from_le_bytes([slice[0], slice[1], slice[2], slice[3]])
    }

    fn read_vector(bytes: &[u8], offset: usize) -> Vector {
        Vector::new(
            Self::read_float(bytes, offset),
            Self::read_float(bytes, offset + 4),
            Self::read_float(bytes, offset + 8),
        )
    }

    fn read_matrix(bytes: &[u8], offset: usize) -> Matrix3 {
        let mut floats = [0.0f32; Matrix3::FLOAT_COUNT as usize];
        for (index, float) in floats.iter_mut().enumerate() {
            *float = Self::read_float(bytes, offset + index * 4);
        }
        Matrix3::from(&floats)
    }

    pub fn create_instance(
        &self,
        archetype: Option<&EngineArchetypeRef>,
        handler: Option<Rc<dyn IInstanceHandler>>,
    ) -> Option<EngineInstanceRef> {
        let archetype = archetype.filter(|archetype| !archetype.is_freed())?;

        if archetype.is_compound() {
            let root = self.create_compound_instance(archetype, handler);
            if let Some(root) = &root {
                root.handler().create_instance();
            }
            return root;
        }

        archetype.add_reference();

        let id = self.next_instance_id.get();
        self.next_instance_id.set(id.wrapping_add(1));
        let handler = handler.unwrap_or_else(|| Rc::new(LocalInstanceHandler::new()));
        let created = Rc::new(EngineInstance::new(
            self.this.clone(),
            id,
            archetype.clone(),
            handler,
        ));

        created.handler().initialize_instance(&created);

        for component in self.components() {
            component.create_instance(&created);
        }

        created.handler().create_instance();
        Some(created)
    }

    fn create_compound_instance(
        &self,
        compound: &EngineArchetypeRef,
        handler: Option<Rc<dyn IInstanceHandler>>,
    ) -> Option<EngineInstanceRef> {
        let mut part_instances: BTreeMap<u32, EngineInstanceRef> = BTreeMap::new();
        let mut part_handler = handler;

        let parts = compound.parts().clone();
        for part in &parts {
            let Some(instance) = self.create_instance(Some(part.archetype()), part_handler.clone())
            else {
                continue;
            };

            instance.set_root_archetype(Some(compound.clone()));
            instance.set_part(Some(part.clone()));

            part_instances.insert(part.crc(), instance);

            compound.add_reference();

            part_handler = None;
        }

        if part_instances.is_empty() {
            return None;
        }

        let mut parent_instance: Option<EngineInstanceRef> = None;

        let joints = compound.joints().clone();
        for joint in &joints {
            let Some(child_instance) = part_instances.get(&joint.child().crc()) else {
                Log::warning(&format!(
                    "Unable to find child part '{}' in archetype '{}'",
                    joint.child().name(),
                    compound.name()
                ));
                continue;
            };

            let Some(parent) = part_instances.get(&joint.parent().crc()) else {
                Log::warning(&format!(
                    "Unable to find parent part '{}' in archetype '{}'",
                    joint.parent().name(),
                    compound.name()
                ));
                continue;
            };
            parent_instance = Some(parent.clone());

            if !parent.add_child(child_instance, joint.info()) {
                Log::warning("Unable to connect child to parent");
            }
        }

        parent_instance
            .map(|parent| parent.root())
            .or_else(|| part_instances.values().next().cloned())
    }

    pub(crate) fn destroy(&self, instance: &EngineInstanceRef) {
        if !instance.is_destroyed() {
            self.destroy_instance_tree(instance);
        }
    }

    fn destroy_instance_tree(&self, instance: &EngineInstanceRef) {
        while let Some(child) = instance.first_child() {
            self.destroy_instance_tree(&child);
        }

        instance.handler().destroy_instance();

        if let Some(parent) = instance.parent() {
            parent.remove_child(instance);
        }

        for component in self.components() {
            component.destroy_instance(instance);
        }

        self.release_archetype(instance.archetype());

        if let Some(root_archetype) = instance.root_archetype() {
            self.release_archetype(&root_archetype);
        }

        instance.mark_destroyed();
    }

    pub fn update_components(&self, instance: Option<&EngineInstanceRef>, seconds: f32) {
        if let Some(instance) = instance.filter(|instance| !instance.is_destroyed()) {
            instance.update_joints_above();
            self.update_components_below(instance, seconds);
        }
    }

    fn update_components_below(&self, instance: &EngineInstanceRef, seconds: f32) {
        for component in self.components() {
            component.update_instance(instance, seconds);
        }
        let mut child = instance.first_child();
        while let Some(current) = child {
            current.update_joint();
            self.update_components_below(&current, seconds);
            child = current.next();
        }
    }
}
