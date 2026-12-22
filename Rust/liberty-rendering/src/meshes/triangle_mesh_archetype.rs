use std::cell::{OnceCell, RefCell};
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::meshes::{TriangleMeshData, TriangleMeshItem};
use liberty_engine::scene::{ComponentSlot, EngineInstanceRef};
use liberty_files::profile::ProfileFile;
use liberty_files::utf::UtfEntry;
use liberty_graphics::{RenderPipelineRef, VertexBufferDescription, VertexData, VertexItem};
use liberty_platform::{PrimitiveType, VertexFormat};

use crate::materials::{MaterialLibrary, MaterialRef, MeshEdges};
use crate::meshes::face_group_pass::FaceGroupPass;
use crate::meshes::triangle_mesh_face_group::TriangleMeshFaceGroup;
use crate::meshes::{IMesh, MeshFaceGroup, MeshPart, RenderOptions, TriangleMeshInstance};

thread_local! {
    static TRISTRIPS: OnceCell<bool> = const { OnceCell::new() };
}

static INSTANCES: ComponentSlot<Rc<TriangleMeshInstance>> = ComponentSlot::new();

pub struct TriangleMeshArchetype {
    data: TriangleMeshData,
    library: Option<Rc<MaterialLibrary>>,
    vertices: VertexBufferDescription,
    face_groups: RefCell<Vec<Rc<TriangleMeshFaceGroup>>>,
    edge_points: OnceCell<Rc<[Vector]>>,
}

impl TriangleMeshArchetype {
    fn tristrips() -> bool {
        TRISTRIPS.with(|tristrips| {
            *tristrips.get_or_init(|| {
                ProfileFile::dacom()
                    .section("TriMesh")
                    .get_bool("Tristrips", true)
            })
        })
    }

    fn new(data: TriangleMeshData, library: &Rc<MaterialLibrary>) -> TriangleMeshArchetype {
        let library = if data.has_face_groups() {
            Some(library.clone())
        } else {
            None
        };
        let face_groups = data
            .face_groups()
            .iter()
            .map(|group| Rc::new(TriangleMeshFaceGroup::new(group.clone())))
            .collect();
        let mut vertices = VertexBufferDescription::default();
        vertices.is_indexed = true;
        vertices.format = Self::vertex_format_of(&data);
        vertices.vertex_count = data.vertex_count();
        vertices.positions = Self::item(data.points());
        vertices.normals = Self::item(data.normals());
        vertices.colors = Self::item(data.colors());
        vertices.map_coordinates_mut()[0] = Self::item(data.uv0());
        vertices.map_coordinates_mut()[1] = Self::item(data.uv1());
        let archetype = TriangleMeshArchetype {
            data,
            library,
            vertices,
            face_groups: RefCell::new(face_groups),
            edge_points: OnceCell::new(),
        };
        archetype.hook_up();
        archetype
    }

    pub(crate) fn load(
        directory: &UtfEntry,
        library: &Rc<MaterialLibrary>,
    ) -> Option<Rc<TriangleMeshArchetype>> {
        let data = TriangleMeshData::load(directory, Self::tristrips())?;
        Some(Rc::new(TriangleMeshArchetype::new(data, library)))
    }

    pub(crate) fn update_instance(instance: &EngineInstanceRef, seconds: f32) {
        if let Some(mesh) = instance.try_get(&INSTANCES) {
            mesh.update(seconds);
        }
    }

    pub fn data(&self) -> &TriangleMeshData {
        &self.data
    }

    pub(crate) fn vertices(&self) -> &VertexBufferDescription {
        &self.vertices
    }

    pub(crate) fn face_groups(&self) -> Vec<Rc<TriangleMeshFaceGroup>> {
        self.face_groups.borrow().clone()
    }

    pub(crate) fn edge_points(&self) -> Rc<[Vector]> {
        self.edge_points
            .get_or_init(|| {
                let points = self.data.points();
                let bytes = points.data.as_deref().unwrap_or(&[]);
                let length = (points.count * 12) as usize;
                if length > bytes.len() {
                    panic!("Specified argument was out of the range of valid values.");
                }
                bytes[..length]
                    .as_chunks::<12>()
                    .0
                    .iter()
                    .map(|chunk| bytemuck::pod_read_unaligned::<Vector>(chunk))
                    .collect()
            })
            .clone()
    }

    fn item(source: &TriangleMeshItem) -> VertexItem {
        let data = match &source.data {
            Some(bytes) => VertexData::new(bytes.clone(), 0),
            None => VertexData::default(),
        };
        let indices: Rc<[u32]> = source
            .indices
            .clone()
            .unwrap_or_else(|| Rc::from(Vec::new()));
        VertexItem::new(data, source.size, source.size, indices, source.count)
    }

