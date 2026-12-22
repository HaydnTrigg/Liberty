use crate::images::BigImageBase;
use crate::images::BigImageBaseBase;
use crate::images::BigImageDescription;
use crate::images::BigImageRectangle;
use crate::images::BigImageRenderCallback;
use crate::images::BigImageUv;
use crate::images::UpdatableBigImageBase;
use crate::images::UpdatableBigImageBaseBase;
use liberty_engine::mathematics::Vector;
use liberty_files::file_systems::GeneralResult;
use liberty_graphics::PipelineTexture;
use liberty_graphics::PixelFormat;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::textures::TextureLibraryRef;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::Rect;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BigImage {
    pub this: Weak<Self>,
    pub base: UpdatableBigImageBaseBase,
    pub render_pipeline: RefCell<Option<RenderPipelineRef>>,
    pub texture_library: RefCell<Option<TextureLibraryRef>>,
    pub textures: RefCell<Vec<PipelineTexture>>,
    pub uvs: RefCell<Vec<BigImageUv>>,
    pub column_count: Cell<u32>,
    pub row_count: Cell<u32>,
    pub width: Cell<i32>,
    pub height: Cell<i32>,
    pub color: Cell<u32>,
    pub alpha: Cell<u8>,
    pub texture_format: Cell<PixelFormat>,
    pub render_callback: RefCell<Option<BigImageRenderCallback>>,
    pub square_textures_only: Cell<bool>,
    pub max_width: Cell<u32>,
    pub max_height: Cell<u32>,
}

