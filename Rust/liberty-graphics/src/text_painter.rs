use std::collections::HashMap;

use egui_wgpu::{Renderer, RendererOptions, ScreenDescriptor};
use epaint::{ClippedPrimitive, ImageData, ImageDelta, Mesh, Primitive, TextureId, Vertex};

use crate::graphics_device::{COLOR_FORMAT, DEPTH_FORMAT};
use crate::interop::{GpuContext, Recorder, Viewport};

struct Atlas {
    texture: wgpu::Texture,
    view: wgpu::TextureView,
    version: u64,
}

struct PooledRenderer {
    renderer: Renderer,
    texture: TextureId,
    version: u64,
}

pub(crate) struct TextPainter {
    atlas: Option<Atlas>,
    pools: HashMap<u32, Vec<PooledRenderer>>,
    used: HashMap<u32, usize>,
    submission: u64,
}

const NEAREST: wgpu::SamplerDescriptor = wgpu::SamplerDescriptor {
    label: Some("text atlas"),
    address_mode_u: wgpu::AddressMode::ClampToEdge,
    address_mode_v: wgpu::AddressMode::ClampToEdge,
    address_mode_w: wgpu::AddressMode::ClampToEdge,
    mag_filter: wgpu::FilterMode::Nearest,
    min_filter: wgpu::FilterMode::Nearest,
    mipmap_filter: wgpu::MipmapFilterMode::Nearest,
    lod_min_clamp: 0.0,
    lod_max_clamp: 32.0,
    compare: None,
    anisotropy_clamp: 1,
    border_color: None,
};

impl TextPainter {
    pub fn new() -> Self {
        Self {
            atlas: None,
            pools: HashMap::new(),
            used: HashMap::new(),
            submission: u64::MAX,
        }
    }

    pub fn atlas_size(&self) -> Option<[u32; 2]> {
        self.atlas
            .as_ref()
            .map(|atlas| [atlas.texture.width(), atlas.texture.height()])
    }

    pub fn update_atlas(&mut self, context: &GpuContext, delta: &ImageDelta) {
        let ImageData::Color(image) = &delta.image;
        let [width, height] = image.resolution().map(|size| size as u32);
        if delta.pos.is_none() {
            let version = self.atlas.as_ref().map_or(0, |atlas| atlas.version + 1);
            let texture = context.device.create_texture(&wgpu::TextureDescriptor {
                label: Some("text atlas"),
                size: wgpu::Extent3d {
                    width,
                    height,
                    depth_or_array_layers: 1,
                },
                mip_level_count: 1,
                sample_count: 1,
                dimension: wgpu::TextureDimension::D2,
                format: wgpu::TextureFormat::Rgba8Unorm,
                usage: wgpu::TextureUsages::TEXTURE_BINDING | wgpu::TextureUsages::COPY_DST,
                view_formats: &[],
            });
            let view = texture.create_view(&wgpu::TextureViewDescriptor::default());
            self.atlas = Some(Atlas {
                texture,
                view,
                version,
            });
        }
        let Some(atlas) = &self.atlas else {
            return;
        };
        let [x, y] = delta
            .pos
            .unwrap_or_default()
            .map(|position| position as u32);
        if x + width > atlas.texture.width() || y + height > atlas.texture.height() {
            return;
        }
        context.queue.write_texture(
            wgpu::TexelCopyTextureInfo {
                texture: &atlas.texture,
                mip_level: 0,
                origin: wgpu::Origin3d { x, y, z: 0 },
                aspect: wgpu::TextureAspect::All,
            },
            bytemuck::cast_slice(image.pixels()),
            wgpu::TexelCopyBufferLayout {
                offset: 0,
                bytes_per_row: Some(width * 4),
                rows_per_image: Some(height),
            },
            wgpu::Extent3d {
                width,
                height,
                depth_or_array_layers: 1,
            },
        );
    }

    pub fn draw(
        &mut self,
        context: &GpuContext,
        recorder: &mut Recorder,
        mesh: &Mesh,
        viewport: Viewport,
        target: Viewport,
    ) {
        let Some(atlas) = &self.atlas else {
            return;
        };
        if mesh.indices.is_empty() {
            return;
        }
        if self.submission != recorder.submission() {
            self.submission = recorder.submission();
            self.used.clear();
        }
        let device = &context.device;
        let samples = recorder.samples();
        let used = self.used.entry(samples).or_default();
        let pool = self.pools.entry(samples).or_default();
        if pool.len() == *used {
            let mut renderer = Renderer::new(
                device,
                COLOR_FORMAT,
                RendererOptions {
                    msaa_samples: samples,
                    depth_stencil_format: Some(DEPTH_FORMAT),
                    dithering: false,
                    predictable_texture_filtering: true,
                },
            );
            let texture =
                renderer.register_native_texture_with_sampler_options(device, &atlas.view, NEAREST);
            pool.push(PooledRenderer {
                renderer,
                texture,
                version: atlas.version,
            });
        }
        let pooled = &mut pool[*used];
        *used += 1;
        if pooled.version != atlas.version {
            pooled
                .renderer
                .update_egui_texture_from_wgpu_texture_with_sampler_options(
                    device,
                    &atlas.view,
                    NEAREST,
                    pooled.texture,
                );
            pooled.version = atlas.version;
        }

        let size = [atlas.texture.width() as f32, atlas.texture.height() as f32];
        let offset = epaint::vec2(
            target.top_left_x - viewport.top_left_x,
            target.top_left_y - viewport.top_left_y,
        );
        let placed = Mesh {
            indices: mesh.indices.clone(),
            vertices: mesh
                .vertices
                .iter()
                .map(|vertex| Vertex {
                    pos: vertex.pos + offset,
                    uv: epaint::pos2(vertex.uv.x / size[0], vertex.uv.y / size[1]),
                    color: vertex.color,
                })
                .collect(),
            texture_id: pooled.texture,
        };
        let jobs = [ClippedPrimitive {
            clip_rect: epaint::Rect::from_min_size(
                epaint::pos2(target.top_left_x, target.top_left_y),
                epaint::vec2(target.width, target.height),
            ),
            primitive: Primitive::Mesh(placed),
        }];
        let screen = ScreenDescriptor {
            size_in_pixels: recorder.target_size(),
            pixels_per_point: recorder.scale(),
        };
        let mut encoder = device.create_command_encoder(&wgpu::CommandEncoderDescriptor {
            label: Some("text"),
        });
        pooled
            .renderer
            .update_buffers(device, &context.queue, &mut encoder, &jobs, &screen);
        recorder.draw_external(|pass| pooled.renderer.render(pass, &jobs, &screen));
    }
}
