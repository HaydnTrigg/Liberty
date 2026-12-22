use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use liberty_files::DataFolder;
use liberty_game::common::Bodypart;
use liberty_game::common::DetailSwitchTable;
use liberty_game::common::LoadingProgress;
use liberty_game::common::RtcSlider;
use liberty_rendering::characters::DeformPartDescription;
use liberty_rendering::characters::DeformPartMeshDescription;
use liberty_rendering::characters::DeformableObject;
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static DEFORMABLE_MODEL_SHARED: RefCell<Option<Rc<DeformableModel>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct DeformableModel {
    pub this: Weak<Self>,
    pub deformable: RefCell<Option<Rc<DeformableObject>>>,
    pub lods: RefCell<Vec<i32>>,
    pub distances: RefCell<Vec<Vec<f32>>>,
    pub tables: RefCell<Vec<Option<Rc<DetailSwitchTable>>>>,
}

impl DeformableModel {
    pub const PART_COUNT: i32 = 4;
    pub const LOD_COUNT: i32 = 16;
    pub fn with_static_shared<R>(f: impl FnOnce(&RefCell<Option<Rc<DeformableModel>>>) -> R) -> R {
        DEFORMABLE_MODEL_SHARED.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            deformable: RefCell::new(None),
            lods: RefCell::new(vec![0; Self::PART_COUNT as usize]),
            distances: RefCell::new(vec![
                vec![0.0; Self::LOD_COUNT as usize];
                Self::PART_COUNT as usize
            ]),
            tables: RefCell::new(vec![None; Self::PART_COUNT as usize]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<DeformableModel>) {
        *self.deformable.borrow_mut() = other.deformable.borrow().clone();
        *self.lods.borrow_mut() = other.lods.borrow().clone();
        *self.distances.borrow_mut() = other.distances.borrow().clone();
        *self.tables.borrow_mut() = other.tables.borrow().clone();
    }
    pub fn release_shared() {
        Self::shared().release();
    }
    pub fn shared() -> Rc<DeformableModel> {
        DEFORMABLE_MODEL_SHARED.with(|shared| {
            shared
                .borrow_mut()
                .get_or_insert_with(DeformableModel::new)
                .clone()
        })
    }
    pub fn load(&self, parts: &[Option<Rc<Bodypart>>]) {
        let part_count = Self::PART_COUNT as usize;
        let parts: Vec<Option<Rc<Bodypart>>> = parts
            .iter()
            .map(|part| part.clone().filter(|part| !part.mesh.borrow().is_empty()))
            .collect();
        let mut dynamic_lods = 2;
        let mut skip_first_lod = false;
        if RtcSlider::is_enabled(Some("low_character_lod")) {
            skip_first_lod = true;
            dynamic_lods = 3;
        }

        let mut descriptions = Vec::new();
        for (part_index, part) in parts.iter().enumerate() {
            let Some(part) = part else {
                continue;
            };
            descriptions.push(DeformPartDescription {
                mesh_count: Self::LOD_COUNT,
                meshes: (0..Self::LOD_COUNT)
                    .map(|_| DeformPartMeshDescription::new_ref())
                    .collect(),
                file_name: Some(DataFolder::full_path(&part.get_mesh().unwrap_or_default())),
                skip_first_lod,
                skip_high_lods: false,
                dynamic_lod_count: if part_index == 0 {
                    u32::MAX
                } else {
                    dynamic_lods
                },
            });
        }

        LoadingProgress::refresh();
        let mut material_libraries: Vec<Option<Rc<ModelLibraries>>> = parts
            .iter()
            .map(|part| {
                part.as_ref().and_then(|part| {
                    ModelLibraryRegister::load(part.get_mesh().as_deref(), true, -1)
                })
            })
            .collect();

        LoadingProgress::refresh();
        let deformable = RenderHost::deformables().create(&mut descriptions);
        *self.deformable.borrow_mut() = deformable;

        LoadingProgress::refresh();
        for part_index in 0..part_count {
            if parts[part_index].is_some() {
                ModelLibraryRegister::release(&mut material_libraries[part_index]);
            }
        }

        LoadingProgress::refresh();
        let mut index = 0;
        for (part_index, part) in parts[..part_count].iter().enumerate() {
            let Some(part) = part else {
                self.lods.borrow_mut()[part_index] = 0;
                self.tables.borrow_mut()[part_index] = None;
                continue;
            };

            let lods = descriptions[index].mesh_count as usize;
            self.lods.borrow_mut()[part_index] = lods as i32;
            for (lod_index, mesh) in descriptions[index].meshes[..lods].iter().enumerate() {
                let table = part.required_switch_table();
                let lod_fraction = mesh.borrow().lod_fraction;
                self.distances.borrow_mut()[part_index][lod_index] =
                    table.get_switch_distance(lod_fraction * 100.0);
                self.tables.borrow_mut()[part_index] = Some(table);
            }
            if lods > 0 {
                self.distances.borrow_mut()[part_index][lods - 1] =
                    part.required_switch_table().get_switch_distance(0.0);
            }
            index += 1;
        }
    }
    pub fn release(&self) {
        let deformable = self.deformable.borrow().clone();
        if deformable.is_some() {
            RenderHost::deformables().destroy(deformable.as_ref());
        }
        *self.deformable.borrow_mut() = None;
        for part_index in 0..Self::PART_COUNT as usize {
            self.lods.borrow_mut()[part_index] = 0;
            self.tables.borrow_mut()[part_index] = None;
        }
    }
}
