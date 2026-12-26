use crate::Setup;
use bytemuck::Pod;
use glam::{Affine3, Mat3, Vec2, Vec3};
use liberty_client::ClientCensus;
use liberty_client::ClientConfig;
use liberty_client::ConfigOption;
use liberty_client::common::*;
use liberty_client::images::{BigImageRectangle, BigImageUv};
use liberty_client::interface::KeyMapState;
use liberty_engine::cameras::{IFxCamera, IRenderCamera, ViewPane, Visibility};
use liberty_engine::components::EngineHost;
use liberty_engine::scene::{EngineInstance, IEngineComponent, PartName, SceneEngine};
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::profile::{ProfileFile, ProfileSection};
use liberty_files::text::TextLibrary;
use liberty_game::common::{
    BaseId, CensusWriter, FormattedText, FormattedTextNavigationMarker, NicknameId, Reputation,
    ReputationVibe, StringId, SystemId, Universe,
};
#[cfg(not(target_arch = "wasm32"))]
use liberty_graphics::RenderPipeline;
use liberty_graphics::textures::TextureLibrary;
use liberty_graphics::{
    BlendFactor, BuffersInfo, ColorDepth, CompareFunction, DrawTrace, RenderPipelineRef,
};
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;

struct FakeFont {
    nickname: String,
    height: i32,
}

impl FakeFont {
    fn shared(nickname: &str, height: i32) -> Rc<dyn IFont> {
        Rc::new(Self {
            nickname: nickname.to_string(),
            height,
        })
    }

    fn width(character: u16) -> f32 {
        match char::from_u32(u32::from(character)) {
            Some(' ') => 4.0,
            Some('\t') => 12.0,
            Some('\r') | Some('\n') => 0.0,
            _ => 5.0 + f32::from(character % 7) + f32::from(character % 3) * 0.25,
        }
    }
}

impl IFont for FakeFont {
    fn get_nickname(&self) -> String {
        self.nickname.clone()
    }

    fn get_fixed_height(&self) -> f32 {
        self.height as f32 / 600.0
    }

    fn get_font_handle(&self) -> isize {
        0
    }

    fn get_char_width(&self, character: u16) -> f32 {
        Self::width(character)
    }

    fn get_height(&self) -> i32 {
        self.height
    }

    fn get_pixel_height(&self) -> i32 {
        self.height
    }

    fn get_size(&self, text: Option<&str>, length: i32) -> TextSize {
        let Some(text) = text else {
            return TextSize::new_width_height(0, 0);
        };
        if length == 0 {
            return TextSize::new_width_height(0, 0);
        }
        let units: Vec<u16> = text.encode_utf16().collect();
        let length = if length == -1 {
            units.len()
        } else {
            length as usize
        };
        let mut width = 0.0f32;
        for unit in &units[..length] {
            width += Self::width(*unit);
        }
        TextSize::new_width_height(width.ceil() as u32, self.height as u32)
    }

    fn get_raster_size(&self, text: Option<&str>, length: i32) -> TextSize {
        self.get_size(text, length)
    }

    fn get_raster_scale(&self) -> f32 {
        1.0
    }

    fn count_fit(&self, width: u32, text: &str, length: i32) -> i32 {
        let units: Vec<u16> = text.encode_utf16().collect();
        let mut count = 0;
        let mut used = 0.0f32;
        let chars = if length == -1 {
            units.len()
        } else {
            length as usize
        };
        for unit in &units[..chars] {
            used += Self::width(*unit);
            if used > width as f32 {
                break;
            }
            count += 1;
        }
        count
    }

    fn get_widths(&self, text: &str, length: i32, widths: &mut [i32]) {
        let units: Vec<u16> = text.encode_utf16().collect();
        for index in 0..length as usize {
            widths[index] = if index < units.len() {
                Self::width(units[index]) as i32
            } else {
                0
            };
        }
    }
}

pub struct TextCamera {
    transform: Affine3,
    width: i32,
    height: i32,
}

impl TextCamera {
    pub fn shared(position: Vec3, width: i32, height: i32) -> Rc<dyn IRenderCamera> {
        Rc::new(Self {
            transform: Affine3::from_mat3_translation(Mat3::IDENTITY, position),
            width,
            height,
        })
    }
}

impl IFxCamera for TextCamera {
    fn position(&self) -> Vec3 {
        self.transform.translation
    }

    fn orientation(&self) -> Mat3 {
        self.transform.matrix3
    }

    fn inverse_transform(&self) -> Affine3 {
        self.transform.inverse()
    }

    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}

impl IRenderCamera for TextCamera {
    fn pane(&self) -> ViewPane {
        ViewPane::new(0, 0, self.width - 1, self.height - 1)
    }

    fn fov_x(&self) -> f32 {
        60.0
    }

    fn fov_y(&self) -> f32 {
        45.0
    }

    fn z_near(&self) -> f32 {
        1.0
    }

    fn z_far(&self) -> f32 {
        1000.0
    }

    fn aspect(&self) -> f32 {
        self.width as f32 / self.height as f32
    }

    fn horizontal_projection_constant(&self) -> f32 {
        self.width as f32 * 0.8
    }

    fn vertical_projection_constant(&self) -> f32 {
        -self.height as f32 * 1.1
    }

    fn object_visibility(&self, _view_position: Vec3, _radius: f32) -> Visibility {
        Visibility::FullyVisible
    }

    fn point_to_screen(
        &self,
        _screen_x: &mut f32,
        _screen_y: &mut f32,
        _depth: &mut f32,
        _world_vector: Vec3,
    ) -> bool {
        false
    }

    fn screen_to_point(&self, _world_vector: &mut Vec3, _screen: Vec2) -> f32 {
        0.0
    }
}

pub fn f(value: f32) -> String {
    if value.is_nan() {
        "nan".to_string()
    } else {
        format!("{:08x}", value.to_bits())
    }
}

pub fn b(value: bool) -> &'static str {
    if value { "True" } else { "False" }
}

fn floats(values: &[f32]) -> String {
    values
        .iter()
        .map(|value| format!("{:08X}", value.to_bits()))
        .collect::<Vec<_>>()
        .join(",")
}

fn fnv_units(units: &[u16]) -> u64 {
    units.iter().fold(14695981039346656037, |hash, unit| {
        (hash ^ u64::from(*unit)).wrapping_mul(1099511628211)
    })
}

pub fn fnv(text: &str) -> u64 {
    fnv_units(&text.encode_utf16().collect::<Vec<u16>>())
}

fn fnv_bytes(bytes: &[u8]) -> u64 {
    bytes.iter().fold(14695981039346656037, |hash, byte| {
        (hash ^ u64::from(*byte)).wrapping_mul(1099511628211)
    })
}

fn escape(text: &str) -> String {
    text.replace('\\', "\\\\")
        .replace('\n', "\\n")
        .replace('\r', "\\r")
        .replace('\t', "\\t")
        .replace('\0', "\\0")
}

fn units(text: &str) -> usize {
    text.encode_utf16().count()
}