impl BigImage {
    const HALF_PIXEL: f32 = 0.5;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UpdatableBigImageBaseBase::new(),
            render_pipeline: RefCell::new(None),
            texture_library: RefCell::new(None),
            textures: RefCell::new(Vec::new()),
            uvs: RefCell::new(Vec::new()),
            column_count: Cell::new(0),
            row_count: Cell::new(0),
            width: Cell::new(0),
            height: Cell::new(0),
            color: Cell::new(0xFFFFFF),
            alpha: Cell::new(0xFF),
            texture_format: Cell::new(PixelFormat::default()),
            render_callback: RefCell::new(None),
            square_textures_only: Cell::new(false),
            max_width: Cell::new(0),
            max_height: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn render_pipeline(&self) -> RenderPipelineRef {
        self.render_pipeline
            .borrow()
            .clone()
            .expect("The image has no pipeline.")
    }
    pub fn set_render_pipeline(&self, value: Option<RenderPipelineRef>) {
        *self.render_pipeline.borrow_mut() = value;
    }
    pub fn texture_library(&self) -> TextureLibraryRef {
        self.texture_library
            .borrow()
            .clone()
            .expect("The image has no texture library.")
    }
    pub fn set_texture_library(&self, value: Option<TextureLibraryRef>) {
        *self.texture_library.borrow_mut() = value;
    }
    pub fn delete(&self) {
        let textures = self.textures.borrow().clone();
        for texture in &textures {
            texture.dispose();
        }

        self.set_texture_library(None);
        self.set_render_pipeline(None);
    }
    pub fn initialize(&self, description: &Rc<BigImageDescription>) -> GeneralResult {
        *self.render_callback.borrow_mut() = description.render_callback.clone();

        let (Some(pipeline), Some(library)) =
            (&description.render_pipeline, &description.texture_library)
        else {
            return GeneralResult::Generic;
        };

        self.set_render_pipeline(Some(pipeline.clone()));
        {
            let pipeline = pipeline.borrow();
            let abilities = pipeline.abilities();
            self.square_textures_only
                .set(abilities.square_textures_only());
            self.max_width.set(abilities.texture_max_width());
            self.max_height.set(abilities.texture_max_height());
        }

        self.set_texture_library(Some(library.clone()));

        let created = self.create_textures(
            description.destination_format.get(),
            description.source_format.get(),
            description.bits.as_deref().unwrap_or(&[]),
            description.width,
            description.height,
            description.stride,
        );

        if created {
            GeneralResult::Ok
        } else {
            GeneralResult::Generic
        }
    }
    pub fn get_column_width(&self, column: u32) -> u32 {
        let remainder = self.width.get() as u32 % self.max_width.get();
        if column + 1 < self.column_count.get() || remainder == 0 {
            self.max_width.get()
        } else {
            remainder
        }
    }
    pub fn get_row_height(&self, row: u32) -> u32 {
        let remainder = self.height.get() as u32 % self.max_height.get();
        if row + 1 < self.row_count.get() || remainder == 0 {
            self.max_height.get()
        } else {
            remainder
        }
    }
    pub fn get_tile(&self, column: u32, row: u32, byte_depth: u32, stride: i32) -> BigImageTile {
        let (width, height) = (self.width.get() as u32, self.height.get() as u32);
        let (max_width, max_height) = (self.max_width.get(), self.max_height.get());
        let full_width = column < width / max_width;
        let full_height = row < height / max_height;
        BigImageTile {
            full_width,
            full_height,
            width: if full_width {
                max_width
            } else {
                width % max_width
            },
            height: if full_height {
                max_height
            } else {
                height % max_height
            },
            offset: (column.wrapping_mul(max_width).wrapping_mul(byte_depth))
                .wrapping_add(row.wrapping_mul(max_height).wrapping_mul(stride as u32))
                as i32,
        }
    }
    pub fn create_textures(
        &self,
        destination_format: PixelFormat,
        source_format: PixelFormat,
        bits: &[u8],
        image_width: i32,
        image_height: i32,
        stride: i32,
    ) -> bool {
        let mut chosen_format = PixelFormat::Unknown;
        if !self
            .texture_library()
            .borrow()
            .choose_format(destination_format, &mut chosen_format)
        {
            return false;
        }
        self.texture_format.set(chosen_format);

        self.width.set(image_width);
        self.height.set(image_height);

        let (max_width, max_height) = (self.max_width.get(), self.max_height.get());
        let columns = (image_width as u32).div_ceil(max_width);
        let rows = (image_height as u32).div_ceil(max_height);
        if columns.wrapping_mul(rows) == 0 {
            return true;
        }

        *self.textures.borrow_mut() = vec![PipelineTexture::none(); (columns * rows) as usize];
        *self.uvs.borrow_mut() = vec![BigImageUv::default(); (columns * rows * 4) as usize];

        let byte_depth = (source_format.bits() as u32 + 7) >> 3;

        for row in 0..rows {
            for column in 0..columns {
                let tile = self.get_tile(column, row, byte_depth, stride);

                let mut texture_width = if tile.full_width {
                    max_width
                } else {
                    Self::next_power_of_two(tile.width as i32) as u32
                };
                let mut texture_height = if tile.full_height {
                    max_height
                } else {
                    Self::next_power_of_two(tile.height as i32) as u32
                };
                if self.square_textures_only.get() {
                    if tile.full_width || tile.full_height {
                        texture_width = max_width;
                        texture_height = max_height;
                    } else {
                        texture_width = texture_width.max(texture_height);
                        texture_height = texture_width;
                    }
                }

                let texture = self.render_pipeline().borrow_mut().create_texture(
                    texture_width as i32,
                    texture_height as i32,
                    chosen_format,
                    1,
                );
                if texture == PipelineTexture::none() {
                    Log::warning(&format!(
                        "Failed to allocate {image_width} by {image_height}, 16 bpp texture."
                    ));
                    return false;
                }

                if !self.set_tile(&texture, &tile, source_format, bits, stride) {
                    Log::warning(" failed to set texture level data ");
                    texture.dispose();
                    return false;
                }
                self.textures.borrow_mut()[(column + row * columns) as usize] = texture;
            }
        }

        self.column_count.set(columns);
        self.row_count.set(rows);
        true
    }
    fn set_tile(
        &self,
        texture: &PipelineTexture,
        tile: &BigImageTile,
        format: PixelFormat,
        bits: &[u8],
        stride: i32,
    ) -> bool {
        self.render_pipeline().borrow_mut().set_texture_level(
            texture,
            0,
            tile.width as i32,
            tile.height as i32,
            stride,
            format,
            &bits[tile.offset as usize..],
            &[],
            &[],
        )
    }
    pub fn calculate_texture_coordinates(&self, source_rectangle: Rect) {
        let (max_width, max_height) = (self.max_width.get(), self.max_height.get());
        let left_column = source_rectangle.left as u32 / max_width;
        let right_column = source_rectangle.right as u32 / max_width;
        let top_row = source_rectangle.top as u32 / max_height;
        let bottom_row = source_rectangle.bottom as u32 / max_height;
        let mut uvs = self.uvs.borrow_mut();

        for column in 0..self.column_count.get() {
            let in_column = left_column <= column && right_column >= column;

            let mut left_texture_u = 0.0f32;
            let mut right_texture_u = 0.0f32;
            if in_column {
                let column_width = self.get_column_width(column) as f32;

                left_texture_u = if left_column == column {
                    (source_rectangle.left as u32 % max_width) as f32 / column_width
                } else {
                    0.0
                };
                right_texture_u = if right_column == column {
                    (source_rectangle.right as u32 % max_width) as f32 / column_width
                } else {
                    1.0
                };
            }

            for row in 0..self.row_count.get() {
                let mut top_texture_v = 0.0f32;
                let mut bottom_texture_v = 0.0f32;
                if in_column && top_row <= row && bottom_row >= row {
                    let row_height = self.get_row_height(row) as f32;

                    top_texture_v = if top_row == row {
                        (source_rectangle.top as u32 % max_height) as f32 / row_height
                    } else {
                        0.0
                    };
                    bottom_texture_v = if bottom_row == row {
                        (source_rectangle.bottom as u32 % max_height) as f32 / row_height
                    } else {
                        1.0
                    };
                }

                let first = (4 * (column + row * self.column_count.get())) as usize;
                uvs[first] = BigImageUv {
                    u: left_texture_u,
                    v: top_texture_v,
                };
                uvs[first + 1] = BigImageUv {
                    u: right_texture_u,
                    v: top_texture_v,
                };
                uvs[first + 2] = BigImageUv {
                    u: left_texture_u,
                    v: bottom_texture_v,
                };
                uvs[first + 3] = BigImageUv {
                    u: right_texture_u,
                    v: bottom_texture_v,
                };
            }
        }
    }
    pub fn create(description: &Rc<BigImageDescription>) -> Option<Rc<BigImage>> {
        let image = BigImage::new();
        if image.initialize(description) != GeneralResult::Ok {
            image.delete();
            return None;
        }
        Some(image)
    }
    pub fn next_power_of_two(size: i32) -> i32 {
        let is_power_of_two = (size & size.wrapping_sub(1)) == 0;

        let mut size = size;
        let mut power: i32 = 1;
        while size != 0 {
            size >>= 1;
            power <<= 1;
        }

        if is_power_of_two { power >> 1 } else { power }
    }
    pub fn normalize_rectangle(rectangle: &mut Rect) -> bool {
        if rectangle.right == rectangle.left || rectangle.bottom == rectangle.top {
            return false;
        }

        if rectangle.right < rectangle.left {
            std::mem::swap(&mut rectangle.left, &mut rectangle.right);
        }

        if rectangle.bottom < rectangle.top {
            std::mem::swap(&mut rectangle.top, &mut rectangle.bottom);
        }

        true
    }
}

