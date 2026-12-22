use std::cell::Cell;

use liberty_engine::mathematics::Vector;
use liberty_graphics::PipelineTexture;
use liberty_graphics::numerics::Vector4;
use liberty_platform::{Log, PrimitiveType};

use crate::materials::freelancer::wire_vertex::WireVertex;
use crate::materials::freelancer::{WireMaterialBase, WireMaterialFields};
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MeshEdges,
};

pub struct ThickWireMaterial {
    parent: WireMaterialFields,
    far_side_color: Cell<u32>,
}

impl ThickWireMaterial {
    pub const EDGE_WIDTH: f32 = 0.005;

    pub fn new() -> ThickWireMaterial {
        let material = ThickWireMaterial {
            parent: WireMaterialFields::new(),
            far_side_color: Cell::new(0),
        };
        material.set_color(Vector4::new(1.0, 1.0, 1.0, 1.0));
        material
    }

    fn set_states(&self) {
        let mut pipeline = self.base().pipeline().borrow_mut();
        MaterialStates::unlit(pipeline.states(), true);
        pipeline.set_texture(0, &PipelineTexture::none());
        MaterialStates::disable(pipeline.stage(0));
    }
}

impl Default for ThickWireMaterial {
    fn default() -> Self {
        ThickWireMaterial::new()
    }
}

impl WireMaterialBase for ThickWireMaterial {
    fn wire_base(&self) -> &WireMaterialFields {
        &self.parent
    }

    fn color_changed(&self) {
        let color = self.color();
        let r = WireMaterialFields::color_byte(color.x);
        let g = WireMaterialFields::color_byte(color.y);
        let b = WireMaterialFields::color_byte(color.z);
        self.far_side_color
            .set(((((r & !7u32) << 8) | (g & !7u32)) << 5) | (b >> 3));
    }
}

impl MaterialBase for ThickWireMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "WireMaterial2"
    }

    fn is_translucent(&self) -> bool {
        false
    }

    fn draws_opacity_pass(&self) -> bool {
        false
    }

    fn applies_per_primitive(&self) -> bool {
        true
    }

    fn load_values(&self, reader: &MaterialReader) {
        WireMaterialFields::load_values(self, reader);
    }

    fn verify_states(&self) -> bool {
        self.set_states();
        let result = self.base().pipeline().borrow().verify_state();
        if !result {
            Log::notice(&format!("failed to verify material {}", self.base().name()));
        }
        result
    }

    fn render(
        &self,
        context: &MaterialContext,
        _primitive_type: PrimitiveType,
        _start_vertex: i32,
        vertex_count: i32,
        _start_index: i32,
        index_count: i32,
        _options: DrawOptions,
    ) {
        let base = self.base();
        if context.vertices.is_none() || vertex_count == 0 || index_count == 0 {
            return;
        }
        let Some(mesh) = base
            .services()
            .instances()
            .and_then(|instances| instances.find_mesh(context.instance.as_ref()))
        else {
            return;
        };
        let edges = self.parent.next_edges(&*mesh);
        if edges == MeshEdges::none() {
            return;
        }

        WireMaterialFields::wire_vertices(6 * edges.point_indices.len() as i32, |vertices| {
            let point_indices = &edges.point_indices;
            let points = &edges.points;
            let edge_count = WireMaterialFields::sharp_edge_count(&edges);
            let packed_color = self.parent.packed_color();
            let far_side_color = self.far_side_color.get();
            let mut written = 0usize;
            {
                let mut write = |point: &Vector, vertex_color: u32, shift: f32| {
                    vertices[written] = WireVertex::new(
                        Vector::new(point.x + shift, point.y + shift, point.z),
                        vertex_color,
                    );
                    written += 1;
                };
                for edge in 0..edge_count as usize {
                    let start = points[point_indices[edge * 2] as usize];
                    let end = points[point_indices[edge * 2 + 1] as usize];
                    for shift in [-Self::EDGE_WIDTH, Self::EDGE_WIDTH] {
                        write(&start, packed_color, 0.0);
                        write(&end, packed_color, 0.0);
                        write(&end, far_side_color, shift);
                        write(&start, packed_color, 0.0);
                        write(&start, far_side_color, shift);
                        write(&end, far_side_color, shift);
                    }
                }
            }
            base.pipeline().borrow_mut().draw::<WireVertex>(
                PrimitiveType::TriangleList,
                WireVertex::FORMAT,
                vertices,
                written as u32,
            );
        });
    }
}
