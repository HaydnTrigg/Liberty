use epaint::{Color32, ImageDelta, Mesh, Pos2, TextOptions, TextureAtlas, Vec2, pos2};
use liberty_platform::fonts::{self, GRAY_LEVELS, Glyph};
use liberty_platform::interop::Rect;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::HashMap;
use std::rc::Rc;

const ATLAS_SIZE: [usize; 2] = [4096, 64];

const ATLAS_RESET_FILL: f32 = 0.75;

const STRETCH_BIAS: f32 = 1.0 / 1024.0;

#[derive(Clone, Copy, PartialEq, Eq, Hash)]
pub enum TextLook {
    Tile,
    Rich([u8; 3]),
}

impl TextLook {
    fn texel(self, level: u8) -> Color32 {
        match self {
            TextLook::Tile => {
                let five = (f32::from(level) / 8.0).floor() / 31.0;
                let truncated = f32::from_bits(five.to_bits() & 0xFFFF_E000);
                let value = (truncated * 255.0).round_ties_even() as u8;
                let alpha = if level > 0 { u8::MAX } else { 0 };
                Color32::from_rgba_premultiplied(value, value, value, alpha)
            }
            TextLook::Rich(color) => {
                rich_texel(color.map(|channel| (u32::from(channel) * u32::from(level) / 255) as u8))
            }
        }
    }
}

fn solid_texel(look: TextLook) -> Pos2 {
    GLYPH_ATLAS.with(|atlas| {
        atlas
            .borrow_mut()
            .texel(AtlasKey::Solid(look), [1, 1], |_, _| look.texel(u8::MAX))
    })
}

fn rich_texel(color: [u8; 3]) -> Color32 {
    if color.iter().all(|&channel| channel < 8) {
        return Color32::TRANSPARENT;
    }
    let [red, green, blue] = color;
    Color32::from_rgba_premultiplied(red, green, blue, u8::MAX)
}

#[derive(Clone, PartialEq, Eq, Hash)]
enum AtlasKey {
    Glyph(u32, u16, TextLook),
    Patch(u32, Vec<(u16, i32)>, i32, TextLook),
    Image(u32),
    Solid(TextLook),
}

struct GlyphAtlas {
    atlas: TextureAtlas,
    entries: HashMap<AtlasKey, Pos2>,
}

thread_local! {
    static GLYPH_ATLAS: RefCell<GlyphAtlas> = RefCell::new(GlyphAtlas::new());
    static GLYPH_ATLAS_GENERATION: Cell<u32> = const { Cell::new(0) };
}

impl GlyphAtlas {
    fn new() -> Self {
        GLYPH_ATLAS_GENERATION.with(|generation| generation.set(generation.get().wrapping_add(1)));
        Self {
            atlas: TextureAtlas::new(ATLAS_SIZE, TextOptions::default()),
            entries: HashMap::new(),
        }
    }

    fn texel(
        &mut self,
        key: AtlasKey,
        size: [usize; 2],
        fill: impl Fn(usize, usize) -> Color32,
    ) -> Pos2 {
        if let Some(&position) = self.entries.get(&key) {
            return position;
        }
        let ((x, y), image) = self.atlas.allocate((size[0], size[1]));
        for row in 0..size[1] {
            for column in 0..size[0] {
                image[(x + column, y + row)] = fill(column, row);
            }
        }
        let position = pos2(x as f32, y as f32);
        self.entries.insert(key, position);
        position
    }

    fn upload(&mut self) {
        let pipeline = RenderHost::pipeline();
        let size = self.atlas.resolution().map(|size| size as u32);
        let delta = self.atlas.take_delta();
        let delta = if pipeline.borrow().text_atlas_size() == Some(size) {
            delta
        } else {
            Some(ImageDelta::full(
                self.atlas.image().clone(),
                TextureAtlas::texture_options(),
            ))
        };
        if let Some(delta) = delta {
            pipeline.borrow_mut().update_text_atlas(&delta);
        }
    }
}

pub fn end_text_frame() {
    GLYPH_ATLAS.with(|atlas| {
        let mut atlas = atlas.borrow_mut();
        if atlas.atlas.fill_ratio() > ATLAS_RESET_FILL {
            *atlas = GlyphAtlas::new();
        }
    });
}

pub fn text_atlas_generation() -> u32 {
    GLYPH_ATLAS_GENERATION.with(Cell::get)
}

pub fn clear_text_atlas() {
    GLYPH_ATLAS.with(|atlas| *atlas.borrow_mut() = GlyphAtlas::new());
}

fn intersect(left: Rect, right: Rect) -> Rect {
    Rect {
        left: left.left.max(right.left),
        top: left.top.max(right.top),
        right: left.right.min(right.right),
        bottom: left.bottom.min(right.bottom),
    }
}

