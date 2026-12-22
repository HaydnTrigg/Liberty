use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{FastMath, Transform, Vector};
use liberty_engine::scene::PartName;
use liberty_files::utf::UtfEntry;
use liberty_platform::{Log, starts_with_ignore_case};

use super::{
    DeformableComponent, DeformableMesh, DeformableMeshFields, DeformablePart, DfmBoneWeight,
    DfmFaceGroup, DfmPoint, DfmUVBone, SkeletonInstance,
};
use crate::PipelineExtensions;
use crate::materials::{MaterialContext, UVBone, UVBoneContext};

const EYE_MATERIAL_TYPE: &str = "EyeMaterial";

const MAXIMUM_BLENDED_BONES: i32 = 4;

pub struct DeformablePartArchetype {
    base: DeformableMeshFields,
    point_indices: Vec<u32>,
    points: Vec<DfmPoint>,
    weights: Vec<DfmBoneWeight>,
    point_bones: Vec<(i32, i32)>,
    bone_points: Vec<Vec<u16>>,
    point_changed: RefCell<Vec<bool>>,
    point_vertices: Vec<Vec<i32>>,
    uvs: Vec<f32>,
    uv_indices: Vec<u32>,
    sphere_valid: Cell<bool>,
    sphere_center: Cell<Vector>,
    sphere_radius: Cell<f32>,
    face_groups: Vec<DfmFaceGroup>,
    uv_bones: Vec<DfmUVBone>,
    dynamic: bool,
}

fn value_at<T: Copy + Default>(values: &[T], index: usize) -> T {
    if index < values.len() {
        values[index]
    } else {
        T::default()
    }
}

impl DeformablePartArchetype {
    pub(crate) fn new(component: &Rc<DeformableComponent>, name: &str) -> DeformablePartArchetype {
        DeformablePartArchetype {
            base: DeformableMeshFields::new(component, name),
            point_indices: Vec::new(),
            points: Vec::new(),
            weights: Vec::new(),
            point_bones: Vec::new(),
            bone_points: Vec::new(),
            point_changed: RefCell::new(Vec::new()),
            point_vertices: Vec::new(),
            uvs: Vec::new(),
            uv_indices: Vec::new(),
            sphere_valid: Cell::new(false),
            sphere_center: Cell::new(Vector::default()),
            sphere_radius: Cell::new(0.0),
            face_groups: Vec::new(),
            uv_bones: Vec::new(),
            dynamic: false,
        }
    }

    pub fn face_groups(&self) -> &[DfmFaceGroup] {
        &self.face_groups
    }

    pub fn uv_bones(&self) -> &[DfmUVBone] {
        &self.uv_bones
    }

    pub fn dynamic(&self) -> bool {
        self.dynamic
    }

    pub(crate) fn set_dynamic(&mut self, value: bool) {
        self.dynamic = value;
    }

    fn strip_to_list(strip: &[u16]) -> Vec<u16> {
        let mut list = Vec::new();
        let mut strip_index = 0usize;
        while strip_index + 2 < strip.len() {
            if strip[strip_index] != strip[strip_index + 1]
                && strip[strip_index + 1] != strip[strip_index + 2]
                && strip[strip_index + 2] != strip[strip_index]
            {
                list.push(strip[strip_index]);
                if (strip_index & 1) != 0 {
                    list.push(strip[strip_index + 2]);
                    list.push(strip[strip_index + 1]);
                } else {
                    list.push(strip[strip_index + 1]);
                    list.push(strip[strip_index + 2]);
                }
            }
            strip_index += 1;
        }
        list
    }

    fn rebase_indices(indices: &mut [u16]) -> (i32, i32) {
        let mut min_vertex = indices[0] as i32;
        let mut max_vertex = indices[0] as i32;

        for &index in indices.iter() {
            if (index as i32) < min_vertex {
                min_vertex = index as i32;
            } else if index as i32 > max_vertex {
                max_vertex = index as i32;
            }
        }

        for index in indices.iter_mut() {
            *index = index.wrapping_sub(min_vertex as u16);
        }
        (min_vertex, max_vertex)
    }