pub fn dump(setup: &Setup, out: &mut String) {
    let config = ClientConfig::current();
    config.debug_option_values.borrow_mut().fill(1);
    config.debug_option_values.borrow_mut()[ConfigOption::LikePetal as usize] = 0;
    #[cfg(not(target_arch = "wasm32"))]
    liberty_platform::interop::gdi::set_font_folder(&DataFolder::path("FONTS"));
    dump_rgba(out);
    dump_wstring(out);
    dump_strings(setup, out);
    dump_formats(setup, out);
    dump_builders(out, None);
    dump_quads(out);
    dump_fades(out);
    dump_layout(out);
    dump_pipeline(setup, out);
}

fn dump_rgba(out: &mut String) {
    for v in [
        -1.0f32,
        0.0,
        0.0039,
        0.1,
        0.5,
        0.7,
        0.999,
        1.0,
        2.0,
        f32::from_bits(0xFFC00000),
        1e10,
        -1e10,
    ] {
        let mut c = Rgba::new();
        c.set(v, v * 0.5, 1.0 - v, v);
        let vector = c.get_vector();
        let from_vector = Rgba::new_color(Vec3::new(v * 255.0, v * 100.0, -v));
        let scaled = Rgba::scale(Rgba::from_argb(0x80FF4020), v);
        let rgb: Rgb = c.into();
        let _ = writeln!(
            out,
            "rgba {} set {:08x} byte {:02x} vector {} {} {} new {:08x} scale {:08x} rgb {:02x}{:02x}{:02x}",
            f(v),
            Rgba::to_argb(c),
            Rgba::component_to_byte(v),
            f(vector.x),
            f(vector.y),
            f(vector.z),
            Rgba::to_argb(from_vector),
            Rgba::to_argb(scaled),
            rgb.r,
            rgb.g,
            rgb.b
        );
    }
    let _ = writeln!(
        out,
        "quadgroup {} {} {} {:08x}",
        b(QuadGroup::new_name("font") == QuadGroup::new_name("FONT")),
        b(QuadGroup::new_name("font") == QuadGroup::new_name("fonts")),
        b(QuadGroup::new(5) == QuadGroup::new(5)),
        liberty_platform::DacomCrc::compute_str("font")
    );
    for value in [
        0u32, 1, 2, 3, 5, 63, 64, 65, 127, 128, 129, 255, 256, 257, 1000, 4096, 5000,
    ] {
        let _ = writeln!(out, "power {value} {}", Font::next_power_of_two(value));
    }
}

fn dump_wstring(out: &mut String) {
    let text = WString::new();
    let state = |out: &mut String, step: &str| {
        let value = text.value.borrow().clone();
        let _ = writeln!(
            out,
            "wstring {step} value {} length {} capacity {} empty {} {} {} {}",
            value.as_deref().map_or("null".to_string(), escape),
            text.length(),
            text.capacity.get(),
            b(text.empty()),
            b(text.not_equal(None)),
            b(text.not_equal(Some(""))),
            b(text.not_equal(Some("Hello")))
        );
    };
    state(out, "new");
    text.assign(Some("Hello"), !0);
    state(out, "assign");
    text.assign(Some("Hello World"), 3);
    state(out, "prefix");
    text.assign(Some("Hi"), 40);
    state(out, "longer");
    text.append("abc".to_string());
    text.add_assign("");
    state(out, "append");
    text.reserve(100);
    state(out, "reserve");
    text.clear();
    state(out, "clear");
    text.assign(None, !0);
    state(out, "null");
    text.assign(Some("caf\u{e9} \u{20ac}"), !0);
    state(out, "unicode");
    let copy = WString::new_text(Some("copy"));
    copy.copy_from(&text);
    let _ = writeln!(
        out,
        "wstring copy {} {}",
        escape(&copy.required_text()),
        copy.capacity.get()
    );
    text.destroy();
    state(out, "destroy");
    text.append("xyz".to_string());
    state(out, "again");
}

const TEXT_MODULES: [&str; 7] = [
    "Resources",
    "InfoCards",
    "MiscText",
    "NameResources",
    "EquipResources",
    "OfferBribeResources",
    "MiscTextInfo2",
];

fn dump_strings(setup: &Setup, out: &mut String) {
    for module in TEXT_MODULES {
        TextLibrary::add_module(&FileSystem::join(
            &FileSystem::join(&setup.exe, "Text"),
            &format!("{module}.txt"),
        ));
    }
    for module in 0..TEXT_MODULES.len() as u32 {
        let mut count = 0;
        let mut hash = 14695981039346656037u64;
        for low in 0..65536u32 {
            let id = StringId(module << 16 | low);
            let text = ResourceStrings::load(id, 4096);
            if text.is_empty() {
                continue;
            }
            count += 1;
            hash = (hash ^ fnv(&text)).wrapping_mul(1099511628211);
            if count % 200 == 1 {
                let short_text = ResourceStrings::load(id, 9);
                let one = ResourceStrings::load(id, 1);
                let two = ResourceStrings::load(id, 2);
                let _ = writeln!(
                    out,
                    "string {} {} {}|{}|{}",
                    id.0,
                    units(&text),
                    escape(&short_text),
                    escape(&one),
                    escape(&two)
                );
                let mut chars = vec![u16::from(b'#'); 24];
                let mut position = 3;
                ResourceStrings::append(&mut chars, &mut position, 20, id);
                let _ = writeln!(
                    out,
                    "append {position} {}",
                    escape(&String::from_utf16_lossy(&chars))
                );
            }
        }
        let _ = writeln!(out, "module {module} count {count} hash {hash:016x}");
    }
    let _ = writeln!(
        out,
        "copy {} {}",
        escape(&ResourceStrings::load_copy(ResourceStrings::IDS_OK)),
        units(&ResourceStrings::load_copy(StringId(0xFFFF)))
    );
    let assigned = WString::new();
    WString::assign_resource(&assigned, ResourceStrings::IDS_CLOSE);
    let _ = writeln!(out, "assign {}", escape(&assigned.required_text()));
    WString::assign_resource(&assigned, StringId(0xFFFF));
    let _ = writeln!(out, "assign {}", escape(&assigned.required_text()));
}

const ZONES: [&str; 3] = [
    "Zone_Li01_001_Planet_Li01_01",
    "Zone_Li01_013_Station_Li01_05",
    "Zone_Li01_011_Battleship_Li01_03",
];

const GROUP_NAMES: [&str; 4] = ["li_n_grp", "fc_x_grp", "co_shi_grp", "gd_im_grp"];

