use crate::common::ModelLibraryRegister;
use crate::interface::BodyPartDescription;
use crate::interface::BodyPartMesh;
use liberty_game::common::Costume;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::CostumePart;
use liberty_platform::Log;
use liberty_rendering::characters::DeformDescription;
use liberty_rendering::characters::DeformableObject;
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BodyDescription {
    pub this: Weak<Self>,
    pub base: RefCell<DeformDescription>,
    pub part_descriptions: Vec<Rc<BodyPartDescription>>,
    pub meshes: Vec<Rc<BodyPartMesh>>,
}

impl BodyDescription {
    pub const MAX_PARTS: i32 = 8;
    pub fn new(costume: &Costume) -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RefCell::new(DeformDescription::default()),
            part_descriptions: (0..Self::MAX_PARTS)
                .map(|_| BodyPartDescription::new())
                .collect(),
            meshes: (0..Self::MAX_PARTS).map(|_| BodyPartMesh::new()).collect(),
        });
        value.add_part(CostumePart::Body, costume.body);
        value.add_part(CostumePart::Head, costume.head);
        value.add_part(CostumePart::LeftHand, costume.left_hand);
        value.add_part(CostumePart::RightHand, costume.right_hand);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add_part(&self, r#type: CostumePart, id: u32) {
        if id != 0 {
            self.add(
                r#type,
                CostumeDescriptions::required()
                    .get_part_mesh(r#type, id)
                    .as_deref(),
            );
        }
    }
    pub fn add(&self, r#type: CostumePart, mesh: Option<&str>) {
        let mut index = self.base.borrow().part_count;
        if index < Self::MAX_PARTS {
            self.base.borrow_mut().part_count += 1;
            if r#type == CostumePart::Body && index != 0 {
                self.shift();
                index = 0;
            }
            self.set(index, mesh);
        }
    }
    pub fn set(&self, index: i32, mesh: Option<&str>) {
        let part_mesh = &self.meshes[index as usize];
        *part_mesh.name.borrow_mut() = mesh.unwrap_or_default().to_string();
        part_mesh.description.borrow_mut().mesh_name = Some(part_mesh.name.borrow().clone());
        let mut part = self.part_descriptions[index as usize].base.borrow_mut();
        part.meshes = vec![part_mesh.description.clone()];
        part.mesh_count = 1;
        part.file_name = None;
        part.skip_first_lod = false;
        part.skip_high_lods = true;
    }
    pub fn shift(&self) {
        for part_index in (1..Self::MAX_PARTS as usize).rev() {
            let mesh = &self.meshes[part_index];
            let previous = &self.meshes[part_index - 1];
            *mesh.name.borrow_mut() = previous.name.borrow().clone();
            mesh.description.borrow_mut().lod_fraction = previous.description.borrow().lod_fraction;
            self.part_descriptions[part_index].copy_from(&self.part_descriptions[part_index - 1]);
            self.part_descriptions[part_index].base.borrow_mut().meshes =
                vec![mesh.description.clone()];
            mesh.description.borrow_mut().mesh_name = Some(mesh.name.borrow().clone());
        }
    }
    pub fn create(&self) -> Option<Rc<DeformableObject>> {
        let part_count = self.base.borrow().part_count as usize;
        if part_count == 0 {
            return None;
        }

        let mut parts: Vec<_> = self.part_descriptions[..part_count]
            .iter()
            .map(|part| part.base.borrow().clone())
            .collect();
        let mut libraries: Vec<_> = parts
            .iter()
            .map(|part| {
                let mesh_name = part.meshes[0].borrow().mesh_name.clone();
                ModelLibraryRegister::load(mesh_name.as_deref(), true, -1)
            })
            .collect();
        let handle = RenderHost::deformables().create(&mut parts);
        if handle.is_none() {
            Log::warning(&format!(
                "BodyDescription: failed to create deformable with {part_count} parts"
            ));
        }
        for library in &mut libraries {
            ModelLibraryRegister::release(library);
        }
        handle
    }
}
