use std::cell::RefCell;
use std::rc::{Rc, Weak};

use bytemuck::Pod;
use epaint::{ImageDelta, Mesh};
use indexmap::IndexSet;
use liberty_files::profile::ProfileSection;
use liberty_platform::{FrameClock, Log, LogSeverity, PrimitiveType, VertexFormat};

use crate::bitmaps::Bitmaps;
use crate::draw_tracer::{DrawTraceRef, DrawTracer};
use crate::fixed_function_state::FixedFunctionState;
use crate::graphics_device::{ERROR_DEVICE_REMOVED, GraphicsDevice};
use crate::graphics_settings::GraphicsSettings;
use crate::interop::{DrawCall, Viewport};
use crate::pipeline_options::PipelineOptions;
use crate::resources::{Dds, GeometryBuffer, PixelConversion, Texture};
use crate::text_painter::TextPainter;
use crate::{
    AntiAliasing, BuffersInfo, ColorDepth, DeviceAbilities, DisplayMode, Instance, Material,
    PipelineIndexBuffer, PipelineLight, PipelineTexture, PipelineVertexBuffer, PixelFormat,
    PixelRectangle, RenderStates, ScreenArea, StageStates, TextureOperation,
};
use glam::{Mat4, Vec4};

pub type RenderPipelineRef = Rc<RefCell<RenderPipeline>>;

pub struct RenderPipeline {
    self_ref: Weak<RefCell<RenderPipeline>>,
    vertex_buffers: IndexSet<PipelineVertexBuffer>,
    index_buffers: IndexSet<PipelineIndexBuffer>,
    vertex_buffer_ids: u32,
    index_buffer_ids: u32,
    tracer: DrawTracer,
    state: FixedFunctionState,
    textures: IndexSet<PipelineTexture>,
    texture_ids: u32,
    device: GraphicsDevice,
    options: PipelineOptions,
    gamma_ramp: [u16; 3 * 256],
    buffers: BuffersInfo,
    buffers_created: bool,
    in_scene: bool,
    sync_interval: u32,
    capture_path: Option<String>,
    clear_color: u32,
    abilities: DeviceAbilities,
    text: Option<TextPainter>,
}

impl RenderPipeline {
    pub const STAGE_COUNT: usize = 8;

    fn stop_resources(&mut self) {
        for buffer in self.vertex_buffers.iter() {
            buffer.take_resource();
        }
        for buffer in self.index_buffers.iter() {
            buffer.take_resource();
        }
        self.vertex_buffers.clear();
        self.index_buffers.clear();
        self.stop_textures();
        self.state.dispose();
        self.text = None;
    }

    pub fn create_vertex_buffer<T: Pod>(
        &mut self,
        vertex_format: VertexFormat,
        vertices: &[T],
    ) -> PipelineVertexBuffer {
        let bytes: &[u8] = bytemuck::cast_slice(vertices);
        let Some(buffer) = GeometryBuffer::create(&self.device, vertex_format, bytes) else {
            return PipelineVertexBuffer::none();
        };
        self.vertex_buffer_ids += 1;
        let vertex_buffer = PipelineVertexBuffer::new(
            Some(self.self_ref.clone()),
            self.vertex_buffer_ids,
            Some(buffer),
        );
        self.vertex_buffers.insert(vertex_buffer.clone());
        vertex_buffer
    }

    pub fn create_index_buffer(&mut self, indices: &[u16]) -> PipelineIndexBuffer {
        let Some(buffer) = GeometryBuffer::create(
            &self.device,
            VertexFormat::None,
            bytemuck::cast_slice(indices),
        ) else {
            return PipelineIndexBuffer::none();
        };
        self.index_buffer_ids += 1;
        let index_buffer = PipelineIndexBuffer::new(
            Some(self.self_ref.clone()),
            self.index_buffer_ids,
            Some(buffer),
        );
        self.index_buffers.insert(index_buffer.clone());
        index_buffer
    }

    pub(crate) fn destroy_vertex_buffer(&mut self, vertex_buffer: &PipelineVertexBuffer) {
        if !self.vertex_buffers.shift_remove(vertex_buffer) {
            return;
        }
        vertex_buffer.take_resource();
    }

    pub(crate) fn destroy_index_buffer(&mut self, index_buffer: &PipelineIndexBuffer) {
        if !self.index_buffers.shift_remove(index_buffer) {
            return;
        }
        index_buffer.take_resource();
    }

    pub fn trace(&self) -> Option<DrawTraceRef> {
        self.tracer.trace()
    }

    pub fn set_trace(&mut self, trace: Option<DrawTraceRef>) {
        self.tracer.set_trace(trace);
    }

    #[allow(clippy::too_many_arguments)]
    fn trace_draw(
        &self,
        call: &str,
        r#type: PrimitiveType,
        vertex_format: VertexFormat,
        primitives: u32,
        vertex_buffer: &PipelineVertexBuffer,
        index_buffer: &PipelineIndexBuffer,
        base_vertex: u32,
    ) {
        if self.tracer.tracing() {
            self.tracer.draw(
                call,
                r#type,
                vertex_format,
                primitives,
                &format!(
                    "vb {} ib {}+{}",
                    vertex_buffer.id(),
                    index_buffer.id(),
                    base_vertex
                ),
                &self.state,
            );
        }
    }

