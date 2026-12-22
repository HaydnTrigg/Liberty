use liberty_files::file_systems::FileSystem;

use crate::textures::Targa;

pub struct Bitmaps;

const FILE_HEADER_SIZE: usize = 14;

const INFO_HEADER_SIZE: usize = 40;

impl Bitmaps {
    pub(crate) fn extension(path: &str) -> &str {
        let name_start = path.rfind(['\\', '/']).map_or(0, |index| index + 1);
        let name = &path[name_start..];
        match name.rfind('.') {
            Some(index) => &name[index..],
            None => "",
        }
    }

    pub fn write(path: &str, pixels: &[u8], width: i32, height: i32, pitch: i32) -> bool {
        let extension = Self::extension(path);
        let is_bitmap = extension.eq_ignore_ascii_case(".bmp");
        let is_targa = extension.eq_ignore_ascii_case(".tga");
        if (!is_bitmap && !is_targa) || width <= 0 || height <= 0 {
            return false;
        }

        let bytes_per_pixel = if is_bitmap { 3 } else { 4 };
        let row_bytes = if is_bitmap {
            ((width * 3 + 3) & !3) as usize
        } else {
            (width * 4) as usize
        };
        let header_size = if is_bitmap {
            FILE_HEADER_SIZE + INFO_HEADER_SIZE
        } else {
            Targa::HEADER_SIZE as usize
        };
        let mut file = vec![0u8; header_size + row_bytes * height as usize];
        let length = file.len() as i32;
        {
            let header = &mut file[..header_size];
            if is_bitmap {
                header[0] = b'B';
                header[1] = b'M';
                header[2..6].copy_from_slice(&length.to_le_bytes());
                header[10..14].copy_from_slice(&(header_size as i32).to_le_bytes());
                header[14..18].copy_from_slice(&(INFO_HEADER_SIZE as i32).to_le_bytes());
                header[18..22].copy_from_slice(&width.to_le_bytes());
                header[22..26].copy_from_slice(&height.to_le_bytes());
                header[26..28].copy_from_slice(&1i16.to_le_bytes());
                header[28..30].copy_from_slice(&24i16.to_le_bytes());
                header[34..38].copy_from_slice(&((row_bytes as i32) * height).to_le_bytes());
            } else {
                header[2] = Targa::TRUE_COLOR_TYPE as u8;
                header[12..14].copy_from_slice(&(width as i16).to_le_bytes());
                header[14..16].copy_from_slice(&(height as i16).to_le_bytes());
                header[16] = 32;
                header[17] = 8;
            }
        }

        for row in 0..height as usize {
            let source_start = (height as usize - 1 - row) * pitch as usize;
            let source = &pixels[source_start..source_start + width as usize * 4];
            let destination_start = header_size + row * row_bytes;
            let destination = &mut file[destination_start..destination_start + row_bytes];
            for column in 0..width as usize {
                destination[column * bytes_per_pixel..(column + 1) * bytes_per_pixel]
                    .copy_from_slice(&source[column * 4..column * 4 + bytes_per_pixel]);
            }
        }

        FileSystem::write_all_bytes(path, &file).is_ok()
    }
}