fn coverage(glyph: &Glyph, column: i32, row: i32) -> u8 {
    if column < 0 || row < 0 || column >= glyph.width || row >= glyph.height {
        return 0;
    }
    glyph.coverage[(row * glyph.width + column) as usize]
}

pub fn text_color(red: u8, green: u8, blue: u8, alpha: u8) -> Color32 {
    let premultiply = |channel: u8| ((u32::from(channel) * u32::from(alpha) + 127) / 255) as u8;
    Color32::from_rgba_premultiplied(
        premultiply(red),
        premultiply(green),
        premultiply(blue),
        alpha,
    )
}

pub struct RichImage<'a> {
    pub id: u32,
    pub width: i32,
    pub height: i32,
    pub pixels: &'a [u32],
}

struct Placed {
    unit: u16,
    glyph: Rc<Glyph>,
    left: i32,
}

struct Run {
    font: u32,
    look: TextLook,
    baseline: i32,
    color: Color32,
    clip: Rect,
}

#[derive(Default)]
pub struct TextMesh {
    mesh: Mesh,
}

impl TextMesh {
    pub fn is_empty(&self) -> bool {
        self.mesh.is_empty()
    }

    pub fn clear(&mut self) {
        self.mesh.clear();
    }

    fn quad(&mut self, area: Rect, texel: Pos2, step: Vec2, color: Color32, clip: Rect) {
        let (left, top) = (area.left.max(clip.left), area.top.max(clip.top));
        let (right, bottom) = (area.right.min(clip.right), area.bottom.min(clip.bottom));
        if left >= right || top >= bottom {
            return;
        }
        let uv = |x: i32, y: i32| {
            texel
                + Vec2::new(
                    (x - area.left) as f32 * step.x,
                    (y - area.top) as f32 * step.y,
                )
        };
        self.mesh.add_rect_with_uv(
            epaint::Rect::from_min_max(
                pos2(left as f32, top as f32),
                pos2(right as f32, bottom as f32),
            ),
            epaint::Rect::from_min_max(uv(left, top), uv(right, bottom)),
            color,
        );
    }

    pub fn rect(&mut self, area: Rect, look: TextLook, color: Color32) {
        self.quad(area, solid_texel(look), Vec2::ZERO, color, area);
    }

    pub fn text(
        &mut self,
        font: &fonts::Font,
        [x, y]: [i32; 2],
        units: &[u16],
        look: TextLook,
        color: Color32,
        clip: Rect,
    ) {
        let run = Run {
            font: font.id(),
            look,
            baseline: y + font.metrics().ascent,
            color,
            clip,
        };
        let mut pen = x;
        let mut placed = Vec::with_capacity(units.len());
        for &unit in units {
            let glyph = font.glyph(unit);
            if glyph.width > 0 && glyph.height > 0 {
                let left = pen + glyph.left;
                placed.push(Placed { unit, glyph, left });
            }
            pen += font.advance(unit);
        }
        let mut order: Vec<usize> = (0..placed.len()).collect();
        order.sort_by_key(|&index| placed[index].left);
        let mut start = 0;
        while start < order.len() {
            let mut end = start + 1;
            let mut right = placed[order[start]].left + placed[order[start]].glyph.width;
            while end < order.len() && placed[order[end]].left < right {
                right = right.max(placed[order[end]].left + placed[order[end]].glyph.width);
                end += 1;
            }
            let mut cluster = order[start..end].to_vec();
            cluster.sort_unstable();
            self.cluster(&run, &placed, &cluster);
            start = end;
        }
        if let Some(line) = font.underline() {
            let top = run.baseline - line.position;
            let area = Rect {
                left: x,
                top,
                right: pen,
                bottom: top + line.thickness,
            };
            self.quad(area, solid_texel(look), Vec2::ZERO, color, clip);
        }
    }

    fn cluster(&mut self, run: &Run, placed: &[Placed], cluster: &[usize]) {
        let mut edges: Vec<i32> = cluster
            .iter()
            .flat_map(|&index| {
                [
                    placed[index].left,
                    placed[index].left + placed[index].glyph.width,
                ]
            })
            .collect();
        edges.sort_unstable();
        edges.dedup();
        for pair in edges.windows(2) {
            let (from, to) = (pair[0], pair[1]);
            let covering: Vec<&Placed> = cluster
                .iter()
                .map(|&index| &placed[index])
                .filter(|item| item.left <= from && item.left + item.glyph.width >= to)
                .collect();
            match covering.as_slice() {
                [] => {}
                [item] => self.glyph_columns(run, item, from, to),
                _ => self.patch(run, &covering, from, to),
            }
        }
    }