fn build_format(
    id: StringId,
    variant: i32,
    systems: &[SystemId],
    bases: &[BaseId],
) -> Rc<FormattedText> {
    let text = FormattedText::new();
    text.string_id.set(id);
    for index in 0..5i32 {
        let value = index * 13 + variant * 7;
        text.append_system(systems[value as usize % systems.len()]);
        text.append_base(bases[(value * 3) as usize % bases.len()]);
        text.append_string(StringId(1300 + value as u32 % 8));
        text.append_int((value * 12345 - variant * 1000000) as u32);
        text.append_reputation_instance(77);
        text.append_reputation_group(Reputation::get_id(
            GROUP_NAMES[(index + variant) as usize % GROUP_NAMES.len()],
        ));
        text.append_zone_id(if index < 2 {
            NicknameId::create(Some(ZONES[(index + variant) as usize % ZONES.len()]))
        } else {
            value as u32 % 80
        });
        text.append_installation(value % 110);
        text.append_loot(value % 105);
        let marker = FormattedTextNavigationMarker::new();
        marker.ids_name.set(StringId(0x30000 + value as u32));
        marker.system.set(systems[0]);
        text.append_navigation_marker(&marker);
        let nested = FormattedText::new();
        nested.string_id.set(StringId(1286 + index as u32));
        text.append_formatted_text(&nested);
    }
    text
}

fn dump_formats(setup: &Setup, out: &mut String) {
    for universe in setup.values("universe") {
        Universe::startup(Some(&universe));
    }
    for groups in setup.values("Groups") {
        Reputation::startup(&DataFolder::path(&groups));
    }
    ReputationVibe::alloc(77);
    let first = FormattedText::new();
    first.string_id.set(StringId(0x30000));
    let last = FormattedText::new();
    last.string_id.set(StringId(0x30001));
    ReputationVibe::set_name(77, &first, &last, None);
    let mut systems = Vec::new();
    let mut system = Universe::get_first_system();
    while let Some(current) = system {
        systems.push(current.get_id());
        system = Universe::get_next_system();
    }
    let mut bases = Vec::new();
    let mut base = Universe::get_first_base();
    while let Some(current) = base {
        bases.push(current.get_id());
        base = Universe::get_next_base();
    }
    let _ = writeln!(out, "universe {} {}", systems.len(), bases.len());
    for variant in 0..3i32 {
        let mut written = 0;
        let mut hash = 14695981039346656037u64;
        for module in 0..TEXT_MODULES.len() as u32 {
            for low in 0..65536u32 {
                let id = StringId(module << 16 | low);
                if !ResourceStrings::load(id, 4096).contains('%') {
                    continue;
                }
                let mut buffer = String::new();
                let length = build_format(id, variant, &systems, &bases)
                    .format(&mut buffer, if variant == 2 { 24 } else { 512 });
                written += 1;
                hash = (hash ^ fnv(&buffer) ^ length as u64).wrapping_mul(1099511628211);
                if written % 10 == 1 {
                    let _ = writeln!(
                        out,
                        "format {variant} {} {length} {}",
                        id.0,
                        escape(&buffer)
                    );
                }
            }
        }
        let _ = writeln!(out, "formats {variant} {written} {hash:016x}");
    }
    let none = FormattedText::new();
    let mut empty = "kept".to_string();
    let first_length = none.format(&mut empty, 10);
    let length = units(&empty);
    let _ = writeln!(
        out,
        "none {first_length} {length} {}",
        none.format(&mut empty, 0)
    );
}

fn dump_builder<TVertex: IPrimitiveVertex + Pod>(
    out: &mut String,
    name: &str,
    builder: &PrimitiveBuilderBase<TVertex>,
    second: impl Fn(&TVertex) -> String,
) {
    let _ = writeln!(
        out,
        "builder {name} type {} current {} capacity {} index {} {} fvf {:x}",
        builder.r#type.get().0,
        builder.current_vertex.get(),
        builder.vertex_capacity.get(),
        builder.current_index.get(),
        builder.index_capacity.get(),
        builder.fvf_vertex_flags.0
    );
    let vertices = builder.vertex_buffer.borrow();
    for index in 0..builder.current_vertex.get() as usize {
        let vertex = &vertices.as_ref().expect("the vertices")[index];
        let position = vertex.position();
        let _ = writeln!(
            out,
            "  {} {} {} {:02x}{:02x}{:02x}{:02x} {} {}{}",
            f(position.x),
            f(position.y),
            f(position.z),
            vertex.r(),
            vertex.g(),
            vertex.b(),
            vertex.a(),
            f(vertex.u()),
            f(vertex.v()),
            second(vertex)
        );
    }
    if let Some(indices) = builder.index_buffer.borrow().as_ref() {
        let _ = writeln!(
            out,
            "  indices {}",
            indices[..builder.current_index.get() as usize]
                .iter()
                .map(u16::to_string)
                .collect::<Vec<_>>()
                .join(",")
        );
    }
}

const PRIMITIVE_MODES: [PrimitiveMode; 10] = [
    PrimitiveMode::Points,
    PrimitiveMode::Lines,
    PrimitiveMode::LineLoop,
    PrimitiveMode::LineStrip,
    PrimitiveMode::Triangles,
    PrimitiveMode::TriangleStrip,
    PrimitiveMode::TriangleFan,
    PrimitiveMode::Quads,
    PrimitiveMode::QuadStrip,
    PrimitiveMode::Polygon,
];

fn dump_builders(out: &mut String, pipeline: Option<RenderPipelineRef>) {
    for mode in PRIMITIVE_MODES {
        let builder = PrimitiveBuilderBase::<PipelineVertex>::new_rc(pipeline.clone(), 4);
        let multi = MultiTexturePrimitiveBuilder::new(None, 4);
        multi.set_pipeline(pipeline.clone());
        builder.begin(mode);
        multi.begin(mode);
        for index in 0..9i32 {
            let number = index as f32;
            if index % 3 == 0 {
                builder.color4f(
                    number * 0.1,
                    0.5,
                    1.0 - number * 0.1,
                    0.25 * (index % 4) as f32,
                );
                multi.color3f(number * 0.1, 0.5, 1.5);
            } else if index % 3 == 1 {
                builder.color4ub(index as u8, 20, 30, 40);
                multi.color4ub(index as u8, 20, 30, 40);
            }
            builder.tex_coord2f(number * 0.125, 1.0 - number * 0.125);
            multi.tex_coord2f(number * 0.125, 1.0 - number * 0.125);
            multi.multi_tex_coord2f(number * 0.5, -index as f32 * 0.5);
            let _ = writeln!(
                out,
                "index {}",
                builder.vertex3f(number, number * 2.5, -index as f32 * 3.5)
            );
            multi.vertex3f_f32_f32_f32(number, number * 2.5, -index as f32 * 3.5);
        }
        builder.end();
        multi.end();
        dump_builder(out, &format!("{mode:?}"), &builder, |_| String::new());
        dump_builder(out, &format!("multi {mode:?}"), &multi.base, |vertex| {
            format!(" {} {}", f(vertex.second_u), f(vertex.second_v))
        });
        if matches!(mode, PrimitiveMode::Triangles | PrimitiveMode::Points) {
            builder.vertex2f(1.0, 2.0);
            for quad in 0..3u32 {
                builder.index_quad(quad, quad + 1, quad + 2, quad + 3);
                builder.index_triangle(quad, quad + 1, quad + 2);
            }
            builder.end_indexed();
            dump_builder(out, &format!("indexed {mode:?}"), &builder, |_| {
                String::new()
            });
            builder.delete();
            let _ = writeln!(
                out,
                "deleted {} {}",
                b(builder.vertex_buffer.borrow().is_none()),
                b(builder.index_buffer.borrow().is_none())
            );
        }
    }
}