impl BigImageBase for BigImage {
    fn big_image_base_base(&self) -> &BigImageBaseBase {
        &self.base.base
    }
    fn big_image_base_rc(&self) -> Rc<dyn BigImageBase> {
        self.rc()
    }
    fn render_rects(&self, source: Option<Rect>, destination: Rect) {
        let whole = Rect {
            left: 0,
            top: 0,
            right: self.width.get(),
            bottom: self.height.get(),
        };
        let source_rectangle = match source {
            Some(mut rectangle) => {
                if Self::normalize_rectangle(&mut rectangle) {
                    rectangle
                } else {
                    whole
                }
            }
            None => whole,
        };

        self.calculate_texture_coordinates(source_rectangle);

        if source_rectangle.right == source_rectangle.left
            || source_rectangle.bottom == source_rectangle.top
        {
            return;
        }

        let x_scale = (destination.right - destination.left) as f32
            / (source_rectangle.right - source_rectangle.left) as f32;
        let y_scale = (destination.bottom - destination.top) as f32
            / (source_rectangle.bottom - source_rectangle.top) as f32;
        let uvs = self.uvs.borrow().clone();
        let render_callback = self.render_callback.borrow().clone();

        let mut tile_left = destination.left as f32;

        for column in 0..self.column_count.get() {
            let first = (4 * column) as usize;
            let texture_u_range = uvs[first + 1].u - uvs[first].u;
            let tile_width = self.get_column_width(column) as f32 * x_scale * texture_u_range;

            let mut tile_top = destination.top as f32;

            for row in 0..self.row_count.get() {
                let index = (column + row * self.column_count.get()) as usize;
                let mut tile_coordinates = uvs[4 * index..4 * index + 4].to_vec();

                let texture_v_range = tile_coordinates[2].v - tile_coordinates[0].v;
                let tile_height = self.get_row_height(row) as f32 * y_scale * texture_v_range;

                if texture_u_range != 0.0 {
                    if texture_v_range != 0.0
                        && let Some(render_callback) = &render_callback
                    {
                        let tile_rectangle = BigImageRectangle::new();
                        tile_rectangle.left.set(tile_left - Self::HALF_PIXEL);
                        tile_rectangle
                            .bottom
                            .set(tile_top + tile_height - Self::HALF_PIXEL);
                        tile_rectangle
                            .right
                            .set(tile_left + tile_width - Self::HALF_PIXEL);
                        tile_rectangle.top.set(tile_top - Self::HALF_PIXEL);

                        let texture = self.textures.borrow()[index].clone();
                        render_callback(
                            &texture,
                            self.color.get() | ((self.alpha.get() as u32) << 24),
                            &tile_rectangle,
                            &mut tile_coordinates,
                        );
                        self.uvs.borrow_mut()[4 * index..4 * index + 4]
                            .copy_from_slice(&tile_coordinates);
                    }

                    tile_top += tile_height;
                }
            }

            tile_left += tile_width;
        }
    }
    fn set_alpha(&self, alpha: f32) {
        self.alpha
            .set(FloatConversion::float_to_int(alpha * 255.0) as u8);
    }
    fn set_color(&self, color: &mut Vector) {
        let channel = |value: f32| FloatConversion::float_to_long(value * 255.0) as u32 & 0xff;
        self.color.set(
            (channel(1.0) << 24)
                | (channel(color.x) << 16)
                | (channel(color.y) << 8)
                | channel(color.z),
        );
    }
}

