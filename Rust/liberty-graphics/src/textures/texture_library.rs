use std::cell::RefCell;
use std::rc::{Rc, Weak};

use indexmap::{IndexMap, IndexSet};
use liberty_files::profile::ProfileSection;
use liberty_files::text::AsciiLowerCaseKey;
use liberty_files::utf::UtfEntry;
use liberty_platform::{DacomCrc, Log, LogSeverity};

use crate::resources::{Dds, DdsHeader};
use crate::textures::{
    FormatMaps, FrameRecord, Targa, TargaHeader, TextureLease, TextureObject, TextureReference,
    TextureSet,
};
use crate::{PipelineTexture, PixelFormat, RenderPipelineRef};

pub type TextureLibraryRef = Rc<RefCell<TextureLibrary>>;

const USE_LAST: u32 = 1;

const TEXTURE_DIRECTORY: &str = "Texture library";
const ANIMATION_DIRECTORY: &str = "Animation library";

const SEARCH_DIRECTORIES: [Option<&str>; 3] =
    [None, Some(TEXTURE_DIRECTORY), Some(ANIMATION_DIRECTORY)];

const MAX_TEXTURE_SIZE: u32 = 2048;

const SQUARE_WHEN_NEEDED: u32 = 1;

const ALWAYS_SQUARE: u32 = 2;

const FRAME_RECORD_SIZE: usize = 20;

pub struct TextureLibrary {
    self_ref: Weak<RefCell<TextureLibrary>>,
    pipeline: RenderPipelineRef,
    format_maps: FormatMaps,
    lod_load: bool,
    lod_load_bias: f32,
    lod_load_scale: f32,
    power_of_two: bool,
    always_square: bool,
    use_last: bool,
    textures: Vec<TextureObject>,
    names: IndexMap<AsciiLowerCaseKey, TextureObject>,
    crcs: IndexMap<u32, TextureObject>,
    references: IndexSet<TextureReference>,
    animated_references: IndexSet<TextureReference>,
    libraries: IndexSet<TextureSet>,
    lod_load_min: u32,
}

impl TextureLibrary {
    pub fn new(
        profile: &ProfileSection,
        format_maps: &ProfileSection,
        pipeline: &RenderPipelineRef,
    ) -> TextureLibraryRef {
        Rc::new_cyclic(|self_ref| {
            RefCell::new(TextureLibrary {
                self_ref: self_ref.clone(),
                pipeline: pipeline.clone(),
                format_maps: FormatMaps::new(format_maps),
                lod_load: profile.get_bool("TEXTURE_LOD_LOAD", true),
                lod_load_bias: profile.get_float("TEXTURE_LOD_LOAD_BIAS", 0.0),
                lod_load_scale: profile.get_float("TEXTURE_LOD_LOAD_SCALE", 1.0),
                lod_load_min: profile.get_unsigned("TEXTURE_LOD_LOAD_MIN", 0),
                always_square: profile.get_unsigned("TEXTURE_DIM_SQUARE", SQUARE_WHEN_NEEDED)
                    == ALWAYS_SQUARE,
                power_of_two: matches!(profile.get_unsigned("TEXTURE_DIM_POW2", 1), 1 | 2),
                use_last: profile.get_unsigned("TEXTURE_LOAD_MODE", 0) == USE_LAST,
                textures: Vec::new(),
                names: IndexMap::new(),
                crcs: IndexMap::new(),
                references: IndexSet::new(),
                animated_references: IndexSet::new(),
                libraries: IndexSet::new(),
            })
        })
    }

    pub fn lod_load_min(&self) -> u32 {
        self.lod_load_min
    }

    pub fn set_lod_load_min(&mut self, value: u32) {
        self.lod_load_min = value;
    }

    fn key(name: &str) -> AsciiLowerCaseKey {
        AsciiLowerCaseKey::new(name)
    }

    pub(crate) fn release_set(&mut self, library: &TextureSet) {
        if self.libraries.shift_remove(library) {
            for reference in library.references() {
                self.release_reference(reference);
            }
        }
        let unused: Vec<TextureObject> = self
            .textures
            .iter()
            .filter(|texture| texture.reference_count() <= 0)
            .cloned()
            .collect();
        for texture in unused {
            texture.pipeline_texture().dispose();
            let name = texture.name();
            self.crcs.shift_remove(&DacomCrc::compute_str(&name));
            self.names.shift_remove(&Self::key(&name));
            texture.set_loaded(false);
        }
        self.textures.retain(|texture| texture.loaded());
    }

