use std::collections::HashMap;

use epaint::{ImageData, ImageDelta, Mesh, Vertex};

use crate::graphics_device::{COLOR_FORMAT, DEPTH_FORMAT};
use crate::interop::{GpuContext, Recorder, Viewport};
use crate::shaders::ShaderCode;

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug)]
pub enum TextBlend {
    Tile,
    Rich,
}

struct Atlas {
    texture: wgpu::Texture,
    group: wgpu::BindGroup,
}

pub(crate) struct TextPainter {
    module: wgpu::ShaderModule,
    group_layout: wgpu::BindGroupLayout,
    layout: wgpu::PipelineLayout,
    atlas: Option<Atlas>,
    pipelines: HashMap<(TextBlend, u32), wgpu::RenderPipeline>,
}

impl TextPainter {
    pub fn new(context: &GpuContext) -> Self {
        let device = &context.device;
        let module = device.create_shader_module(wgpu::ShaderModuleDescriptor {
            label: Some("Text"),
            source: wgpu::ShaderSource::Wgsl(ShaderCode::load("Text").into()),
        });
        let group_layout = device.create_bind_group_layout(&wgpu::BindGroupLayoutDescriptor {
            label: Some("text atlas"),
            entries: &[wgpu::BindGroupLayoutEntry {
                binding: 0,
                visibility: wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Texture {
                    sample_type: wgpu::TextureSampleType::Float { filterable: false },
                    view_dimension: wgpu::TextureViewDimension::D2,
                    multisampled: false,
                },
                count: None,
            }],
        });
        let layout = device.create_pipeline_layout(&wgpu::PipelineLayoutDescriptor {
            label: Some("text"),
            bind_group_layouts: &[Some(&group_layout)],
            immediate_size: 0,
        });
        Self {
            module,
            group_layout,
            layout,
            atlas: None,
            pipelines: HashMap::new(),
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
            self.atlas = Some(self.create_atlas(context, width, height));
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

    fn create_atlas(&self, context: &GpuContext, width: u32, height: u32) -> Atlas {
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
            texture_binding_view_dimension: Some(wgpu::TextureViewDimension::D2),
        });
        let view = texture.create_view(&wgpu::TextureViewDescriptor::default());
        let group = context
            .device
            .create_bind_group(&wgpu::BindGroupDescriptor {
                label: Some("text atlas"),
                layout: &self.group_layout,
                entries: &[wgpu::BindGroupEntry {
                    binding: 0,
                    resource: wgpu::BindingResource::TextureView(&view),
                }],
            });
        Atlas { texture, group }
    }

    fn prepare_pipeline(&mut self, context: &GpuContext, blend: TextBlend, samples: u32) {
        let module = &self.module;
        let layout = &self.layout;
        self.pipelines.entry((blend, samples)).or_insert_with(|| {
            let alpha = wgpu::BlendComponent {
                src_factor: wgpu::BlendFactor::SrcAlpha,
                dst_factor: wgpu::BlendFactor::OneMinusSrcAlpha,
                operation: wgpu::BlendOperation::Add,
            };
            context
                .device
                .create_render_pipeline(&wgpu::RenderPipelineDescriptor {
                    label: Some("text"),
                    layout: Some(layout),
                    vertex: wgpu::VertexState {
                        module,
                        entry_point: Some("text_vertex_main"),
                        compilation_options: Default::default(),
                        buffers: &[Some(wgpu::VertexBufferLayout {
                            array_stride: size_of::<Vertex>() as u64,
                            step_mode: wgpu::VertexStepMode::Vertex,
                            attributes: &wgpu::vertex_attr_array![
                                0 => Float32x2,
                                1 => Float32x2,
                                2 => Unorm8x4
                            ],
                        })],
                    },
                    fragment: Some(wgpu::FragmentState {
                        module,
                        entry_point: Some("text_pixel_main"),
                        compilation_options: wgpu::PipelineCompilationOptions {
                            constants: &[("tile", f64::from(u8::from(blend == TextBlend::Tile)))],
                            ..Default::default()
                        },
                        targets: &[Some(wgpu::ColorTargetState {
                            format: COLOR_FORMAT,
                            blend: Some(wgpu::BlendState {
                                color: alpha,
                                alpha,
                            }),
                            write_mask: wgpu::ColorWrites::ALL,
                        })],
                    }),
                    primitive: wgpu::PrimitiveState {
                        cull_mode: None,
                        ..Default::default()
                    },
                    depth_stencil: Some(wgpu::DepthStencilState {
                        format: DEPTH_FORMAT,
                        depth_write_enabled: Some(false),
                        depth_compare: Some(wgpu::CompareFunction::Always),
                        stencil: wgpu::StencilState::default(),
                        bias: wgpu::DepthBiasState::default(),
                    }),
                    multisample: wgpu::MultisampleState {
                        count: samples,
                        ..Default::default()
                    },
                    multiview_mask: None,
                    cache: None,
                })
        });
    }

    pub fn draw(
        &mut self,
        context: &GpuContext,
        recorder: &mut Recorder,
        mesh: &Mesh,
        blend: TextBlend,
        viewport: Viewport,
        target: Viewport,
    ) {
        if mesh.indices.is_empty() || self.atlas.is_none() {
            return;
        }
        let scale = [2.0 / viewport.width, -2.0 / viewport.height];
        let vertices: Vec<Vertex> = mesh
            .vertices
            .iter()
            .map(|vertex| Vertex {
                pos: epaint::pos2(
                    (vertex.pos.x - viewport.top_left_x) * scale[0] - 1.0,
                    (vertex.pos.y - viewport.top_left_y) * scale[1] + 1.0,
                ),
                ..*vertex
            })
            .collect();
        let device = &context.device;
        let vertices = recorder.vertex_ring.upload(
            device,
            bytemuck::cast_slice(&vertices),
            size_of::<Vertex>() as u64,
        );
        let indices = recorder
            .index_ring
            .upload(device, bytemuck::cast_slice(&mesh.indices), 4);
        let samples = recorder.samples();
        self.prepare_pipeline(context, blend, samples);
        let atlas = self.atlas.as_ref().expect("the atlas is made");
        recorder.draw_text(
            &self.pipelines[&(blend, samples)],
            &atlas.group,
            (&vertices.1, vertices.2),
            (&indices.1, indices.2),
            mesh.indices.len() as u32,
            &target,
        );
    }
}
