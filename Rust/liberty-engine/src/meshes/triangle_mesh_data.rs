use std::cell::{Cell, RefCell};
use std::rc::Rc;

use bytemuck::Pod;
use liberty_files::utf::UtfEntry;
use liberty_platform::{DacomCrc, Log};

use super::{TriangleMeshAnimation, TriangleMeshFaceGroupData, TriangleMeshItem};
use crate::mathematics::Vector;

const VECTOR_SIZE: i32 = 12;
const COORDINATE_SIZE: i32 = 8;
const COLOR_SIZE: i32 = 4;

#[derive(Clone, Debug)]
pub struct TriangleMeshData {
    bounding_box: RefCell<[f32; 6]>,
    centroid: Cell<Vector>,
    sphere_center: Cell<Vector>,
    sphere_radius: Cell<f32>,
    box_valid: Cell<bool>,
    sphere_valid: Cell<bool>,
    has_geometry: bool,
    has_face_groups: bool,
    vertex_count: i32,
    points: TriangleMeshItem,
    normals: TriangleMeshItem,
    uv0: TriangleMeshItem,
    uv1: TriangleMeshItem,
    colors: TriangleMeshItem,
    animation: Option<TriangleMeshAnimation>,
    face_groups: Vec<TriangleMeshFaceGroupData>,
}

impl TriangleMeshData {
    pub const MATERIAL_NAME_LENGTH: i32 = 64;

    fn new() -> TriangleMeshData {
        TriangleMeshData {
            bounding_box: RefCell::new([0.0; 6]),
            centroid: Cell::new(Vector::default()),
            sphere_center: Cell::new(Vector::default()),
            sphere_radius: Cell::new(-1.0),
            box_valid: Cell::new(false),
            sphere_valid: Cell::new(false),
            has_geometry: false,
            has_face_groups: false,
            vertex_count: 0,
            points: TriangleMeshItem::default(),
            normals: TriangleMeshItem::default(),
            uv0: TriangleMeshItem::default(),
            uv1: TriangleMeshItem::default(),
            colors: TriangleMeshItem::default(),
            animation: None,
            face_groups: Vec::new(),
        }
    }

    pub fn has_geometry(&self) -> bool {
        self.has_geometry
    }

    pub fn has_face_groups(&self) -> bool {
        self.has_face_groups
    }

    pub fn vertex_count(&self) -> i32 {
        self.vertex_count
    }

    pub fn points(&self) -> &TriangleMeshItem {
        &self.points
    }

    pub fn normals(&self) -> &TriangleMeshItem {
        &self.normals
    }

    pub fn uv0(&self) -> &TriangleMeshItem {
        &self.uv0
    }

    pub fn uv1(&self) -> &TriangleMeshItem {
        &self.uv1
    }

    pub fn colors(&self) -> &TriangleMeshItem {
        &self.colors
    }

    pub fn animation(&self) -> Option<&TriangleMeshAnimation> {
        self.animation.as_ref()
    }

    pub fn face_groups(&self) -> &[TriangleMeshFaceGroupData] {
        &self.face_groups
    }

    pub fn load(directory: &UtfEntry, tristrips: bool) -> Option<TriangleMeshData> {
        let mesh = directory.directory("Mesh")?;
        let mut mesh_data = TriangleMeshData::new();
        if let Some(geometry) = mesh.directory("Geometry") {
            mesh_data.has_geometry = true;
            let points = geometry.read_all("Points");
            let point_indices = read_array::<u32>(&geometry, "Point_indices");
            mesh_data.vertex_count = point_indices
                .as_ref()
                .map_or(0, |indices| indices.len() as i32);
            let points_count =
                points.as_ref().map_or(0, |points| points.len() as i32) / VECTOR_SIZE;
            mesh_data.points = TriangleMeshItem::new(
                points.map(Rc::from),
                VECTOR_SIZE,
                points_count,
                point_indices.map(Rc::from),
            );
            mesh_data.normals = mesh_data.load_item(
                &geometry,
                "Vertex_normals",
                "Vertex_normal_indices",
                VECTOR_SIZE,
            );
            mesh_data.uv0 = mesh_data.load_item(&geometry, "UV0", "UV0_indices", COORDINATE_SIZE);
            mesh_data.uv1 = mesh_data.load_item(&geometry, "UV1", "UV1_indices", COORDINATE_SIZE);
            mesh_data.colors =
                mesh_data.load_item(&geometry, "Color0", "Color0_indices", COLOR_SIZE);
            if let Some(lookup) =
                read_array::<u32>(&geometry, "UV0_anim_lookup").filter(|lookup| !lookup.is_empty())
            {
                let frame_count = read_value::<u32>(&geometry, "UV0_frame_count");
                let fps = read_value::<f32>(&geometry, "UV0_fps");
                mesh_data.animation = Some(TriangleMeshAnimation {
                    lookup,
                    frame_count,
                    frames: read_array::<f32>(&geometry, "UV0_anim"),
                    fps,
                    interpolate: read_value::<u32>(&geometry, "UV0_interpolate") != 0,
                    duration: frame_count.wrapping_sub(1) as f32 / fps,
                });
            }
        }
        if let Some(groups) = mesh.directory("Face_groups") {
            mesh_data.has_face_groups = true;
            let mut face_groups = Vec::new();
            if let Some(count) = groups.read_all("Count").filter(|count| count.len() >= 4) {
                let group_count = u32::from_le_bytes([count[0], count[1], count[2], count[3]]);
                for group in 0..group_count {
                    if let Some(folder) = groups.directory(&format!("Group{}", group as i32)) {
                        face_groups.push(Self::load_face_group(&folder, tristrips));
                    }
                }
            }
            mesh_data.face_groups = face_groups;
        }
        Some(mesh_data)
    }

