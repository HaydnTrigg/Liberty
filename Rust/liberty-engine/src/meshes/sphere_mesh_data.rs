use std::cell::Cell;
use std::cmp::Ordering;

use liberty_files::utf::UtfEntry;
use liberty_platform::{DacomCrc, Log};

use super::TriangleMeshData;
use crate::mathematics::Vector;

#[derive(Clone, Debug)]
pub struct SphereMeshData {
    radius: f32,
    side_material_ids: Vec<u32>,
    atmosphere_scale: Cell<f32>,
}

impl SphereMeshData {
    fn new(radius: f32, side_material_ids: Vec<u32>) -> SphereMeshData {
        SphereMeshData {
            radius,
            side_material_ids,
            atmosphere_scale: Cell::new(1.0),
        }
    }

    pub fn radius(&self) -> f32 {
        self.radius
    }

    pub fn side_material_ids(&self) -> &[u32] {
        &self.side_material_ids
    }

    pub fn atmosphere_scale(&self) -> f32 {
        self.atmosphere_scale.get()
    }

    pub fn set_atmosphere_scale(&self, value: f32) {
        self.atmosphere_scale.set(value);
    }

    pub fn load(directory: &UtfEntry) -> Option<SphereMeshData> {
        let sphere = directory.directory("Sphere")?;
        let radius = match sphere.read_all("Radius").filter(|file| file.len() >= 4) {
            Some(file) => f32::from_le_bytes([file[0], file[1], file[2], file[3]]),
            None => {
                Log::warning("SphereMeshArchetype: load: no radius! invalid sphere file?");
                -1.0
            }
        };
        let sides = match sphere.read_all("Sides").filter(|file| file.len() >= 4) {
            Some(file) => u32::from_le_bytes([file[0], file[1], file[2], file[3]]),
            None => {
                Log::warning("SphereMeshArchetype: load: no sides! invalid sphere file?");
                0
            }
        };
        let mut ids = vec![0u32; sides as usize];
        for (side, id) in ids.iter_mut().enumerate() {
            if let Some(name) = sphere.read_all(&format!("M{side}")) {
                *id = DacomCrc::compute(
                    &name[..name
                        .len()
                        .min(TriangleMeshData::MATERIAL_NAME_LENGTH as usize - 1)],
                );
            } else {
                Log::warning(
                    "SphereMeshArchetype: load: material name not found! invalid sphere file?",
                );
            }
        }
        Some(SphereMeshData::new(radius, ids))
    }

    pub fn get_bounding_box(&self, bounding_box: &mut [f32]) {
        if self.radius.partial_cmp(&0.0).is_none_or(Ordering::is_lt) {
            bounding_box[..6].fill(0.0);
            return;
        }
        let extent = self.atmosphere_scale.get() * self.radius;
        for axis in (0..6).step_by(2) {
            bounding_box[axis] = extent;
            bounding_box[axis + 1] = -extent;
        }
    }

    pub fn get_bounding_sphere(&self) -> (Vector, f32) {
        let center = Vector::default();
        let radius = if self.radius.partial_cmp(&0.0).is_none_or(Ordering::is_lt) {
            self.radius
        } else {
            self.atmosphere_scale.get() * self.radius
        };
        (center, radius)
    }
}
