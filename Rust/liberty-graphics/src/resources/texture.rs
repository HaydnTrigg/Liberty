use std::cell::Cell;
use std::rc::Rc;

use liberty_platform::{Log, LogSeverity};

use crate::graphics_device::GraphicsDevice;
use crate::interop::{GpuContext, RecorderRef, next_resource_id};
use crate::resources::{BlockDecoder, PixelConversion};
use crate::{PixelFormat, PixelRectangle};

#[derive(Clone, Copy)]
struct Region {
    left: u32,
    top: u32,
}

pub(crate) struct Texture {
    context: Rc<GpuContext>,
    recorder: RecorderRef,
    id: u64,
    texture: Option<wgpu::Texture>,
    view: Option<wgpu::TextureView>,
    format: PixelFormat,
    width: i32,
    height: i32,
    levels: i32,
    is_cube: bool,
    gpu_format: wgpu::TextureFormat,
    is_decoded: bool,
    used: Rc<Cell<u64>>,
}

impl Texture {
    pub fn id(&self) -> u64 {
        self.id
    }

    pub fn format(&self) -> PixelFormat {
        self.format
    }

    pub fn width(&self) -> i32 {
        self.width
    }

    pub fn height(&self) -> i32 {
        self.height
    }

    pub fn levels(&self) -> i32 {
        self.levels
    }

    pub fn is_cube(&self) -> bool {
        self.is_cube
    }

    pub fn view(&self) -> Option<&wgpu::TextureView> {
        self.view.as_ref()
    }

    pub fn used(&self) -> &Rc<Cell<u64>> {
        &self.used
    }

    pub fn create(
        device: &GraphicsDevice,
        format: PixelFormat,
        width: i32,
        height: i32,
        levels: i32,
        cube: bool,
    ) -> Option<Texture> {
        if width <= 0 || height <= 0 || format == PixelFormat::Unknown {
            return None;
        }
        let full_chain = 1 + (31 - (width.max(height) as u32).leading_zeros()) as i32;
        let levels = if levels <= 0 {
            full_chain
        } else {
            levels.min(full_chain)
        };

        let mut gpu_format = format.gpu_format(device);
        let mut decoded = false;
        if format.is_compressed() && (width % 4 != 0 || height % 4 != 0) {
            Log::once(
                LogSeverity::Notice,
                &format!("Texture decoded {width}x{height}"),
                &format!(
                    "Liberty.Graphics: a {format} texture of {width} x {height} is held decoded (block formats need multiples of 4)"
                ),
            );
            gpu_format = wgpu::TextureFormat::Bgra8Unorm;
            decoded = true;
        } else if format.is_compressed() && gpu_format == wgpu::TextureFormat::Bgra8Unorm {
            Log::once(
                LogSeverity::Notice,
                "Texture decoded blocks",
                "Liberty.Graphics: the device cannot sample block compressed textures; they are held decoded",
            );
            decoded = true;
        }

        let maximum = device.context().device.limits().max_texture_dimension_2d as i32;
        if width > maximum || height > maximum {
            Log::warning(&format!(
                "Liberty.Graphics: create_texture({width} x {height} {format}) failed: larger than {maximum}"
            ));
            return None;
        }
        let texture = device
            .context()
            .device
            .create_texture(&wgpu::TextureDescriptor {
                label: Some("texture"),
                size: wgpu::Extent3d {
                    width: width as u32,
                    height: height as u32,
                    depth_or_array_layers: if cube { 6 } else { 1 },
                },
                mip_level_count: levels as u32,
                sample_count: 1,
                dimension: wgpu::TextureDimension::D2,
                format: gpu_format,
                usage: wgpu::TextureUsages::TEXTURE_BINDING | wgpu::TextureUsages::COPY_DST,
                view_formats: &[],
                texture_binding_view_dimension: Some(if cube {
                    wgpu::TextureViewDimension::Cube
                } else {
                    wgpu::TextureViewDimension::D2
                }),
            });
        let view = texture.create_view(&wgpu::TextureViewDescriptor {
            label: Some("texture"),
            dimension: Some(if cube {
                wgpu::TextureViewDimension::Cube
            } else {
                wgpu::TextureViewDimension::D2
            }),
            base_mip_level: 0,
            mip_level_count: Some(levels as u32),
            ..Default::default()
        });
        Some(Texture {
            context: device.context().clone(),
            recorder: device.recorder().clone(),
            id: next_resource_id(),
            texture: Some(texture),
            view: Some(view),
            format,
            width,
            height,
            levels,
            is_cube: cube,
            gpu_format,
            is_decoded: decoded,
            used: Rc::new(Cell::new(0)),
        })
    }

    pub fn level_width(&self, level: i32) -> i32 {
        1.max(self.width >> level)
    }

    pub fn level_height(&self, level: i32) -> i32 {
        1.max(self.height >> level)
    }

    pub fn try_subsurface(&self, subsurface: u32, face: &mut i32, level: &mut i32) -> bool {
        *face = if self.is_cube { subsurface as i32 } else { 0 };
        *level = if self.is_cube { 0 } else { subsurface as i32 };
        subsurface < if self.is_cube { 6 } else { self.levels as u32 }
    }

