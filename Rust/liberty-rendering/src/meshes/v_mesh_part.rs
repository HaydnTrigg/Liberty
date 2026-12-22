use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::meshes::VMeshRef;
use liberty_engine::scene::EngineInstanceRef;
use liberty_files::utf::UtfEntry;
use liberty_graphics::{RenderPipelineRef, VertexBufferDescription};
use liberty_platform::{Log, VertexFormat};

use crate::PipelineExtensions;
use crate::materials::{
    DrawOptions, MaterialContext, MaterialIndexBuffer, MaterialLibrary, MaterialRef,
    MaterialVertexBuffer, MeshEdges,
};
use crate::meshes::{IMesh, MeshFaceGroup, MeshPart, RenderOptions, VMeshEntry, VMeshLibrary};

const DIRECTORY_NAME: &str = "VMeshPart";

pub struct VMeshPart {
    library: Rc<VMeshLibrary>,
    materials: Option<Rc<MaterialLibrary>>,
    vertices: RefCell<VertexBufferDescription>,
    instance_count: Cell<i32>,
    mesh_reference: VMeshRef,
    mesh: RefCell<Option<Rc<VMeshEntry>>>,
}

impl VMeshPart {
    fn new(
        library: &Rc<VMeshLibrary>,
        materials: Option<&Rc<MaterialLibrary>>,
        mesh_reference: VMeshRef,
    ) -> VMeshPart {
        let part = VMeshPart {
            library: library.clone(),
            materials: materials.cloned(),
            vertices: RefCell::new(VertexBufferDescription::default()),
            instance_count: Cell::new(0),
            mesh_reference,
            mesh: RefCell::new(None),
        };
        part.hook_up();
        part
    }

    pub(crate) fn load(
        directory: &UtfEntry,
        library: &Rc<VMeshLibrary>,
        materials: Option<&Rc<MaterialLibrary>>,
    ) -> Option<Rc<VMeshPart>> {
        let part_directory = directory.directory(DIRECTORY_NAME)?;
        Some(Rc::new(VMeshPart::new(
            library,
            materials,
            VMeshRef::read(&part_directory),
        )))
    }

    pub fn mesh_reference(&self) -> &VMeshRef {
        &self.mesh_reference
    }

    pub fn mesh(&self) -> Option<Rc<VMeshEntry>> {
        self.mesh.borrow().clone()
    }

    pub fn get_buffers(&self) -> Option<(MaterialVertexBuffer, MaterialIndexBuffer)> {
        let mesh = self.mesh()?;
        let group = mesh.group()?;
        if !group.prepare_vertex_buffer() || !group.prepare_index_buffer() {
            return None;
        }
        let vertex_buffer = mesh.vertex_buffer();
        let index_buffer = mesh.index_buffer();
        Some((
            MaterialVertexBuffer::new(
                vertex_buffer.handle.clone(),
                vertex_buffer
                    .base_vertex
                    .wrapping_add(self.mesh_reference.start_vertex as u32),
            ),
            MaterialIndexBuffer::new(
                index_buffer.handle.clone(),
                index_buffer
                    .base_index
                    .wrapping_add(self.mesh_reference.start_index as u32),
            ),
        ))
    }

    fn clamped(indices: &[u16], start: i32, count: i32) -> &[u16] {
        let start = (start as usize).min(indices.len());
        let count = (count as usize).min(indices.len() - start);
        &indices[start..start + count]
    }
}

impl MeshPart for VMeshPart {
    fn centroid(&self) -> Vector {
        self.mesh_reference.center
    }

    fn get_bounding_box(&self, r#box: &mut [f32]) {
        r#box[..6].copy_from_slice(&self.mesh_reference.bounding_box);
    }

    fn hook_up(&self) {
        if self.mesh.borrow().is_none() {
            let Some(found) = self.library.find(self.mesh_reference.mesh_crc) else {
                return;
            };
            found.add_reference();
            *self.vertices.borrow_mut() = found.describe(
                self.mesh_reference.start_vertex as i32,
                self.mesh_reference.vertex_count as i32,
            );
            *self.mesh.borrow_mut() = Some(found);
        }
        let Some(materials) = &self.materials else {
            return;
        };
        let mesh = self.mesh().expect("the mesh is hooked up");

        for index in 0..self.mesh_reference.group_count as usize {
            let group_number = self.mesh_reference.start_group as usize + index;
            let crc = mesh.data().groups()[group_number].material_crc;
            let found = if crc != 0 {
                materials.find_material(crc)
            } else {
                None
            };
            if let Some(found) = found {
                mesh.set_material(group_number, Some(found));
            } else {
                Log::notice(&format!(" VMESH: couldnt find material {crc}"));
            }
        }
    }