fn rect(value: QuadRect) -> String {
    format!(
        "{} {} {} {}",
        f(value.x0),
        f(value.y0),
        f(value.x1),
        f(value.y1)
    )
}

fn dump_lists(out: &mut String, groups: &[&str]) {
    for group in groups {
        let list =
            QuadCache::with_lists(|lists| lists.borrow().get(&QuadGroup::new_name(group)).cloned());
        let Some(list) = list else {
            let _ = writeln!(out, "list {group} none");
            continue;
        };
        let active = list.active.borrow().clone();
        let current = list.current.borrow().as_ref().map_or(-1, |current| {
            active
                .iter()
                .position(|batch| Rc::ptr_eq(batch, current))
                .map_or(-1, |index| index as i32)
        });
        let _ = writeln!(
            out,
            "list {group} active {} spare {} current {current}",
            active.len(),
            list.spare.borrow().len()
        );
        for batch in &active {
            let _ = writeln!(
                out,
                "  batch {} texture {} count {}",
                batch.blend.get() as i32,
                batch.texture.borrow().id(),
                batch.vertex_count()
            );
            for quad in batch.quads.borrow().iter() {
                let _ = writeln!(
                    out,
                    "    quad {} {} {} {} {:08x}",
                    rect(quad.rect.get()),
                    f(quad.z.get()),
                    f(quad.rhw.get()),
                    rect(quad.uv.get()),
                    quad.color.get()
                );
            }
            for vertex in batch.vertices.borrow().iter() {
                let _ = writeln!(
                    out,
                    "    vertex {} {} {} {} {:08x} {:08x} {} {}",
                    f(vertex.position.x),
                    f(vertex.position.y),
                    f(vertex.position.z),
                    f(vertex.rhw),
                    vertex.diffuse,
                    vertex.specular,
                    f(vertex.uv.x),
                    f(vertex.uv.y)
                );
            }
        }
    }
}

fn dump_quads(out: &mut String) {
    for low in [-20.0f32, 0.0, 3.5, 99.0, 130.0] {
        for span in [0.0f32, 10.0, 64.0, 300.0] {
            let (mut a, mut c, mut u, mut v) = (low, low + span, 0.25f32, 0.75f32);
            let clipped = QuadCache::clip(&mut a, &mut c, &mut u, &mut v, 0.0, 100.0, span + 1.0);
            let _ = writeln!(
                out,
                "clip {} {} {} {} {}",
                b(clipped),
                f(a),
                f(c),
                f(u),
                f(v)
            );
        }
    }

    let camera = TextCamera::shared(Vec3::new(0.0, 0.0, 0.0), 800, 600);
    let image = QuadImage::new();
    image.uv.set(QuadRect {
        x0: 0.1,
        y0: 0.2,
        x1: 0.9,
        y1: 0.8,
    });
    let other = QuadImage::new();
    other.copy_from(&image);
    other.uv.set(QuadRect {
        x0: 0.3,
        ..other.uv.get()
    });
    let groups = ["a", "b", "never"];
    for (index, group) in groups.iter().take(2).enumerate() {
        QuadCache::set_group(QuadGroup::new_name(group));
        QuadCache::get_batch(&image, QuadBlend::Alpha, false);
        for step in 0..6 {
            let number = step as f32;
            QuadCache::add_billboard(
                &camera,
                Vec3::new(number * 3.0 - 8.0, number * 2.0 - 5.0, -10.0 - number),
                0x80402010 + step as u32,
                2.0 + number,
                number * 0.4,
            );
            QuadCache::add_billboard(
                &camera,
                Vec3::new(number * 3.0 - 8.0, 1.0, -20.0),
                0xFF00FF00,
                30.0,
                0.0,
            );
        }
        QuadCache::get_batch(&other, QuadBlend::Additive, true);
        let red = [1.0f32, 0.5, 0.25, 1.0];
        let dark = [0.001f32, 0.0, 0.002, 1.0];
        for step in 0..5 {
            let number = step as f32;
            QuadCache::add_flare(
                Some(&camera),
                Vec3::new(number * 2.0 - 5.0, number - 2.0, -6.0 - number * 4.0),
                &red,
                &dark,
                1.0 + number,
                0.2 * number,
            );
        }
        QuadCache::add_flare(
            Some(&camera),
            Vec3::new(0.0, 0.0, 5.0),
            &red,
            &red,
            1.0,
            1.0,
        );
        QuadCache::get_batch(&image, QuadBlend::Alpha, index == 0);
        QuadCache::get_batch(&image, QuadBlend::Alpha, false).add_quad_rect_uv_color(
            QuadRect {
                x0: 1.0,
                y0: 2.0,
                x1: 3.0,
                y1: 4.0,
            },
            image.uv.get(),
            0x12345678,
        );
    }
    dump_lists(out, &groups);
    QuadCache::clear();
    dump_lists(out, &groups);
}

fn dump_fades(out: &mut String) {
    DisplayManager::set_screen_width(1024);
    DisplayManager::set_screen_height(768);
    fn state(out: &mut String, step: &str) {
        let _ = writeln!(
            out,
            "fade {step} {} {} {} {} covered {}",
            f(ScreenFade::alpha()),
            f(ScreenFade::target()),
            b(ScreenFade::fading()),
            f(ScreenFade::duration()),
            b(ScreenFade::is_covered())
        );
    }
    fn run(out: &mut String, name: &str, count: i32, seconds: f32) {
        for step in 0..count {
            ScreenFade::update(seconds);
            state(out, &format!("{name} {step}"));
        }
    }
    state(out, "start");
    ScreenFade::fade_in_from(Vec3::new(1.0, 0.5, 0.0), 2.0, true);
    run(out, "in", 30, 0.07);
    ScreenFade::fade_out();
    run(out, "out", 15, 0.09);
    ScreenFade::fade_out_to(Vec3::new(0.0, 0.0, 0.2), 0.5);
    run(out, "outto", 8, 0.25);
    ScreenFade::fade_in(false);
    run(out, "in2", 4, 0.3);
    ScreenFade::fade(0.5, 3.0);
    run(out, "fade", 6, 0.05);
    ScreenFade::set_alpha_f32(1.0);
    state(out, "set");

    fn bars(out: &mut String, step: &str) {
        let visible = Letterbox::visible_rect();
        let _ = writeln!(
            out,
            "letterbox {step} {} {} {} {} {} {} {}",
            f(Letterbox::amount()),
            f(Letterbox::target()),
            b(Letterbox::is_on()),
            visible.leftmost(),
            visible.topmost(),
            visible.get_width(),
            visible.get_height()
        );
    }
    bars(out, "start");
    Letterbox::set(1.0, 3.0);
    for step in 0..20 {
        Letterbox::tick(0.03);
        bars(out, &format!("on {step}"));
    }
    ScreenFade::set_alpha_f32(0.0);
    Letterbox::set(0.25, 1.5);
    for step in 0..12 {
        Letterbox::tick(0.05);
        bars(out, &format!("off {step}"));
    }
    for (width, height) in [(640, 480), (1280, 1024), (1920, 1080), (800, 600)] {
        DisplayManager::set_screen_width(width);
        DisplayManager::set_screen_height(height);
        bars(out, &format!("{width}x{height}"));
    }
}

