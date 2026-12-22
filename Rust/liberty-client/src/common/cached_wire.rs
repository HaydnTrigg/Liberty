use bytemuck::Pod;
use bytemuck::Zeroable;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_graphics::PipelineTexture;
use liberty_platform::Log;
use liberty_platform::PrimitiveType;
use liberty_platform::VertexFormat;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use liberty_rendering::materials::MeshEdges;
use liberty_rendering::meshes::IMesh;
use liberty_rendering::meshes::VMeshWireframe;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CachedWire {
    pub this: Weak<Self>,
    parts: RefCell<Vec<Rc<CachedWirePart>>>,
    part_count: Cell<i32>,
    index_count: Cell<i32>,
    vertex_count: Cell<i32>,
    indices: RefCell<Option<Vec<u16>>>,
    drawn_vertices: RefCell<Vec<CachedWireWireVertex>>,
}

impl CachedWire {
    pub const MAX_INDICES: i32 = 16000;
    pub const WIRE_VERTEX_FORMAT: VertexFormat = VertexFormat(66);
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            parts: RefCell::new(Default::default()),
            part_count: Cell::new(Default::default()),
            index_count: Cell::new(Default::default()),
            vertex_count: Cell::new(Default::default()),
            indices: RefCell::new(Default::default()),
            drawn_vertices: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.clear();
    }
    pub fn clear(&self) {
        let parts = std::mem::take(&mut *self.parts.borrow_mut());
        for part in &parts {
            part.delete();
        }
        self.part_count.set(0);
        self.index_count.set(0);
        self.vertex_count.set(0);
        *self.indices.borrow_mut() = None;
    }
    pub fn mark(&self, instance: Option<&Rc<EngineInstance>>, children: bool) {
        let parts = self.parts.borrow().clone();
        let part_count = self.part_count.get() as usize;
        for part in &parts[..part_count] {
            if same_instance(part.instance.borrow().as_ref(), instance) {
                part.marked.set(true);
                break;
            }
        }

        if !children {
            return;
        }
        let Some(instance) = instance else {
            return;
        };

        for child in instance.descendants() {
            for part in &parts[..part_count] {
                if same_instance(part.instance.borrow().as_ref(), Some(&child)) {
                    part.marked.set(true);
                    break;
                }
            }
        }
    }
    pub fn hide_marked(&self) {
        let parts = self.parts.borrow().clone();
        for part in parts.iter().take(self.part_count.get() as usize).skip(1) {
            if part.marked.get() {
                part.visible.set(false);
            }
        }
    }
    pub fn show(&self, instance: Option<&Rc<EngineInstance>>, children: bool, color: u32) {
        let parts = self.parts.borrow().clone();
        let part_count = self.part_count.get() as usize;
        let show = |target: Option<&Rc<EngineInstance>>| {
            for part in &parts[..part_count] {
                if !same_instance(part.instance.borrow().as_ref(), target) {
                    continue;
                }

                part.visible.set(true);
                if color != part.color.get() {
                    part.color.set(color);
                    let mut vertices = part.vertices.borrow_mut();
                    let vertices = vertices.as_mut().map(Vec::as_mut_slice).unwrap_or(&mut []);
                    for vertex in &mut vertices[..part.vertex_count.get() as usize] {
                        vertex.color = color;
                    }
                }

                return;
            }
        };

        show(instance);

        if children && let Some(instance) = instance {
            for child in instance.descendants() {
                show(Some(&child));
            }
        }
    }
    pub fn init(&self, root: Option<&Rc<EngineInstance>>, color: u32) {
        let Some(root) = root else {
            return;
        };

        self.clear();

        let saved = root.transform();
        root.set_transform(Transform::identity());
        root.update_joints();

        let mut part_count = 1i32;
        for _ in root.descendants() {
            part_count += 1;
        }
        self.part_count.set(part_count);

        let parts: Vec<Rc<CachedWirePart>> =
            (0..part_count).map(|_| CachedWirePart::new()).collect();
        *self.parts.borrow_mut() = parts.clone();
        self.vertex_count.set(0);
        self.index_count.set(0);

        let mut part_index = 0usize;
        parts[part_index].load(root.clone(), color);
        self.index_count
            .set(self.index_count.get() + parts[part_index].index_count.get());
        self.vertex_count
            .set(self.vertex_count.get() + parts[part_index].vertex_count.get());
        part_index += 1;

        for child in root.descendants() {
            parts[part_index].load(child, color);
            self.index_count
                .set(self.index_count.get() + parts[part_index].index_count.get());
            self.vertex_count
                .set(self.vertex_count.get() + parts[part_index].vertex_count.get());
            part_index += 1;
        }

        root.set_transform(saved);
        root.update_joints();

        if self.index_count.get() > CachedWire::MAX_INDICES {
            Log::trace("way too many indicies in the wireframe object");
            self.clear();
            return;
        }

        *self.indices.borrow_mut() = Some(vec![0u16; self.index_count.get() as usize]);
        *self.drawn_vertices.borrow_mut() =
            vec![CachedWireWireVertex::default(); self.vertex_count.get() as usize];
    }
    pub fn draw(&self, camera: &Rc<dyn IRenderCamera>, transform: Transform) {
        let pipeline = RenderHost::pipeline();
        MaterialStates::unlit(pipeline.borrow_mut().states(), false);
        pipeline
            .borrow_mut()
            .set_texture(0, &PipelineTexture::none());
        MaterialStates::vertex_color(pipeline.borrow_mut().states());

        if self.vertex_count.get() == 0 {
            return;
        }

        let parts = self.parts.borrow().clone();
        let mut indices = self.indices.borrow_mut();
        let mut drawn_vertices = self.drawn_vertices.borrow_mut();
        let mut vertex_offset = 0i32;
        let mut visible_index_count = 0u32;
        for part in &parts[..self.part_count.get() as usize] {
            if !part.visible.get() {
                continue;
            }

            let destination = indices.as_mut().map(Vec::as_mut_slice).unwrap_or(&mut []);
            part.copy_indices(
                &mut destination[visible_index_count as usize..],
                vertex_offset,
            );
            visible_index_count = visible_index_count.wrapping_add(part.index_count.get() as u32);

            let start = vertex_offset as usize;
            let drawn = &mut drawn_vertices[start..start + part.vertex_count.get() as usize];
            drawn.fill(CachedWireWireVertex::default());
            let vertices = part.vertices.borrow();
            let vertices = vertices.as_deref().unwrap_or(&[]);
            let copied = vertices.len().min(part.vertex_count.get() as usize);
            drawn[..copied].copy_from_slice(&vertices[..copied]);
            vertex_offset += part.vertex_count.get();
        }

        let mut pipeline = pipeline.borrow_mut();
        MaterialStates::disable(pipeline.stage(0));

        pipeline.set_object_transform(&camera.inverse_transform(), &transform, true, None);

        pipeline.draw_indexed::<CachedWireWireVertex>(
            PrimitiveType::LineList,
            CachedWire::WIRE_VERTEX_FORMAT,
            &drawn_vertices,
            vertex_offset as u32,
            indices.as_deref().unwrap_or(&[]),
            visible_index_count,
        );
        pipeline.states().color_vertex = false;
    }
}