    fn glyph_columns(&mut self, run: &Run, item: &Placed, from: i32, to: i32) {
        let glyph = &item.glyph;
        let texel = GLYPH_ATLAS.with(|atlas| {
            atlas.borrow_mut().texel(
                AtlasKey::Glyph(run.font, item.unit, run.look),
                [glyph.width as usize, glyph.height as usize],
                |column, row| {
                    run.look
                        .texel(GRAY_LEVELS[coverage(glyph, column as i32, row as i32) as usize])
                },
            )
        });
        let top = run.baseline + glyph.top;
        let area = Rect {
            left: from,
            top,
            right: to,
            bottom: top + glyph.height,
        };
        self.quad(
            area,
            texel + Vec2::new((from - item.left) as f32, 0.0),
            Vec2::splat(1.0),
            run.color,
            run.clip,
        );
    }

    fn patch(&mut self, run: &Run, covering: &[&Placed], from: i32, to: i32) {
        let top = covering
            .iter()
            .map(|item| item.glyph.top)
            .min()
            .unwrap_or(0);
        let bottom = covering
            .iter()
            .map(|item| item.glyph.top + item.glyph.height)
            .max()
            .unwrap_or(0);
        let key = AtlasKey::Patch(
            run.font,
            covering
                .iter()
                .map(|item| (item.unit, item.left - from))
                .collect(),
            to - from,
            run.look,
        );
        let texel = GLYPH_ATLAS.with(|atlas| {
            atlas.borrow_mut().texel(
                key,
                [(to - from) as usize, (bottom - top) as usize],
                |column, row| {
                    let mut value = 0i32;
                    for item in covering {
                        let covered = coverage(
                            &item.glyph,
                            from + column as i32 - item.left,
                            top + row as i32 - item.glyph.top,
                        );
                        if covered != 0 {
                            value += (255 - value) * i32::from(GRAY_LEVELS[covered as usize]) / 255;
                        }
                    }
                    run.look.texel(value as u8)
                },
            )
        });
        let area = Rect {
            left: from,
            top: run.baseline + top,
            right: to,
            bottom: run.baseline + bottom,
        };
        self.quad(area, texel, Vec2::splat(1.0), run.color, run.clip);
    }

    pub fn image(&mut self, image: &RichImage, area: Rect, clip: Rect) {
        let (Ok(width), Ok(height)) = (usize::try_from(image.width), usize::try_from(image.height))
        else {
            return;
        };
        if width == 0 || height == 0 || area.right <= area.left || area.bottom <= area.top {
            return;
        }
        let texel = GLYPH_ATLAS.with(|atlas| {
            atlas
                .borrow_mut()
                .texel(AtlasKey::Image(image.id), [width, height], |column, row| {
                    let pixel = image.pixels[row * width + column];
                    rich_texel([(pixel >> 16) as u8, (pixel >> 8) as u8, pixel as u8])
                })
        });
        self.cover(intersect(area, clip));
        let step = Vec2::new(
            image.width as f32 / (area.right - area.left) as f32,
            image.height as f32 / (area.bottom - area.top) as f32,
        );
        self.quad(
            area,
            texel - step * 0.5 + Vec2::splat(STRETCH_BIAS),
            step,
            Color32::WHITE,
            clip,
        );
    }

    fn cover(&mut self, area: Rect) {
        if area.left >= area.right || area.top >= area.bottom {
            return;
        }
        let covered = std::mem::take(&mut self.mesh);
        for [low, _, _, high] in covered.vertices.as_chunks::<4>().0 {
            let rect = Rect {
                left: low.pos.x as i32,
                top: low.pos.y as i32,
                right: high.pos.x as i32,
                bottom: high.pos.y as i32,
            };
            let step = (high.uv - low.uv) / (high.pos - low.pos);
            let (top, bottom) = (rect.top.max(area.top), rect.bottom.min(area.bottom));
            let pieces = [
                Rect {
                    bottom: rect.bottom.min(area.top),
                    ..rect
                },
                Rect {
                    top: rect.top.max(area.bottom),
                    ..rect
                },
                Rect {
                    top,
                    right: rect.right.min(area.left),
                    bottom,
                    ..rect
                },
                Rect {
                    left: rect.left.max(area.right),
                    top,
                    bottom,
                    ..rect
                },
            ];
            for piece in pieces {
                self.quad(rect, low.uv, step, low.color, piece);
            }
        }
    }

    pub fn draw(&self) {
        if self.mesh.is_empty() || !RenderHost::started() {
            return;
        }
        GLYPH_ATLAS.with(|atlas| atlas.borrow_mut().upload());
        RenderHost::pipeline().borrow_mut().draw_text(&self.mesh);
    }
}
