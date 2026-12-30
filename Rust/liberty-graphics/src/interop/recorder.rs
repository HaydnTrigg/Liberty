use std::cell::{Cell, RefCell};
use std::rc::Rc;
use std::sync::Arc;
use std::sync::atomic::{AtomicBool, Ordering};

use crate::interop::Viewport;

thread_local! {
    static NEXT_RESOURCE_ID: Cell<u64> = const { Cell::new(1) };
}

pub(crate) fn next_resource_id() -> u64 {
    NEXT_RESOURCE_ID.with(|next| {
        let id = next.get();
        next.set(id + 1);
        id
    })
}

pub(crate) struct GpuContext {
    pub instance: wgpu::Instance,
    pub adapter: wgpu::Adapter,
    pub device: wgpu::Device,
    pub queue: wgpu::Queue,
    pub compressed_blocks: bool,
    pub polygon_lines: bool,
    pub border_address: bool,
    pub lost: Arc<AtomicBool>,
}

impl GpuContext {
    pub fn is_lost(&self) -> bool {
        self.lost.load(Ordering::Relaxed)
    }
}

pub(crate) type RecorderRef = Rc<RefCell<Recorder>>;

pub(crate) struct RingChunk {
    pub id: u64,
    pub buffer: wgpu::Buffer,
    size: u64,
    data: Vec<u8>,
    used: u64,
}

pub(crate) struct UploadRing {
    initial_size: u64,
    usage: wgpu::BufferUsages,
    label: &'static str,
    current: Option<RingChunk>,
    retired: Vec<RingChunk>,
}

impl UploadRing {
    pub fn new(initial_size: u64, usage: wgpu::BufferUsages, label: &'static str) -> Self {
        Self {
            initial_size,
            usage,
            label,
            current: None,
            retired: Vec::new(),
        }
    }

    pub fn upload(
        &mut self,
        device: &wgpu::Device,
        values: &[u8],
        alignment: u64,
    ) -> (u64, wgpu::Buffer, u64) {
        let length = values.len() as u64;
        let alignment = alignment.max(1);
        let mut start = self
            .current
            .as_ref()
            .map_or(0, |chunk| chunk.used.div_ceil(alignment) * alignment);
        let fits = self
            .current
            .as_ref()
            .is_some_and(|chunk| start + length <= chunk.size);
        if !fits {
            if let Some(chunk) = self.current.take()
                && chunk.used > 0
            {
                self.retired.push(chunk);
            }
            let size = self
                .initial_size
                .max(length.next_power_of_two())
                .div_ceil(4)
                * 4;
            let buffer = device.create_buffer(&wgpu::BufferDescriptor {
                label: Some(self.label),
                size,
                usage: self.usage | wgpu::BufferUsages::COPY_DST,
                mapped_at_creation: false,
            });
            self.current = Some(RingChunk {
                id: next_resource_id(),
                buffer,
                size,
                data: vec![0; size as usize],
                used: 0,
            });
            start = 0;
        }
        let chunk = self.current.as_mut().expect("the ring has a chunk");
        chunk.data[start as usize..(start + length) as usize].copy_from_slice(values);
        chunk.used = start + length;
        (chunk.id, chunk.buffer.clone(), start)
    }

    fn submit(&mut self, queue: &wgpu::Queue) {
        for chunk in self.retired.drain(..) {
            let length = (chunk.used.div_ceil(4) * 4).min(chunk.size) as usize;
            queue.write_buffer(&chunk.buffer, 0, &chunk.data[..length]);
        }
        if let Some(chunk) = self.current.as_mut()
            && chunk.used > 0
        {
            let length = (chunk.used.div_ceil(4) * 4).min(chunk.size) as usize;
            queue.write_buffer(&chunk.buffer, 0, &chunk.data[..length]);
            chunk.used = 0;
        }
    }
}