    fn primitive_count(r#type: PrimitiveType, count: u32) -> u32 {
        match r#type {
            PrimitiveType::PointList => count,
            PrimitiveType::LineList => count / 2,
            PrimitiveType::LineStrip => count.saturating_sub(1),
            PrimitiveType::TriangleList => count / 3,
            PrimitiveType::TriangleStrip | PrimitiveType::TriangleFan => count.saturating_sub(2),
            _ => 0,
        }
    }

    fn element_count(r#type: PrimitiveType, primitives: u32) -> u32 {
        match r#type {
            PrimitiveType::PointList => primitives,
            PrimitiveType::LineList => primitives * 2,
            PrimitiveType::LineStrip => primitives + 1,
            PrimitiveType::TriangleStrip => primitives + 2,
            _ => primitives * 3,
        }
    }

    fn can_draw(&mut self, call: &str) -> bool {
        if !self.buffers_created {
            return false;
        }
        if !self.in_scene {
            Log::once(
                LogSeverity::Warning,
                "Draw outside scene",
                &format!("Liberty.Graphics: {call} outside of BeginScene / EndScene"),
            );
            return false;
        }
        self.state.has_functions() && self.state.functions().is_valid()
    }

    fn upload_fan(&mut self, fan: &[u16], primitives: u32) -> Option<(u64, wgpu::Buffer, u32)> {
        let mut list = vec![0u16; (primitives * 3) as usize];
        for primitive in 0..primitives as usize {
            list[primitive * 3] = fan[0];
            list[primitive * 3 + 1] = fan[primitive + 1];
            list[primitive * 3 + 2] = fan[primitive + 2];
        }
        self.upload_indices(&list)
    }

    fn upload_indices(&mut self, indices: &[u16]) -> Option<(u64, wgpu::Buffer, u32)> {
        let (id, buffer, offset) = self.state.functions().upload_indices(indices)?;
        Some((id, buffer, (offset / 2) as u32))
    }

    fn topology(r#type: PrimitiveType) -> wgpu::PrimitiveTopology {
        match r#type {
            PrimitiveType::PointList => wgpu::PrimitiveTopology::PointList,
            PrimitiveType::LineList => wgpu::PrimitiveTopology::LineList,
            PrimitiveType::LineStrip => wgpu::PrimitiveTopology::LineStrip,
            PrimitiveType::TriangleStrip => wgpu::PrimitiveTopology::TriangleStrip,
            _ => wgpu::PrimitiveTopology::TriangleList,
        }
    }

    fn fan_of_vertices(first: u32, count: u32) -> Vec<u16> {
        (0..count).map(|vertex| (first + vertex) as u16).collect()
    }

    fn submission(&self) -> u64 {
        self.device.recorder().borrow().submission()
    }

    pub fn draw<T: Pod>(
        &mut self,
        r#type: PrimitiveType,
        vertex_format: VertexFormat,
        vertices: &[T],
        vertex_count: u32,
    ) {
        self.draw_bytes(
            r#type,
            vertex_format,
            bytemuck::cast_slice(vertices),
            vertex_count,
        );
    }

    fn draw_bytes(
        &mut self,
        r#type: PrimitiveType,
        vertex_format: VertexFormat,
        vertices: &[u8],
        vertex_count: u32,
    ) {
        if vertices.is_empty() || vertex_count == 0 {
            return;
        }
        let primitives = Self::primitive_count(r#type, vertex_count);
        if primitives == 0 || !self.can_draw("Draw") {
            return;
        }
        let stride = vertex_format.size() as u32;
        let drawn = &vertices[..(stride * vertex_count) as usize];
        let Some((id, buffer, offset)) = self.state.functions().upload_vertices(drawn, stride)
        else {
            return;
        };
        self.state.flush(&self.device, vertex_format);
        let topology = Self::topology(r#type);
        self.trace_draw(
            "Draw",
            r#type,
            vertex_format,
            primitives,
            &PipelineVertexBuffer::none(),
            &PipelineIndexBuffer::none(),
            0,
        );
        #[cfg(feature = "testing")]
        self.tracer.vertices(drawn, &[]);
        let submission = self.submission();
        if r#type == PrimitiveType::TriangleFan {
            let Some((index_id, index_buffer, start_index)) =
                self.upload_fan(&Self::fan_of_vertices(0, vertex_count), primitives)
            else {
                return;
            };
            self.state.draw(
                submission,
                vertex_format,
                topology,
                (id, &buffer, offset),
                Some((index_id, &index_buffer, 0)),
                DrawCall::Indexed {
                    count: primitives * 3,
                    first: start_index,
                    base_vertex: 0,
                },
            );
        } else {
            self.state.draw(
                submission,
                vertex_format,
                topology,
                (id, &buffer, offset),
                None,
                DrawCall::Vertices {
                    count: Self::element_count(r#type, primitives),
                },
            );
        }
    }

    pub fn draw_indexed<T: Pod>(
        &mut self,
        r#type: PrimitiveType,
        vertex_format: VertexFormat,
        vertices: &[T],
        vertex_count: u32,
        indices: &[u16],
        index_count: u32,
    ) {
        self.draw_indexed_bytes(
            r#type,
            vertex_format,
            bytemuck::cast_slice(vertices),
            vertex_count,
            indices,
            index_count,
        );
    }

    fn draw_indexed_bytes(
        &mut self,
        r#type: PrimitiveType,
        vertex_format: VertexFormat,
        vertices: &[u8],
        vertex_count: u32,
        indices: &[u16],
        index_count: u32,
    ) {
        if vertices.is_empty() || vertex_count == 0 || indices.is_empty() || index_count == 0 {
            return;
        }
        let primitives = Self::primitive_count(r#type, index_count);
        if primitives == 0 || !self.can_draw("DrawIndexed") {
            return;
        }
        let stride = vertex_format.size() as u32;
        let drawn = &vertices[..(stride * vertex_count) as usize];
        let Some((id, buffer, offset)) = self.state.functions().upload_vertices(drawn, stride)
        else {
            return;
        };
        self.state.flush(&self.device, vertex_format);
        let topology = Self::topology(r#type);
        let source = &indices[..index_count as usize];
        let uploaded = if r#type == PrimitiveType::TriangleFan {
            self.upload_fan(source, primitives)
        } else {
            self.upload_indices(&source[..Self::element_count(r#type, primitives) as usize])
        };
        let Some((index_id, index_buffer, start_index)) = uploaded else {
            return;
        };
        self.trace_draw(
            "DrawIndexed",
            r#type,
            vertex_format,
            primitives,
            &PipelineVertexBuffer::none(),
            &PipelineIndexBuffer::none(),
            0,
        );
        #[cfg(feature = "testing")]
        self.tracer.vertices(drawn, source);
        let submission = self.submission();
        self.state.draw(
            submission,
            vertex_format,
            topology,
            (id, &buffer, offset),
            Some((index_id, &index_buffer, 0)),
            DrawCall::Indexed {
                count: Self::element_count(r#type, primitives),
                first: start_index,
                base_vertex: 0,
            },
        );
    }

    fn bind(
        &mut self,
        vertex_buffer: &PipelineVertexBuffer,
        vertex_format: &mut VertexFormat,
    ) -> bool {
        *vertex_format = VertexFormat::None;
        let resource = vertex_buffer.resource();
        let Some(buffer) = resource.as_ref() else {
            Log::once(
                LogSeverity::Warning,
                "Draw without vertex buffer",
                "Liberty.Graphics: a draw without its vertex buffer",
            );
            return false;
        };
        *vertex_format = buffer.vertex_format();
        self.state.flush(&self.device, *vertex_format);
        true
    }

    pub fn draw_indexed_vertex_buffer(
        &mut self,
        r#type: PrimitiveType,
        vertex_buffer: &PipelineVertexBuffer,
        base_vertex: u32,
        vertex_count: u32,
        indices: &[u16],
        index_count: u32,
    ) -> bool {
        self.draw_vertex_buffer(
            r#type,
            vertex_buffer,
            base_vertex,
            vertex_count,
            indices,
            index_count,
            None,
        )
    }

    pub fn draw_instanced(
        &mut self,
        r#type: PrimitiveType,
        vertex_buffer: &PipelineVertexBuffer,
        vertex_count: u32,
        indices: &[u16],
        instances: &[Instance],
    ) -> bool {
        self.draw_vertex_buffer(
            r#type,
            vertex_buffer,
            0,
            vertex_count,
            indices,
            indices.len() as u32,
            Some(instances),
        )
    }

    #[allow(clippy::too_many_arguments)]
    fn draw_vertex_buffer(
        &mut self,
        r#type: PrimitiveType,
        vertex_buffer: &PipelineVertexBuffer,
        base_vertex: u32,
        vertex_count: u32,
        indices: &[u16],
        index_count: u32,
        instances: Option<&[Instance]>,
    ) -> bool {
        if *vertex_buffer == PipelineVertexBuffer::none()
            || vertex_count == 0
            || indices.is_empty()
            || index_count == 0
            || instances.is_some_and(<[Instance]>::is_empty)
        {
            return false;
        }
        let primitives = Self::primitive_count(r#type, index_count);
        if primitives == 0 || !self.can_draw("DrawIndexedVertexBuffer") {
            return false;
        }
        let mut vertex_format = VertexFormat::None;
        if !self.bind(vertex_buffer, &mut vertex_format) {
            return false;
        }
        let topology = Self::topology(r#type);
        let source = &indices[..index_count as usize];
        let uploaded = if r#type == PrimitiveType::TriangleFan {
            self.upload_fan(source, primitives)
        } else {
            self.upload_indices(&source[..Self::element_count(r#type, primitives) as usize])
        };
        let Some((index_id, index_buffer, start_index)) = uploaded else {
            return false;
        };
        self.trace_draw(
            "DrawIndexedVertexBuffer",
            r#type,
            vertex_format,
            primitives,
            vertex_buffer,
            &PipelineIndexBuffer::none(),
            base_vertex,
        );
        let count = Self::element_count(r#type, primitives);
        let base_vertex = base_vertex as i32;
        let uploaded = instances.map(|instances| {
            (
                self.state.functions().upload_instances(instances),
                instances.len() as u32,
            )
        });
        let submission = self.submission();
        let resource = vertex_buffer.resource();
        let buffer = resource.as_ref().expect("the vertex buffer is bound");
        buffer.mark_used(submission);
        self.state.draw(
            submission,
            vertex_format,
            topology,
            (buffer.id(), buffer.buffer(), 0),
            Some((index_id, &index_buffer, 0)),
            match &uploaded {
                Some(((id, buffer, offset), instance_count)) => DrawCall::Instanced {
                    count,
                    first: start_index,
                    base_vertex,
                    instances: (*id, buffer, *offset),
                    instance_count: *instance_count,
                },
                None => DrawCall::Indexed {
                    count,
                    first: start_index,
                    base_vertex,
                },
            },
        );
        true
    }

    pub fn draw_buffers(
        &mut self,
        r#type: PrimitiveType,
        vertex_buffer: &PipelineVertexBuffer,
        index_buffer: &PipelineIndexBuffer,
        base_vertex: u32,
        start_index: u32,
        index_count: u32,
    ) -> bool {
        let primitives = Self::primitive_count(r#type, index_count);
        if primitives == 0 || !self.can_draw("Draw") {
            return false;
        }
        let index_resource = index_buffer.resource();
        let Some(indices) = index_resource.as_ref() else {
            Log::once(
                LogSeverity::Warning,
                "Draw without index buffer",
                "Liberty.Graphics: an indexed draw without its index buffer",
            );
            return false;
        };
        let mut vertex_format = VertexFormat::None;
        if !self.bind(vertex_buffer, &mut vertex_format) {
            return false;
        }
        let topology = Self::topology(r#type);
        let in_range = start_index as u64 + index_count as u64 <= indices.count() as u64;
        self.trace_draw(
            "Draw",
            r#type,
            vertex_format,
            primitives,
            vertex_buffer,
            index_buffer,
            base_vertex,
        );
        let submission = self.submission();
        let vertex_resource = vertex_buffer.resource();
        let vertices = vertex_resource
            .as_ref()
            .expect("the vertex buffer is bound");
        vertices.mark_used(submission);
        if r#type == PrimitiveType::TriangleFan {
            if !in_range {
                return false;
            }
            let drawn: Vec<u16> = indices.indices()
                [start_index as usize..(start_index + index_count) as usize]
                .to_vec();
            let Some((index_id, fan_buffer, fan_start)) = self.upload_fan(&drawn, primitives)
            else {
                return false;
            };
            self.state.draw(
                submission,
                vertex_format,
                topology,
                (vertices.id(), vertices.buffer(), 0),
                Some((index_id, &fan_buffer, 0)),
                DrawCall::Indexed {
                    count: primitives * 3,
                    first: fan_start,
                    base_vertex: base_vertex as i32,
                },
            );
            return true;
        }
        let count = Self::element_count(r#type, primitives);
        if start_index as u64 + count as u64 > indices.count() as u64 {
            Log::once(
                LogSeverity::Warning,
                "Draw past index buffer",
                "Liberty.Graphics: an indexed draw reads past its index buffer; it is skipped",
            );
            return true;
        }
        indices.mark_used(submission);
        self.state.draw(
            submission,
            vertex_format,
            topology,
            (vertices.id(), vertices.buffer(), 0),
            Some((indices.id(), indices.buffer(), 0)),
            DrawCall::Indexed {
                count,
                first: start_index,
                base_vertex: base_vertex as i32,
            },
        );
        true
    }

    pub fn text_atlas_size(&self) -> Option<[u32; 2]> {
        self.text.as_ref().and_then(TextPainter::atlas_size)
    }

    pub fn update_text_atlas(&mut self, delta: &ImageDelta) {
        let context = self.device.context().clone();
        self.text
            .get_or_insert_with(TextPainter::new)
            .update_atlas(&context, delta);
    }

    pub fn draw_text(&mut self, mesh: &Mesh) {
        if !self.can_draw("DrawText") {
            return;
        }
        let Some(text) = self.text.as_mut() else {
            return;
        };
        let viewport = self.state.viewport();
        let target = self.state.screen_area().map(viewport);
        let context = self.device.context().clone();
        let recorder = self.device.recorder().clone();
        text.draw(&context, &mut recorder.borrow_mut(), mesh, viewport, target);
    }

    pub fn verify_state(&self) -> bool {
        if !self.buffers_created {
            return false;
        }
        let last_stage = self.options.last_stage as usize;
        if self.state.stages[last_stage].color_operation != TextureOperation::Disable
            || self.state.stages[last_stage].alpha_operation != TextureOperation::Disable
        {
            return false;
        }
        if self.options.broken_modulate_2x {
            for stage_state in &self.state.stages[..=last_stage] {
                let operation = stage_state.color_operation;
                if operation == TextureOperation::Disable {
                    break;
                }
                if operation == TextureOperation::Modulate2X {
                    return false;
                }
            }
        }
        true
    }

    fn track_texture(&mut self, texture: Texture) -> PipelineTexture {
        self.texture_ids += 1;
        let tracked =
            PipelineTexture::new(Some(self.self_ref.clone()), self.texture_ids, Some(texture));
        self.textures.insert(tracked.clone());
        tracked
    }

    pub fn create_texture(
        &mut self,
        width: i32,
        height: i32,
        format: PixelFormat,
        levels: i32,
    ) -> PipelineTexture {
        if format == PixelFormat::Unknown {
            Log::notice("RenderPipeline.CreateTexture: cannot find suitable texture format.");
            return PipelineTexture::none();
        }
        match Texture::create(&self.device, format, width, height, levels, false) {
            Some(texture) => self.track_texture(texture),
            None => PipelineTexture::none(),
        }
    }

    pub(crate) fn destroy_texture(&mut self, texture: &PipelineTexture) {
        if !self.textures.shift_remove(texture) {
            return;
        }
        self.state.unbind_texture(texture);
        texture.take_resource();
    }

    #[allow(clippy::too_many_arguments)]
    pub fn set_texture_level(
        &mut self,
        handle: &PipelineTexture,
        subsurface: u32,
        width: i32,
        height: i32,
        stride: i32,
        format: PixelFormat,
        pixels: &[u8],
        alpha: &[u8],
        palette: &[u8],
    ) -> bool {
        if !handle.is_live() {
            Log::warning("SetTextureLevel: invalid texture handle passed");
            return false;
        }
        if format == PixelFormat::Unknown {
            Log::warning("SetTextureLevel: invalid source format passed");
            return false;
        }

        self.state.unbind_texture(handle);
        if subsurface != 0 && !self.options.texture_levels {
            return true;
        }
        let resource = handle.resource();
        let texture = resource.as_ref().expect("the texture is live");
        let mut face = 0;
        let mut level = 0;
        if !texture.try_subsurface(subsurface, &mut face, &mut level) {
            return false;
        }

        let level_width = texture.level_width(level);
        let level_height = texture.level_height(level);
        let destination_layout = texture.format().layout();
        if texture.format().is_compressed()
            || format.is_compressed()
            || destination_layout.bits == 0
        {
            if texture.format() != format || width != level_width || height != level_height {
                Log::warning("SetTextureLevel: compressed data of another format or size");
                return false;
            }
            texture.upload_level(face, level, pixels, texture.format().row_bytes(level_width));
            return true;
        }

        let pitch = texture.format().row_bytes(level_width);
        let mut converted = vec![0u8; (pitch * level_height) as usize];
        PixelConversion::convert(
            &mut converted,
            level_width,
            level_height,
            pitch,
            destination_layout,
            pixels,
            width,
            height,
            stride,
            format.layout(),
            palette,
            alpha,
        );
        texture.upload_level(face, level, &converted, pitch);
        true
    }

    pub fn load_dds(&mut self, file: &[u8], cube: bool) -> PipelineTexture {
        if cube && !self.abilities.cube_maps() {
            return PipelineTexture::none();
        }
        match Dds::load(&self.device, file, cube) {
            Some(texture) => self.track_texture(texture),
            None => PipelineTexture::none(),
        }
    }

    pub fn set_texture(&mut self, stage: u32, texture: &PipelineTexture) {
        if stage >= Self::STAGE_COUNT as u32 {
            return;
        }
        if !self.options.textures {
            return;
        }
        if self.state.stage_texture(stage as usize) != texture {
            self.state.set_stage_texture(stage, texture.clone());
        }
    }

    fn stop_textures(&mut self) {
        for texture in self.textures.iter() {
            texture.take_resource();
        }
        self.textures.clear();
        self.state.forget_textures();
    }

    pub fn view_space_lights(&self) -> bool {
        self.options.view_space_lights
    }

    fn is_view_flipped(&self) -> bool {
        !self.view_space_lights()
    }

    pub fn set_world(&mut self, world: Mat4) {
        let view = self.state.view();
        self.set_world_view(world, view);
    }

    pub fn set_view(&mut self, view: Mat4) {
        let world = self.state.world();
        self.set_world_view(world, FixedFunctionState::mirrored(view));
    }

    pub fn set_model_view(&mut self, model_view: Mat4) {
        let flipped = self.is_view_flipped();
        self.set_world_view(
            if flipped {
                model_view
            } else {
                FixedFunctionState::mirrored(model_view)
            },
            if flipped {
                FixedFunctionState::mirrored(Mat4::IDENTITY)
            } else {
                Mat4::IDENTITY
            },
        );
    }

    fn set_world_view(&mut self, world: Mat4, view: Mat4) {
        if self.buffers_created {
            self.state.set_world_view(world, view);
        }
    }

    pub fn projection(&self) -> Mat4 {
        self.state.projection()
    }

    pub fn set_projection(&mut self, value: Mat4) {
        if self.buffers_created {
            self.state.set_projection(value);
        }
    }

    pub fn set_orthographic(
        &mut self,
        left: f32,
        right: f32,
        bottom: f32,
        top: f32,
        near_z: f32,
        far_z: f32,
    ) {
        self.set_projection(Mat4::from_cols(
            Vec4::new(2.0 / (right - left), 0.0, 0.0, 0.0),
            Vec4::new(0.0, 2.0 / (top - bottom), 0.0, 0.0),
            Vec4::new(0.0, 0.0, 2.0 / (far_z - near_z), 0.0),
            Vec4::new(
                -(right + left) / (right - left),
                -(bottom + top) / (top - bottom),
                -near_z / (far_z - near_z),
                1.0,
            ),
        ));
    }

    pub fn set_perspective(&mut self, field_of_view_y: f32, aspect: f32, near_z: f32, far_z: f32) {
        if near_z <= 0.0 || far_z <= 0.0 || far_z == near_z {
            return;
        }
        let cotangent = 1.0 / (field_of_view_y * (std::f32::consts::PI / 180.0)).tan();
        let inverse_depth = 1.0 / (far_z - near_z);
        self.set_projection(Mat4::from_cols(
            Vec4::new(cotangent / aspect, 0.0, 0.0, 0.0),
            Vec4::new(0.0, cotangent, 0.0, 0.0),
            Vec4::new(0.0, 0.0, far_z * inverse_depth, 1.0),
            Vec4::new(0.0, 0.0, -far_z * near_z * inverse_depth, 0.0),
        ));
    }

    pub fn set_texture_transform(&mut self, stage: u32, transform: Mat4) {
        if self.buffers_created && stage < Self::STAGE_COUNT as u32 {
            self.state.set_texture_transform(stage, transform);
        }
    }

    pub fn create_light(&mut self) -> PipelineLight {
        PipelineLight::new(Some(self.self_ref.clone()))
    }

    pub(crate) fn track_light(&mut self, light: &PipelineLight) -> bool {
        if !self.buffers_created {
            return false;
        }
        self.state.track_light(light);
        true
    }

    pub(crate) fn lights_changed(&mut self) {
        self.state.lights_changed();
    }

    pub(crate) fn destroy_light(&mut self, light: &PipelineLight) {
        if self.buffers_created && light.index() >= 0 {
            self.state.destroy_light(light);
        }
    }

    pub fn set_material(&mut self, values: &Material) {
        if !self.buffers_created {
            return;
        }
        self.state.set_material(*values);
    }

    pub fn get_material(&self, values: &mut Material) {
        *values = self.state.material();
    }

    async fn create_device() -> Option<GraphicsDevice> {
        GraphicsDevice::create_async(GraphicsSettings::debug()).await
    }

    fn new(
        device: GraphicsDevice,
        profile: &ProfileSection,
        self_ref: Weak<RefCell<RenderPipeline>>,
    ) -> RenderPipeline {
        let options = PipelineOptions::read(profile);
        let abilities = DeviceAbilities::read(profile, device.max_texture_size());
        let mut gamma_ramp = [0u16; 3 * 256];
        for entry in 0..256 {
            for channel in 0..3 {
                gamma_ramp[channel * 256 + entry] = (entry * 257) as u16;
            }
        }
        let mut pipeline = RenderPipeline {
            self_ref,
            vertex_buffers: IndexSet::new(),
            index_buffers: IndexSet::new(),
            vertex_buffer_ids: 0,
            index_buffer_ids: 0,
            tracer: DrawTracer::new(),
            state: FixedFunctionState::new(),
            textures: IndexSet::new(),
            texture_ids: 0,
            device,
            clear_color: options.clear_color,
            options,
            gamma_ramp,
            buffers: BuffersInfo::default(),
            buffers_created: false,
            in_scene: false,
            sync_interval: 0,
            capture_path: None,
            abilities,
            text: None,
        };
        pipeline.state.use_profile(profile);
        pipeline
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn create(profile: &ProfileSection) -> Option<RenderPipelineRef> {
        pollster::block_on(Self::create_async(profile))
    }

    pub async fn create_async(profile: &ProfileSection) -> Option<RenderPipelineRef> {
        let Some(device) = Self::create_device().await else {
            Log::warning("Liberty.Graphics: no wgpu device could be made");
            return None;
        };
        let pipeline = Rc::new_cyclic(|self_ref| {
            RefCell::new(RenderPipeline::new(device, profile, self_ref.clone()))
        });
        Some(pipeline)
    }

    pub fn read_frame_pixels(&mut self) -> Option<(i32, i32, Vec<u32>)> {
        let frame = self.read_frame()?;
        let pixels = frame
            .as_chunks::<4>()
            .0
            .iter()
            .map(|pixel| u32::from(pixel[0]) | u32::from(pixel[1]) << 8 | u32::from(pixel[2]) << 16)
            .collect();
        Some((
            self.buffers.width as i32,
            self.buffers.height as i32,
            pixels,
        ))
    }

    pub fn dispose(&mut self) {
        self.destroy_buffers();
        self.stop_resources();
        self.device.dispose();
    }

    pub fn clear_color(&self) -> u32 {
        self.clear_color
    }

    pub fn set_clear_color(&mut self, value: u32) {
        self.clear_color = value;
    }

    pub fn abilities(&self) -> &DeviceAbilities {
        &self.abilities
    }

    pub fn get_display_mode_count(&self, count: &mut u32) {
        *count = self.device.modes().len() as u32 * 2;
    }

    pub fn get_display_mode(&self, index: u32, mode: &mut DisplayMode) -> bool {
        *mode = DisplayMode::default();
        self.try_get_mode(index, mode) && !self.is_bad_mode(*mode)
    }

    fn is_bad_mode(&self, mode: DisplayMode) -> bool {
        self.abilities.bad_mode_width() != 0 && mode.width >= self.abilities.bad_mode_width()
    }

    fn try_get_mode(&self, index: u32, mode: &mut DisplayMode) -> bool {
        *mode = DisplayMode::default();
        let modes = self.device.modes();
        let count = modes.len() as u32;
        if index >= count * 2 {
            return false;
        }
        let output = modes[(index % count) as usize];
        *mode = DisplayMode {
            width: output.width,
            height: output.height,
            pixel_format: if index < count {
                PixelFormat::X8R8G8B8
            } else {
                PixelFormat::R5G6B5
            },
        };
        true
    }

    pub fn create_buffers(
        &mut self,
        window: isize,
        requested: &BuffersInfo,
        made: &mut BuffersInfo,
    ) -> bool {
        *made = BuffersInfo::default();
        self.destroy_buffers();

        if requested.color_depth != ColorDepth::Any
            && requested.color_depth != ColorDepth::Bits16
            && requested.color_depth != ColorDepth::Bits32
        {
            return false;
        }
        let color_depth = if requested.color_depth == ColorDepth::Any {
            ColorDepth::Bits32
        } else {
            requested.color_depth
        };

        let mut depth_bits = color_depth.0;
        let mut stencil_bits = 0;
        if !Self::choose_depth_format(&mut depth_bits, requested.stencil_bits, &mut stencil_bits) {
            return false;
        }

        let (width, height, mut anti_aliasing) =
            (requested.width, requested.height, requested.anti_aliasing);
        if !self.device.supports(anti_aliasing, width, height) {
            Log::notice(&format!(
                "Liberty.Graphics: anti-aliasing {} is not supported at {width} x {height}; it is off",
                anti_aliasing.name()
            ));
            anti_aliasing = AntiAliasing::Off;
        }
        if requested.width == 0
            || requested.height == 0
            || !self
                .device
                .create_targets(window, requested.width, requested.height, anti_aliasing)
        {
            return false;
        }

        let flip = requested.flip && !self.options.broken_flip;
        self.sync_interval = if FrameClock::fixed_frame_seconds() > 0.0 {
            0
        } else {
            requested.presentation_interval.min(1)
        };

        self.buffers = BuffersInfo {
            width: requested.width,
            height: requested.height,
            color_depth,
            depth_bits,
            stencil_bits,
            presentation_interval: requested.presentation_interval,
            buffer_count: 2,
            flip: !flip || requested.presentation_interval == 0,
            anti_aliasing,
        };
        *made = self.buffers;
        self.buffers_created = true;
        self.in_scene = false;
        let ramp = self.gamma_ramp;
        self.device.set_gamma_ramp(Some(&ramp));

        let viewport = Viewport {
            width: self.buffers.width as f32,
            height: self.buffers.height as f32,
            min_depth: 0.0,
            max_depth: 1.0,
            ..Viewport::default()
        };
        let flipped = self.is_view_flipped();
        self.state
            .reset(&self.device, viewport, flipped, self.options.last_stage);
        true
    }

    fn choose_depth_format(
        depth_bits: &mut u32,
        stencil_bits: u32,
        made_stencil_bits: &mut u32,
    ) -> bool {
        let formats: [(u32, u32); 3] = [(16, 0), (24, 8), (24, 0)];
        let mut best: i32 = -1;
        let mut best_depth: i64 = 100;
        let mut best_stencil: i64 = 100;
        for (index, format) in formats.iter().enumerate() {
            let depth_delta = *depth_bits as i64 - format.0 as i64;
            let stencil_delta = stencil_bits as i64 - format.1 as i64;
            if depth_delta < 0 || stencil_delta < 0 || (best >= 0 && stencil_delta > best_stencil) {
                continue;
            }
            if best < 0 || stencil_delta < best_stencil || depth_delta < best_depth {
                best = index as i32;
                best_depth = depth_delta;
                best_stencil = stencil_delta;
            }
        }
        *made_stencil_bits = 0;
        if best < 0 {
            return false;
        }
        *depth_bits = formats[best as usize].0;
        *made_stencil_bits = formats[best as usize].1;
        true
    }

    pub fn supports_anti_aliasing(&self, anti_aliasing: AntiAliasing) -> bool {
        self.device
            .supports(anti_aliasing, self.buffers.width, self.buffers.height)
    }

    pub fn destroy_buffers(&mut self) {
        self.device.destroy_targets();
        self.buffers_created = false;
        self.in_scene = false;
    }

    pub fn release_surface(&mut self) {
        self.destroy_buffers();
        self.device.dispose();
    }

    pub fn clear(
        &mut self,
        clear_color: bool,
        clear_depth: bool,
        rectangle: Option<PixelRectangle>,
    ) {
        if !self.buffers_created {
            return;
        }
        let viewport = self.state.viewport();
        let mut area = PixelRectangle {
            left: viewport.top_left_x as i32,
            top: viewport.top_left_y as i32,
            right: (viewport.top_left_x + viewport.width) as i32,
            bottom: (viewport.top_left_y + viewport.height) as i32,
        };
        if let Some(part) = rectangle {
            area.left = area.left.max(part.left);
            area.top = area.top.max(part.top);
            area.right = area.right.min(part.right);
            area.bottom = area.bottom.min(part.bottom);
        }
        let screen = self.state.screen_area();
        let (width, height) = (self.buffers.width as i32, self.buffers.height as i32);
        let area = PixelRectangle {
            left: (area.left + screen.x).clamp(0, width),
            top: (area.top + screen.y).clamp(0, height),
            right: (area.right + screen.x).clamp(0, width),
            bottom: (area.bottom + screen.y).clamp(0, height),
        };
        if area.right <= area.left || area.bottom <= area.top || (!clear_color && !clear_depth) {
            return;
        }

        let color = self.clear_color;
        let depth = self.options.clear_depth;
        if area.left == 0
            && area.top == 0
            && area.right == self.buffers.width as i32
            && area.bottom == self.buffers.height as i32
        {
            self.device
                .clear_whole(clear_color, clear_depth, color, depth);
        } else {
            self.device
                .clear_area(area, clear_color, clear_depth, color, depth);
            self.state.invalidate();
        }
    }

    pub fn begin_scene(&mut self) -> bool {
        if !self.buffers_created {
            return false;
        }
        self.in_scene = true;
        true
    }

    pub fn begin_world(&mut self) {
        if self.buffers_created {
            self.device.begin_world();
        }
    }

    pub fn end_world(&mut self) {
        if self.buffers_created && self.device.end_world() {
            self.device
                .clear_whole(false, true, 0, self.options.clear_depth);
        }
    }

    pub fn end_scene(&mut self) {
        if !self.buffers_created {
            return;
        }
        self.in_scene = false;
    }

    pub fn is_device_lost(&self) -> bool {
        self.device.context().is_lost()
    }

    pub fn present(&mut self) -> bool {
        if !self.buffers_created {
            return false;
        }
        self.device.end_world();
        if let Some(path) = self.capture_path.take() {
            self.save_frame(&path);
        }
        self.tracer.frame_ended();

        let result = self.device.present(self.sync_interval);
        if result == ERROR_DEVICE_REMOVED {
            Log::fatal(&format!(
                "Liberty.Graphics: the wgpu device was lost (0x{:08X})",
                result as u32
            ));
            return false;
        }
        self.state.invalidate();
        result >= 0
    }

    pub fn capture_next_frame(&mut self, path: Option<&str>) -> bool {
        if !self.buffers_created {
            return false;
        }
        let extension = Bitmaps::extension(path.unwrap_or(""));
        let Some(path) = path.filter(|_| {
            extension.eq_ignore_ascii_case(".bmp") || extension.eq_ignore_ascii_case(".tga")
        }) else {
            Log::warning(&format!(
                "couldnt find appropriate extension for {}",
                path.unwrap_or("")
            ));
            return false;
        };
        self.capture_path = Some(path.to_string());
        true
    }

    fn save_frame(&mut self, path: &str) {
        let frame = self.device.read_frame();
        let saved = frame.is_some_and(|frame| {
            Bitmaps::write(
                path,
                &frame,
                self.buffers.width as i32,
                self.buffers.height as i32,
                self.buffers.width as i32 * 4,
            )
        });
        if !saved {
            Log::warning(&format!(
                "Liberty.Graphics: the frame could not be saved as {path}"
            ));
        }
    }

    pub fn read_frame(&mut self) -> Option<Vec<u8>> {
        if !self.buffers_created {
            return None;
        }
        self.device.read_frame()
    }

    #[cfg(feature = "testing")]
    pub fn present_offscreen(&mut self, ramp: Option<&[u16]>) -> Option<Vec<u8>> {
        if !self.buffers_created {
            return None;
        }
        self.device.present_offscreen(ramp)
    }

    #[cfg(feature = "testing")]
    pub fn gamma_ramp(&self) -> [u16; 3 * 256] {
        self.gamma_ramp
    }

    pub fn set_viewport(&mut self, x: i32, y: i32, width: i32, height: i32) {
        if !self.buffers_created {
            return;
        }
        let viewport = Viewport {
            top_left_x: x as f32,
            top_left_y: y as f32,
            width: width as u32 as f32,
            height: height as u32 as f32,
            ..self.state.viewport()
        };
        self.state.set_viewport(viewport);
    }

    pub fn set_screen_area(&mut self, area: ScreenArea) {
        if self.buffers_created {
            self.state.set_screen_area(area);
        }
    }

    pub fn get_viewport(&self, x: &mut i32, y: &mut i32, width: &mut i32, height: &mut i32) {
        let viewport = self.state.viewport();
        *x = viewport.top_left_x as i32;
        *y = viewport.top_left_y as i32;
        *width = viewport.width as i32;
        *height = viewport.height as i32;
    }

    pub fn set_depth_range(&mut self, lower: f32, upper: f32) {
        if !self.buffers_created {
            return;
        }
        let viewport = Viewport {
            min_depth: lower,
            max_depth: upper,
            ..self.state.viewport()
        };
        self.state.set_viewport(viewport);
    }

    pub fn set_gamma_function(&mut self, gamma: f32, bias: f32, slope: f32, black: f32) {
        if !self.buffers_created {
            return;
        }
        let correction = 1.0 / gamma;
        for entry in 0..256 {
            let input = entry as f32 / 255.0;
            let output = (bias + (slope * input + black).powf(correction)).clamp(0.0, 1.0);
            let value = (output * 65535.0) as u16;
            for channel in 0..3 {
                self.gamma_ramp[channel * 256 + entry] = value;
            }
        }
        let ramp = self.gamma_ramp;
        self.device.set_gamma_ramp(Some(&ramp));
    }

    pub fn states(&mut self) -> &mut RenderStates {
        &mut self.state.render
    }

    pub fn stage(&mut self, stage: u32) -> &mut StageStates {
        &mut self.state.stages[stage as usize]
    }
}

impl Drop for RenderPipeline {
    fn drop(&mut self) {
        self.dispose();
    }
}
