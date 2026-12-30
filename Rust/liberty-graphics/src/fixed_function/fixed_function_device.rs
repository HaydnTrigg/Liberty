use std::cell::Cell;
use std::collections::HashMap;
use std::num::NonZeroU64;
use std::rc::Rc;

use bytemuck::Pod;
use liberty_platform::{Log, LogSeverity, VertexFormat};

use crate::fixed_function::{
    BlendKey, DepthStencilKey, DrawConstants, FixedFunctionConstants, LightingConstants,
    PixelConstants, RasterizerKey, SamplerKey, TransformConstants,
};
use crate::graphics_device::GraphicsDevice;
use crate::instance::InstanceData;
use crate::interop::{DrawBindings, DrawCall, GpuContext, RecorderRef, Viewport, next_resource_id};
use crate::shaders::ShaderCode;
use crate::{
    BlendFactor, BlendOperation, CompareFunction, CullMode, FillMode, Instance, StencilOperation,
    TextureAddress, TextureFilter,
};

const CONSTANT_SIZES: [u64; 4] = [
    size_of::<TransformConstants>() as u64,
    size_of::<LightingConstants>() as u64,
    size_of::<PixelConstants>() as u64,
    size_of::<DrawConstants>() as u64,
];

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug)]
pub(crate) struct PipelineKey {
    pub blend: BlendKey,
    pub depth_stencil: DepthStencilKey,
    pub rasterizer: RasterizerKey,
    pub vertex_format: VertexFormat,
    pub topology: wgpu::PrimitiveTopology,
    pub color_format: wgpu::TextureFormat,
    pub depth_format: wgpu::TextureFormat,
    pub samples: u32,
}

#[derive(Clone, Copy, Debug, Default)]
pub(crate) struct OutputStates {
    pub blend: BlendKey,
    pub depth_stencil: DepthStencilKey,
    pub rasterizer: RasterizerKey,
    pub stencil_reference: u32,
    pub viewport: Viewport,
}

#[derive(Clone)]
pub(crate) struct BoundTexture {
    pub id: u64,
    pub view: wgpu::TextureView,
    pub cube: bool,
    pub used: Rc<Cell<u64>>,
}

pub(crate) struct VertexLayout {
    stride: u64,
    vertex: Vec<wgpu::VertexAttribute>,
    defaults: Vec<wgpu::VertexAttribute>,
}

#[derive(Clone, Copy)]
struct BlendDescription {
    blend: Option<wgpu::BlendState>,
    write_mask: wgpu::ColorWrites,
}

#[derive(Clone, Copy)]
struct RasterizerDescription {
    polygon_mode: wgpu::PolygonMode,
    cull_mode: Option<wgpu::Face>,
    depth_bias: i32,
}

#[derive(Clone, Copy)]
struct WrittenConstants {
    submission: u64,
    chunk: u64,
    offset: u64,
}

pub(crate) type TextureGroupKey = (
    [(u64, bool); FixedFunctionConstants::STAGES],
    [u64; FixedFunctionConstants::STAGES],
);

pub(crate) struct FixedFunctionDevice {
    context: Rc<GpuContext>,
    recorder: RecorderRef,
    module: wgpu::ShaderModule,
    constants_layout: wgpu::BindGroupLayout,
    textures_layout: wgpu::BindGroupLayout,
    pipeline_layout: wgpu::PipelineLayout,
    defaults: (u64, wgpu::Buffer),
    dummy_plane: wgpu::TextureView,
    dummy_cube: wgpu::TextureView,
    color_format: wgpu::TextureFormat,
    depth_format: wgpu::TextureFormat,
    constant_alignment: u64,
    constant_data: [Vec<u8>; 4],
    constant_buffers: [Option<wgpu::Buffer>; 4],
    written: [Option<WrittenConstants>; 4],
    constant_group: Option<([u64; 4], u64, wgpu::BindGroup)>,
    layouts: HashMap<VertexFormat, VertexLayout>,
    blend_states: HashMap<BlendKey, BlendDescription>,
    depth_stencil_states: HashMap<DepthStencilKey, wgpu::DepthStencilState>,
    rasterizer_states: HashMap<RasterizerKey, RasterizerDescription>,
    samplers: HashMap<SamplerKey, (u64, wgpu::Sampler)>,
    pipelines: HashMap<PipelineKey, (u64, wgpu::RenderPipeline)>,
    texture_groups: HashMap<TextureGroupKey, (u64, wgpu::BindGroup)>,
}

