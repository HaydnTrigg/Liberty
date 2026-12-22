use liberty_files::utf::UtfEntry;
use liberty_graphics::TextureAddress;
use liberty_graphics::numerics::Vector4;

use crate::materials::MaterialTexture;

#[derive(Clone)]
pub struct MaterialReader {
    directory: UtfEntry,
}

impl MaterialReader {
    pub fn new(directory: UtfEntry) -> MaterialReader {
        MaterialReader { directory }
    }

    pub fn color(&self, name: &str, color: &mut Vector4) -> bool {
        let mut data = [0u8; 12];
        if !self.read(name, &mut data) {
            return false;
        }
        *color = Vector4::new(
            Self::single(&data, 0),
            Self::single(&data, 1),
            Self::single(&data, 2),
            color.w,
        );
        true
    }

    pub fn color4(&self, name: &str, color: &mut Vector4) -> bool {
        let mut data = [0u8; 16];
        if !self.read(name, &mut data) {
            return false;
        }
        *color = Vector4::new(
            Self::single(&data, 0),
            Self::single(&data, 1),
            Self::single(&data, 2),
            Self::single(&data, 3),
        );
        true
    }

    pub fn float(&self, name: &str, value: &mut f32) -> bool {
        let mut data = [0u8; 4];
        if !self.read(name, &mut data) {
            return false;
        }
        *value = Self::single(&data, 0);
        true
    }

    pub fn uint(&self, name: &str, value: &mut u32) -> bool {
        let mut data = [0u8; 4];
        if !self.read(name, &mut data) {
            return false;
        }
        *value = u32::from_le_bytes(data);
        true
    }

    pub fn texture(&self, name: &str, texture: &MaterialTexture, read_address_v: bool) {
        if let Some(text) = self.directory.read_all(&format!("{name}_name")) {
            let end = text
                .iter()
                .position(|&byte| byte == 0)
                .unwrap_or(text.len());
            texture.set_name(Some(text[..end].iter().map(|&byte| byte as char).collect()));
        }
        let mut data = [0u8; 4];
        if !self.read(&format!("{name}_flags"), &mut data) {
            return;
        }
        let flags = u32::from_le_bytes(data);
        texture.wrap_mode.set((data[0] as u32) >> 4);
        texture.address_u.set(TextureAddress((flags & 3) + 1));
        if read_address_v {
            texture
                .address_v
                .set(TextureAddress(((flags >> 2) & 3) + 1));
        }
    }

    fn read(&self, name: &str, data: &mut [u8]) -> bool {
        match self.directory.file(name) {
            Some(file) => file.read(data, 0) == data.len() as i32,
            None => false,
        }
    }

    fn single(data: &[u8], index: usize) -> f32 {
        f32::from_le_bytes(
            data[index * 4..index * 4 + 4]
                .try_into()
                .expect("four bytes"),
        )
    }
}
