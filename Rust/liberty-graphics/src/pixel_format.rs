use crate::GraphicsDevice;
use crate::resources::PixelLayout;

liberty_platform::open_enum! {
    pub struct PixelFormat(u32) {
        Unknown = 0,
        P8 = 1,
        R8G8B8 = 2,
        R5G6B5 = 3,
        X1R5G5B5 = 4,
        A4R4G4B4 = 5,
        A1R5G5B5 = 6,
        A8R8G8B8 = 7,
        X8R8G8B8 = 8,
        X4R4G4B4 = 9,
        A8 = 10,
        L8 = 11,
        A8L8 = 12,
        Dxt1 = 13,
        Dxt2 = 14,
        Dxt3 = 15,
        Dxt4 = 16,
        Dxt5 = 17,
    }
}

impl PixelFormat {
    pub fn bits(self) -> i32 {
        self.layout().bits
    }

    pub fn alpha_bits(self) -> i32 {
        if self == PixelFormat::Dxt1 {
            1
        } else {
            self.layout().alpha_mask.count_ones() as i32
        }
    }

    pub fn has_alpha(self) -> bool {
        self.alpha_bits() != 0 || (self >= PixelFormat::Dxt2 && self <= PixelFormat::Dxt5)
    }

    pub fn is_compressed(self) -> bool {
        self.block_size() != 0
    }

    pub(crate) fn layout(self) -> PixelLayout {
        match self {
            PixelFormat::R8G8B8 => PixelLayout::new(24, 0xFF0000, 0xFF00, 0xFF, 0),
            PixelFormat::A8R8G8B8 => PixelLayout::new(32, 0xFF0000, 0xFF00, 0xFF, 0xFF000000),
            PixelFormat::X8R8G8B8 => PixelLayout::new(32, 0xFF0000, 0xFF00, 0xFF, 0),
            PixelFormat::R5G6B5 => PixelLayout::new(16, 0xF800, 0x7E0, 0x1F, 0),
            PixelFormat::X1R5G5B5 => PixelLayout::new(16, 0x7C00, 0x3E0, 0x1F, 0),
            PixelFormat::A1R5G5B5 => PixelLayout::new(16, 0x7C00, 0x3E0, 0x1F, 0x8000),
            PixelFormat::A4R4G4B4 => PixelLayout::new(16, 0xF00, 0xF0, 0xF, 0xF000),
            PixelFormat::X4R4G4B4 => PixelLayout::new(16, 0xF00, 0xF0, 0xF, 0),
            PixelFormat::A8 => PixelLayout::new(8, 0, 0, 0, 0xFF),
            PixelFormat::P8 => PixelLayout::indexed(8),
            PixelFormat::L8 => PixelLayout::new(8, 0xFF, 0, 0, 0),
            PixelFormat::A8L8 => PixelLayout::new(16, 0xFF, 0, 0, 0xFF00),
            _ => PixelLayout::default(),
        }
    }

    pub(crate) fn block_size(self) -> i32 {
        match self {
            PixelFormat::Dxt1 => 8,
            PixelFormat::Dxt2 | PixelFormat::Dxt3 | PixelFormat::Dxt4 | PixelFormat::Dxt5 => 16,
            _ => 0,
        }
    }

    pub(crate) fn row_bytes(self, width: i32) -> i32 {
        let block_size = self.block_size();
        if block_size != 0 {
            1.max((width + 3) / 4) * block_size
        } else {
            width * self.layout().bytes()
        }
    }

    pub(crate) fn rows(self, height: i32) -> i32 {
        if self.is_compressed() {
            1.max((height + 3) / 4)
        } else {
            height
        }
    }

    pub(crate) fn level_size(self, width: i32, height: i32) -> i32 {
        self.row_bytes(width) * self.rows(height)
    }

    pub(crate) fn gpu_format(self, device: &GraphicsDevice) -> wgpu::TextureFormat {
        match self {
            PixelFormat::A8R8G8B8 => wgpu::TextureFormat::Bgra8Unorm,
            PixelFormat::X8R8G8B8 => wgpu::TextureFormat::Bgra8Unorm,
            PixelFormat::R5G6B5 => wgpu::TextureFormat::Bgra8Unorm,
            PixelFormat::A1R5G5B5 => wgpu::TextureFormat::Bgra8Unorm,
            PixelFormat::A4R4G4B4 => wgpu::TextureFormat::Bgra8Unorm,
            PixelFormat::A8 => wgpu::TextureFormat::Bgra8Unorm,
            PixelFormat::Dxt1 => device.sampled_or_decoded(wgpu::TextureFormat::Bc1RgbaUnorm),
            PixelFormat::Dxt2 | PixelFormat::Dxt3 => {
                device.sampled_or_decoded(wgpu::TextureFormat::Bc2RgbaUnorm)
            }
            PixelFormat::Dxt4 | PixelFormat::Dxt5 => {
                device.sampled_or_decoded(wgpu::TextureFormat::Bc3RgbaUnorm)
            }
            _ => wgpu::TextureFormat::Bgra8Unorm,
        }
    }

    pub(crate) fn same_bytes(self, gpu_format: wgpu::TextureFormat) -> bool {
        match self {
            PixelFormat::A8R8G8B8 => true,
            _ => self.is_compressed() && gpu_format != wgpu::TextureFormat::Bgra8Unorm,
        }
    }
}