impl FixedFunctionDevice {
    pub fn new(device: &GraphicsDevice) -> Self {
        let context = device.context().clone();
        let gpu = &context.device;
        let module = gpu.create_shader_module(wgpu::ShaderModuleDescriptor {
            label: Some("FixedFunction"),
            source: wgpu::ShaderSource::Wgsl(ShaderCode::load("FixedFunction").into()),
        });

        let constant_entries: Vec<wgpu::BindGroupLayoutEntry> = (0..4)
            .map(|slot| wgpu::BindGroupLayoutEntry {
                binding: slot as u32,
                visibility: wgpu::ShaderStages::VERTEX | wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Buffer {
                    ty: wgpu::BufferBindingType::Uniform,
                    has_dynamic_offset: true,
                    min_binding_size: NonZeroU64::new(CONSTANT_SIZES[slot]),
                },
                count: None,
            })
            .collect();
        let constants_layout = gpu.create_bind_group_layout(&wgpu::BindGroupLayoutDescriptor {
            label: Some("fixed function constants"),
            entries: &constant_entries,
        });

        let mut texture_entries = Vec::new();
        for stage in 0..FixedFunctionConstants::STAGES as u32 {
            texture_entries.push(wgpu::BindGroupLayoutEntry {
                binding: stage,
                visibility: wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Texture {
                    sample_type: wgpu::TextureSampleType::Float { filterable: true },
                    view_dimension: wgpu::TextureViewDimension::D2,
                    multisampled: false,
                },
                count: None,
            });
        }
        for stage in 0..FixedFunctionConstants::STAGES as u32 {
            texture_entries.push(wgpu::BindGroupLayoutEntry {
                binding: stage + 8,
                visibility: wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Texture {
                    sample_type: wgpu::TextureSampleType::Float { filterable: true },
                    view_dimension: wgpu::TextureViewDimension::Cube,
                    multisampled: false,
                },
                count: None,
            });
        }
        for stage in 0..FixedFunctionConstants::STAGES as u32 {
            texture_entries.push(wgpu::BindGroupLayoutEntry {
                binding: stage + 16,
                visibility: wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Sampler(wgpu::SamplerBindingType::Filtering),
                count: None,
            });
        }
        let textures_layout = gpu.create_bind_group_layout(&wgpu::BindGroupLayoutDescriptor {
            label: Some("fixed function textures"),
            entries: &texture_entries,
        });
        let pipeline_layout = gpu.create_pipeline_layout(&wgpu::PipelineLayoutDescriptor {
            label: Some("fixed function"),
            bind_group_layouts: &[Some(&constants_layout), Some(&textures_layout)],
            immediate_size: 0,
        });

        let defaults = gpu.create_buffer(&wgpu::BufferDescriptor {
            label: Some("vertex defaults"),
            size: InstanceData::SIZE,
            usage: wgpu::BufferUsages::VERTEX | wgpu::BufferUsages::COPY_DST,
            mapped_at_creation: false,
        });
        let values = InstanceData::new(&Instance::default());
        context
            .queue
            .write_buffer(&defaults, 0, bytemuck::bytes_of(&values));

        let dummy = |layers: u32, dimension: wgpu::TextureViewDimension| {
            let texture = gpu.create_texture(&wgpu::TextureDescriptor {
                label: Some("no texture"),
                size: wgpu::Extent3d {
                    width: 1,
                    height: 1,
                    depth_or_array_layers: layers,
                },
                mip_level_count: 1,
                sample_count: 1,
                dimension: wgpu::TextureDimension::D2,
                format: wgpu::TextureFormat::Bgra8Unorm,
                usage: wgpu::TextureUsages::TEXTURE_BINDING,
                view_formats: &[],
            });
            texture.create_view(&wgpu::TextureViewDescriptor {
                dimension: Some(dimension),
                ..Default::default()
            })
        };
        let dummy_plane = dummy(1, wgpu::TextureViewDimension::D2);
        let dummy_cube = dummy(6, wgpu::TextureViewDimension::Cube);

        let constant_alignment = gpu.limits().min_uniform_buffer_offset_alignment as u64;
        FixedFunctionDevice {
            recorder: device.recorder().clone(),
            module,
            constants_layout,
            textures_layout,
            pipeline_layout,
            defaults: (next_resource_id(), defaults),
            dummy_plane,
            dummy_cube,
            color_format: device.color_format(),
            depth_format: device.depth_format(),
            constant_alignment,
            constant_data: CONSTANT_SIZES.map(|size| vec![0u8; size as usize]),
            constant_buffers: [None, None, None, None],
            written: [None; 4],
            constant_group: None,
            layouts: HashMap::new(),
            blend_states: HashMap::new(),
            depth_stencil_states: HashMap::new(),
            rasterizer_states: HashMap::new(),
            samplers: HashMap::new(),
            pipelines: HashMap::new(),
            texture_groups: HashMap::new(),
            context,
        }
    }