    pub fn update(&mut self, milliseconds: f32) {
        for reference in self.animated_references.iter() {
            reference.update(milliseconds);
        }
    }

    pub fn acquire_crc(&mut self, crc: u32) -> TextureLease {
        match self.crcs.get(&crc).cloned() {
            Some(found) => self.acquire(&found),
            None => TextureLease::none(),
        }
    }

    pub fn acquire(&mut self, texture: &TextureObject) -> TextureLease {
        if !texture.loaded() {
            return TextureLease::new(None, texture.clone());
        }
        texture.add_reference();
        TextureLease::new(Some(self.self_ref.clone()), texture.clone())
    }

    pub fn create_reference_crc(&mut self, crc: u32) -> TextureReference {
        match self.crcs.get(&crc).cloned() {
            Some(found) => self.create_reference(&found),
            None => TextureReference::none(),
        }
    }

    fn create_reference(&mut self, texture: &TextureObject) -> TextureReference {
        if !texture.loaded() {
            return TextureReference::none();
        }
        texture.add_reference();
        let reference = TextureReference::new(Some(self.self_ref.clone()), texture.clone());
        self.references.insert(reference.clone());
        if texture.frames_count() > 1 {
            self.animated_references.insert(reference.clone());
        }
        reference
    }

    pub(crate) fn release_object(&mut self, texture: &TextureObject) {
        if texture.loaded() {
            self.release_texture(Some(texture), true);
        }
    }

    pub(crate) fn release_reference(&mut self, reference: &TextureReference) {
        if self.references.shift_remove(reference) {
            self.release_texture(Some(reference.texture()), true);
            self.animated_references.shift_remove(reference);
        }
    }

    pub fn choose_format(&self, source: PixelFormat, format: &mut PixelFormat) -> bool {
        self.format_maps.choose(source, format)
    }

    fn add(&mut self, name: &str) -> TextureObject {
        let texture = TextureObject::new(name);
        texture.set_loaded(true);
        self.textures.push(texture.clone());
        texture
    }

    fn build_normal_texture(
        &mut self,
        pipeline_texture: &PipelineTexture,
        name: &str,
        texture: &mut TextureObject,
        add_reference: bool,
    ) -> bool {
        let mut built = false;
        let named = self.names.get(&Self::key(name)).cloned();
        match named {
            Some(named) if named.loaded() => {
                *texture = named;
                if self.use_last {
                    Self::make_normal(texture, pipeline_texture, name);
                    built = true;
                }
            }
            _ => {
                *texture = self.add(name);
                Self::make_normal(texture, pipeline_texture, name);
                self.insert_name(name, texture);
                built = true;
            }
        }
        if add_reference {
            texture.add_reference();
        }
        built
    }

    fn make_normal(texture: &TextureObject, pipeline_texture: &PipelineTexture, name: &str) {
        {
            let mut data = texture.data_mut();
            data.pipeline_texture = pipeline_texture.clone();
            data.name = name.to_string();
        }
        texture.set_frame_index(0, 0);
        texture.set_frame_rectangle(0, 0.0, 0.0, 1.0, 1.0);
        texture.data_mut().frames_per_second = 0.0;
        texture.set_frame_texture(0, texture);
    }

    fn insert_name(&mut self, name: &str, texture: &TextureObject) {
        self.names
            .entry(Self::key(name))
            .or_insert_with(|| texture.clone());
        self.crcs
            .insert(DacomCrc::compute_str(name), texture.clone());
    }

    fn release_texture(&mut self, texture: Option<&TextureObject>, remove: bool) {
        let Some(texture) = texture else {
            return;
        };
        if texture.frames_count() > 1 {
            let frame_textures = texture.data().frame_textures.clone();
            for frame_texture in frame_textures.iter() {
                self.release_texture(frame_texture.as_ref(), remove);
            }
        }
        texture.data_mut().reference_count -= 1;
        let name = texture.name();
        if texture.reference_count() > 0 || !remove {
            return;
        }
        let Some(named) = self.names.get(&Self::key(&name)).cloned() else {
            return;
        };
        if !named.loaded() {
            return;
        }
        named.pipeline_texture().dispose();
        named.set_loaded(false);
        if let Some(index) = self.textures.iter().position(|texture| *texture == named) {
            self.textures.remove(index);
        }
        self.crcs.shift_remove(&DacomCrc::compute_str(&name));
        self.names.shift_remove(&Self::key(&name));
    }