    fn destroy(&self) {
        let mesh = self.mesh.borrow_mut().take();
        if let Some(mesh) = mesh {
            let start = self.mesh_reference.start_group as usize;
            for index in start..start + self.mesh_reference.group_count as usize {
                mesh.set_material(index, None);
            }
            mesh.release();
        }
    }

    fn create_instance(self: Rc<Self>, instance: &EngineInstanceRef) {
        self.instance_count.set(self.instance_count.get() + 1);
        let (radius, _) = instance.get_bounding_sphere(false);
        if radius <= 0.0 {
            instance.set_bounding_sphere(
                self.mesh_reference.radius,
                self.mesh_reference.center,
                false,
            );
        }
    }

    fn destroy_instance(&self, _instance: &EngineInstanceRef) {
        self.instance_count.set(self.instance_count.get() - 1);
        if self.instance_count.get() <= 0
            && let Some(group) = self.mesh().and_then(|mesh| mesh.group())
        {
            group.destroy_vertex_buffer();
            group.destroy_index_buffer();
        }
    }

    fn as_mesh(self: Rc<Self>) -> Option<Rc<dyn IMesh>> {
        Some(self)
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
        let Some(mesh) = self.mesh() else {
            return;
        };

        let world_to_view = camera.inverse_transform();
        let object_to_world = instance.transform();
        pipeline.borrow_mut().set_object_transform(
            &world_to_view,
            &object_to_world,
            modifier.is_none(),
            modifier,
        );

        let draw_options = DrawOptions {
            prebound: true,
            persistent_indices: true,
            persistent_vertices: true,
            ..<dyn MeshPart>::sorted_draw(options)
        };

        let data = mesh.data();
        let indices = mesh.indices();
        let mut context = MaterialContext {
            instance: Some(instance.clone()),
            object_to_world,
            world_to_view,
            vertices: Some(self.vertices.borrow().clone()),
            indices: indices
                .slice_from((self.mesh_reference.start_index as usize).min(indices.len())),
            ..MaterialContext::new()
        };

        let materials = mesh.materials();
        let mut start_index = 0i32;
        for index in 0..self.mesh_reference.group_count as usize {
            let group_number = self.mesh_reference.start_group as usize + index;
            let group = data.groups()[group_number];
            let mut group_material = materials[group_number].clone();

            context.material = None;
            if let Some(material) = material {
                context.material = group_material;
                group_material = Some(material.clone());
            }

            if let Some(group_material) = group_material {
                let Some((vertex_buffer, index_buffer)) = self.get_buffers() else {
                    return;
                };
                context.vertex_buffer = Some(vertex_buffer);
                context.index_buffer = Some(index_buffer);
                group_material.submit(
                    &context,
                    data.primitive_type(),
                    group.start_vertex as i32,
                    group
                        .end_vertex
                        .wrapping_sub(group.start_vertex)
                        .wrapping_add(1) as i32,
                    start_index,
                    group.index_count as i32,
                    draw_options,
                );
            }

            start_index += group.index_count as i32;
        }
    }
}

impl IMesh for VMeshPart {
    fn face_group_count(&self) -> i32 {
        self.mesh_reference.group_count as i32
    }

    fn face_group(&self, face_group: i32) -> MeshFaceGroup {
        let mesh = self.mesh();
        let primitive_type = mesh
            .as_ref()
            .map(|mesh| mesh.data().primitive_type())
            .unwrap_or_default();
        let material = if (face_group as u32) < self.mesh_reference.group_count as u32 {
            mesh.as_ref().and_then(|mesh| {
                mesh.materials()[self.mesh_reference.start_group as usize + face_group as usize]
                    .clone()
            })
        } else {
            None
        };
        MeshFaceGroup::new(primitive_type, material, MeshEdges::none())
    }

    fn vertex_count(&self) -> i32 {
        self.mesh_reference.vertex_count as i32
    }

    fn copy_vertices(
        &self,
        destination: &mut [u8],
        vertex_format: VertexFormat,
        start: i32,
        count: i32,
    ) {
        if self.mesh.borrow().is_none() {
            return;
        }
        self.vertices
            .borrow()
            .copy(destination, vertex_format, start, count);
    }

    fn index_count(&self) -> i32 {
        self.mesh_reference.index_count as i32
    }

    fn copy_indices(&self, destination: &mut [u16]) {
        let Some(mesh) = self.mesh() else {
            return;
        };
        if destination.len() != self.mesh_reference.index_count as usize {
            return;
        }
        let source = Self::clamped(
            mesh.data().indices(),
            self.mesh_reference.start_index as i32,
            destination.len() as i32,
        );
        if source.len() > destination.len() {
            panic!("Destination is too short.");
        }
        destination[..source.len()].copy_from_slice(source);
    }
}