    fn load_face_groups(&mut self, mesh: &UtfEntry) -> bool {
        let Some(groups) = mesh.directory("Face_groups") else {
            return false;
        };

        let mut count = 0u32;
        groups.read_value("Count", &mut count);

        let materials = self.base.component().materials().clone();
        for entry in groups.children() {
            if self.face_groups.len() as u32 >= count {
                break;
            }
            if !starts_with_ignore_case(&entry.name(), "Group") {
                continue;
            }
            let mut group = DfmFaceGroup::new();

            let mut material_name = Vec::<u8>::new();
            match entry.open_directory() {
                None => Log::warning("couldnt open dfm face group"),
                Some(group_file) => {
                    if group_file.read_array("Material_name", &mut material_name)
                        && !material_name.is_empty()
                    {
                        let name = UtfEntry::c_string(&material_name);
                        match materials.find_material(PartName::from_name(&name).crc) {
                            None => Log::warning(&format!(
                                "couldnt find material {} for {}",
                                name,
                                self.base.name()
                            )),
                            Some(material) => {
                                group.material = Some(material);

                                let mut strip = Vec::<u16>::new();
                                group_file.read_array("Tristrip_indices", &mut strip);
                                if !strip.is_empty() {
                                    group.indices = Self::strip_to_list(&strip);
                                } else {
                                    let mut indices = Vec::<u16>::new();
                                    group_file.read_array("Face_indices", &mut indices);
                                    group.indices = indices;
                                }

                                if !group.indices.is_empty() {
                                    let (min_vertex, max_vertex) =
                                        Self::rebase_indices(&mut group.indices);
                                    group.min_vertex = min_vertex;
                                    group.max_vertex = max_vertex;
                                }
                            }
                        }
                    }
                }
            }
            self.face_groups.push(group);
        }
        true
    }

    fn load_geometry(&mut self, mesh: &UtfEntry) -> bool {
        let Some(geometry) = mesh.directory("Geometry") else {
            return false;
        };

        geometry.read_array("Point_indices", &mut self.point_indices);

        let mut positions = Vec::<Vector>::new();
        let mut normals = Vec::<Vector>::new();
        geometry.read_array("Points", &mut positions);
        geometry.read_array("Vertex_normals", &mut normals);
        self.points = vec![DfmPoint::default(); positions.len()];
        for point_index in 0..self.points.len() {
            self.points[point_index].position = positions[point_index];
            self.points[point_index].normal = if point_index < normals.len() {
                normals[point_index]
            } else {
                Vector::new(0.0, 0.0, 0.0)
            };
        }

        geometry.read_array("UV0_indices", &mut self.uv_indices);
        geometry.read_array("UV0", &mut self.uvs);

        let mut bone_counts = Vec::<i32>::new();
        let mut bone_ids = Vec::<i32>::new();
        let mut bone_weights = Vec::<f32>::new();
        geometry.read_array("Point_bone_count", &mut bone_counts);
        geometry.read_array("Bone_id_chain", &mut bone_ids);
        geometry.read_array("Bone_weight_chain", &mut bone_weights);

        self.weights = vec![DfmBoneWeight::default(); bone_ids.len()];
        for weight_index in 0..self.weights.len() {
            self.weights[weight_index].bone = bone_ids[weight_index];
            self.weights[weight_index].weight = if weight_index < bone_weights.len() {
                bone_weights[weight_index]
            } else {
                0.0
            };
        }

        let mut first = 0i32;
        self.point_bones = vec![(0, 0); self.points.len()];
        for point_index in 0..self.point_bones.len() {
            let weights_left = self.weights.len() as i32 - first;
            let mut bone_count = if point_index < bone_counts.len() && bone_counts[point_index] > 0
            {
                bone_counts[point_index]
            } else {
                0
            };
            if bone_count > weights_left {
                bone_count = weights_left;
            }

            self.point_bones[point_index] = (bone_count, first);
            first += bone_count;
        }

        true
    }