fn dump_block(out: &mut String, name: &str, block: &Rc<TextBlock>) {
    let size = block.get_size();
    let _ = writeln!(
        out,
        "block {name} lines {} size {} {} text {}",
        block.get_line_count(),
        size.width,
        size.height,
        block.text.length()
    );
    let lines = block.lines.borrow().clone();
    for line in &lines {
        let string = line.string.borrow().clone();
        let line_size = string.get_size();
        let _ = writeln!(
            out,
            "  {} {} {} {}",
            b(line.number.get()),
            line_size.width,
            line_size.height,
            escape(string.get_text().as_deref().unwrap_or("null"))
        );
    }
}

const SAMPLES: [&str; 9] = [
    "",
    " ",
    "Word",
    "The quick brown fox jumps over the lazy dog.",
    "Two  spaces   and trailing   ",
    "Line one\nLine two\r\nLine three\tand a tab",
    "Supercalifragilisticexpialidocious pneumonoultramicroscopicsilicovolcanoconiosis",
    "\n\n",
    "caf\u{e9} \u{20ac} 100 \u{2014} na\u{ef}ve r\u{e9}sum\u{e9}",
];

fn dump_layout(out: &mut String) {
    let font = FakeFont::shared("fake", 17);
    let larger = FakeFont::shared("larger", 23);
    let mut texts: Vec<String> = SAMPLES.iter().map(|text| text.to_string()).collect();
    let mut low = 0u32;
    while low < 65536 && texts.len() < SAMPLES.len() + 25 {
        let text = ResourceStrings::load(StringId(1 << 16 | low), 700);
        if units(&text) > 60 {
            texts.push(text);
        }
        low += 37;
    }
    for (text_index, text) in texts.iter().enumerate() {
        for width in [40u32, 150, 400, 0x7FFF] {
            let block = TextBlock::new();
            block.set_font(Some(font.clone()));
            block.set_max_width(width);
            block.set_wrap(true);
            block.set_text(Some(text));
            dump_block(out, &format!("wrap {text_index} {width}"), &block);
            block.max_lines.set(2);
            block.set_max_width(width + 1);
            block.set_font(Some(larger.clone()));
            dump_block(out, &format!("wrap2 {text_index} {width}"), &block);
            block.set_wrap(false);
            dump_block(out, &format!("plain {text_index} {width}"), &block);
            block.set_text(None);
            dump_block(out, &format!("null {text_index} {width}"), &block);
            block.clear();
        }
    }
    for length in -1..12i32 {
        let size = font.get_size(Some("sizes"), if length == -1 { -1 } else { length.min(5) });
        let _ = writeln!(
            out,
            "size {length} {} {} fit {}",
            size.width,
            size.height,
            font.count_fit((length * 5 + 5) as u32, "sizes", -1)
        );
    }
}

pub fn frame(
    out: &mut String,
    scene: &str,
    width: i32,
    height: i32,
    body: impl FnOnce(&mut String),
) {
    let pipeline = RenderHost::pipeline();
    let trace = Rc::new(RefCell::new(DrawTrace::new()));
    {
        let requested = BuffersInfo {
            width: width as u32,
            height: height as u32,
            color_depth: ColorDepth::Bits32,
            depth_bits: 24,
            stencil_bits: 8,
            presentation_interval: 0,
            buffer_count: 2,
            flip: true,
            ..Default::default()
        };
        let mut made = BuffersInfo::default();
        assert!(
            pipeline
                .borrow_mut()
                .create_buffers(0, &requested, &mut made),
            "the buffers are made"
        );
        DisplayManager::set_screen_width(width);
        DisplayManager::set_screen_height(height);
        let mut pipeline = pipeline.borrow_mut();
        pipeline.set_trace(Some(trace.clone()));
        pipeline.set_clear_color(0xFF203050);
        pipeline.begin_scene();
        pipeline.clear(true, true, None);
    }
    body(out);
    {
        let mut pipeline = pipeline.borrow_mut();
        pipeline.end_scene();
        pipeline.present();
        pipeline.set_trace(None);
    }
    for line in trace.borrow().lines() {
        let _ = writeln!(out, "{scene}: {line}");
    }
}

pub fn dump_vertices(out: &mut String) {
    let state = OpenGl::state();
    let vertices = state.vertices.borrow();
    let used = &vertices[..state.vertex_count.get() as usize];
    let mode = state
        .mode
        .get()
        .map_or("none".to_string(), |mode| format!("{mode:?}"));
    let _ = writeln!(
        out,
        "gl {mode} {} {} {:016x}",
        state.vertex_count.get(),
        state.index_count.get(),
        fnv_bytes(bytemuck::cast_slice(used))
    );
}

#[cfg(not(target_arch = "wasm32"))]
fn create_pipeline(profile: &ProfileSection) -> Option<RenderPipelineRef> {
    RenderPipeline::create(profile)
}

#[cfg(target_arch = "wasm32")]
fn create_pipeline(_profile: &ProfileSection) -> Option<RenderPipelineRef> {
    None
}

pub fn start_engine(setup: &Setup) -> (RenderPipelineRef, Rc<SceneEngine>) {
    assert!(
        ProfileFile::open_dacom(&FileSystem::join(&setup.exe, "dacom.ini")),
        "dacom.ini opens"
    );
    liberty_graphics::testing::set_detailed_trace(true);
    let dacom = ProfileFile::dacom();
    let pipeline = create_pipeline(dacom.section("RenderPipeline")).expect("a graphics device");
    let textures = TextureLibrary::new(
        dacom.section("TextureLibrary"),
        dacom.section("TextureFormatMaps"),
        &pipeline,
    );
    RenderHost::start(&pipeline, &textures);
    let engine = SceneEngine::new();
    EngineHost::set_engine(engine.clone());
    engine.add_component(RenderHost::create_deformables(&engine) as Rc<dyn IEngineComponent>);
    engine.add_component(RenderHost::renderer() as Rc<dyn IEngineComponent>);
    engine.add_component(RenderHost::wires() as Rc<dyn IEngineComponent>);
    (pipeline, engine)
}

pub fn stop_engine(pipeline: RenderPipelineRef, engine: Rc<SceneEngine>) {
    RenderHost::stop();
    EngineHost::set_engine(SceneEngine::new());
    drop(engine);
    pipeline.borrow_mut().dispose();
}

