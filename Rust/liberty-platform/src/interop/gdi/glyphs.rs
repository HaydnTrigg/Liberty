use std::rc::Rc;

use skrifa::font::glyph::outline::DropoutControl;
use skrifa::raw::TableProvider;
use skrifa::raw::tables::gasp::GaspRangeBehavior;
use skrifa::{DrawMemory, GlyphId, HintOptions, PathSink, RasterTarget, ScalerFont};

use super::fonts::{FaceData, VerticalMetrics};

const MINIMUM_PIXELS_PER_EM: i32 = 2;

const VERTICAL_METRICS_LIMIT: i32 = 255;

const SMOOTH_SAMPLES: i32 = 4;

const CURVE_STEPS: i32 = 16;

const ITALIC_SLOPE: f32 = 0.34;

const OUTLINE_UNITS: f32 = 64.0;

const MINIMUM_COVERAGE: u8 = 2;

pub const FULL_COVERAGE: usize = (SMOOTH_SAMPLES * SMOOTH_SAMPLES) as usize;

#[derive(Default)]
pub struct Glyph {
    pub left: i32,
    pub top: i32,
    pub width: i32,
    pub height: i32,
    pub coverage: Vec<u8>,
}

impl Glyph {
    fn emboldened(self) -> Self {
        let smear = |row: &[u8]| {
            let previous = std::iter::once(0).chain(row.iter().copied());
            let current = row.iter().copied().chain([0]);
            previous
                .zip(current)
                .map(|(left, right)| (left + right).min(FULL_COVERAGE as u8))
                .collect::<Vec<_>>()
        };
        let coverage = self
            .coverage
            .chunks(self.width as usize)
            .flat_map(smear)
            .collect();
        Self {
            width: self.width + 1,
            coverage,
            ..self
        }
    }
}

pub struct ScaledFace {
    face: Rc<FaceData>,
    scaler: ScalerFont,
    scale: i64,
    smooth: bool,
    pub pixels_per_em: i32,
    pub ascent: i32,
    pub descent: i32,
}

fn fixed_scale(pixels: i32, units: i32) -> i64 {
    ((pixels as i64) * 0x20000 + units as i64) / (2 * units as i64)
}

fn scaled(units: i32, scale: i64) -> i32 {
    ((units as i64 * scale + 0x8000) >> 16) as i32
}

fn vertical_metrics(face: &FaceData, height: i32, linear: i32) -> Option<VerticalMetrics> {
    let table = &face.vertical_metrics;
    if linear >= VERTICAL_METRICS_LIMIT {
        return None;
    }
    if height < 0 {
        return table
            .iter()
            .find(|metrics| metrics.pixels_per_em == linear)
            .copied();
    }
    let cell = |metrics: &&VerticalMetrics| metrics.ascent + metrics.descent;
    let exact = table
        .iter()
        .find(|metrics| height < VERTICAL_METRICS_LIMIT && cell(metrics) == height);
    exact
        .or_else(|| {
            table
                .iter()
                .take_while(|metrics| cell(metrics) <= height)
                .last()
        })
        .copied()
}

