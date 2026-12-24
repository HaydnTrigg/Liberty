use std::cell::{Ref, RefCell};
use std::rc::Rc;

use liberty_engine::scene::{ArchetypeLease, EngineArchetypeRef, PartName, SceneEngine};
use liberty_files::utf::UtfEntry;
use liberty_platform::ends_with_ignore_case;

use super::BoneArchetype;
use liberty_engine::mathematics::affine_from_floats;

pub struct SkeletonArchetype {
    engine: Rc<SceneEngine>,
    root: RefCell<Option<ArchetypeLease>>,
    bones: RefCell<Vec<Rc<BoneArchetype>>>,
}

impl SkeletonArchetype {
    pub fn new(engine: &Rc<SceneEngine>) -> SkeletonArchetype {
        SkeletonArchetype {
            engine: engine.clone(),
            root: RefCell::new(None),
            bones: RefCell::new(Vec::new()),
        }
    }

    pub fn bones(&self) -> Ref<'_, Vec<Rc<BoneArchetype>>> {
        self.bones.borrow()
    }

    pub fn root(&self) -> Option<EngineArchetypeRef> {
        self.root
            .borrow()
            .as_ref()
            .map(|lease| lease.archetype().clone())
    }

    pub fn load(&self, name: &str, root: &UtfEntry) -> bool {
        for entry in root.children() {
            if !ends_with_ignore_case(&entry.name(), ".3db") {
                continue;
            }
            let Some(bone) = entry.open_directory() else {
                continue;
            };
            let skeleton = bone.directory("DFMSkeleton").unwrap_or(bone);
            let mut floats = [0.0f32; 12];
            if skeleton.read_value("Bone to root", &mut floats) {
                let bone_to_root = affine_from_floats(&floats);
                let lease = self
                    .engine
                    .create_archetype(&PartName::from_name(&entry.name()), Some(&skeleton));
                self.bones
                    .borrow_mut()
                    .push(Rc::new(BoneArchetype::new(lease, bone_to_root)));
            }
        }

        let search_path = self.engine.search_path();
        self.engine.set_search_path(Some(root.clone()));

        let created = self
            .engine
            .create_archetype(&PartName::from_name(name), Some(root));
        *self.root.borrow_mut() = created;

        self.engine.set_search_path(search_path);

        self.root.borrow().is_some()
    }

    pub fn release(&self) {
        let bones = self.bones.borrow().clone();
        for bone in &bones {
            bone.dispose_lease();
        }

        let root = self.root.borrow_mut().take();
        if let Some(mut root) = root {
            root.dispose();
        }
        self.bones.borrow_mut().clear();
    }
}