#[derive(Default)]
pub struct CachedWirePart {
    pub this: Weak<Self>,
    pub vertex_count: Cell<i32>,
    pub vertices: RefCell<Option<Vec<CachedWireWireVertex>>>,
    pub index_count: Cell<i32>,
    pub indices: RefCell<Option<Vec<u16>>>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub color: Cell<u32>,
    pub marked: Cell<bool>,
    pub visible: Cell<bool>,
    pub all_edges: Cell<bool>,
}

impl CachedWirePart {
    pub const SHARP_EDGE_ANGLE: f32 = 0.1;
    pub const UNMAPPED: u16 = 65535;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            vertex_count: Cell::new(Default::default()),
            vertices: RefCell::new(Default::default()),
            index_count: Cell::new(Default::default()),
            indices: RefCell::new(Default::default()),
            instance: RefCell::new(Default::default()),
            color: Cell::new(4294967295),
            marked: Cell::new(Default::default()),
            visible: Cell::new(true),
            all_edges: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        let _ = self;
    }
    pub fn load(&self, instance: Rc<EngineInstance>, part_color: u32) {
        self.color.set(part_color);
        *self.instance.borrow_mut() = Some(instance.clone());
        self.all_edges.set(false);

        let transform = instance.transform();

        if let Some(wire) = RenderHost::wires().query_instance(Some(&instance)) {
            self.build_wire(&wire, transform);
        } else if let Some(mesh) = RenderHost::renderer().instance_mesh(Some(&instance)) {
            self.build(&mesh, transform);
        }
    }
    pub fn build(&self, mesh: &Rc<dyn IMesh>, transform: Transform) {
        self.index_count.set(self.build_edges(mesh, transform));
        self.build_edges(mesh, transform);
    }
    pub fn copy_indices(&self, destination: &mut [u16], vertex_offset: i32) {
        let indices = self.indices.borrow();
        let indices = indices.as_deref().unwrap_or(&[]);
        for index in 0..self.index_count.get() as usize {
            destination[index] = (i32::from(indices[index]) + vertex_offset) as u16;
        }
    }
    pub fn build_wire(&self, wire: &Rc<VMeshWireframe>, transform: Transform) {
        let wire_data = wire.data();
        wire.with_mesh_data(|mesh| {
            let Some(mesh) = mesh else {
                return;
            };

            self.vertex_count.set(i32::from(wire_data.vertex_count()));
            if self.vertex_count.get() == 0 {
                return;
            }

            let vertex_size = mesh.vertex_format().size() as u32;
            let mut vertices =
                vec![CachedWireWireVertex::default(); self.vertex_count.get() as usize];
            self.index_count.set(wire_data.indices().len() as i32);
            let mut indices = vec![0u16; self.index_count.get() as usize];

            let mesh_vertex_bytes = &mesh.bytes()[mesh.vertex_offset() as usize..];

            let map_size = mesh.vertex_count() as u32;
            let mut wire_vertex_of_mesh_vertex = vec![CachedWirePart::UNMAPPED; map_size as usize];

            let mut next_wire_vertex = 0u16;
            let wire_indices = wire_data.indices();
            for wire_index in 0..self.index_count.get() as usize {
                let index = wire_indices[wire_index];
                let mapped = &mut wire_vertex_of_mesh_vertex[index as usize];
                if *mapped == CachedWirePart::UNMAPPED {
                    *mapped = next_wire_vertex;
                    next_wire_vertex = next_wire_vertex.wrapping_add(1);
                    let offset = (u32::from(index.wrapping_add(wire_data.start_vertex())))
                        .wrapping_mul(vertex_size) as usize;
                    let point: Vector = bytemuck::pod_read_unaligned(
                        &mesh_vertex_bytes[offset..offset + std::mem::size_of::<Vector>()],
                    );
                    vertices[*mapped as usize].position = transform.rotate_translate(point);
                    vertices[*mapped as usize].color = self.color.get();
                }

                indices[wire_index] = *mapped;
            }
            *self.vertices.borrow_mut() = Some(vertices);
            *self.indices.borrow_mut() = Some(indices);
        });
    }
    pub fn build_edges(&self, mesh: &Rc<dyn IMesh>, transform: Transform) -> i32 {
        let mut sharp_edge_index_count = 0i32;
        let mut wire_vertex_count = 0u32;
        let mut next_index = 0usize;
        let mut wire_vertex_of_mesh_vertex: Vec<u16> = Vec::new();
        let mut points: Rc<[Vector]> = Rc::from(Vec::new());

        if self.index_count.get() != 0 && self.indices.borrow().is_none() {
            *self.indices.borrow_mut() = Some(vec![0u16; self.index_count.get() as usize]);
            points = mesh.face_group(0).edges.points.clone();
            *self.vertices.borrow_mut() = Some(vec![CachedWireWireVertex::default(); points.len()]);
            wire_vertex_of_mesh_vertex = vec![CachedWirePart::UNMAPPED; points.len()];
        }

        for group in 0..mesh.face_group_count() {
            let edges = mesh.face_group(group).edges;
            if edges == MeshEdges::none() {
                return 0;
            }

            let angles = &edges.angles;
            let edge_indices = &edges.point_indices;
            for edge in 0..edge_indices.len() / 2 {
                if !self.all_edges.get() && angles[edge] <= CachedWirePart::SHARP_EDGE_ANGLE {
                    break;
                }

                let mut indices = self.indices.borrow_mut();
                if let Some(indices) = indices.as_mut() {
                    let mut vertices = self.vertices.borrow_mut();
                    let vertices = vertices.as_mut().map(Vec::as_mut_slice).unwrap_or(&mut []);
                    for end in 0..2 {
                        let index = edge_indices[edge * 2 + end] as usize;
                        let mut vertex = wire_vertex_of_mesh_vertex[index];
                        if vertex == CachedWirePart::UNMAPPED {
                            vertex = wire_vertex_count as u16;
                            wire_vertex_count += 1;
                            wire_vertex_of_mesh_vertex[index] = vertex;
                            vertices[vertex as usize].position =
                                transform.rotate_translate(points[index]);
                            vertices[vertex as usize].color = self.color.get();
                        }

                        indices[next_index] = vertex;
                        next_index += 1;
                    }
                }

                sharp_edge_index_count += 2;
            }
        }

        if self.vertices.borrow().is_some() {
            self.vertex_count.set(wire_vertex_count as i32);
        }

        sharp_edge_index_count
    }
}

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct CachedWireWireVertex {
    pub position: Vector,
    pub color: u32,
}

fn same_instance(left: Option<&Rc<EngineInstance>>, right: Option<&Rc<EngineInstance>>) -> bool {
    match (left, right) {
        (None, None) => true,
        (Some(left), Some(right)) => Rc::ptr_eq(left, right),
        _ => false,
    }
}
