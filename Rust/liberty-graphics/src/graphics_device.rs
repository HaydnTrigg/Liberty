use std::cell::RefCell;
use std::collections::HashMap;
use std::rc::Rc;
use std::sync::Arc;
use std::sync::atomic::{AtomicBool, Ordering};

use liberty_platform::interop::{HResult, Rect, user32};
use liberty_platform::{GameWindow, Log, Rectangle, SurfaceTarget};

use crate::interop::{GpuContext, Recorder, RecorderRef, Viewport, next_resource_id};
use crate::output_mode::OutputMode;
use crate::shaders::ShaderCode;
use crate::{AntiAliasing, PixelRectangle};
use glam::Vec4;

pub(crate) const COLOR_FORMAT: wgpu::TextureFormat = wgpu::TextureFormat::Bgra8Unorm;
pub(crate) const DEPTH_FORMAT: wgpu::TextureFormat = wgpu::TextureFormat::Depth24PlusStencil8;
const VERTEX_RING_SIZE: u64 = 4 << 20;
const INDEX_RING_SIZE: u64 = 1 << 20;
const CONSTANT_RING_SIZE: u64 = 256 << 10;
const WANTED_FEATURES: wgpu::Features = wgpu::Features::TEXTURE_COMPRESSION_BC
    .union(wgpu::Features::POLYGON_MODE_LINE)
    .union(wgpu::Features::ADDRESS_MODE_CLAMP_TO_BORDER)
    .union(wgpu::Features::TEXTURE_ADAPTER_SPECIFIC_FORMAT_FEATURES);
const RESIZE_FAILED: i32 = HResult::FAIL;
pub(crate) const ERROR_DEVICE_REMOVED: i32 = 0x887A0005_u32 as i32;

#[cfg(target_arch = "wasm32")]
const ADAPTER_CHOICES: [(wgpu::Backends, bool); 2] = [
    (wgpu::Backends::BROWSER_WEBGPU, false),
    (wgpu::Backends::BROWSER_WEBGPU, true),
];

#[cfg(not(target_arch = "wasm32"))]
const ADAPTER_CHOICES: [(wgpu::Backends, bool); 3] = [
    (wgpu::Backends::PRIMARY, false),
    (wgpu::Backends::GL, false),
    (wgpu::Backends::all(), true),
];

struct WorldTarget {
    color: wgpu::TextureView,
    depth: wgpu::TextureView,
    anti_aliasing: AntiAliasing,
    downsample: Option<(wgpu::RenderPipeline, wgpu::BindGroup)>,
}

pub(crate) struct GraphicsDevice {
    context: Rc<GpuContext>,
    recorder: RecorderRef,

    surface: Option<wgpu::Surface<'static>>,
    surface_config: Option<wgpu::SurfaceConfiguration>,
    window: isize,
    swap_width: u32,
    swap_height: u32,

    color_texture: Option<wgpu::Texture>,
    color_view: Option<wgpu::TextureView>,
    depth_texture: Option<wgpu::Texture>,
    depth_view: Option<wgpu::TextureView>,
    world: Option<WorldTarget>,
    world_bound: bool,

    screen_module: wgpu::ShaderModule,
    present_layout: wgpu::BindGroupLayout,
    present_pipeline_layout: wgpu::PipelineLayout,
    present_pipelines: HashMap<wgpu::TextureFormat, wgpu::RenderPipeline>,
    present_groups: Option<[wgpu::BindGroup; 2]>,
    clear_pipeline_layout: wgpu::PipelineLayout,
    clear_pipelines: HashMap<(bool, bool, u32), (u64, wgpu::RenderPipeline)>,
    clear_group: wgpu::BindGroup,
    gamma_texture: wgpu::Texture,
    gamma_view: wgpu::TextureView,
    point_sampler: wgpu::Sampler,
    linear_sampler: wgpu::Sampler,
    clear_values: wgpu::Buffer,

    max_texture_size: u32,
    width: u32,
    height: u32,
}

impl GraphicsDevice {
    pub fn context(&self) -> &Rc<GpuContext> {
        &self.context
    }

    pub fn recorder(&self) -> &RecorderRef {
        &self.recorder
    }

    pub fn size(&self) -> [u32; 2] {
        [self.width, self.height]
    }

    pub fn max_texture_size(&self) -> u32 {
        self.max_texture_size
    }

    /** Lists the video modes of the main window's monitor, empty until the window exists. */
    pub fn modes(&self) -> Vec<OutputMode> {
        Self::read_modes()
    }

    pub fn color_format(&self) -> wgpu::TextureFormat {
        COLOR_FORMAT
    }

    pub fn depth_format(&self) -> wgpu::TextureFormat {
        DEPTH_FORMAT
    }

