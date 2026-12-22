use std::cell::RefCell;
use std::rc::{Rc, Weak};

use indexmap::IndexMap;
use liberty_engine::meshes::VMeshData;
use liberty_files::utf::UtfEntry;
use liberty_graphics::RenderPipelineRef;
use liberty_platform::{DacomCrc, Log};

use crate::meshes::v_mesh_buffer_group::VMeshBufferGroup;
use crate::meshes::{VMeshEntry, VMeshSet};

const DIRECTORY_NAME: &str = "VMeshLibrary";

pub struct VMeshLibrary {
    self_ref: Weak<VMeshLibrary>,
    pipeline: RenderPipelineRef,
    meshes: RefCell<IndexMap<u32, Rc<VMeshEntry>>>,
}

impl VMeshLibrary {
    pub fn new(pipeline: &RenderPipelineRef) -> Rc<VMeshLibrary> {
        Rc::new_cyclic(|self_ref| VMeshLibrary {
            self_ref: self_ref.clone(),
            pipeline: pipeline.clone(),
            meshes: RefCell::new(IndexMap::new()),
        })
    }

    pub fn load_library(&self, directory: Option<&UtfEntry>) -> VMeshSet {
        let Some(library) = directory.and_then(|directory| directory.directory(DIRECTORY_NAME))
        else {
            return VMeshSet::none();
        };

        let mut loaded = Vec::new();
        let mut group: Option<Rc<VMeshBufferGroup>> = None;
        for entry in library.children() {
            let name = entry.name();
            if !entry.is_directory() || name.starts_with('.') {
                continue;
            }

            let Some(mesh) = self.load(&entry, &name) else {
                Log::warning(&format!("couldnt load {name}"));
                continue;
            };

            loaded.push(mesh.clone());
            let current = group
                .get_or_insert_with(|| VMeshBufferGroup::new(&self.pipeline))
                .clone();
            if !current.add(&mesh) {
                if current.is_empty() {
                    current.free_buffers();
                }
                let replacement = VMeshBufferGroup::new(&self.pipeline);
                group = Some(replacement.clone());
                if !replacement.add(&mesh) {
                    Log::warning(&format!("couldnt add vmesh to vmeshlibrary? {name}"));
                }
            }
        }

        if let Some(group) = &group
            && group.is_empty()
        {
            group.free_buffers();
        }
        if !loaded.is_empty() {
            VMeshSet::new(loaded)
        } else {
            VMeshSet::none()
        }
    }

    pub fn find(&self, name_crc: u32) -> Option<Rc<VMeshEntry>> {
        self.meshes.borrow().get(&name_crc).cloned()
    }

    pub(crate) fn forget(&self, name_crc: u32) {
        let removed = self.meshes.borrow_mut().shift_remove(&name_crc);
        drop(removed);
    }

    fn load(&self, directory: &UtfEntry, name: &str) -> Option<Rc<VMeshEntry>> {
        let crc = DacomCrc::compute_str(name);
        if let Some(shared) = self.find(crc) {
            shared.add_reference();
            return Some(shared);
        }
        let Some(data) = VMeshData::read(directory) else {
            Log::error("couldnt load vmesh persistant data; bad version?");
            return None;
        };
        if !data.has_group_indices() {
            Log::warning(&format!("mesh in old format: {name}"));
            return None;
        }
        let mesh = Rc::new(VMeshEntry::new(self.self_ref.clone(), crc, data));
        self.meshes.borrow_mut().insert(crc, mesh.clone());
        Some(mesh)
    }
}