fn dump_pipeline(setup: &Setup, out: &mut String) {
    let (pipeline, engine) = start_engine(setup);

    dump_shapes(setup);
    dump_cursors(setup, out);
    dump_draws(setup);
    dump_wires(setup, &engine);
    dump_fonts(setup);
    Mouse::shutdown();
    let _ = writeln!(
        out,
        "shutdown {} {} {}",
        Mouse::with_cursors(|cursors| cursors.borrow().len()),
        Mouse::cursor_shapes().count(),
        b(Mouse::cursors_loaded())
    );

    stop_engine(pipeline, engine);
}

fn census(setup: &Setup, name: &str) -> Rc<CensusWriter> {
    CensusWriter::create(&setup.path(name)).expect("the census opens")
}

fn dump_shapes(setup: &Setup) {
    let census = census(setup, "shapes.txt");
    let mut files = setup.values("effect_shapes");
    files.extend(
        [
            "mouse.ini",
            r"Interface\ButtonTextures.ini",
            r"Interface\NeuroNet\NavMap\NewNavMap\NavMapTextures.ini",
        ]
        .map(str::to_string),
    );
    for file in files {
        let map: Rc<dyn ShapeMap> = ShapeMapBase::new_rc();
        map.load(&file);
        ClientCensus::write_shape_map(&census, &file, &map);
        let first = map.get_enumerator().next().map(|(name, _)| name);
        census.flag(Some("found"), map.find_shape(first.as_deref()).is_some());
        census.flag(
            Some("missing"),
            map.lookup(Some("no_such_shape".to_string())).is_some(),
        );
        map.unload();
        census.integer(Some("unloaded"), i64::from(map.count()));
    }
    census.close();
}

fn current_cursor() -> String {
    Mouse::with_current_cursor(|cursor| {
        cursor
            .borrow()
            .as_ref()
            .map_or("none".to_string(), |cursor| cursor.name.borrow().clone())
    })
}

fn dump_cursors(setup: &Setup, out: &mut String) {
    DisplayManager::set_screen_width(1024);
    DisplayManager::set_screen_height(768);
    Mouse::load_cursors();
    let census = census(setup, "cursors.txt");
    Mouse::census_cursors(&census);
    census.close();
    let _ = writeln!(
        out,
        "cursor {} {}",
        current_cursor(),
        b(Mouse::is_arrow_cursor())
    );
    let cursors = Mouse::with_cursors(|cursors| cursors.borrow().clone());
    for cursor in &cursors {
        let name = cursor.name.borrow().clone();
        Mouse::set_cursor(Some(&name.to_uppercase()), units(&name).is_multiple_of(2));
        let found = Mouse::find_cursor(Some("default"))
            .map_or("none".to_string(), |cursor| cursor.name.borrow().clone());
        let _ = writeln!(
            out,
            "cursor {name} current {} arrow {} found {found}",
            current_cursor(),
            b(Mouse::is_arrow_cursor())
        );
        for time in [0.0f32, 0.37, 1.9, 100.25] {
            cursor.update(&Mouse::cursor_shapes(), time);
            let mut corners = [0.0f32; 8];
            let drawn = cursor.get_corners(&mut corners, 400, 300);
            let _ = writeln!(
                out,
                "  {} frame {} shape {} angle {} {} {}",
                f(time),
                cursor.shown_frame.get(),
                cursor.shape_name.borrow(),
                f(cursor.angle.get()),
                b(drawn),
                floats(&corners)
            );
        }
    }
    Mouse::set_cursor(Some("no such cursor"), false);
    let _ = writeln!(out, "cursor {}", current_cursor());
    Mouse::set_cursor(Some("DEFAULT"), false);
    let _ = writeln!(out, "cursor {}", current_cursor());
    for component in [-5, 0, 128, 255, 300] {
        let _ = writeln!(
            out,
            "component {component} {}",
            MouseCursor::clamp_component(component)
        );
    }
    for button in [-1, 0, 1, 8, 9] {
        let event = MouseMouseEvent::new_button_pressed_double_click(button, true, button % 2 == 0);
        let base = event.key_map_state_base();
        let _ = writeln!(
            out,
            "event {button} {} {} {} {}",
            base.key.get().0,
            b(base.down.get()),
            b(base.double_click.get()),
            b(event.moved.get())
        );
    }
}

fn shapes(out: &mut String) {
    for mode in PRIMITIVE_MODES {
        OpenGl::begin(mode);
        for index in 0..9i32 {
            let number = index as f32;
            OpenGl::tex_coord2f(number * 0.1, number * 0.2);
            OpenGl::color4f(number * 0.1, 0.3, 1.2, 0.5);
            if index % 2 == 0 {
                OpenGl::color3ub((index * 20) as u8, 5, 250);
            }
            OpenGl::vertex3f(number * 7.0, number * number * 3.0, number * 0.1);
        }
        dump_vertices(out);
        OpenGl::end();
    }
}