    fn load_uv_bones(&mut self, mesh: &UtfEntry) -> bool {
        let Some(geometry) = mesh.directory("Geometry") else {
            return false;
        };

        let mut bone_ids = Vec::<i32>::new();
        let mut distances = Vec::<f32>::new();
        let mut x_scales = Vec::<f32>::new();
        let mut y_scales = Vec::<f32>::new();
        let mut min_du = Vec::<f32>::new();
        let mut max_du = Vec::<f32>::new();
        let mut min_dv = Vec::<f32>::new();
        let mut max_dv = Vec::<f32>::new();
        geometry.read_array("UV_bone_id", &mut bone_ids);
        geometry.read_array("UV_plane_distance", &mut distances);
        geometry.read_array("Bone_X_to_U_scale", &mut x_scales);
        geometry.read_array("Bone_Y_to_V_scale", &mut y_scales);
        geometry.read_array("Min_du", &mut min_du);
        geometry.read_array("Max_du", &mut max_du);
        geometry.read_array("Min_dv", &mut min_dv);
        geometry.read_array("Max_dv", &mut max_dv);

        self.uv_bones.clear();
        for (uv_bone_index, &bone) in bone_ids.iter().enumerate() {
            self.uv_bones.push(DfmUVBone {
                bone,
                projection: UVBone {
                    plane_distance: value_at(&distances, uv_bone_index),
                    x_to_u_scale: value_at(&x_scales, uv_bone_index),
                    y_to_v_scale: value_at(&y_scales, uv_bone_index),
                    minimum_u_offset: value_at(&min_du, uv_bone_index),
                    maximum_u_offset: value_at(&max_du, uv_bone_index),
                    minimum_v_offset: value_at(&min_dv, uv_bone_index),
                    maximum_v_offset: value_at(&max_dv, uv_bone_index),
                },
            });
        }

        true
    }

    pub(crate) fn load(&mut self, skeleton: &SkeletonInstance, mesh: &UtfEntry) -> bool {
        if !self.load_face_groups(mesh) || !self.load_geometry(mesh) || !self.load_uv_bones(mesh) {
            return false;
        }

        for group in &mut self.face_groups {
            if group
                .material
                .as_ref()
                .is_some_and(|material| material.type_name() == EYE_MATERIAL_TYPE)
            {
                group.uv_bone = 0;
            }
        }

        self.point_vertices = vec![Vec::new(); self.points.len()];
        for vertex_index in 0..self.point_indices.len() {
            let point = self.point_indices[vertex_index];
            if (point as usize) < self.points.len() {
                self.point_vertices[point as usize].push(vertex_index as i32);
            }
        }

        self.bone_points = vec![Vec::new(); skeleton.bones().len()];
        for point_index in 0..self.points.len() {
            let (count, first) = self.point_bones[point_index];
            for weight_index in 0..count {
                let bone = self.weights[(first + weight_index) as usize].bone;
                if bone < 0 || bone as usize >= self.bone_points.len() {
                    return false;
                }
                self.bone_points[bone as usize].push(point_index as u16);
            }
        }

        *self.point_changed.borrow_mut() = vec![false; self.points.len()];
        true
    }

    fn compute_bounding_sphere(points: &[Vector]) -> Option<(Vector, f32)> {
        if points.is_empty() {
            return None;
        }

        let (mut min_x, mut max_x, mut min_y, mut max_y, mut min_z, mut max_z) =
            (0usize, 0usize, 0usize, 0usize, 0usize, 0usize);

        for point_index in 1..points.len() {
            if points[point_index].x < points[min_x].x {
                min_x = point_index;
            } else if points[point_index].x > points[max_x].x {
                max_x = point_index;
            }

            if points[point_index].y < points[min_y].y {
                min_y = point_index;
            } else if points[point_index].y > points[max_y].y {
                max_y = point_index;
            }

            if points[point_index].z < points[min_z].z {
                min_z = point_index;
            } else if points[point_index].z > points[max_z].z {
                max_z = point_index;
            }
        }

        let extent_x = points[max_x].x - points[min_x].x;
        let extent_y = points[max_y].y - points[min_y].y;
        let extent_z = points[max_z].z - points[min_z].z;

        let mut center = 0.5
            * Vector::new(
                points[min_x].x + points[max_x].x,
                points[max_y].y + points[min_y].y,
                points[max_z].z + points[min_z].z,
            );
        let larger = if extent_x > extent_y {
            extent_x
        } else {
            extent_y
        };
        let mut radius = 0.5 * (if larger > extent_z { larger } else { extent_z });
        let mut radius_squared = radius * radius;

        for &point in points {
            let delta = point - center;
            let distance_squared = Vector::dot(delta, delta);
            if distance_squared > radius_squared {
                let distance = (distance_squared as f64).sqrt() as f32;
                radius = 0.5 * (radius + distance);
                radius_squared = radius * radius;
                let offset = distance - radius;
                center = (radius * center + offset * point) / distance;
            }
        }
        Some((center, radius))
    }