impl UpdatableBigImageBase for BigImage {
    fn updatable_big_image_base_base(&self) -> &UpdatableBigImageBaseBase {
        &self.base
    }
    fn updatable_big_image_base_rc(&self) -> Rc<dyn UpdatableBigImageBase> {
        self.rc()
    }
    fn update_textures(
        &self,
        bits: &mut [u8],
        format: PixelFormat,
        width: u32,
        height: u32,
        stride: i32,
    ) -> GeneralResult {
        if width != self.width.get() as u32 || height != self.height.get() as u32 {
            return GeneralResult::InvalidParameters;
        }

        if bits.is_empty() {
            return GeneralResult::InvalidParameters;
        }

        let byte_depth = (format.bits() as u32 + 7) >> 3;

        for row in 0..self.row_count.get() {
            for column in 0..self.column_count.get() {
                let tile = self.get_tile(column, row, byte_depth, stride);
                let texture = self.textures.borrow()
                    [(column + row * self.column_count.get()) as usize]
                    .clone();

                if !self.set_tile(&texture, &tile, format, bits, stride) {
                    Log::notice(" failed to set texture level data ");
                    return GeneralResult::Generic;
                }
            }
        }

        GeneralResult::Ok
    }
}

#[derive(Clone, Copy, Default)]
pub struct BigImageTile {
    pub width: u32,
    pub height: u32,
    pub offset: i32,
    pub full_width: bool,
    pub full_height: bool,
}