impl ScaledFace {
    pub fn new(face: Rc<FaceData>, height: i32) -> Self {
        let mut scale = if height < 0 {
            fixed_scale(-height, face.units_per_em)
        } else {
            fixed_scale(height, face.ascent + face.descent)
        };
        let mut pixels_per_em = scaled(face.units_per_em, scale);
        if pixels_per_em < MINIMUM_PIXELS_PER_EM {
            pixels_per_em = MINIMUM_PIXELS_PER_EM;
            scale = fixed_scale(pixels_per_em, face.units_per_em);
        }
        let device = vertical_metrics(&face, height, pixels_per_em);
        let (ascent, descent) = (scaled(face.ascent, scale), scaled(face.descent, scale));
        if height > 0
            && let Some(first) = face.vertical_metrics.first()
        {
            if pixels_per_em < VERTICAL_METRICS_LIMIT {
                pixels_per_em = device
                    .map_or(pixels_per_em.min(first.pixels_per_em - 1), |metrics| {
                        metrics.pixels_per_em
                    });
            }
            scale = fixed_scale(pixels_per_em, face.units_per_em);
        }
        let smooth = face.font.tables().gasp().ok().and_then(|gasp| {
            let range = gasp
                .gasp_ranges()
                .iter()
                .find(|range| pixels_per_em <= range.range_max_ppem() as i32)?;
            Some(
                range
                    .range_gasp_behavior()
                    .contains(GaspRangeBehavior::GASP_DOGRAY),
            )
        });
        let options = HintOptions::interpreter().with_target(RasterTarget::Mono);
        let scaler = ScalerFont::hinted(face.font.clone(), pixels_per_em as f32, options);
        Self {
            scaler,
            scale,
            smooth: smooth.unwrap_or(true),
            pixels_per_em,
            ascent: device.map_or(ascent, |metrics| metrics.ascent),
            descent: device.map_or(descent, |metrics| metrics.descent),
            face,
        }
    }

    pub fn scaled(&self, units: i32) -> i32 {
        scaled(units, self.scale)
    }

    fn glyph_id(&self, character: u16) -> GlyphId {
        self.face
            .font
            .charmap()
            .map_unicode(character as u32)
            .unwrap_or(GlyphId::NOTDEF)
    }

    pub fn advance(&self, character: u16) -> i32 {
        let glyph = self.glyph_id(character);
        let index = glyph.to_u32() as usize;
        let tables = self.face.font.tables();
        let device = tables.hdmx().ok().and_then(|table| {
            table
                .record_for_size(u8::try_from(self.pixels_per_em).ok()?)?
                .widths
                .get(index)
                .copied()
        });
        if let Some(width) = device {
            return width as i32;
        }
        let linear = self
            .face
            .linear_thresholds
            .get(index)
            .is_some_and(|&threshold| threshold as i32 <= self.pixels_per_em);
        let hinted = || {
            self.scaler
                .outline(glyph)?
                .draw(DrawMemory::Scratch, &mut Outline::default())
                .ok()?
                .h_advance
        };
        if !linear && let Some(advance) = hinted() {
            return advance.round() as i32;
        }
        self.scaled(self.face.font.glyph_metrics().h_advance(glyph) as i32)
    }

    pub fn render(&self, character: u16, bold: bool, italic: bool) -> Glyph {
        let mut outline = Outline::default();
        let drawn = self
            .scaler
            .outline(self.glyph_id(character))
            .and_then(|glyph| glyph.draw(DrawMemory::Scratch, &mut outline).ok());
        if italic {
            outline.slant();
        }
        let glyph = drawn
            .map(|metrics| outline.rasterize(self.smooth, metrics.dropout_control))
            .unwrap_or_default();
        if bold && glyph.width > 0 {
            glyph.emboldened()
        } else {
            glyph
        }
    }
}

#[derive(Default)]
struct Outline {
    lines: Vec<[[f32; 2]; 2]>,
    start: [f32; 2],
    last: [f32; 2],
}

impl PathSink for Outline {
    fn move_to(&mut self, x: f32, y: f32) {
        self.start = [x, y];
        self.last = self.start;
    }

    fn line_to(&mut self, x: f32, y: f32) {
        self.lines.push([self.last, [x, y]]);
        self.last = [x, y];
    }

    fn quad_to(&mut self, cx: f32, cy: f32, x: f32, y: f32) {
        let [from_x, from_y] = self.last;
        let toward = |from: f32, control: f32| from + (control - from) * 2.0 / 3.0;
        self.curve_to(
            toward(from_x, cx),
            toward(from_y, cy),
            toward(x, cx),
            toward(y, cy),
            x,
            y,
        );
    }