    fn scale(transform: &Transform, factor: f32) -> Transform {
        let mut elements = [0.0f32; Transform::FLOAT_COUNT as usize];
        transform.copy_to(&mut elements);
        for element in elements.iter_mut() {
            *element *= factor;
        }
        Transform::from(&elements)
    }

    fn add_scaled(sum: &mut Transform, addend: &Transform, factor: f32) {
        let mut sum_elements = [0.0f32; Transform::FLOAT_COUNT as usize];
        let mut addend_elements = [0.0f32; Transform::FLOAT_COUNT as usize];
        sum.copy_to(&mut sum_elements);
        addend.copy_to(&mut addend_elements);
        for element_index in 0..sum_elements.len() {
            sum_elements[element_index] += factor * addend_elements[element_index];
        }
        *sum = Transform::from(&sum_elements);
    }
}

impl DeformableMesh for DeformablePartArchetype {
    fn base(&self) -> &DeformableMeshFields {
        &self.base
    }

    fn index_count(&self) -> i32 {
        let mut result = 0;
        for group in &self.face_groups {
            result += group.indices.len() as i32;
        }
        result
    }

    fn vertex_count(&self) -> i32 {
        self.point_indices.len() as i32
    }

    fn get_bounding_sphere(&self) -> Option<(f32, Vector)> {
        if !self.sphere_valid.get() {
            let mut points = vec![Vector::default(); self.points.len()];
            for (point_index, slot) in points.iter_mut().enumerate() {
                let point = self.points[point_index / 2];
                *slot = if (point_index & 1) == 0 {
                    point.position
                } else {
                    point.normal
                };
            }
            match Self::compute_bounding_sphere(&points) {
                Some((center, radius)) => {
                    self.sphere_center.set(center);
                    self.sphere_radius.set(radius);
                    self.sphere_valid.set(true);
                }
                None => {
                    self.sphere_center.set(Vector::default());
                    self.sphere_radius.set(0.0);
                    self.sphere_valid.set(false);
                }
            }
        }

        Some((self.sphere_radius.get(), self.sphere_center.get()))
    }

