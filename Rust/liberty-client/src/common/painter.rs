use bytemuck::Pod;
use bytemuck::Zeroable;
use epaint::Color32;
use epaint::Mesh;
use epaint::Rect;
use glam::{Vec2, Vec3};
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_graphics::PipelineTexture;
use liberty_graphics::TextureAddress;
use liberty_graphics::TextureFilter;
use liberty_graphics::TextureTransformFlags;
use liberty_platform::PrimitiveType;
use liberty_platform::VertexFormat;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct Blend(pub BlendFactor, pub BlendFactor);

impl Blend {
    pub const OPAQUE: Blend = Blend(BlendFactor::One, BlendFactor::Zero);
    pub const ALPHA: Blend = Blend(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
    pub const ADDITIVE: Blend = Blend(BlendFactor::One, BlendFactor::One);
}

#[derive(Clone)]
pub struct Paint {
    pub texture: PipelineTexture,
    pub blend: Blend,
    pub filter: TextureFilter,
    pub depth: CompareFunction,
}

impl Paint {
    pub fn new(texture: PipelineTexture, blend: Blend, filter: TextureFilter) -> Self {
        Self {
            texture,
            blend,
            filter,
            depth: CompareFunction::Always,
        }
    }
    pub fn flat(blend: Blend) -> Self {
        Self::new(PipelineTexture::none(), blend, TextureFilter::Linear)
    }
}

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct ScreenVertex {
    pub position: Vec3,
    pub rhw: f32,
    pub diffuse: u32,
    pub specular: u32,
    pub uv: Vec2,
}

impl ScreenVertex {
    pub const FORMAT: VertexFormat = VertexFormat(452);
    pub fn new(position: Vec3, rhw: f32, diffuse: u32, uv: Vec2) -> Self {
        Self {
            position,
            rhw,
            diffuse,
            specular: 0,
            uv,
        }
    }
}

pub fn argb_color(argb: u32) -> Color32 {
    let [blue, green, red, alpha] = argb.to_le_bytes();
    Color32::from_rgba_premultiplied(red, green, blue, alpha)
}

fn color_argb(color: Color32) -> u32 {
    let [red, green, blue, alpha] = color.to_array();
    u32::from_le_bytes([blue, green, red, alpha])
}

pub fn clip_rect(rect: Rect, uv: Rect, clip: Rect) -> Option<(Rect, Rect)> {
    if rect.max.x < clip.min.x
        || rect.min.x >= clip.max.x
        || rect.max.y < clip.min.y
        || rect.min.y >= clip.max.y
    {
        return None;
    }
    let clipped = Rect::from_min_max(rect.min.max(clip.min), rect.max.min(clip.max));
    let uv_at = |point: epaint::Pos2| uv.min + (point - rect.min) / rect.size() * uv.size();
    Some((
        clipped,
        Rect::from_min_max(uv_at(clipped.min), uv_at(clipped.max)),
    ))
}

pub fn quad_indices(count: usize) -> Vec<u16> {
    (0..count as u16)
        .flat_map(|quad| [0, 1, 2, 0, 2, 3].map(|corner| quad * 4 + corner))
        .collect()
}

pub fn draw_mesh(mesh: &Mesh, paint: &Paint) {
    if mesh.is_empty() {
        return;
    }
    for part in mesh.clone().split_to_u16() {
        let vertices: Vec<ScreenVertex> = part
            .vertices
            .iter()
            .map(|vertex| {
                ScreenVertex::new(
                    Vec3::new(vertex.pos.x, vertex.pos.y, 1.0),
                    1.0,
                    color_argb(vertex.color),
                    Vec2::new(vertex.uv.x, vertex.uv.y),
                )
            })
            .collect();
        draw_vertices(&vertices, &part.indices, paint);
    }
}

pub fn draw_vertices(vertices: &[ScreenVertex], indices: &[u16], paint: &Paint) {
    if indices.is_empty() || !RenderHost::started() {
        return;
    }
    let pipeline = RenderHost::pipeline();
    let mut pipeline = pipeline.borrow_mut();
    let saved = (*pipeline.states(), *pipeline.stage(0), *pipeline.stage(1));
    {
        let states = pipeline.states();
        MaterialStates::blend(states, false, paint.blend.0, paint.blend.1);
        MaterialStates::vertex_color(states);
        states.clipping = false;
        states.cull_mode = CullMode::None;
        states.z_function = paint.depth;
        states.z_write_enable = false;
        states.alpha_test_enable = false;
        states.ambient = 0xFFFFFFFF;
    }
    {
        let stage = pipeline.stage(0);
        MaterialStates::modulate(stage);
        stage.texture_coordinate_index = 0;
        stage.texture_transform_flags = TextureTransformFlags::Disable;
        stage.address_u = TextureAddress::Clamp;
        stage.address_v = TextureAddress::Clamp;
        stage.magnification_filter = paint.filter;
        stage.minification_filter = paint.filter;
    }
    MaterialStates::disable(pipeline.stage(1));
    pipeline.set_texture(0, &paint.texture);
    pipeline.draw_indexed(
        PrimitiveType::TriangleList,
        ScreenVertex::FORMAT,
        vertices,
        vertices.len() as u32,
        indices,
        indices.len() as u32,
    );
    pipeline.set_texture(0, &PipelineTexture::none());
    *pipeline.states() = saved.0;
    *pipeline.stage(0) = saved.1;
    *pipeline.stage(1) = saved.2;
}
