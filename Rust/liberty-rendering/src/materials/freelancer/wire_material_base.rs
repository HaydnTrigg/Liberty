use std::cell::{Cell, RefCell};

use liberty_files::ini::Numbers;
use liberty_graphics::numerics::Vector4;

use crate::materials::freelancer::wire_vertex::WireVertex;
use crate::materials::freelancer::{ThickWireMaterial, WireMaterial};
use crate::materials::{MaterialBase, MaterialFields, MaterialReader, MeshEdges};
use crate::meshes::IMesh;

thread_local! {
    static VERTICES: RefCell<Vec<WireVertex>> = const { RefCell::new(Vec::new()) };
}

pub trait WireMaterialBase: MaterialBase {
    fn wire_base(&self) -> &WireMaterialFields;

    #[doc(hidden)]
    fn color_changed(&self) {}

    fn color(&self) -> Vector4 {
        self.wire_base().color.get()
    }

    fn set_color(&self, value: Vector4) {
        let wire = self.wire_base();
        wire.color.set(value);
        wire.packed_color.set(
            WireMaterialFields::color_byte(value.w) << 24
                | WireMaterialFields::color_byte(value.x) << 16
                | WireMaterialFields::color_byte(value.y) << 8
                | WireMaterialFields::color_byte(value.z),
        );
        wire.face_group.set(0);
        self.color_changed();
    }
}

impl dyn WireMaterialBase {
    pub const MINIMUM_EDGE_ANGLE: f64 = 0.1;
}

pub fn wire_material_base(material: &dyn MaterialBase) -> Option<&dyn WireMaterialBase> {
    if let Some(wire) = material.downcast_ref::<WireMaterial>() {
        return Some(wire);
    }
    if let Some(wire) = material.downcast_ref::<ThickWireMaterial>() {
        return Some(wire);
    }
    None
}

pub struct WireMaterialFields {
    pub(super) base: MaterialFields,
    color: Cell<Vector4>,
    packed_color: Cell<u32>,
    face_group: Cell<i32>,
}

impl WireMaterialFields {
    pub(super) fn new() -> WireMaterialFields {
        WireMaterialFields {
            base: MaterialFields::new(Vec::new()),
            color: Cell::new(Vector4::default()),
            packed_color: Cell::new(0),
            face_group: Cell::new(0),
        }
    }

    pub(super) fn packed_color(&self) -> u32 {
        self.packed_color.get()
    }

    pub(super) fn load_values<M: WireMaterialBase + ?Sized>(material: &M, reader: &MaterialReader) {
        let mut color = material.color();
        if reader.color4("Dc", &mut color) {
            material
                .base()
                .with_material(|values| values.ambient = values.diffuse);
            material.set_color(color);
        }
    }

    pub(super) fn wire_vertices<R>(
        count: i32,
        use_vertices: impl FnOnce(&mut [WireVertex]) -> R,
    ) -> R {
        VERTICES.with(|vertices| {
            let mut vertices = vertices.borrow_mut();
            if (vertices.len() as i32) < count {
                *vertices = vec![WireVertex::default(); count as usize];
            }
            use_vertices(&mut vertices)
        })
    }

    pub(super) fn color_byte(value: f32) -> u32 {
        Numbers::truncate_to_int(value as f64 * 255.0) as u8 as u32
    }

    pub(super) fn next_edges(&self, mesh: &dyn IMesh) -> MeshEdges {
        if self.face_group.get() >= mesh.face_group_count() {
            self.face_group.set(0);
        }
        if self.face_group.get() < mesh.face_group_count() {
            let face_group = self.face_group.get();
            self.face_group.set(face_group + 1);
            mesh.face_group(face_group).edges
        } else {
            MeshEdges::none()
        }
    }

    pub(super) fn sharp_edge_count(edges: &MeshEdges) -> i32 {
        let angles = &edges.angles;
        let point_indices = &edges.point_indices;
        let points = edges.points.len() as i32;
        let mut edge = 0i32;
        while edge < point_indices.len() as i32 / 2 {
            if edge >= angles.len() as i32
                || point_indices[(edge * 2) as usize] as i32 >= points
                || point_indices[(edge * 2 + 1) as usize] as i32 >= points
                || angles[edge as usize] as f64 <= <dyn WireMaterialBase>::MINIMUM_EDGE_ANGLE
            {
                break;
            }
            edge += 1;
        }
        edge
    }
}