    pub fn load_library(&mut self, directory: Option<&UtfEntry>) -> TextureSet {
        match Self::required(directory, "LoadLibrary") {
            Some(found) => self.load_library_from(found),
            None => TextureSet::none(),
        }
    }

    pub fn load_texture(&mut self, directory: Option<&UtfEntry>, name: Option<&str>) -> bool {
        let Some(found) = Self::required(directory, "LoadTexture") else {
            return false;
        };
        let Some(name) = name else {
            return false;
        };
        let mut texture = TextureObject::none();
        self.load_texture_entry(found, name, &mut texture, false)
    }

    fn required<'a>(directory: Option<&'a UtfEntry>, call: &str) -> Option<&'a UtfEntry> {
        if directory.is_none() {
            Log::warning(&format!("TextureLibrary: no UTF file passed to {call}"));
        }
        directory
    }

    fn load_library_from(&mut self, directory: &UtfEntry) -> TextureSet {
        let Some(library) = directory.directory(TEXTURE_DIRECTORY) else {
            return TextureSet::none();
        };
        let mut references = Vec::new();
        for entry in library.children() {
            let name = entry.name();
            if name.starts_with('.') {
                continue;
            }
            let mut texture = TextureObject::none();
            if !self.load_texture_entry(&library, &name, &mut texture, false) {
                Log::warning(&format!("failed to load '{name}'"));
            } else {
                let reference = self.create_reference(&texture);
                if reference != TextureReference::none() {
                    references.push(reference);
                }
            }
        }
        let loaded = TextureSet::new(Some(self.self_ref.clone()), references);
        self.libraries.insert(loaded.clone());
        loaded
    }

    fn load_texture_entry(
        &mut self,
        directory: &UtfEntry,
        path: &str,
        texture: &mut TextureObject,
        add_reference: bool,
    ) -> bool {
        let name = Self::file_name_part(path).to_string();
        *texture = TextureObject::none();
        if let Some(existing) = self.names.get(&Self::key(&name)).cloned() {
            *texture = existing.clone();
            if add_reference && existing.loaded() {
                existing.add_reference();
            }
            if !self.use_last {
                return true;
            }
        }

        for subdirectory in SEARCH_DIRECTORIES {
            let search = match subdirectory {
                None => Some(directory.clone()),
                Some(subdirectory) => directory.directory(subdirectory),
            };
            let Some(from) = search else {
                continue;
            };
            let Some(entry) = from.child(path) else {
                continue;
            };
            if !entry.is_directory() {
                Log::warning(&format!(
                    "load texture: file contains an old or unknown format, ignoring\n{name}"
                ));
                return false;
            }
            let mut value = 0;
            if Self::read_u32(&entry, "Texture count", &mut value) {
                return self.load_animated(directory, &entry, &name, texture, add_reference);
            }
            if Self::read_u32(&entry, "Filename", &mut value) {
                Log::once(
                    LogSeverity::Warning,
                    "TextureLibrary external reference",
                    "TextureLibrary: textures of external files are not supported",
                );
                return false;
            }
            return self.load_normal(&entry, &name, texture, add_reference);
        }
        false
    }

    fn load_normal(
        &mut self,
        directory: &UtfEntry,
        name: &str,
        texture: &mut TextureObject,
        add_reference: bool,
    ) -> bool {
        let pipeline_texture;
        let mut value = 0;
        if let Some(mips) = directory.file("MIPS") {
            pipeline_texture = self.load_dds(&mips, name);
        } else if directory.directory("MIP0").is_some()
            || Self::read_u32(directory, "Image X size", &mut value)
        {
            Log::warning(&format!(
                "TextureLibrary: '{name}' is in a format older than Freelancer's, which is not supported"
            ));
            return false;
        } else if let levels @ 1.. = self.targa_level_count(directory) {
            return self.load_targa(directory, name, levels, texture, add_reference);
        } else if let Some(cube) = directory.file("CUBE") {
            pipeline_texture = self.load_cube(&cube);
        } else {
            Log::warning(&format!(
                "load texture: file contains an old or unknown format, ignoring\n{name}"
            ));
            return false;
        }
        if pipeline_texture == PipelineTexture::none() {
            return false;
        }
        if !self.build_normal_texture(&pipeline_texture, name, texture, add_reference) {
            pipeline_texture.dispose();
        }
        true
    }

    fn load_animated(
        &mut self,
        parent: &UtfEntry,
        animation: &UtfEntry,
        name: &str,
        animated: &mut TextureObject,
        add_reference: bool,
    ) -> bool {
        let mut count = 0;
        if !Self::read_u32(animation, "Texture count", &mut count) {
            return false;
        }
        let mut children: Vec<TextureObject> = Vec::new();
        for index in 0..count {
            let mut child = TextureObject::none();
            let loaded =
                self.load_texture_entry(parent, &format!("{name}_{index}"), &mut child, true);
            children.push(child);
            if !loaded {
                for child in &children[..index as usize] {
                    if child.loaded() {
                        let child = child.clone();
                        self.release_texture(Some(&child), true);
                    }
                }
                return false;
            }
        }

        let mut rate = 0.0;
        let frames_per_second = if Self::read_single(animation, "FPS", &mut rate) {
            rate
        } else {
            24.0
        };
        let mut frame_count = 0;
        if !Self::read_u32(animation, "Frame count", &mut frame_count) {
            return false;
        }
        let rectangles_size = frame_count as i64 * FRAME_RECORD_SIZE as i64;
        let Some(rectangles_file) = animation
            .file("Frame rects")
            .filter(|file| file.size() as i64 >= rectangles_size)
        else {
            return false;
        };
        let mut rectangles = vec![0u8; rectangles_size as usize];
        if rectangles_file.read(&mut rectangles, 0) as i64 != rectangles.len() as i64 {
            return false;
        }

        let texture = self.add(name);
        *animated = texture.clone();
        for frame in 0..frame_count as usize {
            let record = &rectangles[frame * FRAME_RECORD_SIZE..(frame + 1) * FRAME_RECORD_SIZE];
            let word = |offset: usize| {
                [
                    record[offset],
                    record[offset + 1],
                    record[offset + 2],
                    record[offset + 3],
                ]
            };
            texture.data_mut().frames.push(FrameRecord {
                texture_index: u32::from_le_bytes(word(0)),
                u0: f32::from_le_bytes(word(4)),
                v0: f32::from_le_bytes(word(8)),
                u1: f32::from_le_bytes(word(12)),
                v1: f32::from_le_bytes(word(16)),
            });
        }
        texture.data_mut().frames_per_second = frames_per_second;
        for (index, child) in children.iter().enumerate() {
            if child.loaded() {
                texture.set_frame_texture(index, child);
                self.release_texture(Some(child), false);
            } else {
                texture.data_mut().frame_textures.push(None);
            }
        }
        self.insert_name(name, &texture);
        if add_reference {
            texture.add_reference();
        }
        true
    }

    fn load_dds(&mut self, mips: &UtfEntry, name: &str) -> PipelineTexture {
        let Some(file) = Self::rent(mips) else {
            return PipelineTexture::none();
        };
        self.load_dds_levels(name, &file)
    }

    fn load_dds_levels(&mut self, name: &str, bytes: &[u8]) -> PipelineTexture {
        let size = bytes.len() as i64;
        let mut header = DdsHeader::default();
        if !Dds::try_read_header(bytes, &mut header) {
            Log::warning(&format!("LoadDdsLevels: {name}: couldnt load dds info!"));
            return PipelineTexture::none();
        }

        let four_cc = Dds::dxt_format(header.four_cc);
        let source = header.format;
        let compressed = header.compressed();
        let mut level_size: u32 = if compressed {
            header.pitch
        } else {
            header.height.wrapping_mul(header.pitch)
        };
        let mut minimum_size: u32 = 1;
        if compressed {
            minimum_size = four_cc.block_size() as u32;
            if minimum_size == 0 {
                Log::warning(&format!("LoadDdsLevels: {name}: unknown dds format!"));
                return PipelineTexture::none();
            }
        }

        let mut width = header.width;
        let mut height = header.height;
        let mut skip = 0;
        let mut levels = 1;
        if self.lod_load {
            skip = self.lod_load_skip(&mut width, &mut height);
            if header.file_levels() <= skip {
                return PipelineTexture::none();
            }
            levels = header.file_levels() - skip;
        }
        let (texture_width, texture_height) = self.massage_dimensions(width, height);
        let mut format = PixelFormat::Unknown;
        self.format_maps.choose(source, &mut format);
        let texture = self.pipeline.borrow_mut().create_texture(
            texture_width as i32,
            texture_height as i32,
            format,
            levels as i32,
        );
        if texture == PipelineTexture::none() {
            Log::warning(&format!("LoadDdsLevels: {name}: failed to create texture!"));
            return PipelineTexture::none();
        }

        let mut offset: i64 = Dds::HEADER_SIZE as i64;
        let mut level_width = header.width;
        let mut level_height = header.height;
        let next = |offset: &mut i64,
                    level_size: &mut u32,
                    level_width: &mut u32,
                    level_height: &mut u32| {
            *offset += *level_size as i64;
            *level_size = (*level_size >> 2).max(minimum_size);
            *level_width = (*level_width >> 1).max(1);
            *level_height = (*level_height >> 1).max(1);
        };

        for _ in 0..skip {
            next(
                &mut offset,
                &mut level_size,
                &mut level_width,
                &mut level_height,
            );
        }
        for level in 0..levels {
            let blocks_wide = level_width.wrapping_add(3) >> 2;
            let stride: u32 = if compressed {
                level_size.checked_div(blocks_wide).unwrap_or(0)
            } else {
                level_width.wrapping_mul(header.bit_count >> 3)
            };
            let needed: i64 = if compressed {
                (level_size as i64)
                    .max(four_cc.level_size(level_width as i32, level_height as i32) as i64)
            } else {
                stride as i64 * level_height as i64
            };
            let level_bytes: &[u8] = if offset <= size {
                &bytes[offset as usize..]
            } else {
                &[]
            };
            let padded: Vec<u8>;
            let level_bytes = if (level_bytes.len() as i64) < needed {
                Log::once(
                    LogSeverity::Warning,
                    &format!("TextureLibrary short {name}"),
                    &format!("TextureLibrary: '{name}' has fewer bytes than its levels need"),
                );
                let mut extended = vec![0u8; needed as usize];
                extended[..level_bytes.len()].copy_from_slice(level_bytes);
                padded = extended;
                &padded[..]
            } else {
                level_bytes
            };
            let set = self.pipeline.borrow_mut().set_texture_level(
                &texture,
                level,
                level_width as i32,
                level_height as i32,
                stride as i32,
                source,
                level_bytes,
                &[],
                &[],
            );
            if !set {
                Log::warning(&format!(
                    "LoadDdsLevels: {name}: dx couldnt load mip {} !",
                    skip + level
                ));
                texture.dispose();
                return PipelineTexture::none();
            }
            next(
                &mut offset,
                &mut level_size,
                &mut level_width,
                &mut level_height,
            );
        }
        texture
    }

    fn load_targa(
        &mut self,
        directory: &UtfEntry,
        name: &str,
        level_count: u32,
        texture: &mut TextureObject,
        add_reference: bool,
    ) -> bool {
        let mut pipeline_texture = PipelineTexture::none();
        let mut width: u32 = 0;
        let mut height: u32 = 0;
        let mut set: u32 = 0;
        let mut read: u32 = 0;
        while set == 0 || read < level_count {
            let Some(level) = directory.file(&format!("MIP{set}")) else {
                if set == 0 {
                    return false;
                }
                read = read.wrapping_add(1);
                continue;
            };
            let Some(bytes) = Self::rent(&level) else {
                return false;
            };
            let header = TargaHeader::new(&bytes);
            if !header.is_valid() {
                if set == 0 {
                    return false;
                }
            } else {
                if set == 0 {
                    width = header.width as u32;
                    height = header.height as u32;
                    if width > self.lod_load_min && height > self.lod_load_min {
                        let start = level_count
                            - ((self.lod_load_scale * level_count as f32
                                + self.lod_load_bias
                                + 0.5f32) as u32)
                                .min(level_count);
                        read = (level_count - 1).min(start);
                        width = width.wrapping_shr(read);
                        height = height.wrapping_shr(read);
                    }
                }
                if width <= MAX_TEXTURE_SIZE && height <= MAX_TEXTURE_SIZE {
                    let image = Targa::decode(&bytes, &header, width as i32, height as i32);
                    if set == 0 {
                        let mut format = PixelFormat::Unknown;
                        self.format_maps.choose(image.format, &mut format);
                        let (texture_width, texture_height) =
                            self.massage_dimensions(width, height);
                        pipeline_texture = self.pipeline.borrow_mut().create_texture(
                            texture_width as i32,
                            texture_height as i32,
                            format,
                            level_count.wrapping_sub(read) as i32,
                        );
                        if pipeline_texture == PipelineTexture::none() {
                            return false;
                        }
                    }
                    self.pipeline.borrow_mut().set_texture_level(
                        &pipeline_texture,
                        set,
                        width as i32,
                        height as i32,
                        image.stride,
                        image.format,
                        &image.pixels,
                        &[],
                        &image.palette,
                    );
                    set += 1;
                }
            }
            width >>= 1;
            height >>= 1;
            read = read.wrapping_add(1);
        }

        if !self.build_normal_texture(&pipeline_texture, name, texture, add_reference) {
            pipeline_texture.dispose();
        }
        true
    }

    fn load_cube(&mut self, cube: &UtfEntry) -> PipelineTexture {
        let Some(file) = Self::rent(cube) else {
            Log::warning("LoadCube: could not read the CUBE");
            return PipelineTexture::none();
        };
        let loaded = self.pipeline.borrow_mut().load_dds(&file, true);
        if loaded == PipelineTexture::none() {
            Log::warning("LoadCube: CUBE could not be loaded");
        }
        loaded
    }

    fn targa_level_count(&self, directory: &UtfEntry) -> u32 {
        let mut count = 0;
        for entry in directory.children() {
            let name = entry.name();
            if name.len() >= 3 && name.is_char_boundary(3) && name[..3].eq_ignore_ascii_case("MIP")
            {
                count += 1;
            }
        }
        if count != 0 && !self.lod_load {
            1
        } else {
            count
        }
    }

    fn lod_load_skip(&self, width: &mut u32, height: &mut u32) -> u32 {
        let mut skip = 0;
        if self.lod_load_min != 0 {
            while *width > self.lod_load_min || *height > self.lod_load_min {
                *width >>= 1;
                *height >>= 1;
                skip += 1;
            }
        }
        skip
    }

    fn massage_dimensions(&self, width: u32, height: u32) -> (u32, u32) {
        let mut texture_width = width;
        let mut texture_height = height;
        if width == 0 || height == 0 {
            return (texture_width, texture_height);
        }
        if self.power_of_two {
            texture_width = texture_width.checked_next_power_of_two().unwrap_or(0);
            texture_height = texture_height.checked_next_power_of_two().unwrap_or(0);
        }
        if self.always_square {
            texture_width = texture_width.max(texture_height);
            texture_height = texture_width;
        }
        (texture_width, texture_height)
    }

    fn file_name_part(path: &str) -> &str {
        let without_drive = if path.len() >= 2 && path.as_bytes()[1] == b':' {
            &path[2..]
        } else {
            path
        };
        match without_drive.rfind(['\\', '/']) {
            Some(index) => &without_drive[index + 1..],
            None => without_drive,
        }
    }

    fn read_u32(directory: &UtfEntry, name: &str, value: &mut u32) -> bool {
        let mut bytes = [0u8; 4];
        *value = 0;
        let Some(file) = directory.file(name) else {
            return false;
        };
        if file.size() < 4 || file.read(&mut bytes, 0) != 4 {
            return false;
        }
        *value = u32::from_le_bytes(bytes);
        true
    }

    fn read_single(directory: &UtfEntry, name: &str, value: &mut f32) -> bool {
        let mut bits = 0;
        let read = Self::read_u32(directory, name, &mut bits);
        *value = f32::from_bits(bits);
        read
    }

    fn rent(file: &UtfEntry) -> Option<Vec<u8>> {
        let size = file.size() as usize;
        let mut buffer = vec![0u8; size];
        if file.read(&mut buffer, 0) as usize != size {
            return None;
        }
        Some(buffer)
    }
}
