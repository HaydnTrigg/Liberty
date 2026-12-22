use std::cell::Cell;
use std::rc::Rc;

use liberty_platform::{Log, LogSeverity, VertexFormat};

use crate::graphics_device::GraphicsDevice;
use crate::interop::{GpuContext, RecorderRef, next_resource_id};

pub(crate) struct GeometryBuffer {
    context: Rc<GpuContext>,
    recorder: RecorderRef,
    id: u64,
    buffer: wgpu::Buffer,
    size: u64,
    vertex_format: VertexFormat,
    count: u32,
    indices: Vec<u16>,
    used: Cell<u64>,
}

impl GeometryBuffer {
    pub fn vertex_format(&self) -> VertexFormat {
        self.vertex_format
    }

    pub fn count(&self) -> u32 {
        self.count
    }

    pub fn id(&self) -> u64 {
        self.id
    }

    pub fn buffer(&self) -> &wgpu::Buffer {
        &self.buffer
    }

    pub fn indices(&self) -> &[u16] {
        &self.indices
    }

    pub fn mark_used(&self, submission: u64) {
        self.used.set(submission);
    }

    pub fn create(
        device: &GraphicsDevice,
        vertex_format: VertexFormat,
        contents: &[u8],
    ) -> Option<GeometryBuffer> {
        let is_index_buffer = vertex_format == VertexFormat::None;
        let stride = if is_index_buffer {
            size_of::<u16>() as i32
        } else {
            vertex_format.size()
        };
        let length = contents.len() as u32;
        if length == 0
            || stride <= 0
            || length as u64 > device.context().device.limits().max_buffer_size
        {
            Log::warning(&format!(
                "Liberty.Graphics: a buffer of {length} bytes could not be made"
            ));
            return None;
        }
        let size = (length as u64).div_ceil(4) * 4;
        let buffer = device
            .context()
            .device
            .create_buffer(&wgpu::BufferDescriptor {
                label: Some("geometry"),
                size,
                usage: (if is_index_buffer {
                    wgpu::BufferUsages::INDEX
                } else {
                    wgpu::BufferUsages::VERTEX
                }) | wgpu::BufferUsages::COPY_DST,
                mapped_at_creation: false,
            });
        let count = length / stride as u32;
        let mut created = GeometryBuffer {
            context: device.context().clone(),
            recorder: device.recorder().clone(),
            id: next_resource_id(),
            buffer,
            size,
            vertex_format,
            count,
            indices: if is_index_buffer {
                vec![0; count as usize]
            } else {
                Vec::new()
            },
            used: Cell::new(0),
        };
        created.update(contents);
        Some(created)
    }

    pub fn update(&mut self, bytes: &[u8]) {
        if self.vertex_format == VertexFormat::None {
            let indices: Vec<u16> = bytes
                .as_chunks::<2>()
                .0
                .iter()
                .map(|pair| u16::from_le_bytes([pair[0], pair[1]]))
                .collect();
            if indices.len() > self.indices.len() {
                panic!("Destination is too short. (Parameter 'destination')");
            }
            self.indices[..indices.len()].copy_from_slice(&indices);
        }
        self.recorder.borrow_mut().prepare_write(self.used.get());
        let length = (bytes.len() as u64).min(self.size) as usize;
        if length < bytes.len() {
            Log::once(
                LogSeverity::Warning,
                "Geometry update overrun",
                "Liberty.Graphics: a buffer update is larger than its buffer",
            );
        }
        if length.is_multiple_of(4) {
            self.context
                .queue
                .write_buffer(&self.buffer, 0, &bytes[..length]);
        } else {
            let mut padded = bytes[..length].to_vec();
            padded.resize(length.div_ceil(4) * 4, 0);
            self.context.queue.write_buffer(&self.buffer, 0, &padded);
        }
    }
}
