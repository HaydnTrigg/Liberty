use liberty_graphics::numerics::Vector4;
use liberty_graphics::{PipelineTexture, ScopedState};
use liberty_platform::PrimitiveType;

use crate::materials::freelancer::wire_vertex::WireVertex;
use crate::materials::freelancer::{WireMaterialBase, WireMaterialFields};
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MeshEdges,
};

pub struct WireMaterial {
    parent: WireMaterialFields,
}

impl WireMaterial {
    pub fn new() -> WireMaterial {
        let material = WireMaterial {
            parent: WireMaterialFields::new(),
        };
        material.set_color(Vector4::new(1.0, 1.0, 1.0, 1.0));
        material
    }
}

impl Default for WireMaterial {
    fn default() -> Self {
        WireMaterial::new()
    }
}

impl WireMaterialBase for WireMaterial {
    fn wire_base(&self) -> &WireMaterialFields {
        &self.parent
    }

    fn color_changed(&self) {
        let color = self.color();
        self.base().with_material(|material| {
            material.ambient = Vector4::new(color.x, color.y, color.z, material.diffuse.w);
            material.diffuse.w = color.w;
        });
    }
}

impl MaterialBase for WireMaterial {
    fn base(&self) -> &MaterialFields {
        &self.parent.base
    }

    fn type_name(&self) -> &str {
        "WireMaterial"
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

    fn apply(&self, _context: Option<&MaterialContext>) {
        let material = self.base().material.get();
        let mut pipeline = self.base().pipeline().borrow_mut();
        pipeline.set_material(&material);
        MaterialStates::unlit(pipeline.states(), (self.color().w as f64) < 0.99);
        pipeline.set_texture(0, &PipelineTexture::none());
        MaterialStates::disable(pipeline.stage(0));
    }

    fn render(
        &self,
        context: &MaterialContext,
        _primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        _start_index: i32,
        index_count: i32,
        _options: DrawOptions,
    ) {
        let base = self.base();
        if context.vertices.is_none() || vertex_count == 0 || index_count == 0 {
            return;
        }
        let Some(instances) = base.services().instances() else {
            return;
        };

        if let Some(wire) = instances.find_wireframe(context.instance.as_ref()) {
            if start_vertex == 0 {
                let _lighting =
                    ScopedState::new(base.pipeline(), |states| &mut states.lighting, true);
                let _ambient = ScopedState::new(
                    base.pipeline(),
                    |states| &mut states.ambient,
                    self.parent.packed_color(),
                );
                wire.draw();
            }
            return;
        }

        let Some(mesh) = instances.find_mesh(context.instance.as_ref()) else {
            return;
        };
        let edges = self.parent.next_edges(&*mesh);
        if edges == MeshEdges::none() {
            return;
        }

        WireMaterialFields::wire_vertices(edges.point_indices.len() as i32, |vertices| {
            let point_indices = &edges.point_indices;
            let points = &edges.points;
            let edge_count = WireMaterialFields::sharp_edge_count(&edges);
            let packed_color = self.parent.packed_color();
            for edge in 0..edge_count as usize {
                vertices[edge * 2] =
                    WireVertex::new(points[point_indices[edge * 2] as usize], packed_color);
                vertices[edge * 2 + 1] =
                    WireVertex::new(points[point_indices[edge * 2 + 1] as usize], packed_color);
            }
            base.pipeline().borrow_mut().draw::<WireVertex>(
                PrimitiveType::LineList,
                WireVertex::FORMAT,
                vertices,
                (edge_count * 2) as u32,
            );
        });
    }
}