fn dump_draws(setup: &Setup) {
    let mut out = String::new();
    let camera = TextCamera::shared(Vec3::new(5.0, 2.0, 30.0), 800, 600);
    let mut world = Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(1.0, -2.0, 3.0));
    world.matrix3 = Mat3::from_rotation_z(20.0f32.to_radians())
        * Mat3::from_rotation_x(10.0f32.to_radians())
        * Mat3::from_rotation_y(30.0f32.to_radians());
    let map: Rc<dyn ShapeMap> = ShapeMapBase::new_rc();
    map.load("mouse.ini");
    let shape = map.get_enumerator().next().expect("a shape").1;
    let image = QuadImage::new();
    *image.texture.borrow_mut() = shape.get_pipeline_handle(0);
    image.uv.set(QuadRect {
        x0: 0.0,
        y0: 0.25,
        x1: 1.0,
        y1: 0.75,
    });

    frame(&mut out, "gl", 800, 600, |out| {
        OpenGl::init();
        OpenGl::frame_reset();
        OpenGl::clear_color(0.2, 0.4, 0.6, 1.0);
        OpenGl::clear(true, true);
        OpenGl::set_viewport(10, 20, 700, 500);
        OpenGl::ortho_screen();
        shapes(out);
        for capability in [
            GlCapability::CullFace,
            GlCapability::Lighting,
            GlCapability::Fog,
            GlCapability::DepthTest,
            GlCapability::Blend,
            GlCapability::Texture2D,
        ] {
            OpenGl::enable(capability);
            OpenGl::begin(PrimitiveMode::Triangles);
            OpenGl::vertex3fv(Vec3::new(1.0, 2.0, 3.0));
            OpenGl::vertex3fv(Vec3::new(4.0, 2.0, 3.0));
            OpenGl::vertex3fv(Vec3::new(4.0, 6.0, 3.0));
            OpenGl::end();
            OpenGl::disable(capability);
            OpenGl::begin(PrimitiveMode::LineStrip);
            OpenGl::vertex3f(1.0, 2.0, 3.0);
            OpenGl::vertex3f(4.0, 2.0, 3.0);
            OpenGl::end();
        }
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::enable(GlCapability::Blend);
        OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        OpenGl::depth_function(CompareFunction::Less);
        OpenGl::depth_mask(false);
        OpenGl::set_fog(&[0.5, 0.25, 1.0], 10.0, 200.0);
        OpenGl::bind_texture(shape.get_pipeline_handle(0));
        shapes(out);
        OpenGl::disable(GlCapability::Fog);
        OpenGl::push_projection();
        OpenGl::set_camera(Some(&camera));
        OpenGl::set_viewport_to_camera(Some(&camera));
        shapes(out);
        OpenGl::world_transform(Some(&camera), world);
        shapes(out);
        OpenGl::pop_projection();
        shapes(out);
        OpenGl::ortho_camera(Some(&camera));
        OpenGl::begin_flat_draw(world);
        shapes(out);
        OpenGl::set_viewport_to_camera(None);
        OpenGl::perspective_camera(Some(&camera));
        OpenGl::perspective(60.0, 1.5, 0.5, 900.0);
        shapes(out);
        let mut viewport = [0i32; 4];
        OpenGl::get_viewport(&mut viewport);
        let _ = writeln!(
            out,
            "viewport {} {} {} {}",
            viewport[0], viewport[1], viewport[2], viewport[3]
        );
        OpenGl::depth_mask(true);
        OpenGl::depth_function(CompareFunction::LessEqual);
    });

    frame(&mut out, "fade", 1280, 720, |_| {
        for alpha in [0.0f32, 0.4, 0.9995, 1.0] {
            ScreenFade::set_alpha_f32(alpha);
            ScreenFade::draw(None);
            ScreenFade::fade_in_from(Vec3::new(0.25, 0.5, 0.75), 1.0, false);
            ScreenFade::set_alpha(alpha);
            ScreenFade::draw(Some(&camera));
        }
    });

    frame(&mut out, "sphere", 800, 600, |out| {
        OpenGl::set_camera(Some(&camera));
        WireSphere::draw(Some(&camera), world, 5.0, 12, 7);
        let _ = writeln!(
            out,
            "points {:016x}",
            WireSphere::with_points(|points| fnv_bytes(bytemuck::cast_slice(
                &points.borrow()[..12 * 7]
            )))
        );
        WireSphere::draw(None, Affine3::IDENTITY, 2.5, 3, 3);
        let _ = writeln!(
            out,
            "points {:016x}",
            WireSphere::with_points(|points| fnv_bytes(bytemuck::cast_slice(
                &points.borrow()[..9]
            )))
        );
    });

    frame(&mut out, "builders", 800, 600, |out| {
        dump_builders(out, Some(RenderHost::pipeline()))
    });

    frame(&mut out, "quads", 1024, 768, |out| {
        QuadCache::set_group(QuadGroup::new_name("test"));
        QuadCache::get_batch(&image, QuadBlend::Alpha, false);
        for step in 0..4 {
            let number = step as f32;
            QuadCache::add_billboard(
                &camera,
                Vec3::new(number * 3.0 - 8.0, number * 2.0 - 5.0, number),
                0x80402010 + step as u32,
                2.0 + number,
                number * 0.4,
            );
        }
        QuadCache::get_batch(&image, QuadBlend::Additive, false).add_quad_rect_uv_color(
            QuadRect {
                x0: 1.0,
                y0: 2.0,
                x1: 300.0,
                y1: 40.0,
            },
            image.uv.get(),
            0x12345678,
        );
        QuadCache::set_group(QuadGroup::new_name("other"));
        QuadCache::get_batch(&image, QuadBlend::None, true).add_quad_rect_uv_color(
            QuadRect {
                x0: 5.0,
                y0: 6.0,
                x1: 7.0,
                y1: 8.0,
            },
            image.uv.get(),
            0xFFFFFFFF,
        );
        let pipeline = RenderHost::pipeline();
        QuadCache::flush(&pipeline, QuadGroup::new_name("test"));
        dump_lists(out, &["test", "other"]);
        QuadCache::set_group(QuadGroup::new_name("other"));
        QuadCache::flush(&pipeline, QuadCache::current_group_key());
        dump_lists(out, &["test", "other"]);
        let mut uvs = [
            BigImageUv { u: 0.0, v: 1.0 },
            BigImageUv { u: 1.0, v: 1.0 },
            BigImageUv { u: 1.0, v: 0.0 },
            BigImageUv { u: 1.0, v: 0.0 },
        ];
        for (left, right) in [(-20.0f32, 600.0f32), (2000.0, 2100.0)] {
            let rectangle = BigImageRectangle::new();
            rectangle.left.set(left);
            rectangle.right.set(right);
            rectangle.top.set(500.0);
            rectangle.bottom.set(30.0);
            QuadCache::draw_image(
                shape.get_pipeline_handle(0),
                0xFF808080,
                &rectangle,
                &mut uvs,
            );
        }
    });

    frame(&mut out, "mouse", 1024, 768, |out| {
        Mouse::set_cursor(Some("ARROW"), false);
        Mouse::update();
        let position = Mouse::position();
        let _ = writeln!(
            out,
            "mouse {} {} {}",
            position.x,
            position.y,
            b(Mouse::left_down())
        );
    });
    map.unload();
    FileSystem::write_all_bytes(&setup.path("draws.txt"), out.as_bytes())
        .expect("the draws are written");
}

