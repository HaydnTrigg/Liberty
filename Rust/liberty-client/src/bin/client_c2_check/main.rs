mod controls;
mod fixed_context;
mod keys;
mod pages;
mod window_dump;

use liberty_client::ClientConfig;
use liberty_client::PerformanceOptions;
use liberty_client::common::CameraDistances;
use liberty_client::common::DisplayManager;
use liberty_client::interface::WindowManager;
use liberty_engine::cameras::ViewPane;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::profile::ProfileFile;
use liberty_files::text::TextLibrary;
use liberty_graphics::BuffersInfo;
use liberty_graphics::ColorDepth;
use liberty_graphics::RenderPipeline;
use liberty_graphics::textures::TextureLibrary;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use liberty_platform::interop::gdi;
use liberty_rendering::interop::RenderHost;

pub struct Setup {
    pub output: String,
}

impl Setup {
    pub fn path(&self, name: &str) -> String {
        FileSystem::join(&self.output, name)
    }
}

pub struct Random(u32);

impl Random {
    pub fn new(seed: u32) -> Self {
        Self(seed)
    }
    pub fn next(&mut self, count: u32) -> u32 {
        self.0 = self.0.wrapping_mul(1664525).wrapping_add(1013904223);
        (self.0 >> 16) % count
    }
}

pub fn f(value: f32) -> String {
    if value.is_nan() {
        "nan".to_string()
    } else {
        format!("{:08x}", value.to_bits())
    }
}

pub fn v(value: Vector) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

type Section = fn(&Setup, &mut String);

const SECTIONS: [(&str, Section); 3] = [
    ("keys", keys::dump),
    ("controls", controls::dump),
    ("pages", pages::dump),
];

const TABLES: [&str; 7] = [
    "Resources.txt",
    "InfoCards.txt",
    "MiscText.txt",
    "NameResources.txt",
    "EquipResources.txt",
    "OfferBribeResources.txt",
    "MiscTextInfo2.txt",
];

const SCREEN_WIDTH: i32 = 1024;
const SCREEN_HEIGHT: i32 = 768;

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 4 && arguments.len() != 5 {
        eprintln!(
            "usage: client-c2-check <data folder> <exe folder> <output folder> [<sections|all>]"
        );
        std::process::exit(2);
    }
    let (data, exe, output) = (&arguments[1], &arguments[2], &arguments[3]);
    let sections = arguments
        .get(4)
        .cloned()
        .unwrap_or_else(|| "all".to_string());
    Log::set_max_severity(LogSeverity::Fatal);
    DataFolder::open(data);
    for table in TABLES {
        TextLibrary::add_module(&FileSystem::join(&FileSystem::join(exe, "Text"), table));
    }
    gdi::set_font_folder(&DataFolder::path("FONTS"));
    start_rendering(exe);
    PerformanceOptions::with_enum_values(|values| values.borrow_mut().fill(1.0));
    ClientConfig::current()
        .debug_option_values
        .borrow_mut()
        .fill(1);
    let camera = WindowManager::camera();
    camera.set_viewport(ViewPane::new(0, 0, SCREEN_WIDTH - 1, SCREEN_HEIGHT - 1));
    camera.set_clip(
        CameraDistances::INTERFACE_Z_NEAR,
        CameraDistances::INTERFACE_Z_FAR,
    );
    camera.set_fov_x(WindowManager::INTERFACE_FOV_X);
    DisplayManager::set_screen_width(SCREEN_WIDTH);
    DisplayManager::set_screen_height(SCREEN_HEIGHT);

    let setup = Setup {
        output: output.clone(),
    };
    for (name, dump) in SECTIONS {
        if sections == "all"
            || sections
                .split(',')
                .any(|item| item.eq_ignore_ascii_case(name))
        {
            let mut out = String::new();
            dump(&setup, &mut out);
            FileSystem::write_all_bytes(&setup.path(&format!("{name}.txt")), out.as_bytes())
                .expect("cannot write the dump");
        }
    }
    std::process::exit(0);
}

fn start_rendering(exe: &str) {
    assert!(
        ProfileFile::open_dacom(&FileSystem::join(exe, "dacom.ini")),
        "dacom.ini opens"
    );
    let pipeline = RenderPipeline::create(ProfileFile::dacom().section("RenderPipeline"))
        .expect("a graphics device");
    let textures = TextureLibrary::new(
        ProfileFile::dacom().section("TextureLibrary"),
        ProfileFile::dacom().section("TextureFormatMaps"),
        &pipeline,
    );
    RenderHost::start(&pipeline, &textures);
    let requested = BuffersInfo {
        width: SCREEN_WIDTH as u32,
        height: SCREEN_HEIGHT as u32,
        color_depth: ColorDepth::Bits32,
        depth_bits: 24,
        stencil_bits: 8,
        presentation_interval: 0,
        buffer_count: 2,
        flip: true,
        ..Default::default()
    };
    assert!(
        pipeline
            .borrow_mut()
            .create_buffers(0, &requested, &mut BuffersInfo::default()),
        "the buffers are made"
    );
    let engine = SceneEngine::new();
    EngineHost::set_engine(engine.clone());
    engine.add_component(RenderHost::create_deformables(&engine));
    engine.add_component(RenderHost::renderer());
    engine.add_component(RenderHost::wires());
}