    pub fn get_bounding_box(&self, bounding_box: &mut [f32]) {
        if !self.box_valid.get() {
            let mut cached = self.bounding_box.borrow_mut();
            cached.fill(0.0);
            let points = self.point_span();
            if !points.is_empty() {
                cached[0] = points[0].x;
                cached[1] = points[0].x;
                cached[2] = points[0].y;
                cached[3] = points[0].y;
                cached[4] = points[0].z;
                cached[5] = points[0].z;
                for point in &points[1..] {
                    bound(&mut cached, point.x, 0);
                    bound(&mut cached, point.y, 2);
                    bound(&mut cached, point.z, 4);
                }
                self.box_valid.set(true);
            }
        }
        bounding_box[..6].copy_from_slice(&*self.bounding_box.borrow());
    }

    pub fn get_bounding_sphere(&self) -> (Vector, f32) {
        if !self.sphere_valid.get() {
            let mut sphere_center = Vector::default();
            let mut sphere_radius = 0.0f32;
            let points = self.point_span();
            if !points.is_empty() {
                let (mut min_x, mut max_x, mut min_y, mut max_y, mut min_z, mut max_z) =
                    (0usize, 0usize, 0usize, 0usize, 0usize, 0usize);
                for point_index in 1..points.len() {
                    extreme(
                        point_index,
                        points[point_index].x,
                        points[min_x].x,
                        points[max_x].x,
                        &mut min_x,
                        &mut max_x,
                    );
                    extreme(
                        point_index,
                        points[point_index].y,
                        points[min_y].y,
                        points[max_y].y,
                        &mut min_y,
                        &mut max_y,
                    );
                    extreme(
                        point_index,
                        points[point_index].z,
                        points[min_z].z,
                        points[max_z].z,
                        &mut min_z,
                        &mut max_z,
                    );
                }
                let span_x = points[max_x].x - points[min_x].x;
                let span_y = points[max_y].y - points[min_y].y;
                let span_z = points[max_z].z - points[min_z].z;
                let mut largest = if span_x > span_y { span_x } else { span_y };
                largest = if largest > span_z { largest } else { span_z };
                sphere_center = 0.5
                    * Vector::new(
                        points[min_x].x + points[max_x].x,
                        points[max_y].y + points[min_y].y,
                        points[max_z].z + points[min_z].z,
                    );
                sphere_radius = 0.5 * largest;
                let mut squared = sphere_radius * sphere_radius;
                for point in &points {
                    let delta = *point - sphere_center;
                    let distance_squared =
                        delta.y * delta.y + delta.z * delta.z + delta.x * delta.x;
                    if distance_squared > squared {
                        let distance = distance_squared.sqrt();
                        sphere_radius = 0.5 * (sphere_radius + distance);
                        squared = sphere_radius * sphere_radius;
                        let offset = distance - sphere_radius;
                        sphere_center =
                            (sphere_radius * sphere_center + offset * *point) / distance;
                    }
                }
                self.sphere_valid.set(true);
            }
            self.sphere_center.set(sphere_center);
            self.sphere_radius.set(sphere_radius);
        }
        (self.sphere_center.get(), self.sphere_radius.get())
    }

    pub fn get_centroid(&self) -> Vector {
        if self.sphere_valid.get() {
            return self.centroid.get();
        }
        let mut centroid = Vector::default();
        let points = self.point_span();
        if !points.is_empty() {
            for _ in 0..points.len() {
                centroid += points[0];
            }
            centroid /= points.len() as i32 as f32;
        }
        self.centroid.set(centroid);
        centroid
    }