    pub fn is_valid(&self) -> bool {
        !self.context.is_lost()
    }

    pub fn bind(&mut self) {}

    pub fn write_constants<T: Pod>(&mut self, index: usize, values: &T) {
        self.constant_data[index].copy_from_slice(bytemuck::bytes_of(values));
        self.upload_constants(index);
    }

    fn upload_constants(&mut self, index: usize) {
        let mut recorder = self.recorder.borrow_mut();
        let submission = recorder.submission();
        let (chunk, buffer, offset) = recorder.constant_rings[index].upload(
            &self.context.device,
            &self.constant_data[index],
            self.constant_alignment,
        );
        self.written[index] = Some(WrittenConstants {
            submission,
            chunk,
            offset,
        });
        self.constant_buffers[index] = Some(buffer);
    }

    fn constants_binding(&mut self) -> (u64, [u32; 4]) {
        let submission = self.recorder.borrow().submission();
        for index in 0..4 {
            if self.written[index].is_none_or(|written| written.submission != submission) {
                self.upload_constants(index);
            }
        }
        let written = self
            .written
            .map(|written| written.expect("the constants are written"));
        let chunks = written.map(|written| written.chunk);
        if self
            .constant_group
            .as_ref()
            .is_none_or(|(bound, _, _)| *bound != chunks)
        {
            let entries: Vec<wgpu::BindGroupEntry> = (0..4)
                .map(|slot| wgpu::BindGroupEntry {
                    binding: slot as u32,
                    resource: wgpu::BindingResource::Buffer(wgpu::BufferBinding {
                        buffer: self.constant_buffers[slot]
                            .as_ref()
                            .expect("the constants have a buffer"),
                        offset: 0,
                        size: NonZeroU64::new(CONSTANT_SIZES[slot]),
                    }),
                })
                .collect();
            let group = self
                .context
                .device
                .create_bind_group(&wgpu::BindGroupDescriptor {
                    label: Some("fixed function constants"),
                    layout: &self.constants_layout,
                    entries: &entries,
                });
            self.constant_group = Some((chunks, next_resource_id(), group));
        }
        let id = self
            .constant_group
            .as_ref()
            .expect("the constants are grouped")
            .1;
        (id, written.map(|written| written.offset as u32))
    }

    pub fn layout(&mut self, format: VertexFormat) -> &VertexLayout {
        if self.layouts.contains_key(&format) {
            return &self.layouts[&format];
        }

        let mut vertex = Vec::new();
        let mut defaults = Vec::new();
        let rhw = (format & VertexFormat::PositionKindMask) == VertexFormat::XyzRhw;
        let mut add =
            |location: u32, element: wgpu::VertexFormat, from_vertex: bool, offset: u64| {
                let attribute = wgpu::VertexAttribute {
                    format: element,
                    offset,
                    shader_location: location,
                };
                if from_vertex {
                    vertex.push(attribute)
                } else {
                    defaults.push(attribute)
                }
            };
        add(
            0,
            if rhw {
                wgpu::VertexFormat::Float32x4
            } else {
                wgpu::VertexFormat::Float32x3
            },
            true,
            0,
        );

        let mut offset = format.position_size() as u64;
        let has_normal = (format & VertexFormat::Normal) != VertexFormat::None;
        add(
            1,
            wgpu::VertexFormat::Float32x3,
            has_normal,
            if has_normal {
                offset
            } else {
                InstanceData::NORMAL
            },
        );
        offset += if has_normal { 12 } else { 0 };
        offset += if (format & VertexFormat::PointSize) != VertexFormat::None {
            4
        } else {
            0
        };
        let has_diffuse = (format & VertexFormat::Diffuse) != VertexFormat::None;
        add(
            2,
            wgpu::VertexFormat::Unorm8x4,
            has_diffuse,
            if has_diffuse {
                offset
            } else {
                InstanceData::DIFFUSE
            },
        );
        offset += if has_diffuse { 4 } else { 0 };
        let has_specular = (format & VertexFormat::Specular) != VertexFormat::None;
        add(
            3,
            wgpu::VertexFormat::Unorm8x4,
            has_specular,
            if has_specular {
                offset
            } else {
                InstanceData::SPECULAR
            },
        );
        offset += if has_specular { 4 } else { 0 };

        let sets = format.texture_sets();
        for set in 0..FixedFunctionConstants::STAGES as i32 {
            if set < sets {
                let size = format.texture_set_size(set);
                add(4 + set as u32, Self::float_format(size), true, offset);
                offset += size as u64 * 4;
            } else {
                add(
                    4 + set as u32,
                    wgpu::VertexFormat::Float32x4,
                    false,
                    InstanceData::TEXTURE,
                );
            }
        }
        add(
            12,
            wgpu::VertexFormat::Float32x4,
            false,
            InstanceData::POSITION_AND_ALPHA,
        );
        add(
            13,
            wgpu::VertexFormat::Float32x4,
            false,
            InstanceData::ROTATION,
        );

        self.layouts.insert(
            format,
            VertexLayout {
                stride: format.size() as u64,
                vertex,
                defaults,
            },
        );
        &self.layouts[&format]
    }