    pub fn upload_level(&self, face: i32, level: i32, pixels: &[u8], pitch: i32) {
        self.upload(
            face,
            level,
            self.level_width(level),
            self.level_height(level),
            None,
            pixels,
            pitch,
        );
    }

    pub fn upload_area(&self, level: i32, area: PixelRectangle, pixels: &[u8], pitch: i32) -> bool {
        if self.is_decoded || self.format == PixelFormat::P8 || self.format.is_compressed() {
            Log::once(
                LogSeverity::Warning,
                &format!("Texture region {}", self.format),
                &format!(
                    "Liberty.Graphics: a region of a {} texture cannot be written",
                    self.format
                ),
            );
            return false;
        }
        let region = Region {
            left: area.left as u32,
            top: area.top as u32,
        };
        self.upload(
            0,
            level,
            area.right - area.left,
            area.bottom - area.top,
            Some(region),
            pixels,
            pitch,
        );
        true
    }

    #[allow(clippy::too_many_arguments)]
    fn upload(
        &self,
        face: i32,
        level: i32,
        width: i32,
        height: i32,
        region: Option<Region>,
        pixels: &[u8],
        pitch: i32,
    ) {
        let Some(texture) = self.texture.as_ref() else {
            panic!("The texture is disposed.");
        };
        if width <= 0 || height <= 0 {
            return;
        }
        self.recorder.borrow_mut().prepare_write(self.used.get());
        let origin = wgpu::Origin3d {
            x: region.map_or(0, |area| area.left),
            y: region.map_or(0, |area| area.top),
            z: face as u32,
        };
        if self.format.same_bytes(self.gpu_format) && !self.is_decoded {
            let compressed = self.format.is_compressed();
            let (copy_width, copy_height, rows) = if compressed {
                (
                    ((width + 3) / 4 * 4) as u32,
                    ((height + 3) / 4 * 4) as u32,
                    self.format.rows(height) as u32,
                )
            } else {
                (width as u32, height as u32, height as u32)
            };
            self.context.queue.write_texture(
                wgpu::TexelCopyTextureInfo {
                    texture,
                    mip_level: level as u32,
                    origin,
                    aspect: wgpu::TextureAspect::All,
                },
                pixels,
                wgpu::TexelCopyBufferLayout {
                    offset: 0,
                    bytes_per_row: Some(pitch as u32),
                    rows_per_image: Some(rows),
                },
                wgpu::Extent3d {
                    width: copy_width,
                    height: copy_height,
                    depth_or_array_layers: 1,
                },
            );
            return;
        }

        let mut expanded = vec![0u8; (width * height * 4) as usize];
        if self.is_decoded {
            BlockDecoder::decode(self.format, pixels, width, height, &mut expanded);
        } else if Self::sampled_natively(self.format) {
            Self::expand_unorm(&mut expanded, width, height, pixels, pitch, self.format);
        } else {
            PixelConversion::convert(
                &mut expanded,
                width,
                height,
                width * 4,
                PixelFormat::A8R8G8B8.layout(),
                pixels,
                width,
                height,
                pitch,
                self.format.layout(),
                &[],
                &[],
            );
        }
        self.context.queue.write_texture(
            wgpu::TexelCopyTextureInfo {
                texture,
                mip_level: level as u32,
                origin,
                aspect: wgpu::TextureAspect::All,
            },
            &expanded,
            wgpu::TexelCopyBufferLayout {
                offset: 0,
                bytes_per_row: Some(width as u32 * 4),
                rows_per_image: Some(height as u32),
            },
            wgpu::Extent3d {
                width: width as u32,
                height: height as u32,
                depth_or_array_layers: 1,
            },
        );
    }

    fn sampled_natively(format: PixelFormat) -> bool {
        format == PixelFormat::R5G6B5
            || format == PixelFormat::A1R5G5B5
            || format == PixelFormat::A4R4G4B4
    }

    fn unorm_channel(pixel: u32, mask: u32) -> u8 {
        if mask == 0 {
            return 0xFF;
        }
        let maximum = mask >> mask.trailing_zeros();
        let value = (pixel & mask) >> mask.trailing_zeros();
        let half = f32::from_bits((value as f32 / maximum as f32).to_bits() & !0x1FFF);
        (half * 255.0).round_ties_even() as u8
    }

    fn expand_unorm(
        destination: &mut [u8],
        width: i32,
        height: i32,
        source: &[u8],
        pitch: i32,
        format: PixelFormat,
    ) {
        let layout = format.layout();
        for y in 0..height as usize {
            for x in 0..width as usize {
                let at = y * pitch as usize + x * 2;
                let pixel = u16::from_le_bytes([source[at], source[at + 1]]) as u32;
                let to = (y * width as usize + x) * 4;
                destination[to] = Self::unorm_channel(pixel, layout.blue_mask);
                destination[to + 1] = Self::unorm_channel(pixel, layout.green_mask);
                destination[to + 2] = Self::unorm_channel(pixel, layout.red_mask);
                destination[to + 3] = Self::unorm_channel(pixel, layout.alpha_mask);
            }
        }
    }
}
