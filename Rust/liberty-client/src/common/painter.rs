use crate::common::EngineCamera;
use bytemuck::Pod;
use bytemuck::Zeroable;
use epaint::Color32;
use epaint::Mesh;
use epaint::Pos2;
use epaint::Rect;
use epaint::Vertex;
use glam::{Affine3, Vec2, Vec3};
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
use std::rc::Rc;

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
    pub address: TextureAddress,
    pub depth: CompareFunction,
}

impl Paint {
    pub fn new(texture: PipelineTexture, blend: Blend, filter: TextureFilter) -> Self {
        Self {
            texture,
            blend,
            filter,
            address: TextureAddress::Clamp,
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

pub fn rgba_color(rgba: &[u8]) -> Color32 {
    Color32::from_rgba_premultiplied(rgba[0], rgba[1], rgba[2], rgba[3])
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

pub struct ProjectedMesh {
    camera: Rc<dyn EngineCamera>,
    view: Affine3,
    pub mesh: Mesh,
}

impl ProjectedMesh {
    pub fn new(camera: Rc<dyn EngineCamera>, view: Affine3) -> Self {
        Self {
            camera,
            view,
            mesh: Mesh::default(),
        }
    }
    pub fn point(&self, x: f32, y: f32) -> Pos2 {
        let base = self.camera.engine_camera_base();
        let view_point = self.view.transform_point3(Vec3::new(x, y, 0.0));
        let screen = view_point.truncate() * base.pixels_per_unit.get() * (-1.0 / view_point.z)
            + base.center.get();
        Pos2::new(screen.x, screen.y)
    }
    pub fn polygon(&mut self, corners: &[[f32; 4]], color: Color32) {
        let placed: Vec<(Pos2, Pos2)> = corners
            .iter()
            .map(|&[x, y, u, v]| (self.point(x, y), Pos2::new(u, v)))
            .collect();
        add_polygon(&mut self.mesh, &placed, color);
    }
    pub fn line(&mut self, [x0, y0]: [f32; 2], [x1, y1]: [f32; 2], color: Color32) {
        let (from, to) = (self.point(x0, y0), self.point(x1, y1));
        add_line(&mut self.mesh, from, to, color);
    }
    pub fn line_loop(&mut self, points: &[[f32; 2]], color: Color32) {
        let placed: Vec<Pos2> = points.iter().map(|&[x, y]| self.point(x, y)).collect();
        add_line_loop(&mut self.mesh, &placed, color);
    }
    pub fn draw(&mut self, paint: &Paint) {
        draw_mesh(&self.mesh, paint);
        self.mesh.clear();
    }
}

pub fn add_polygon(mesh: &mut Mesh, corners: &[(Pos2, Pos2)], color: Color32) {
    let first = mesh.vertices.len() as u32;
    for &(pos, uv) in corners {
        mesh.vertices.push(Vertex { pos, uv, color });
    }
    for corner in 2..corners.len() as u32 {
        mesh.add_triangle(first, first + corner - 1, first + corner);
    }
}

pub fn add_line(mesh: &mut Mesh, from: Pos2, to: Pos2, color: Color32) {
    let side = (to - from).normalized().rot90() * 0.5;
    let corners = [from - side, to - side, to + side, from + side];
    add_polygon(mesh, &corners.map(|corner| (corner, Pos2::ZERO)), color);
}

pub fn add_line_loop(mesh: &mut Mesh, points: &[Pos2], color: Color32) {
    for (index, &point) in points.iter().enumerate() {
        add_line(mesh, point, points[(index + 1) % points.len()], color);
    }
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
        stage.address_u = paint.address;
        stage.address_v = paint.address;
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