    pub async fn create_async(debug: bool) -> Option<GraphicsDevice> {
        let mut found = None;
        for (backends, software) in ADAPTER_CHOICES {
            let instance = Self::create_instance(debug, backends);
            let surface = Self::create_window_surface(
                &instance,
                GameWindow::main().map_or(0, |window| window.handle()),
            );
            let options = wgpu::RequestAdapterOptions {
                power_preference: wgpu::PowerPreference::HighPerformance,
                force_fallback_adapter: software,
                compatible_surface: surface.as_ref(),
                apply_limit_buckets: false,
            };
            if let Ok(adapter) = instance.request_adapter(&options).await {
                found = Some((instance, surface, adapter, software));
                break;
            }
        }
        let Some((instance, surface, adapter, fallback)) = found else {
            Log::warning("Liberty.Graphics: no graphics adapter was found");
            return None;
        };

        let offered = adapter.features();
        #[cfg(not(feature = "testing"))]
        let wanted = WANTED_FEATURES;
        #[cfg(feature = "testing")]
        let mut wanted = WANTED_FEATURES;
        #[cfg(feature = "testing")]
        if liberty_platform::Settings::get_value("Graphics", "SoftwareBlocks")
            .is_some_and(|value| value != "0")
        {
            wanted.remove(wgpu::Features::TEXTURE_COMPRESSION_BC);
        }
        let features = offered & wanted;
        let adapter_limits = adapter.limits();
        let mut limits = wgpu::Limits::default()
            .using_resolution(adapter_limits.clone())
            .using_alignment(adapter_limits.clone());
        limits.max_texture_dimension_2d = limits.max_texture_dimension_2d.min(16384);
        if !limits.check_limits(&adapter_limits) {
            limits = adapter_limits.clone();
        }
        let requested = adapter
            .request_device(&wgpu::DeviceDescriptor {
                label: Some("Liberty.Graphics"),
                required_features: features,
                required_limits: limits.clone(),
                ..Default::default()
            })
            .await;
        let (device, queue) = match requested {
            Ok(created) => created,
            Err(error) => {
                HResult::check(HResult::FAIL, &format!("request_device: {error}"));
                return None;
            }
        };
        device.on_uncaptured_error(Arc::new(|error: wgpu::Error| {
            Log::error(&format!("Liberty.Graphics: wgpu: {error}"))
        }));
        let lost = Arc::new(AtomicBool::new(false));
        let flag = lost.clone();
        device.set_device_lost_callback(move |reason, message| {
            if reason != wgpu::DeviceLostReason::Destroyed {
                flag.store(true, Ordering::Relaxed);
                Log::error(&format!(
                    "Liberty.Graphics: the wgpu device was lost: {message}"
                ));
            }
        });

        let info = adapter.get_info();
        Log::notice(&format!(
            "Liberty.Graphics: wgpu device on {:?}, {}{}",
            info.backend,
            info.name,
            if fallback || info.device_type == wgpu::DeviceType::Cpu {
                " (software)"
            } else {
                ""
            }
        ));

        let context = Rc::new(GpuContext {
            instance,
            adapter,
            device,
            queue,
            compressed_blocks: features.contains(wgpu::Features::TEXTURE_COMPRESSION_BC),
            polygon_lines: features.contains(wgpu::Features::POLYGON_MODE_LINE),
            border_address: features.contains(wgpu::Features::ADDRESS_MODE_CLAMP_TO_BORDER),
            lost,
        });
        let mut created = Self::initialize(context, limits.max_texture_dimension_2d);
        created.surface = surface;
        created.set_gamma_ramp(None);
        Some(created)
    }

    fn create_instance(debug: bool, backends: wgpu::Backends) -> wgpu::Instance {
        let mut descriptor = wgpu::InstanceDescriptor {
            backends,
            ..wgpu::InstanceDescriptor::new_without_display_handle()
        }
        .with_env();
        if debug {
            descriptor.flags |= wgpu::InstanceFlags::DEBUG | wgpu::InstanceFlags::VALIDATION;
        }
        wgpu::Instance::new(descriptor)
    }