pub(crate) struct DrawBindings<'a> {
    pub pipeline: (u64, &'a wgpu::RenderPipeline),
    pub constants: (u64, &'a wgpu::BindGroup),
    pub constant_offsets: [u32; 4],
    pub textures: (u64, &'a wgpu::BindGroup),
    pub vertices: (u64, &'a wgpu::Buffer, u64),
    /** Vertex defaults and an identity instance, for draws without instances. */
    pub defaults: (u64, &'a wgpu::Buffer, u64),
    pub indices: Option<(u64, &'a wgpu::Buffer, u64)>,
    pub viewport: Viewport,
    pub stencil_reference: u32,
}

#[derive(Clone, Copy)]
pub(crate) enum DrawCall<'a> {
    Vertices {
        count: u32,
    },
    Indexed {
        count: u32,
        first: u32,
        base_vertex: i32,
    },
    Instanced {
        count: u32,
        first: u32,
        base_vertex: i32,
        instances: (u64, &'a wgpu::Buffer, u64),
        instance_count: u32,
    },
}

#[derive(Default)]
struct PassBindings {
    pipeline: Option<u64>,
    constants: Option<(u64, [u32; 4])>,
    textures: Option<u64>,
    vertices: Option<(u64, u64)>,
    defaults: Option<(u64, u64)>,
    indices: Option<(u64, u64)>,
    viewport: Option<[u32; 6]>,
    stencil: Option<u32>,
    screen_pipeline: Option<u64>,
}

pub(crate) struct Recorder {
    pub context: Rc<GpuContext>,
    encoder: Option<wgpu::CommandEncoder>,
    pass: Option<wgpu::RenderPass<'static>>,
    color: Option<wgpu::TextureView>,
    depth: Option<wgpu::TextureView>,
    samples: u32,
    scale: f32,
    target_size: [u32; 2],
    submission: u64,
    recorded: bool,
    bound: PassBindings,
    pub vertex_ring: UploadRing,
    pub index_ring: UploadRing,
    pub constant_rings: [UploadRing; 4],
}

impl Recorder {
    pub fn new(
        context: Rc<GpuContext>,
        vertex_ring_size: u64,
        index_ring_size: u64,
        constant_ring_size: u64,
    ) -> Self {
        let constants = || {
            UploadRing::new(
                constant_ring_size,
                wgpu::BufferUsages::UNIFORM,
                "fixed function constants",
            )
        };
        Self {
            context,
            encoder: None,
            pass: None,
            color: None,
            depth: None,
            samples: 1,
            scale: 1.0,
            target_size: [0, 0],
            submission: 1,
            recorded: false,
            bound: PassBindings::default(),
            vertex_ring: UploadRing::new(
                vertex_ring_size,
                wgpu::BufferUsages::VERTEX,
                "upload ring",
            ),
            index_ring: UploadRing::new(index_ring_size, wgpu::BufferUsages::INDEX, "upload ring"),
            constant_rings: [constants(), constants(), constants(), constants()],
        }
    }

    pub fn submission(&self) -> u64 {
        self.submission
    }

    pub fn samples(&self) -> u32 {
        self.samples
    }

    pub fn scale(&self) -> f32 {
        self.scale
    }

    pub fn target_size(&self) -> [u32; 2] {
        self.target_size
    }

    pub fn set_targets(
        &mut self,
        color: Option<wgpu::TextureView>,
        depth: Option<wgpu::TextureView>,
        samples: u32,
        scale: u32,
        target_size: [u32; 2],
    ) {
        self.end_pass();
        self.color = color;
        self.depth = depth;
        self.samples = samples;
        self.scale = scale as f32;
        self.target_size = target_size;
    }

    pub fn end_pass(&mut self) {
        self.pass = None;
    }

    fn encoder(&mut self) -> &mut wgpu::CommandEncoder {
        let device = &self.context.device;
        self.encoder.get_or_insert_with(|| {
            device.create_command_encoder(&wgpu::CommandEncoderDescriptor {
                label: Some("Liberty.Graphics"),
            })
        })
    }

    fn begin_pass(&mut self, color: wgpu::LoadOp<wgpu::Color>, depth: wgpu::LoadOp<f32>) -> bool {
        self.end_pass();
        let (Some(color_view), Some(depth_view)) = (self.color.clone(), self.depth.clone()) else {
            return false;
        };
        let encoder = self.encoder();
        let pass = encoder.begin_render_pass(&wgpu::RenderPassDescriptor {
            label: Some("fixed function"),
            color_attachments: &[Some(wgpu::RenderPassColorAttachment {
                view: &color_view,
                depth_slice: None,
                resolve_target: None,
                ops: wgpu::Operations {
                    load: color,
                    store: wgpu::StoreOp::Store,
                },
            })],
            depth_stencil_attachment: Some(wgpu::RenderPassDepthStencilAttachment {
                view: &depth_view,
                depth_ops: Some(wgpu::Operations {
                    load: depth,
                    store: wgpu::StoreOp::Store,
                }),
                stencil_ops: Some(wgpu::Operations {
                    load: wgpu::LoadOp::Load,
                    store: wgpu::StoreOp::Store,
                }),
            }),
            ..Default::default()
        });
        self.pass = Some(pass.forget_lifetime());
        self.bound = PassBindings::default();
        self.recorded = true;
        true
    }

    fn pass(&mut self) -> Option<&mut wgpu::RenderPass<'static>> {
        if self.pass.is_none() && !self.begin_pass(wgpu::LoadOp::Load, wgpu::LoadOp::Load) {
            return None;
        }
        self.pass.as_mut()
    }

    pub fn clear_whole(&mut self, color: Option<wgpu::Color>, depth: Option<f32>) {
        let color_load = color.map_or(wgpu::LoadOp::Load, wgpu::LoadOp::Clear);
        let depth_load = depth.map_or(wgpu::LoadOp::Load, wgpu::LoadOp::Clear);
        self.begin_pass(color_load, depth_load);
    }

    fn viewport_key(viewport: &Viewport) -> [u32; 6] {
        [
            viewport.top_left_x.to_bits(),
            viewport.top_left_y.to_bits(),
            viewport.width.to_bits(),
            viewport.height.to_bits(),
            viewport.min_depth.to_bits(),
            viewport.max_depth.to_bits(),
        ]
    }

    fn set_viewport(
        pass: &mut wgpu::RenderPass<'static>,
        viewport: &Viewport,
        limit: f32,
        scale: f32,
    ) {
        let range = limit * 2.0;
        let width = (viewport.width * scale).clamp(0.0, limit);
        let height = (viewport.height * scale).clamp(0.0, limit);
        let x = (viewport.top_left_x * scale).clamp(-range, range - 1.0 - width);
        let y = (viewport.top_left_y * scale).clamp(-range, range - 1.0 - height);
        let min_depth = viewport.min_depth.clamp(0.0, 1.0);
        let max_depth = viewport.max_depth.clamp(0.0, 1.0).max(min_depth);
        pass.set_viewport(x, y, width, height, min_depth, max_depth);
    }

    pub fn draw(&mut self, bindings: &DrawBindings<'_>, call: DrawCall<'_>) {
        let limit = self.context.device.limits().max_texture_dimension_2d as f32;
        if self.pass().is_none() {
            return;
        }
        let mut bound = std::mem::take(&mut self.bound);
        let scale = self.scale;
        let pass = self.pass.as_mut().expect("the pass is open");
        if bound.pipeline != Some(bindings.pipeline.0) {
            pass.set_pipeline(bindings.pipeline.1);
            bound.pipeline = Some(bindings.pipeline.0);
            bound.screen_pipeline = None;
        }
        if bound.constants != Some((bindings.constants.0, bindings.constant_offsets)) {
            pass.set_bind_group(0, bindings.constants.1, &bindings.constant_offsets);
            bound.constants = Some((bindings.constants.0, bindings.constant_offsets));
        }
        if bound.textures != Some(bindings.textures.0) {
            pass.set_bind_group(1, bindings.textures.1, &[]);
            bound.textures = Some(bindings.textures.0);
        }
        if bound.vertices != Some((bindings.vertices.0, bindings.vertices.2)) {
            pass.set_vertex_buffer(0, bindings.vertices.1.slice(bindings.vertices.2..));
            bound.vertices = Some((bindings.vertices.0, bindings.vertices.2));
        }
        let (id, buffer, offset) = match call {
            DrawCall::Instanced { instances, .. } => instances,
            _ => bindings.defaults,
        };
        if bound.defaults != Some((id, offset)) {
            pass.set_vertex_buffer(1, buffer.slice(offset..));
            bound.defaults = Some((id, offset));
        }
        if let Some((id, buffer, offset)) = bindings.indices
            && bound.indices != Some((id, offset))
        {
            pass.set_index_buffer(buffer.slice(offset..), wgpu::IndexFormat::Uint16);
            bound.indices = Some((id, offset));
        }
        let viewport = Self::viewport_key(&bindings.viewport);
        if bound.viewport != Some(viewport) {
            Self::set_viewport(pass, &bindings.viewport, limit, scale);
            bound.viewport = Some(viewport);
        }
        if bound.stencil != Some(bindings.stencil_reference) {
            pass.set_stencil_reference(bindings.stencil_reference);
            bound.stencil = Some(bindings.stencil_reference);
        }
        match call {
            DrawCall::Vertices { count } => pass.draw(0..count, 0..1),
            DrawCall::Indexed {
                count,
                first,
                base_vertex,
            } => pass.draw_indexed(first..first + count, base_vertex, 0..1),
            DrawCall::Instanced {
                count,
                first,
                base_vertex,
                instance_count,
                ..
            } => pass.draw_indexed(first..first + count, base_vertex, 0..instance_count),
        }
        self.bound = bound;
    }

    pub fn draw_screen(
        &mut self,
        pipeline: (u64, &wgpu::RenderPipeline),
        bind_group: &wgpu::BindGroup,
        viewport: &Viewport,
    ) {
        let limit = self.context.device.limits().max_texture_dimension_2d as f32;
        if self.pass().is_none() {
            return;
        }
        let scale = self.scale;
        let pass = self.pass.as_mut().expect("the pass is open");
        pass.set_pipeline(pipeline.1);
        pass.set_bind_group(0, bind_group, &[]);
        Self::set_viewport(pass, viewport, limit, scale);
        pass.draw(0..3, 0..1);
        self.bound = PassBindings {
            screen_pipeline: Some(pipeline.0),
            ..PassBindings::default()
        };
    }

    pub fn draw_external(&mut self, draw: impl FnOnce(&mut wgpu::RenderPass<'static>)) {
        let Some(pass) = self.pass() else {
            return;
        };
        draw(pass);
        self.bound = PassBindings::default();
    }

    pub fn present(
        &mut self,
        target: &wgpu::TextureView,
        pipeline: &wgpu::RenderPipeline,
        bind_group: &wgpu::BindGroup,
        viewport: &Viewport,
    ) {
        self.end_pass();
        let limit = self.context.device.limits().max_texture_dimension_2d as f32;
        let encoder = self.encoder();
        {
            let mut pass = encoder
                .begin_render_pass(&wgpu::RenderPassDescriptor {
                    label: Some("present"),
                    color_attachments: &[Some(wgpu::RenderPassColorAttachment {
                        view: target,
                        depth_slice: None,
                        resolve_target: None,
                        ops: wgpu::Operations {
                            load: wgpu::LoadOp::Clear(wgpu::Color {
                                r: 0.0,
                                g: 0.0,
                                b: 0.0,
                                a: 1.0,
                            }),
                            store: wgpu::StoreOp::Store,
                        },
                    })],
                    ..Default::default()
                })
                .forget_lifetime();
            Self::set_viewport(&mut pass, viewport, limit, 1.0);
            pass.set_pipeline(pipeline);
            pass.set_bind_group(0, bind_group, &[]);
            pass.draw(0..3, 0..1);
        }
        self.recorded = true;
    }

    pub fn resolve(&mut self, source: &wgpu::TextureView, target: &wgpu::TextureView) {
        self.end_pass();
        self.encoder()
            .begin_render_pass(&wgpu::RenderPassDescriptor {
                label: Some("resolve"),
                color_attachments: &[Some(wgpu::RenderPassColorAttachment {
                    view: source,
                    depth_slice: None,
                    resolve_target: Some(target),
                    ops: wgpu::Operations {
                        load: wgpu::LoadOp::Load,
                        store: wgpu::StoreOp::Store,
                    },
                })],
                ..Default::default()
            });
        self.recorded = true;
    }

    pub fn submit(&mut self) {
        self.end_pass();
        let queue = self.context.queue.clone();
        self.vertex_ring.submit(&queue);
        self.index_ring.submit(&queue);
        for ring in self.constant_rings.iter_mut() {
            ring.submit(&queue);
        }
        if let Some(encoder) = self.encoder.take() {
            queue.submit([encoder.finish()]);
        }
        self.submission += 1;
        self.recorded = false;
    }

    pub fn prepare_write(&mut self, used_in: u64) {
        if used_in == self.submission && self.recorded {
            self.submit();
        }
    }

    pub fn prepare_any_write(&mut self) {
        let submission = self.submission;
        self.prepare_write(submission);
    }

    pub fn read_texture(
        &mut self,
        texture: &wgpu::Texture,
        width: u32,
        height: u32,
    ) -> Option<Vec<u8>> {
        self.end_pass();
        let row_bytes = width * 4;
        let padded = row_bytes.div_ceil(wgpu::COPY_BYTES_PER_ROW_ALIGNMENT)
            * wgpu::COPY_BYTES_PER_ROW_ALIGNMENT;
        let buffer = self.context.device.create_buffer(&wgpu::BufferDescriptor {
            label: Some("read back"),
            size: padded as u64 * height as u64,
            usage: wgpu::BufferUsages::MAP_READ | wgpu::BufferUsages::COPY_DST,
            mapped_at_creation: false,
        });
        self.encoder().copy_texture_to_buffer(
            wgpu::TexelCopyTextureInfo {
                texture,
                mip_level: 0,
                origin: wgpu::Origin3d::ZERO,
                aspect: wgpu::TextureAspect::All,
            },
            wgpu::TexelCopyBufferInfo {
                buffer: &buffer,
                layout: wgpu::TexelCopyBufferLayout {
                    offset: 0,
                    bytes_per_row: Some(padded),
                    rows_per_image: Some(height),
                },
            },
            wgpu::Extent3d {
                width,
                height,
                depth_or_array_layers: 1,
            },
        );
        self.recorded = true;
        self.submit();
        Self::map_read(&self.context.device, &buffer, row_bytes, padded, height)
    }

    #[cfg(not(target_arch = "wasm32"))]
    fn map_read(
        device: &wgpu::Device,
        buffer: &wgpu::Buffer,
        row_bytes: u32,
        padded: u32,
        height: u32,
    ) -> Option<Vec<u8>> {
        let mapped = Arc::new(AtomicBool::new(false));
        let done = mapped.clone();
        buffer
            .slice(..)
            .map_async(wgpu::MapMode::Read, move |result| {
                done.store(result.is_ok(), Ordering::Release)
            });
        if device.poll(wgpu::PollType::wait_indefinitely()).is_err()
            || !mapped.load(Ordering::Acquire)
        {
            return None;
        }
        let view = buffer.slice(..).get_mapped_range().ok()?;
        let mut pixels = vec![0u8; (row_bytes * height) as usize];
        for row in 0..height as usize {
            let from = row * padded as usize;
            pixels[row * row_bytes as usize..(row + 1) * row_bytes as usize]
                .copy_from_slice(&view[from..from + row_bytes as usize]);
        }
        drop(view);
        buffer.unmap();
        Some(pixels)
    }

    #[cfg(target_arch = "wasm32")]
    fn map_read(
        _device: &wgpu::Device,
        _buffer: &wgpu::Buffer,
        _row_bytes: u32,
        _padded: u32,
        _height: u32,
    ) -> Option<Vec<u8>> {
        None
    }
}