    fn vertex_format_of(data: &TriangleMeshData) -> VertexFormat {
        if !data.has_geometry() {
            return VertexFormat::None;
        }
        let mut format = VertexFormat::Xyz;
        format |= if data.normals().data.is_some() {
            VertexFormat::Normal
        } else {
            VertexFormat::None
        };
        format |= if data.uv1().data.is_some() {
            VertexFormat::Texture2
        } else if data.uv0().data.is_some() {
            VertexFormat::Texture1
        } else {
            VertexFormat::None
        };
        format |= if data.colors().data.is_some() {
            VertexFormat::Diffuse
        } else {
            VertexFormat::None
        };
        format
    }
}

impl MeshPart for TriangleMeshArchetype {
    fn centroid(&self) -> Vector {
        self.data.get_centroid()
    }

    fn get_bounding_box(&self, r#box: &mut [f32]) {
        self.data.get_bounding_box(r#box);
    }

    fn hook_up(&self) {
        let Some(library) = &self.library else {
            return;
        };
        let groups = self.face_groups.borrow().clone();
        for group in groups.iter() {
            let material = if group.data().material_id != 0 {
                library.find_material(group.data().material_id)
            } else {
                None
            };
            let render_order = match &material {
                None => FaceGroupPass::NoMaterial,
                Some(material) if material.is_two_sided() => FaceGroupPass::TwoSided,
                Some(material) if !material.draws_opacity_pass() => FaceGroupPass::NoOpacityPass,
                Some(material) if material.is_translucent() || material.is_batched() => {
                    FaceGroupPass::Translucent
                }
                Some(_) => FaceGroupPass::Opacity,
            };
            *group.material.borrow_mut() = material;
            group.render_order.set(render_order);
        }
        let mut ordered = groups;
        ordered.sort_by_key(|group| group.render_order.get());
        *self.face_groups.borrow_mut() = ordered;
    }

    fn create_instance(self: Rc<Self>, instance: &EngineInstanceRef) {
        if instance.try_get(&INSTANCES).is_none() {
            instance.set(
                &INSTANCES,
                Rc::new(TriangleMeshInstance::new(self.clone(), instance)),
            );
            let (center, radius) = self.data.get_bounding_sphere();
            instance.set_bounding_sphere(radius, center, false);
        }
    }

    fn select(self: Rc<Self>, instance: &EngineInstanceRef) -> bool {
        let Some(mesh) = instance.try_get(&INSTANCES) else {
            return false;
        };
        mesh.set_archetype(self);
        true
    }

    fn hook_up_instance(&self, instance: &EngineInstanceRef) {
        if let Some(mesh) = instance.try_get(&INSTANCES) {
            mesh.archetype().hook_up();
        }
    }

    fn as_mesh(self: Rc<Self>) -> Option<Rc<dyn IMesh>> {
        Some(self)
    }

    fn instance_mesh(self: Rc<Self>, instance: &EngineInstanceRef) -> Option<Rc<dyn IMesh>> {
        instance
            .try_get(&INSTANCES)
            .map(|mesh| mesh.archetype() as Rc<dyn IMesh>)
    }

    fn render(
        &self,
        pipeline: &RenderPipelineRef,
        camera: &dyn IRenderCamera,
        instance: &EngineInstanceRef,
        options: RenderOptions,
        modifier: Option<Transform>,
        material: Option<&MaterialRef>,
    ) {
        if let Some(mesh) = instance.try_get(&INSTANCES) {
            mesh.render(
                pipeline,
                camera,
                <dyn MeshPart>::sorted_draw(options),
                modifier,
                material,
            );
        }
    }
}

impl IMesh for TriangleMeshArchetype {
    fn face_group_count(&self) -> i32 {
        self.face_groups.borrow().len() as i32
    }

    fn face_group(&self, face_group: i32) -> MeshFaceGroup {
        let groups = self.face_groups.borrow();
        if face_group as u32 >= groups.len() as u32 {
            return MeshFaceGroup::new(PrimitiveType::default(), None, MeshEdges::none());
        }
        let group = &groups[face_group as usize];
        let data = group.data();
        let edges = match (&data.edge_indices, &data.edge_angles) {
            (Some(indices), Some(angles)) => {
                if indices.len() / 2 > angles.len() {
                    panic!("Specified argument was out of the range of valid values.");
                }
                MeshEdges::new(
                    Rc::from(&angles[..indices.len() / 2]),
                    self.edge_points(),
                    Rc::from(indices.as_slice()),
                )
            }
            _ => MeshEdges::none(),
        };
        MeshFaceGroup::new(
            group.primitive_type(),
            group.material.borrow().clone(),
            edges,
        )
    }

    fn vertex_count(&self) -> i32 {
        self.data.vertex_count()
    }

    fn copy_vertices(&self, destination: &mut [u8], format: VertexFormat, start: i32, count: i32) {
        self.vertices.copy(destination, format, start, count);
    }

    fn index_count(&self) -> i32 {
        let groups = self.face_groups.borrow();
        if !groups.is_empty() {
            groups[0].face_indices().len() as i32
        } else {
            0
        }
    }

    fn copy_indices(&self, destination: &mut [u16]) {
        let groups = self.face_groups.borrow();
        if groups.is_empty() || destination.len() != groups[0].face_indices().len() {
            return;
        }
        destination.copy_from_slice(groups[0].face_indices().span());
    }
}