fn dump_wires(setup: &Setup, engine: &Rc<SceneEngine>) {
    let mut out = String::new();
    let mut libraries: Vec<Box<dyn FnOnce()>> = Vec::new();
    let camera = TextCamera::shared(Vec3::new(0.0, 5.0, 60.0), 800, 600);
    for model in [
        r"ships\liberty\li_elite\li_elite.cmp",
        r"solar\dockable\station_large_b_lod.cmp",
        r"solar\nebula\exclu_generic_sphere.3db",
    ] {
        let archive = DataFolder::open_archive(model).expect("the archive opens");
        let root = archive.root();
        let textures = RenderHost::textures()
            .borrow_mut()
            .load_library(Some(&root));
        let materials = RenderHost::materials().load_library(Some(&root));
        let meshes = RenderHost::meshes().load_library(Some(&root));
        libraries.push(Box::new(move || textures.dispose()));
        libraries.push(Box::new(move || materials.dispose()));
        libraries.push(Box::new(move || meshes.dispose()));
        let mut lease = engine
            .create_archetype(&PartName::from_name(model), Some(&root))
            .expect("the archetype is made");
        let instance = engine
            .create_instance(Some(lease.archetype()), None)
            .expect("the instance is made");
        let orientation = Mat3::from_rotation_x(15.0f32.to_radians())
            * Mat3::from_rotation_y(35.0f32.to_radians());
        instance.set_transform(Affine3::from_mat3_translation(
            orientation,
            Vec3::new(1.0, 2.0, 3.0),
        ));
        let mut parts: Vec<Rc<EngineInstance>> = vec![instance.clone()];
        parts.extend(instance.descendants());
        let _ = writeln!(out, "model {model} parts {}", parts.len());
        for part in parts.iter().take(12) {
            let wire = CachedWirePart::new();
            wire.load(part.clone(), 0xFF102030);
            let vertices = wire.vertices.borrow();
            let mut hash = 14695981039346656037u64;
            if let Some(vertices) = vertices.as_ref() {
                for vertex in vertices {
                    hash = fnv_bytes(bytemuck::bytes_of(vertex)) ^ hash.wrapping_mul(31);
                }
            }
            let indices = wire
                .indices
                .borrow()
                .as_ref()
                .map_or("none".to_string(), |indices| {
                    format!("{:016x}", fnv_units(indices))
                });
            let _ = writeln!(
                out,
                "  part {} vertices {} {} indices {} {indices} {hash:016x}",
                part.archetype().name(),
                wire.vertex_count.get(),
                vertices
                    .as_ref()
                    .map_or(-1, |vertices| vertices.len() as i32),
                wire.index_count.get()
            );
        }
        frame(&mut out, "wire", 800, 600, |out| {
            RenderHost::pipeline()
                .borrow_mut()
                .set_perspective(50.0, 1.0, 1.0, 1000.0);
            let cached = CachedWire::new();
            cached.init(Some(&instance), 0xFF405060);
            cached.draw(&camera, instance.transform());
            cached.mark(parts.last(), false);
            cached.hide_marked();
            cached.draw(&camera, instance.transform());
            cached.mark(Some(&instance), true);
            cached.hide_marked();
            cached.draw(&camera, instance.transform());
            cached.show(Some(&instance), parts.len() < 8, 0xFF0000FF);
            cached.draw(&camera, instance.transform());
            cached.delete();
            Wireframe::draw(
                Some(&camera),
                Some(&instance),
                true,
                Rgba::new_u8_u8_u8_u8(255, 128, 0, 255),
                true,
                1.0,
            );
            Wireframe::draw(
                Some(&camera),
                Some(&instance),
                false,
                Rgba::new_u8_u8_u8_u8(255, 128, 0, 128),
                false,
                1.5,
            );
            Wireframe::draw_hidden_line(
                Some(&camera),
                Some(&instance),
                true,
                Rgba::new_u8_u8_u8_u8(20, 200, 90, 255),
                1.0,
            );
            let solid = Wireframe::draw_solid(
                Some(&camera),
                Some(&instance),
                true,
                Rgba::new_u8_u8_u8_u8(20, 200, 90, 100),
                true,
                1.0,
                false,
            );
            let scaled = Wireframe::draw_solid(
                Some(&camera),
                Some(&instance),
                false,
                Rgba::new_u8_u8_u8_u8(20, 200, 90, 100),
                false,
                1.2,
                true,
            );
            let none =
                Wireframe::draw_solid(Some(&camera), None, true, Rgba::new(), true, 1.0, false);
            let _ = writeln!(out, "solid {solid:?} {scaled:?} {none:?}");
            RenderHost::batcher().flush(true);
        });
        instance.destroy();
        lease.dispose();
    }
    while let Some(library) = libraries.pop() {
        library();
    }
    FileSystem::write_all_bytes(&setup.path("wires.txt"), out.as_bytes())
        .expect("the wires are written");
}

fn dump_fonts(setup: &Setup) {
    DisplayManager::set_screen_width(1024);
    DisplayManager::set_screen_height(768);
    for fonts in setup.values("fonts") {
        Font::read_file(Some(&fonts));
    }
    let census = census(setup, "fonts.txt");
    Font::census_fonts(&census);
    census.close();
    let mut out = String::new();
    let list = Font::with_fonts(|fonts| fonts.borrow().clone());
    for (width, height) in [(1024, 768), (800, 600), (1600, 1200)] {
        DisplayManager::set_screen_width(width);
        DisplayManager::set_screen_height(height);
        Font::reset();
        for font in &list {
            let size = font.get_size(
                Some("The quick brown fox jumps over the lazy dog 0123456789"),
                -1,
            );
            let none = font.get_size(None, -1);
            let mut widths = [0i32; 20];
            font.get_widths("-.0123456789MK%/", 18, &mut widths);
            let offset = font
                .height_offsets_by_screen_width
                .borrow()
                .get(&width)
                .copied()
                .unwrap_or(0);
            let _ = writeln!(
                out,
                "{width}x{height} {} height {} pixel {} offset {offset} size {} {} {} A {} fit {} widths {}",
                font.get_nickname(),
                font.get_height(),
                font.get_pixel_height(),
                size.width,
                size.height,
                none.width,
                f(font.get_char_width(u16::from(b'A'))),
                font.count_fit(200, "The quick brown fox jumps over the lazy dog", -1),
                widths
                    .iter()
                    .map(i32::to_string)
                    .collect::<Vec<_>>()
                    .join(",")
            );
        }
    }
    let found = Font::find_font(Some("ListText")).map_or(String::new(), |font| font.get_nickname());
    let _ = writeln!(
        out,
        "found {found} {}",
        b(Font::find_font(Some("missing")).is_none())
    );
    FileSystem::write_all_bytes(&setup.path("font_metrics.txt"), out.as_bytes())
        .expect("the metrics are written");

    let mut draws = String::new();
    frame(&mut draws, "fonts", 1024, 768, |draws| {
        Font::reset();
        Font::set_color(Rgba::new_u8_u8_u8_u8(255, 200, 100, 255));
        let font = Font::require_font("ListText");
        let text = Font::create_string();
        text.set_font(Some(font.clone()));
        text.set_text(Some("Parity of text drawing"));
        let position = [100.25f32, 50.75];
        text.draw(&position, 0.0, 0.0);
        text.draw(&position, 20.0, 30.0);
        text.set_shadow(false);
        text.draw(&[-30.0, 760.0], 0.0, 0.0);
        let block = TextBlock::new();
        block.set_font(Some(font.clone()));
        block.set_wrap(true);
        block.set_text(Some("A block of text that wraps over a few lines so that the box draws them below each other."));
        let boxed = TextBox::new();
        boxed.x.set(200.0);
        boxed.y.set(100.0);
        boxed.width.set(150.0);
        boxed.height.set(80.0);
        boxed.horizontal_align.set(TextAlignment::Center);
        boxed.vertical_align.set(TextAlignment::Far);
        boxed.draw_text(Some(&block), 0.0, 0.0);
        boxed.horizontal_align.set(TextAlignment::Far);
        boxed.vertical_align.set(TextAlignment::Center);
        boxed.draw(&text, 0.0, 0.0);
        block.set_number("-123,456K");
        block.get_size();
        let line = block.lines.borrow()[0].string.borrow().clone();
        line.draw(&[300.0, 300.0], 0.0, 0.0);
        let number = FontGlyphNumberString::new();
        number.set_font(Some(font));
        number.print("98.7%");
        let size = number.get_size();
        let _ = writeln!(draws, "number {} {}", size.width, size.height);
        number.draw(&[1000.0, 10.0], 0.0, 0.0);
        Font::flush();
        dump_lists(draws, &["font"]);
    });
    FileSystem::write_all_bytes(&setup.path("font_draws.txt"), draws.as_bytes())
        .expect("the draws are written");
    Font::shutdown();
}