    fn float_format(count: i32) -> wgpu::VertexFormat {
        match count {
            1 => wgpu::VertexFormat::Float32,
            2 => wgpu::VertexFormat::Float32x2,
            3 => wgpu::VertexFormat::Float32x3,
            _ => wgpu::VertexFormat::Float32x4,
        }
    }

    fn blend(&mut self, key: BlendKey) -> BlendDescription {
        if let Some(state) = self.blend_states.get(&key) {
            return *state;
        }
        let (mut source, mut destination) = (
            Self::supported(key.source, true),
            Self::supported(key.destination, false),
        );
        if key.source == BlendFactor::BothSourceAlpha {
            (source, destination) = (BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        } else if key.source == BlendFactor::BothInverseSourceAlpha {
            (source, destination) = (BlendFactor::InverseSourceAlpha, BlendFactor::SourceAlpha);
        }
        let operation =
            if key.operation >= BlendOperation::Add && key.operation <= BlendOperation::Maximum {
                key.operation
            } else {
                BlendOperation::Add
            };
        let wgpu_operation = Self::blend_operation(operation);
        let minimum_or_maximum = matches!(
            wgpu_operation,
            wgpu::BlendOperation::Min | wgpu::BlendOperation::Max
        );
        let color = wgpu::BlendComponent {
            src_factor: if minimum_or_maximum {
                wgpu::BlendFactor::One
            } else {
                Self::blend_factor(source)
            },
            dst_factor: if minimum_or_maximum {
                wgpu::BlendFactor::One
            } else {
                Self::blend_factor(destination)
            },
            operation: wgpu_operation,
        };
        let created = BlendDescription {
            blend: key.enable.then_some(wgpu::BlendState {
                color,
                alpha: wgpu::BlendComponent::REPLACE,
            }),
            write_mask: wgpu::ColorWrites::from_bits_truncate(key.write_mask & 0xF),
        };
        self.blend_states.insert(key, created);
        created
    }

    fn supported(factor: BlendFactor, source: bool) -> BlendFactor {
        match factor {
            _ if (factor >= BlendFactor::Zero && factor <= BlendFactor::InverseSourceAlpha)
                || factor == BlendFactor::DestinationColor
                || factor == BlendFactor::InverseDestinationColor
                || factor == BlendFactor::SourceAlphaSaturate =>
            {
                factor
            }
            BlendFactor::DestinationAlpha => BlendFactor::One,
            BlendFactor::InverseDestinationAlpha => BlendFactor::Zero,
            _ => {
                if source {
                    BlendFactor::One
                } else {
                    BlendFactor::Zero
                }
            }
        }
    }

    fn blend_factor(factor: BlendFactor) -> wgpu::BlendFactor {
        match factor {
            BlendFactor::Zero => wgpu::BlendFactor::Zero,
            BlendFactor::One => wgpu::BlendFactor::One,
            BlendFactor::SourceColor => wgpu::BlendFactor::Src,
            BlendFactor::InverseSourceColor => wgpu::BlendFactor::OneMinusSrc,
            BlendFactor::SourceAlpha => wgpu::BlendFactor::SrcAlpha,
            BlendFactor::InverseSourceAlpha => wgpu::BlendFactor::OneMinusSrcAlpha,
            BlendFactor::DestinationAlpha => wgpu::BlendFactor::DstAlpha,
            BlendFactor::InverseDestinationAlpha => wgpu::BlendFactor::OneMinusDstAlpha,
            BlendFactor::DestinationColor => wgpu::BlendFactor::Dst,
            BlendFactor::InverseDestinationColor => wgpu::BlendFactor::OneMinusDst,
            BlendFactor::SourceAlphaSaturate => wgpu::BlendFactor::SrcAlphaSaturated,
            _ => wgpu::BlendFactor::One,
        }
    }

    fn blend_operation(operation: BlendOperation) -> wgpu::BlendOperation {
        match operation {
            BlendOperation::Subtract => wgpu::BlendOperation::Subtract,
            BlendOperation::ReverseSubtract => wgpu::BlendOperation::ReverseSubtract,
            BlendOperation::Minimum => wgpu::BlendOperation::Min,
            BlendOperation::Maximum => wgpu::BlendOperation::Max,
            _ => wgpu::BlendOperation::Add,
        }
    }

    fn depth_stencil(&mut self, key: DepthStencilKey) -> wgpu::DepthStencilState {
        if let Some(state) = self.depth_stencil_states.get(&key) {
            return state.clone();
        }
        let face = wgpu::StencilFaceState {
            compare: Self::compare(Self::clamp_compare(key.function)),
            fail_op: Self::stencil_operation(Self::clamp_stencil(key.fail)),
            depth_fail_op: Self::stencil_operation(Self::clamp_stencil(key.depth_fail)),
            pass_op: Self::stencil_operation(Self::clamp_stencil(key.pass)),
        };
        let stencil = if key.stencil_enable {
            wgpu::StencilState {
                front: face,
                back: face,
                read_mask: key.read_mask as u32,
                write_mask: key.write_mask as u32,
            }
        } else {
            wgpu::StencilState::default()
        };
        let created = wgpu::DepthStencilState {
            format: self.depth_format,
            depth_write_enabled: Some(key.depth_enable && key.depth_write),
            depth_compare: Some(if key.depth_enable {
                Self::compare(Self::clamp_compare(key.depth_function))
            } else {
                wgpu::CompareFunction::Always
            }),
            stencil,
            bias: wgpu::DepthBiasState::default(),
        };
        self.depth_stencil_states.insert(key, created.clone());
        created
    }

    pub(crate) fn compare(function: CompareFunction) -> wgpu::CompareFunction {
        match function {
            CompareFunction::Never => wgpu::CompareFunction::Never,
            CompareFunction::Less => wgpu::CompareFunction::Less,
            CompareFunction::Equal => wgpu::CompareFunction::Equal,
            CompareFunction::LessEqual => wgpu::CompareFunction::LessEqual,
            CompareFunction::Greater => wgpu::CompareFunction::Greater,
            CompareFunction::NotEqual => wgpu::CompareFunction::NotEqual,
            CompareFunction::GreaterEqual => wgpu::CompareFunction::GreaterEqual,
            _ => wgpu::CompareFunction::Always,
        }
    }

    fn stencil_operation(operation: StencilOperation) -> wgpu::StencilOperation {
        match operation {
            StencilOperation::Zero => wgpu::StencilOperation::Zero,
            StencilOperation::Replace => wgpu::StencilOperation::Replace,
            StencilOperation::IncrementSaturate => wgpu::StencilOperation::IncrementClamp,
            StencilOperation::DecrementSaturate => wgpu::StencilOperation::DecrementClamp,
            StencilOperation::Invert => wgpu::StencilOperation::Invert,
            StencilOperation::Increment => wgpu::StencilOperation::IncrementWrap,
            StencilOperation::Decrement => wgpu::StencilOperation::DecrementWrap,
            _ => wgpu::StencilOperation::Keep,
        }
    }

    fn rasterizer(&mut self, key: RasterizerKey) -> RasterizerDescription {
        if let Some(state) = self.rasterizer_states.get(&key) {
            return *state;
        }
        let wireframe = key.fill_mode == FillMode::Wireframe;
        if wireframe && !self.context.polygon_lines {
            Log::once(
                LogSeverity::Notice,
                "Wireframe fill",
                "Liberty.Graphics: the device cannot draw wireframes; they are filled",
            );
        }
        let created = RasterizerDescription {
            polygon_mode: if wireframe && self.context.polygon_lines {
                wgpu::PolygonMode::Line
            } else {
                wgpu::PolygonMode::Fill
            },
            cull_mode: match Self::clamp_cull(key.cull_mode) {
                CullMode::Clockwise => Some(wgpu::Face::Front),
                CullMode::CounterClockwise => Some(wgpu::Face::Back),
                _ => None,
            },
            depth_bias: key.depth_bias,
        };
        self.rasterizer_states.insert(key, created);
        created
    }

    pub fn sampler(&mut self, key: SamplerKey) -> (u64, wgpu::Sampler) {
        if let Some((id, state)) = self.samplers.get(&key) {
            return (*id, state.clone());
        }
        let anisotropic = key.min_filter == TextureFilter::Anisotropic
            || key.mag_filter == TextureFilter::Anisotropic;
        let linear = |filter: TextureFilter| {
            if anisotropic || filter == TextureFilter::Linear {
                wgpu::FilterMode::Linear
            } else {
                wgpu::FilterMode::Nearest
            }
        };
        let mip = if anisotropic || key.mip_filter >= TextureFilter::Linear {
            wgpu::MipmapFilterMode::Linear
        } else {
            wgpu::MipmapFilterMode::Nearest
        };
        if key.lod_bias != 0.0 {
            Log::once(
                LogSeverity::Notice,
                "Sampler LOD bias",
                "Liberty.Graphics: WebGPU samplers have no LOD bias; it is ignored",
            );
        }
        let border = self.border(key.border_color);
        let address =
            |mode: TextureAddress| self.address(Self::clamp_address(mode), border.is_some());
        let max_lod = if key.mip_filter == TextureFilter::None {
            key.max_mip_level as f32
        } else {
            32.0
        };
        let descriptor = wgpu::SamplerDescriptor {
            label: Some("fixed function"),
            address_mode_u: address(key.address_u),
            address_mode_v: address(key.address_v),
            address_mode_w: address(key.address_w),
            mag_filter: linear(key.mag_filter),
            min_filter: linear(key.min_filter),
            mipmap_filter: mip,
            lod_min_clamp: (key.max_mip_level as f32).min(32.0),
            lod_max_clamp: max_lod.clamp((key.max_mip_level as f32).min(32.0), 32.0),
            compare: None,
            anisotropy_clamp: if anisotropic {
                key.max_anisotropy.clamp(1, 16) as u16
            } else {
                1
            },
            border_color: border,
        };
        let created = (
            next_resource_id(),
            self.context.device.create_sampler(&descriptor),
        );
        self.samplers.insert(key, created.clone());
        created
    }

    fn border(&self, color: u32) -> Option<wgpu::SamplerBorderColor> {
        if !self.context.border_address {
            return None;
        }
        match color {
            0x00000000 => Some(wgpu::SamplerBorderColor::TransparentBlack),
            0xFF000000 => Some(wgpu::SamplerBorderColor::OpaqueBlack),
            0xFFFFFFFF => Some(wgpu::SamplerBorderColor::OpaqueWhite),
            _ => None,
        }
    }

    fn address(&self, mode: TextureAddress, border: bool) -> wgpu::AddressMode {
        match mode {
            TextureAddress::Mirror => wgpu::AddressMode::MirrorRepeat,
            TextureAddress::Clamp => wgpu::AddressMode::ClampToEdge,
            TextureAddress::Border => {
                if border {
                    wgpu::AddressMode::ClampToBorder
                } else {
                    Log::once(
                        LogSeverity::Notice,
                        "Border address",
                        "Liberty.Graphics: border addressing is clamped to the edge",
                    );
                    wgpu::AddressMode::ClampToEdge
                }
            }
            TextureAddress::MirrorOnce => {
                Log::once(
                    LogSeverity::Notice,
                    "Mirror once address",
                    "Liberty.Graphics: mirror-once addressing is mirrored",
                );
                wgpu::AddressMode::MirrorRepeat
            }
            _ => wgpu::AddressMode::Repeat,
        }
    }

    fn clamp_compare(value: CompareFunction) -> CompareFunction {
        if value.0 < CompareFunction::Never.0 || value.0 > CompareFunction::Always.0 {
            CompareFunction::Never
        } else {
            value
        }
    }

    fn clamp_stencil(value: StencilOperation) -> StencilOperation {
        if value.0 < StencilOperation::Keep.0 || value.0 > StencilOperation::Decrement.0 {
            StencilOperation::Keep
        } else {
            value
        }
    }

    fn clamp_cull(value: CullMode) -> CullMode {
        if value.0 < CullMode::None.0 || value.0 > CullMode::CounterClockwise.0 {
            CullMode::None
        } else {
            value
        }
    }

    fn clamp_address(value: TextureAddress) -> TextureAddress {
        if value.0 < TextureAddress::Wrap.0 || value.0 > TextureAddress::MirrorOnce.0 {
            TextureAddress::Wrap
        } else {
            value
        }
    }

    fn pipeline(&mut self, key: PipelineKey) -> u64 {
        if let Some((id, _)) = self.pipelines.get(&key) {
            return *id;
        }
        let blend = self.blend(key.blend);
        let mut depth_stencil = self.depth_stencil(key.depth_stencil);
        let rasterizer = self.rasterizer(key.rasterizer);
        let triangles = matches!(
            key.topology,
            wgpu::PrimitiveTopology::TriangleList | wgpu::PrimitiveTopology::TriangleStrip
        );
        depth_stencil.bias = wgpu::DepthBiasState {
            constant: if triangles { rasterizer.depth_bias } else { 0 },
            slope_scale: 0.0,
            clamp: 0.0,
        };
        self.layout(key.vertex_format);
        let layout = &self.layouts[&key.vertex_format];
        let buffers = [
            Some(wgpu::VertexBufferLayout {
                array_stride: layout.stride,
                step_mode: wgpu::VertexStepMode::Vertex,
                attributes: &layout.vertex,
            }),
            Some(wgpu::VertexBufferLayout {
                array_stride: InstanceData::SIZE,
                step_mode: wgpu::VertexStepMode::Instance,
                attributes: &layout.defaults,
            }),
        ];
        let strip = matches!(
            key.topology,
            wgpu::PrimitiveTopology::LineStrip | wgpu::PrimitiveTopology::TriangleStrip
        );
        let pipeline =
            self.context
                .device
                .create_render_pipeline(&wgpu::RenderPipelineDescriptor {
                    label: Some("fixed function"),
                    layout: Some(&self.pipeline_layout),
                    vertex: wgpu::VertexState {
                        module: &self.module,
                        entry_point: Some("vertex_main"),
                        compilation_options: Default::default(),
                        buffers: &buffers,
                    },
                    fragment: Some(wgpu::FragmentState {
                        module: &self.module,
                        entry_point: Some("pixel_main"),
                        compilation_options: Default::default(),
                        targets: &[Some(wgpu::ColorTargetState {
                            format: key.color_format,
                            blend: blend.blend,
                            write_mask: blend.write_mask,
                        })],
                    }),
                    primitive: wgpu::PrimitiveState {
                        topology: key.topology,
                        strip_index_format: if strip {
                            Some(wgpu::IndexFormat::Uint16)
                        } else {
                            None
                        },
                        front_face: wgpu::FrontFace::Cw,
                        cull_mode: if triangles {
                            rasterizer.cull_mode
                        } else {
                            None
                        },
                        unclipped_depth: false,
                        polygon_mode: if triangles {
                            rasterizer.polygon_mode
                        } else {
                            wgpu::PolygonMode::Fill
                        },
                        conservative: false,
                    },
                    depth_stencil: Some(depth_stencil),
                    multisample: wgpu::MultisampleState {
                        count: key.samples,
                        ..Default::default()
                    },
                    multiview_mask: None,
                    cache: None,
                });
        let id = next_resource_id();
        self.pipelines.insert(key, (id, pipeline));
        id
    }

    pub fn texture_group(
        &mut self,
        textures: &[Option<BoundTexture>; FixedFunctionConstants::STAGES],
        samplers: &[(u64, wgpu::Sampler); FixedFunctionConstants::STAGES],
    ) -> TextureGroupKey {
        let key: TextureGroupKey = (
            std::array::from_fn(|stage| {
                textures[stage]
                    .as_ref()
                    .map_or((0, false), |texture| (texture.id, texture.cube))
            }),
            std::array::from_fn(|stage| samplers[stage].0),
        );
        if self.texture_groups.contains_key(&key) {
            return key;
        }
        let mut entries = Vec::new();
        for (stage, texture) in textures.iter().enumerate() {
            let plane = texture
                .as_ref()
                .filter(|texture| !texture.cube)
                .map_or(&self.dummy_plane, |texture| &texture.view);
            entries.push(wgpu::BindGroupEntry {
                binding: stage as u32,
                resource: wgpu::BindingResource::TextureView(plane),
            });
        }
        for (stage, texture) in textures.iter().enumerate() {
            let cube = texture
                .as_ref()
                .filter(|texture| texture.cube)
                .map_or(&self.dummy_cube, |texture| &texture.view);
            entries.push(wgpu::BindGroupEntry {
                binding: stage as u32 + 8,
                resource: wgpu::BindingResource::TextureView(cube),
            });
        }
        for (stage, (_, sampler)) in samplers.iter().enumerate() {
            entries.push(wgpu::BindGroupEntry {
                binding: stage as u32 + 16,
                resource: wgpu::BindingResource::Sampler(sampler),
            });
        }
        let group = self
            .context
            .device
            .create_bind_group(&wgpu::BindGroupDescriptor {
                label: Some("fixed function textures"),
                layout: &self.textures_layout,
                entries: &entries,
            });
        self.texture_groups.insert(key, (next_resource_id(), group));
        key
    }

    pub fn forget_texture(&mut self, id: u64) {
        self.texture_groups
            .retain(|key, _| !key.0.iter().any(|(texture, _)| *texture == id));
    }

    pub fn upload_vertices(
        &mut self,
        vertices: &[u8],
        stride: u32,
    ) -> Option<(u64, wgpu::Buffer, u64)> {
        Some(self.recorder.borrow_mut().vertex_ring.upload(
            &self.context.device,
            vertices,
            (stride as u64).div_ceil(4) * 4,
        ))
    }

    pub fn upload_instances(&mut self, instances: &[Instance]) -> (u64, wgpu::Buffer, u64) {
        let data: Vec<InstanceData> = instances.iter().map(InstanceData::new).collect();
        self.recorder.borrow_mut().vertex_ring.upload(
            &self.context.device,
            bytemuck::cast_slice(&data),
            4,
        )
    }

    pub fn upload_indices(&mut self, indices: &[u16]) -> Option<(u64, wgpu::Buffer, u64)> {
        let bytes: &[u8] = bytemuck::cast_slice(indices);
        Some(
            self.recorder
                .borrow_mut()
                .index_ring
                .upload(&self.context.device, bytes, 4),
        )
    }

    #[allow(clippy::too_many_arguments)]
    pub fn draw(
        &mut self,
        output: &OutputStates,
        vertex_format: VertexFormat,
        topology: wgpu::PrimitiveTopology,
        texture_group: &TextureGroupKey,
        vertices: (u64, &wgpu::Buffer, u64),
        indices: Option<(u64, &wgpu::Buffer, u64)>,
        call: DrawCall<'_>,
    ) {
        let key = PipelineKey {
            blend: output.blend,
            depth_stencil: output.depth_stencil,
            rasterizer: output.rasterizer,
            vertex_format,
            topology,
            color_format: self.color_format,
            depth_format: self.depth_format,
            samples: self.recorder.borrow().samples(),
        };
        let pipeline_id = self.pipeline(key);
        let (constants_id, constant_offsets) = self.constants_binding();
        let pipeline = &self.pipelines[&key].1;
        let constants = &self
            .constant_group
            .as_ref()
            .expect("the constants are grouped")
            .2;
        let Some((texture_id, textures)) = self.texture_groups.get(texture_group) else {
            return;
        };
        let bindings = DrawBindings {
            pipeline: (pipeline_id, pipeline),
            constants: (constants_id, constants),
            constant_offsets,
            textures: (*texture_id, textures),
            vertices,
            defaults: (self.defaults.0, &self.defaults.1, 0),
            indices,
            viewport: output.viewport,
            stencil_reference: output.stencil_reference,
        };
        self.recorder.borrow_mut().draw(&bindings, call);
    }

    pub fn dispose(&mut self) {
        self.layouts.clear();
        self.blend_states.clear();
        self.depth_stencil_states.clear();
        self.rasterizer_states.clear();
        self.samplers.clear();
        self.pipelines.clear();
        self.texture_groups.clear();
        self.constant_group = None;
    }
}