    fn create_window_surface(
        instance: &wgpu::Instance,
        target_window: isize,
    ) -> Option<wgpu::Surface<'static>> {
        let window = GameWindow::main()?;
        if target_window == 0 || window.handle() != target_window {
            return None;
        }
        let target = window.surface_target()?;
        let created = match target {
            #[cfg(not(target_arch = "wasm32"))]
            SurfaceTarget::Window(window) => instance.create_surface(window),
            #[cfg(target_arch = "wasm32")]
            SurfaceTarget::OffscreenCanvas(canvas) => {
                instance.create_surface(wgpu::SurfaceTarget::OffscreenCanvas(canvas))
            }
        };
        match created {
            Ok(surface) => Some(surface),
            Err(error) => {
                HResult::check(HResult::FAIL, &format!("create_surface: {error}"));
                None
            }
        }
    }

    fn initialize(context: Rc<GpuContext>, max_texture_size: u32) -> GraphicsDevice {
        let device = &context.device;
        let screen_module = device.create_shader_module(wgpu::ShaderModuleDescriptor {
            label: Some("Screen"),
            source: wgpu::ShaderSource::Wgsl(ShaderCode::load("Screen").into()),
        });

        let present_layout = device.create_bind_group_layout(&wgpu::BindGroupLayoutDescriptor {
            label: Some("present"),
            entries: &[
                wgpu::BindGroupLayoutEntry {
                    binding: 0,
                    visibility: wgpu::ShaderStages::FRAGMENT,
                    ty: wgpu::BindingType::Texture {
                        sample_type: wgpu::TextureSampleType::Float { filterable: true },
                        view_dimension: wgpu::TextureViewDimension::D2,
                        multisampled: false,
                    },
                    count: None,
                },
                wgpu::BindGroupLayoutEntry {
                    binding: 1,
                    visibility: wgpu::ShaderStages::FRAGMENT,
                    ty: wgpu::BindingType::Texture {
                        sample_type: wgpu::TextureSampleType::Float { filterable: false },
                        view_dimension: wgpu::TextureViewDimension::D2,
                        multisampled: false,
                    },
                    count: None,
                },
                wgpu::BindGroupLayoutEntry {
                    binding: 2,
                    visibility: wgpu::ShaderStages::FRAGMENT,
                    ty: wgpu::BindingType::Sampler(wgpu::SamplerBindingType::Filtering),
                    count: None,
                },
            ],
        });
        let present_pipeline_layout =
            device.create_pipeline_layout(&wgpu::PipelineLayoutDescriptor {
                label: Some("present"),
                bind_group_layouts: &[Some(&present_layout)],
                immediate_size: 0,
            });
        let clear_layout = device.create_bind_group_layout(&wgpu::BindGroupLayoutDescriptor {
            label: Some("clear"),
            entries: &[wgpu::BindGroupLayoutEntry {
                binding: 3,
                visibility: wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Buffer {
                    ty: wgpu::BufferBindingType::Uniform,
                    has_dynamic_offset: false,
                    min_binding_size: None,
                },
                count: None,
            }],
        });
        let clear_pipeline_layout =
            device.create_pipeline_layout(&wgpu::PipelineLayoutDescriptor {
                label: Some("clear"),
                bind_group_layouts: &[Some(&clear_layout)],
                immediate_size: 0,
            });

        let gamma_texture = device.create_texture(&wgpu::TextureDescriptor {
            label: Some("gamma ramp"),
            size: wgpu::Extent3d {
                width: 256,
                height: 1,
                depth_or_array_layers: 1,
            },
            mip_level_count: 1,
            sample_count: 1,
            dimension: wgpu::TextureDimension::D2,
            format: wgpu::TextureFormat::Rgba32Float,
            usage: wgpu::TextureUsages::TEXTURE_BINDING | wgpu::TextureUsages::COPY_DST,
            view_formats: &[],
        });
        let gamma_view = gamma_texture.create_view(&wgpu::TextureViewDescriptor::default());

        let point_sampler = Self::create_sampler(
            device,
            wgpu::FilterMode::Nearest,
            wgpu::MipmapFilterMode::Nearest,
        );
        let linear_sampler = Self::create_sampler(
            device,
            wgpu::FilterMode::Linear,
            wgpu::MipmapFilterMode::Linear,
        );

        let clear_values = device.create_buffer(&wgpu::BufferDescriptor {
            label: Some("clear values"),
            size: 32,
            usage: wgpu::BufferUsages::UNIFORM | wgpu::BufferUsages::COPY_DST,
            mapped_at_creation: false,
        });
        let clear_group = device.create_bind_group(&wgpu::BindGroupDescriptor {
            label: Some("clear"),
            layout: &clear_layout,
            entries: &[wgpu::BindGroupEntry {
                binding: 3,
                resource: clear_values.as_entire_binding(),
            }],
        });

        let recorder = Rc::new(RefCell::new(Recorder::new(
            context.clone(),
            VERTEX_RING_SIZE,
            INDEX_RING_SIZE,
            CONSTANT_RING_SIZE,
        )));
        GraphicsDevice {
            context,
            recorder,
            surface: None,
            surface_config: None,
            window: 0,
            swap_width: 0,
            swap_height: 0,
            color_texture: None,
            color_view: None,
            depth_texture: None,
            depth_view: None,
            world: None,
            world_bound: false,
            screen_module,
            present_layout,
            present_pipeline_layout,
            present_pipelines: HashMap::new(),
            present_groups: None,
            clear_pipeline_layout,
            clear_pipelines: HashMap::new(),
            clear_group,
            gamma_texture,
            gamma_view,
            point_sampler,
            linear_sampler,
            clear_values,
            max_texture_size,
            width: 0,
            height: 0,
        }
    }

    fn create_sampler(
        device: &wgpu::Device,
        filter: wgpu::FilterMode,
        mip: wgpu::MipmapFilterMode,
    ) -> wgpu::Sampler {
        device.create_sampler(&wgpu::SamplerDescriptor {
            label: Some("screen"),
            address_mode_u: wgpu::AddressMode::ClampToEdge,
            address_mode_v: wgpu::AddressMode::ClampToEdge,
            address_mode_w: wgpu::AddressMode::ClampToEdge,
            mag_filter: filter,
            min_filter: filter,
            mipmap_filter: mip,
            lod_min_clamp: 0.0,
            lod_max_clamp: 32.0,
            compare: None,
            anisotropy_clamp: 1,
            border_color: None,
        })
    }

    pub fn sampled_or_decoded(&self, format: wgpu::TextureFormat) -> wgpu::TextureFormat {
        if self.can_sample(format) {
            format
        } else {
            COLOR_FORMAT
        }
    }

    pub fn can_sample(&self, format: wgpu::TextureFormat) -> bool {
        if format.is_compressed() && !self.context.compressed_blocks {
            return false;
        }
        let support = self.context.adapter.get_texture_format_features(format);
        support
            .allowed_usages
            .contains(wgpu::TextureUsages::TEXTURE_BINDING)
            && support
                .flags
                .contains(wgpu::TextureFormatFeatureFlags::FILTERABLE)
    }

    pub fn supports(&self, anti_aliasing: AntiAliasing, width: u32, height: u32) -> bool {
        let features = self.context.device.features();
        let flags = |format: wgpu::TextureFormat| {
            if features.contains(wgpu::Features::TEXTURE_ADAPTER_SPECIFIC_FORMAT_FEATURES) {
                self.context
                    .adapter
                    .get_texture_format_features(format)
                    .flags
            } else {
                format.guaranteed_format_features(features).flags
            }
        };
        let (samples, scale) = (anti_aliasing.samples(), anti_aliasing.scale());
        (scale == 1 || !cfg!(target_arch = "wasm32"))
            && width * scale <= self.max_texture_size
            && height * scale <= self.max_texture_size
            && (samples == 1
                || flags(COLOR_FORMAT)
                    .contains(wgpu::TextureFormatFeatureFlags::MULTISAMPLE_RESOLVE))
            && [COLOR_FORMAT, DEPTH_FORMAT]
                .into_iter()
                .all(|format| flags(format).sample_count_supported(samples))
    }

    /** Lists the distinct video modes of the main window's monitor. */
    fn read_modes() -> Vec<OutputMode> {
        let Some(window) = GameWindow::main() else {
            return Vec::new();
        };
        let mut modes = Vec::new();
        for mode in window.video_modes() {
            let entry = OutputMode {
                width: mode.width,
                height: mode.height,
                refresh_rate: mode.refresh_rate,
            };
            if !modes.contains(&entry) {
                modes.push(entry);
            }
        }

        modes
    }

    pub fn create_targets(
        &mut self,
        target_window: isize,
        width: u32,
        height: u32,
        anti_aliasing: AntiAliasing,
    ) -> bool {
        self.destroy_targets();
        self.width = width;
        self.height = height;

        let device = &self.context.device;
        if width > self.max_texture_size || height > self.max_texture_size {
            HResult::check(
                HResult::FAIL,
                &format!("create_texture(render target {width} x {height})"),
            );
            self.destroy_targets();
            return false;
        }
        let size = wgpu::Extent3d {
            width,
            height,
            depth_or_array_layers: 1,
        };
        let color_texture = device.create_texture(&wgpu::TextureDescriptor {
            label: Some("render target"),
            size,
            mip_level_count: 1,
            sample_count: 1,
            dimension: wgpu::TextureDimension::D2,
            format: COLOR_FORMAT,
            usage: wgpu::TextureUsages::RENDER_ATTACHMENT
                | wgpu::TextureUsages::TEXTURE_BINDING
                | wgpu::TextureUsages::COPY_SRC,
            view_formats: &[],
        });
        let depth_texture = device.create_texture(&wgpu::TextureDescriptor {
            label: Some("depth"),
            size,
            mip_level_count: 1,
            sample_count: 1,
            dimension: wgpu::TextureDimension::D2,
            format: DEPTH_FORMAT,
            usage: wgpu::TextureUsages::RENDER_ATTACHMENT,
            view_formats: &[],
        });
        self.color_view = Some(color_texture.create_view(&wgpu::TextureViewDescriptor::default()));
        self.depth_view = Some(depth_texture.create_view(&wgpu::TextureViewDescriptor::default()));
        self.color_texture = Some(color_texture);
        self.depth_texture = Some(depth_texture);
        self.world =
            (anti_aliasing != AntiAliasing::Off).then(|| self.create_world_target(anti_aliasing));

        if target_window != 0 && !self.create_swap_chain(target_window) {
            self.destroy_targets();
            return false;
        }
        self.bind_targets();
        self.color_view.is_some() && self.depth_view.is_some()
    }

    fn create_world_target(&self, anti_aliasing: AntiAliasing) -> WorldTarget {
        let scale = anti_aliasing.scale();
        let size = wgpu::Extent3d {
            width: self.width * scale,
            height: self.height * scale,
            depth_or_array_layers: 1,
        };
        let sampled = if scale > 1 {
            wgpu::TextureUsages::TEXTURE_BINDING
        } else {
            wgpu::TextureUsages::empty()
        };
        let target = |label, format, usage: wgpu::TextureUsages| {
            let texture = self
                .context
                .device
                .create_texture(&wgpu::TextureDescriptor {
                    label: Some(label),
                    size,
                    mip_level_count: 1,
                    sample_count: anti_aliasing.samples(),
                    dimension: wgpu::TextureDimension::D2,
                    format,
                    usage: wgpu::TextureUsages::RENDER_ATTACHMENT | usage,
                    view_formats: &[],
                });
            texture.create_view(&wgpu::TextureViewDescriptor::default())
        };
        let color = target("world target", COLOR_FORMAT, sampled);
        let depth = target("world depth", DEPTH_FORMAT, wgpu::TextureUsages::empty());
        let downsample = (scale > 1).then(|| {
            let group = self
                .context
                .device
                .create_bind_group(&wgpu::BindGroupDescriptor {
                    label: Some("downsample"),
                    layout: &self.present_layout,
                    entries: &[
                        wgpu::BindGroupEntry {
                            binding: 0,
                            resource: wgpu::BindingResource::TextureView(&color),
                        },
                        wgpu::BindGroupEntry {
                            binding: 1,
                            resource: wgpu::BindingResource::TextureView(&self.gamma_view),
                        },
                        wgpu::BindGroupEntry {
                            binding: 2,
                            resource: wgpu::BindingResource::Sampler(&self.point_sampler),
                        },
                    ],
                });
            (
                self.screen_pipeline(
                    "downsample",
                    "downsample_pixel_main",
                    COLOR_FORMAT,
                    &[("scale", scale as f64)],
                ),
                group,
            )
        });
        WorldTarget {
            color,
            depth,
            anti_aliasing,
            downsample,
        }
    }

    pub fn begin_world(&mut self) {
        if let Some(world) = &self.world {
            let (samples, scale) = (world.anti_aliasing.samples(), world.anti_aliasing.scale());
            self.recorder.borrow_mut().set_targets(
                Some(world.color.clone()),
                Some(world.depth.clone()),
                samples,
                scale,
                [self.width * scale, self.height * scale],
            );
            self.world_bound = true;
        }
    }

    pub fn end_world(&mut self) -> bool {
        if !std::mem::take(&mut self.world_bound) {
            return false;
        }
        if let (Some(world), Some(target)) = (&self.world, &self.color_view) {
            let mut recorder = self.recorder.borrow_mut();
            match &world.downsample {
                Some((pipeline, group)) => {
                    let viewport = Viewport {
                        width: self.width as f32,
                        height: self.height as f32,
                        min_depth: 0.0,
                        max_depth: 1.0,
                        ..Viewport::default()
                    };
                    recorder.present(target, pipeline, group, &viewport);
                }
                None => recorder.resolve(&world.color, target),
            }
        }
        self.bind_targets();
        true
    }

    fn create_swap_chain(&mut self, target_window: isize) -> bool {
        self.window = target_window;
        let (width, height) = self.client_size();
        if self.surface.is_none() {
            self.surface = Self::create_window_surface(&self.context.instance, target_window);
        }
        let Some(surface) = self.surface.as_ref() else {
            return false;
        };
        let capabilities = surface.get_capabilities(&self.context.adapter);
        let format = [
            wgpu::TextureFormat::Bgra8Unorm,
            wgpu::TextureFormat::Rgba8Unorm,
        ]
        .into_iter()
        .find(|format| capabilities.formats.contains(format))
        .or_else(|| {
            capabilities
                .formats
                .iter()
                .copied()
                .find(|format| format.remove_srgb_suffix() == *format)
        })
        .or_else(|| capabilities.formats.first().copied());
        let Some(format) = format else {
            HResult::check(
                HResult::FAIL,
                "create_swap_chain: the surface has no formats",
            );
            return false;
        };
        let alpha_mode = if capabilities
            .alpha_modes
            .contains(&wgpu::CompositeAlphaMode::Opaque)
        {
            wgpu::CompositeAlphaMode::Opaque
        } else {
            capabilities
                .alpha_modes
                .first()
                .copied()
                .unwrap_or(wgpu::CompositeAlphaMode::Auto)
        };
        let config = wgpu::SurfaceConfiguration {
            usage: wgpu::TextureUsages::RENDER_ATTACHMENT,
            format,
            width,
            height,
            present_mode: wgpu::PresentMode::Fifo,
            desired_maximum_frame_latency: 2,
            alpha_mode,
            view_formats: vec![],
            color_space: wgpu::SurfaceColorSpace::Auto,
        };
        surface.configure(&self.context.device, &config);
        self.surface_config = Some(config);
        self.swap_width = width;
        self.swap_height = height;
        true
    }

    fn client_size(&self) -> (u32, u32) {
        let mut client = Rect::default();
        user32::get_client_rect(self.window, &mut client);
        (1.max(client.right) as u32, 1.max(client.bottom) as u32)
    }

    pub fn destroy_targets(&mut self) {
        self.recorder.borrow_mut().submit();
        self.recorder
            .borrow_mut()
            .set_targets(None, None, 1, 1, [0, 0]);
        self.present_groups = None;
        self.surface_config = None;
        self.color_view = None;
        self.color_texture = None;
        self.depth_view = None;
        self.depth_texture = None;
        self.world = None;
        self.world_bound = false;
        self.window = 0;
        self.width = 0;
        self.height = 0;
    }

    pub fn bind_targets(&mut self) {
        self.recorder.borrow_mut().set_targets(
            self.color_view.clone(),
            self.depth_view.clone(),
            1,
            1,
            [self.width, self.height],
        );
    }

    pub fn clear_whole(&mut self, clear_color: bool, clear_depth: bool, color: u32, depth: f32) {
        let value = Self::color_of(color);
        let color = clear_color.then_some(wgpu::Color {
            r: value.x as f64,
            g: value.y as f64,
            b: value.z as f64,
            a: value.w as f64,
        });
        self.recorder
            .borrow_mut()
            .clear_whole(color, clear_depth.then_some(depth));
    }

    pub fn clear_area(
        &mut self,
        area: PixelRectangle,
        clear_color: bool,
        clear_depth: bool,
        color: u32,
        depth: f32,
    ) {
        let value = Self::color_of(color);
        let values = [value.x, value.y, value.z, value.w, depth, 0.0, 0.0, 0.0];
        self.recorder.borrow_mut().prepare_any_write();
        self.context
            .queue
            .write_buffer(&self.clear_values, 0, bytemuck::cast_slice(&values));

        let key = (clear_depth, clear_color, self.recorder.borrow().samples());
        if !self.clear_pipelines.contains_key(&key) {
            let pipeline = self.create_clear_pipeline(key);
            self.clear_pipelines
                .insert(key, (next_resource_id(), pipeline));
        }
        let viewport = Viewport {
            top_left_x: area.left as f32,
            top_left_y: area.top as f32,
            width: (area.right - area.left) as f32,
            height: (area.bottom - area.top) as f32,
            min_depth: 0.0,
            max_depth: 1.0,
        };
        let (id, pipeline) = &self.clear_pipelines[&key];
        self.recorder
            .borrow_mut()
            .draw_screen((*id, pipeline), &self.clear_group, &viewport);
    }

    fn create_clear_pipeline(
        &self,
        (clear_depth, clear_color, samples): (bool, bool, u32),
    ) -> wgpu::RenderPipeline {
        self.context
            .device
            .create_render_pipeline(&wgpu::RenderPipelineDescriptor {
                label: Some("clear"),
                layout: Some(&self.clear_pipeline_layout),
                vertex: wgpu::VertexState {
                    module: &self.screen_module,
                    entry_point: Some("screen_vertex_main"),
                    compilation_options: Default::default(),
                    buffers: &[],
                },
                fragment: Some(wgpu::FragmentState {
                    module: &self.screen_module,
                    entry_point: Some("clear_pixel_main"),
                    compilation_options: Default::default(),
                    targets: &[Some(wgpu::ColorTargetState {
                        format: COLOR_FORMAT,
                        blend: None,
                        write_mask: if clear_color {
                            wgpu::ColorWrites::ALL
                        } else {
                            wgpu::ColorWrites::empty()
                        },
                    })],
                }),
                primitive: wgpu::PrimitiveState {
                    cull_mode: None,
                    ..Default::default()
                },
                depth_stencil: Some(wgpu::DepthStencilState {
                    format: DEPTH_FORMAT,
                    depth_write_enabled: Some(clear_depth),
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
    }

    pub fn set_gamma_ramp(&mut self, ramp: Option<&[u16]>) {
        let mut texels = vec![0f32; 256 * 4];
        for entry in 0..256 {
            for channel in 0..3 {
                let value = match ramp {
                    Some(ramp) => ramp[channel * 256 + entry],
                    None => (entry * 257) as u16,
                };
                texels[entry * 4 + channel] = value as f32 / 65535.0;
            }
            texels[entry * 4 + 3] = 1.0;
        }
        self.recorder.borrow_mut().prepare_any_write();
        self.context.queue.write_texture(
            wgpu::TexelCopyTextureInfo {
                texture: &self.gamma_texture,
                mip_level: 0,
                origin: wgpu::Origin3d::ZERO,
                aspect: wgpu::TextureAspect::All,
            },
            bytemuck::cast_slice(&texels),
            wgpu::TexelCopyBufferLayout {
                offset: 0,
                bytes_per_row: Some(256 * 16),
                rows_per_image: Some(1),
            },
            wgpu::Extent3d {
                width: 256,
                height: 1,
                depth_or_array_layers: 1,
            },
        );
    }

    fn screen_pipeline(
        &self,
        label: &str,
        entry_point: &str,
        format: wgpu::TextureFormat,
        constants: &[(&str, f64)],
    ) -> wgpu::RenderPipeline {
        self.context
            .device
            .create_render_pipeline(&wgpu::RenderPipelineDescriptor {
                label: Some(label),
                layout: Some(&self.present_pipeline_layout),
                vertex: wgpu::VertexState {
                    module: &self.screen_module,
                    entry_point: Some("screen_vertex_main"),
                    compilation_options: Default::default(),
                    buffers: &[],
                },
                fragment: Some(wgpu::FragmentState {
                    module: &self.screen_module,
                    entry_point: Some(entry_point),
                    compilation_options: wgpu::PipelineCompilationOptions {
                        constants,
                        ..Default::default()
                    },
                    targets: &[Some(wgpu::ColorTargetState {
                        format,
                        blend: None,
                        write_mask: wgpu::ColorWrites::ALL,
                    })],
                }),
                primitive: wgpu::PrimitiveState {
                    cull_mode: None,
                    ..Default::default()
                },
                depth_stencil: None,
                multisample: Default::default(),
                multiview_mask: None,
                cache: None,
            })
    }

    fn present_pipeline(&mut self, format: wgpu::TextureFormat) -> &wgpu::RenderPipeline {
        if !self.present_pipelines.contains_key(&format) {
            let pipeline = self.screen_pipeline("present", "present_pixel_main", format, &[]);
            self.present_pipelines.insert(format, pipeline);
        }
        &self.present_pipelines[&format]
    }

    fn present_groups(&mut self) -> Option<&[wgpu::BindGroup; 2]> {
        if self.present_groups.is_none() {
            let color_view = self.color_view.as_ref()?;
            let group = |sampler: &wgpu::Sampler| {
                self.context
                    .device
                    .create_bind_group(&wgpu::BindGroupDescriptor {
                        label: Some("present"),
                        layout: &self.present_layout,
                        entries: &[
                            wgpu::BindGroupEntry {
                                binding: 0,
                                resource: wgpu::BindingResource::TextureView(color_view),
                            },
                            wgpu::BindGroupEntry {
                                binding: 1,
                                resource: wgpu::BindingResource::TextureView(&self.gamma_view),
                            },
                            wgpu::BindGroupEntry {
                                binding: 2,
                                resource: wgpu::BindingResource::Sampler(sampler),
                            },
                        ],
                    })
            };
            self.present_groups = Some([group(&self.point_sampler), group(&self.linear_sampler)]);
        }
        self.present_groups.as_ref()
    }

    pub fn present(&mut self, sync_interval: u32) -> i32 {
        if self.context.is_lost() {
            return ERROR_DEVICE_REMOVED;
        }
        if self.surface.is_none() || self.surface_config.is_none() {
            self.recorder.borrow_mut().submit();
            return HResult::OK;
        }

        let (width, height) = self.client_size();
        let present_mode = if sync_interval == 0 {
            wgpu::PresentMode::AutoNoVsync
        } else {
            wgpu::PresentMode::Fifo
        };
        let reconfigure = {
            let config = self
                .surface_config
                .as_mut()
                .expect("the surface is configured");
            let changed = width != self.swap_width
                || height != self.swap_height
                || config.present_mode != present_mode;
            config.width = width;
            config.height = height;
            config.present_mode = present_mode;
            changed
        };
        if reconfigure {
            self.recorder.borrow_mut().submit();
            let surface = self.surface.as_ref().expect("the surface exists");
            surface.configure(
                &self.context.device,
                self.surface_config
                    .as_ref()
                    .expect("the surface is configured"),
            );
            self.swap_width = width;
            self.swap_height = height;
        }

        let surface = self.surface.as_ref().expect("the surface exists");
        let mut current = surface.get_current_texture();
        if matches!(
            current,
            wgpu::CurrentSurfaceTexture::Outdated | wgpu::CurrentSurfaceTexture::Lost
        ) {
            surface.configure(
                &self.context.device,
                self.surface_config
                    .as_ref()
                    .expect("the surface is configured"),
            );
            current = surface.get_current_texture();
        }
        let frame = match current {
            wgpu::CurrentSurfaceTexture::Success(frame)
            | wgpu::CurrentSurfaceTexture::Suboptimal(frame) => frame,
            other => {
                self.recorder.borrow_mut().submit();
                let gone = matches!(
                    other,
                    wgpu::CurrentSurfaceTexture::Outdated | wgpu::CurrentSurfaceTexture::Lost
                );
                if matches!(other, wgpu::CurrentSurfaceTexture::Lost) {
                    self.surface = None;
                }
                return if gone { RESIZE_FAILED } else { HResult::OK };
            }
        };
        let format = frame.texture.format();
        let target = frame
            .texture
            .create_view(&wgpu::TextureViewDescriptor::default());

        let area = Rectangle::fitted(
            self.width as i32,
            self.height as i32,
            width as i32,
            height as i32,
        );
        let viewport = Viewport {
            top_left_x: area.x as f32,
            top_left_y: area.y as f32,
            width: area.width as f32,
            height: area.height as f32,
            min_depth: 0.0,
            max_depth: 1.0,
        };
        let point = area.width as u32 == self.width && area.height as u32 == self.height;
        self.present_pipeline(format);
        let groups = self.present_groups().cloned();
        if let Some(groups) = groups {
            let pipeline = &self.present_pipelines[&format];
            self.recorder.borrow_mut().present(
                &target,
                pipeline,
                &groups[if point { 0 } else { 1 }],
                &viewport,
            );
        }
        self.recorder.borrow_mut().submit();
        self.context.queue.present(frame);
        #[cfg(target_arch = "wasm32")]
        {
            let queue = self.context.queue.clone();
            liberty_platform::web::frame_submitted(move || {
                queue.submit([]);
            });
            self.context
                .queue
                .on_submitted_work_done(liberty_platform::web::frame_finished);
        }
        self.bind_targets();
        HResult::OK
    }

    #[cfg(feature = "testing")]
    pub fn present_offscreen(&mut self, ramp: Option<&[u16]>) -> Option<Vec<u8>> {
        self.set_gamma_ramp(ramp);
        let target = self
            .context
            .device
            .create_texture(&wgpu::TextureDescriptor {
                label: Some("present capture"),
                size: wgpu::Extent3d {
                    width: self.width,
                    height: self.height,
                    depth_or_array_layers: 1,
                },
                mip_level_count: 1,
                sample_count: 1,
                dimension: wgpu::TextureDimension::D2,
                format: COLOR_FORMAT,
                usage: wgpu::TextureUsages::RENDER_ATTACHMENT | wgpu::TextureUsages::COPY_SRC,
                view_formats: &[],
            });
        let view = target.create_view(&wgpu::TextureViewDescriptor::default());
        let viewport = Viewport {
            width: self.width as f32,
            height: self.height as f32,
            min_depth: 0.0,
            max_depth: 1.0,
            ..Viewport::default()
        };
        self.present_pipeline(COLOR_FORMAT);
        let groups = self.present_groups().cloned()?;
        let pipeline = &self.present_pipelines[&COLOR_FORMAT];
        self.recorder
            .borrow_mut()
            .present(&view, pipeline, &groups[0], &viewport);
        let pixels = self
            .recorder
            .borrow_mut()
            .read_texture(&target, self.width, self.height);
        self.set_gamma_ramp(None);
        self.bind_targets();
        pixels
    }

    pub fn read_frame(&mut self) -> Option<Vec<u8>> {
        let texture = self.color_texture.clone()?;
        let mut pixels =
            self.recorder
                .borrow_mut()
                .read_texture(&texture, self.width, self.height)?;
        let mut pixel = 3;
        while pixel < pixels.len() {
            pixels[pixel] = 0xFF;
            pixel += 4;
        }
        Some(pixels)
    }

    pub fn color_of(color: u32) -> Vec4 {
        Vec4::new(
            ((color >> 16) & 0xFF) as f32 / 255.0,
            ((color >> 8) & 0xFF) as f32 / 255.0,
            (color & 0xFF) as f32 / 255.0,
            (color >> 24) as f32 / 255.0,
        )
    }

    pub fn dispose(&mut self) {
        self.destroy_targets();
        self.surface = None;
    }
}
