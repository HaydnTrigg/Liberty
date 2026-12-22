use std::rc::Rc;

use liberty_files::utf::UtfEntry;

use super::{SphereMeshData, TriangleMeshData};
use crate::scene::{ComponentSlot, EngineArchetypeRef, EngineInstanceRef};

#[derive(Clone, Debug)]
pub enum MeshLevel {
    Sphere(Rc<SphereMeshData>),
    TriangleMesh(Rc<TriangleMeshData>),
}

type Loader = fn(&UtfEntry) -> Option<MeshLevel>;

const COMPONENTS: [Loader; 2] = [
    |directory| SphereMeshData::load(directory).map(|sphere| MeshLevel::Sphere(Rc::new(sphere))),
    |directory| {
        TriangleMeshData::load(directory, true).map(|mesh| MeshLevel::TriangleMesh(Rc::new(mesh)))
    },
];

static LEVELS: ComponentSlot<Rc<Vec<MeshLevel>>> = ComponentSlot::new();

#[derive(Default)]
pub struct MeshBoundsComponent;

impl MeshBoundsComponent {
    pub fn new() -> MeshBoundsComponent {
        MeshBoundsComponent
    }

    pub fn create_archetype(&self, archetype: &EngineArchetypeRef, directory: &UtfEntry) {
        if archetype.try_get(&LEVELS).is_some() {
            return;
        }
        let levels = Self::create_multi_level(directory)
            .or_else(|| Self::create(directory).map(|level| vec![level]));
        let Some(levels) = levels else {
            return;
        };
        archetype.set(&LEVELS, Rc::new(levels));
    }

    pub fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        archetype.clear(&LEVELS);
    }

    pub fn create_instance(&self, instance: &EngineInstanceRef) {
        let Some(levels) = instance.archetype().try_get(&LEVELS) else {
            return;
        };
        let mut triangle_mesh = false;
        for level in levels.iter() {
            let (center, radius) = match level {
                MeshLevel::TriangleMesh(mesh) => {
                    if triangle_mesh {
                        continue;
                    }
                    triangle_mesh = true;
                    mesh.get_bounding_sphere()
                }
                MeshLevel::Sphere(sphere) => sphere.get_bounding_sphere(),
            };
            instance.set_bounding_sphere(radius, center, false);
        }
    }

    fn create(directory: &UtfEntry) -> Option<MeshLevel> {
        for component in COMPONENTS {
            if let Some(level) = component(directory) {
                return Some(level);
            }
        }
        None
    }

    fn create_multi_level(directory: &UtfEntry) -> Option<Vec<MeshLevel>> {
        let multi_level = directory.directory("MultiLevel")?;
        let count = match multi_level.read_all("Switch2") {
            Some(distances) if distances.len() >= size_of::<f32>() => {
                (distances.len() / size_of::<f32>()) as i32 - 1
            }
            _ => 1,
        };
        let mut levels = Vec::with_capacity(count.max(0) as usize);
        for level in 0..count {
            let mut read = None;
            if let Some(folder) = multi_level.directory(&format!("Level{level}")) {
                for component in COMPONENTS {
                    read = component(&folder).or(read);
                }
            }
            levels.push(read?);
        }
        Some(levels)
    }
}