    fn fill_vertices(&self, skeleton: &SkeletonInstance, part: &DeformablePart, all: bool) -> bool {
        let bones = skeleton.bones();
        if bones.len() < self.bone_points.len() {
            return false;
        }

        let root_inverse = bones[0].transform().inverse();

        {
            let mut point_changed = self.point_changed.borrow_mut();
            let mut bone_index = 0usize;
            while (bone_index as i32) < skeleton.next_bone() && bone_index < self.bone_points.len()
            {
                let bone = &bones[bone_index];
                let moved = &self.bone_points[bone_index];

                if bone.changed() || all {
                    bone.set_changed(false);
                    if !moved.is_empty() {
                        if !self.dynamic {
                            bone.set_skin(Transform::identity());
                        } else {
                            bone.update(&root_inverse);
                            for &moved_point_index in moved {
                                point_changed[moved_point_index as usize] = true;
                            }
                        }
                    }
                }
                bone_index += 1;
            }
        }

        {
            let Some(mut vertices) = part.lock_vertices(self.vertex_count()) else {
                return false;
            };

            if all {
                for vertex_index in 0..self.vertex_count() as usize {
                    let point = self.points[self.point_indices[vertex_index] as usize];
                    vertices[vertex_index].position = point.position;
                    vertices[vertex_index].normal = point.normal;
                    let uv_index = self.uv_indices[vertex_index];
                    vertices[vertex_index].u = self.uvs[uv_index.wrapping_mul(2) as usize];
                    vertices[vertex_index].v =
                        self.uvs[uv_index.wrapping_mul(2).wrapping_add(1) as usize];
                }
            }

            let mut point_changed = self.point_changed.borrow_mut();
            for point_index in 0..self.points.len() {
                if !point_changed[point_index] {
                    continue;
                }
                point_changed[point_index] = false;

                let (count, first) = self.point_bones[point_index];
                let first_weight = self.weights[first as usize];
                let skin = bones[first_weight.bone as usize].skin();
                let point = self.points[point_index];
                let position;
                let mut normal;

                if count == 1 {
                    position = skin.rotate_translate(point.position);
                    normal = skin.orientation * point.normal;
                } else {
                    let mut blend = Self::scale(&skin, first_weight.weight);
                    if count <= MAXIMUM_BLENDED_BONES {
                        let mut other = count - 1;
                        while other >= 1 {
                            let weight = self.weights[(first + other) as usize];
                            Self::add_scaled(
                                &mut blend,
                                &bones[weight.bone as usize].skin(),
                                weight.weight,
                            );
                            other -= 1;
                        }
                    }

                    position = blend.rotate_translate(point.position);
                    normal = blend.orientation * point.normal;
                    normal *= FastMath::inverse_square_root(normal.magnitude_squared());
                }

                for &vertex_index in &self.point_vertices[point_index] {
                    vertices[vertex_index as usize].position = position;
                    vertices[vertex_index as usize].normal = normal;
                }
            }
        }

        part.unlock_vertices(self.vertex_count())
    }

    fn fill_indices(&self, part: &DeformablePart) -> bool {
        {
            let Some(mut indices) = part.lock_indices(self.index_count()) else {
                return false;
            };

            let mut next_index = 0usize;
            for group in &self.face_groups {
                for &index in &group.indices {
                    indices[next_index] = (index as i32 + group.min_vertex) as u16;
                    next_index += 1;
                }
            }
        }
        part.unlock_indices(self.index_count())
    }

    fn render(&self, camera: &dyn IRenderCamera, part: &DeformablePart) {
        let skeleton = part.skeleton();
        let root = skeleton.bones()[0].transform();
        let world_to_view = camera.inverse_transform();

        let pipeline = self.base.component().pipeline().clone();
        let view_space_lights = pipeline.borrow().view_space_lights();
        if view_space_lights {
            pipeline
                .borrow_mut()
                .set_model_view_transform(&(world_to_view * root));
        } else {
            pipeline
                .borrow_mut()
                .set_world_transform(&Transform::identity());
        }

        let mut context = MaterialContext {
            instance: skeleton.bones()[0].instance(),
            object_to_world: root,
            world_to_view,
            ..MaterialContext::new()
        };

        let uv_context = Rc::new(UVBoneContext::new());

        let mut start_index = 0;
        for group in &self.face_groups {
            let mut driven = false;
            if group.uv_bone >= 0 && (group.uv_bone as usize) < self.uv_bones.len() {
                let uv_bone = self.uv_bones[group.uv_bone as usize];
                if uv_bone.bone >= 0 && (uv_bone.bone as usize) < skeleton.bones().len() {
                    let bone = &skeleton.bones()[uv_bone.bone as usize];
                    uv_context.uv_bone.set(Some(uv_bone.projection));
                    uv_context.bone_transform.set(bone.transform());
                    *uv_context.bone_instance.borrow_mut() = bone.instance();
                    driven = true;
                }
            }

            group.render(
                part,
                &mut context,
                start_index,
                if driven { Some(&uv_context) } else { None },
            );
            start_index += group.indices.len() as i32;
        }
    }
}