    fn point_span(&self) -> Vec<Vector> {
        let length = (self.points.count * VECTOR_SIZE) as usize;
        let data: &[u8] = match &self.points.data {
            Some(data) => &data[..length],
            None => &[][..length],
        };
        data.as_chunks::<{ VECTOR_SIZE as usize }>()
            .0
            .iter()
            .map(|chunk| bytemuck::pod_read_unaligned::<Vector>(chunk))
            .collect()
    }

    fn load_item(
        &mut self,
        geometry: &UtfEntry,
        data_name: &str,
        indices_name: &str,
        size: i32,
    ) -> TriangleMeshItem {
        let data = geometry.read_all(data_name);
        let count = data.as_ref().map_or(0, |data| data.len() as i32) / size;
        if count == 0 {
            return TriangleMeshItem::default();
        }
        let indices = read_array::<u32>(geometry, indices_name);
        if let Some(indices) = &indices {
            self.vertex_count = indices.len() as i32;
        }
        TriangleMeshItem::new(data.map(Rc::from), size, count, indices.map(Rc::from))
    }

    fn load_face_group(folder: &UtfEntry, tristrips: bool) -> TriangleMeshFaceGroupData {
        let mut material_id = 0;
        if let Some(name) = folder.read_all("Material_name") {
            material_id =
                DacomCrc::compute(&name[..name.len().min(Self::MATERIAL_NAME_LENGTH as usize - 1)]);
        } else {
            Log::warning("No Material_name found");
        }
        let mut faces = read_array::<u16>(folder, "Tristrip_indices");
        let mut strip = faces.is_some();
        if let Some(strip_faces) = faces.as_ref().filter(|_| !tristrips) {
            faces = Some(strip_to_list(strip_faces));
            strip = false;
        } else if !strip {
            faces = read_array::<u16>(folder, "Face_indices");
        }
        let (min, max) = make_relative(faces.as_deref_mut());
        TriangleMeshFaceGroupData {
            material_id,
            strip,
            face_indices: faces,
            min_vertex: min,
            max_vertex: max,
            edge_indices: read_array::<u16>(folder, "Edge_indices"),
            edge_angles: read_array::<f32>(folder, "Edge_angles"),
        }
    }
}

fn bound(bounding_box: &mut [f32; 6], value: f32, max_slot: usize) {
    if value > bounding_box[max_slot] {
        bounding_box[max_slot] = value;
    } else if value < bounding_box[max_slot + 1] {
        bounding_box[max_slot + 1] = value;
    }
}

fn extreme(
    index: usize,
    value: f32,
    min: f32,
    max: f32,
    min_index: &mut usize,
    max_index: &mut usize,
) {
    if value < min {
        *min_index = index;
    } else if value > max {
        *max_index = index;
    }
}

fn make_relative(indices: Option<&mut [u16]>) -> (i32, i32) {
    let Some(indices) = indices.filter(|indices| !indices.is_empty()) else {
        return (0, 0);
    };
    let first = indices[0];
    let last = indices[indices.len() - 1];
    let mut min = if first < last { first } else { last } as i32;
    let mut max = if first < last { last } else { first } as i32;
    for &index in indices.iter() {
        if (index as i32) < min {
            min = index as i32;
        } else if index as i32 > max {
            max = index as i32;
        }
    }
    for index in indices.iter_mut() {
        *index = index.wrapping_sub(min as u16);
    }
    (min, max)
}

fn strip_to_list(strip: &[u16]) -> Vec<u16> {
    let mut list = Vec::new();
    let mut triangle = 0usize;
    while triangle + 2 < strip.len() {
        let (corner0, corner1, corner2) =
            (strip[triangle], strip[triangle + 1], strip[triangle + 2]);
        if corner0 != corner1 && corner1 != corner2 && corner2 != corner0 {
            list.push(corner0);
            list.push(if (triangle & 1) != 0 {
                corner2
            } else {
                corner1
            });
            list.push(if (triangle & 1) != 0 {
                corner1
            } else {
                corner2
            });
        }
        triangle += 1;
    }
    list
}

fn read_array<T: Pod>(directory: &UtfEntry, name: &str) -> Option<Vec<T>> {
    let bytes = directory.read_all(name)?;
    let size = size_of::<T>();
    Some(
        bytes
            .chunks_exact(size)
            .map(bytemuck::pod_read_unaligned::<T>)
            .collect(),
    )
}

fn read_value<T: Pod + Default>(directory: &UtfEntry, name: &str) -> T {
    match directory.read_all(name) {
        Some(bytes) if bytes.len() >= size_of::<T>() => {
            bytemuck::pod_read_unaligned::<T>(&bytes[..size_of::<T>()])
        }
        _ => T::default(),
    }
}