    fn curve_to(&mut self, cx0: f32, cy0: f32, cx1: f32, cy1: f32, x: f32, y: f32) {
        let [from_x, from_y] = self.last;
        for step in 1..=CURVE_STEPS {
            let t = step as f32 / CURVE_STEPS as f32;
            let u = 1.0 - t;
            let at = |from: f32, first: f32, second: f32, to: f32| {
                u * u * u * from
                    + 3.0 * u * u * t * first
                    + 3.0 * u * t * t * second
                    + t * t * t * to
            };
            self.line_to(at(from_x, cx0, cx1, x), at(from_y, cy0, cy1, y));
        }
    }

    fn close(&mut self) {
        self.line_to(self.start[0], self.start[1]);
    }
}

impl Outline {
    fn slant(&mut self) {
        for point in self.lines.iter_mut().flatten() {
            point[0] += (point[1] * ITALIC_SLOPE * OUTLINE_UNITS).round() / OUTLINE_UNITS;
        }
    }

    fn spans(&self, axis: usize, position: f32) -> Vec<(f32, f32)> {
        let across = 1 - axis;
        let mut crossings = Vec::new();
        for [from, to] in &self.lines {
            if (from[across] <= position) != (to[across] <= position) {
                let at = from[axis]
                    + (position - from[across]) * (to[axis] - from[axis])
                        / (to[across] - from[across]);
                crossings.push((at, if from[across] < to[across] { 1 } else { -1 }));
            }
        }
        crossings.sort_by(|left, right| left.0.total_cmp(&right.0));
        let mut spans = Vec::new();
        let mut winding = 0;
        let mut start = 0.0;
        for (at, direction) in crossings {
            if winding == 0 {
                start = at;
            }
            winding += direction;
            if winding == 0 {
                spans.push((start, at));
            }
        }
        spans
    }

    fn rasterize(mut self, smooth: bool, dropout: DropoutControl) -> Glyph {
        if self.lines.is_empty() {
            return Glyph::default();
        }
        let samples = if smooth { SMOOTH_SAMPLES } else { 1 };
        let extreme = |axis: usize, pick: fn(f32, f32) -> f32| {
            self.lines
                .iter()
                .flatten()
                .map(|point| point[axis])
                .reduce(pick)
                .unwrap_or_default()
        };
        let low = [0, 1].map(|axis| extreme(axis, f32::min).floor() as i32);
        let size = [0, 1].map(|axis| extreme(axis, f32::max).ceil() as i32 - low[axis]);
        for point in self.lines.iter_mut().flatten() {
            *point = [0, 1].map(|axis| (point[axis] - low[axis] as f32) * samples as f32 - 0.5);
        }
        let grid = size.map(|size| size * samples);
        let strides = [1, grid[0]];
        let restore = dropout.is_enabled() && !smooth;
        let mut inside = vec![false; (grid[0] * grid[1]) as usize];
        for axis in 0..=restore as usize {
            for line in 0..grid[1 - axis] {
                let at = |index: i32| (line * strides[1 - axis] + index * strides[axis]) as usize;
                for (from, to) in self.spans(axis, line as f32) {
                    let (first, last) = (from.ceil() as i32, to.floor() as i32);
                    for index in first..=last {
                        inside[at(index)] = true;
                    }
                    let known = |index| (0..grid[axis]).contains(&index) && inside[at(index)];
                    if restore && first > last && !known(first) && !known(last) {
                        inside[at(last.clamp(0, grid[axis] - 1))] = true;
                    }
                }
            }
        }
        let [width, height] = size;
        let mut coverage = vec![0; (width * height) as usize];
        for (index, _) in inside.iter().enumerate().filter(|(_, inside)| **inside) {
            let (column, row) = (
                index as i32 % grid[0] / samples,
                index as i32 / grid[0] / samples,
            );
            coverage[((height - 1 - row) * width + column) as usize] +=
                FULL_COVERAGE as u8 / (samples * samples) as u8;
        }
        for value in coverage
            .iter_mut()
            .filter(|value| **value < MINIMUM_COVERAGE)
        {
            *value = 0;
        }
        Glyph {
            left: low[0],
            top: -low[1] - height,
            width,
            height,
            coverage,
        }
    }
}
