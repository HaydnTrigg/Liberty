mod chat_state;
#[path = "../client_c2_check/fixed_context.rs"]
mod fixed_context;
mod map_state;
mod scenario;
mod server;
mod state;
mod trade_state;
#[path = "../client_c2_check/window_dump.rs"]
mod window_dump;

use liberty_client::ClientConfig;
use liberty_client::ClientMain;
use liberty_client::PerformanceOptions;
use liberty_client::bases::LocationController;
use liberty_client::common::ArchetypeClientFactory;
use liberty_client::common::DisplayManager;
use liberty_client::interface::InterfaceSound;
use liberty_client::interface::RichText;
use liberty_client::interface::WindowManager;
use liberty_client::screens::Chat;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::profile::ProfileFile;
use liberty_game::GameRandom;
use liberty_game::common::ArchetypeIClientObjectFactory;
use liberty_game::common::DataConfig;
use liberty_game::common::GdiTextContext;
use liberty_game::common::RichTextLayout;
use liberty_game::common::Timing;
use liberty_graphics::BuffersInfo;
use liberty_graphics::ColorDepth;
use liberty_graphics::RenderPipeline;
use liberty_graphics::textures::TextureLibrary;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use liberty_platform::interop::gdi;
use liberty_rendering::interop::RenderHost;
use std::rc::Rc;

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

fn main() {
    let arguments: Vec<String> = std::env::args().skip(1).collect();
    if arguments.len() != 5 {
        eprintln!(
            "usage: client-c6-check <exe folder> <scenario file> <output file> <width> <height>"
        );
        std::process::exit(2);
    }
    let (exe, scenario, output) = (&arguments[0], &arguments[1], &arguments[2]);
    let width: i32 = arguments[3].parse().expect("no width");
    let height: i32 = arguments[4].parse().expect("no height");
    std::env::set_current_dir(exe).expect("cannot enter the exe folder");
    Log::set_max_severity(LogSeverity::Fatal);
    liberty_graphics::testing::set_detailed_trace(true);
    start_rendering(width, height);
    start_data(width, height);
    let commands =
        String::from_utf8(FileSystem::read_all_bytes(scenario).expect("cannot read the scenario"))
            .expect("the scenario is not text");
    let out = scenario::run(&commands);
    FileSystem::write_all_bytes(output, out.as_bytes()).expect("cannot write the dump");
    std::process::exit(0);
}

fn start_rendering(width: i32, height: i32) {
    assert!(ProfileFile::open_dacom("dacom.ini"), "dacom.ini opens");
    let pipeline = RenderPipeline::create(ProfileFile::dacom().section("RenderPipeline"))
        .expect("a graphics device");
    let textures = TextureLibrary::new(
        ProfileFile::dacom().section("TextureLibrary"),
        ProfileFile::dacom().section("TextureFormatMaps"),
        &pipeline,
    );
    RenderHost::start(&pipeline, &textures);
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

fn start_data(width: i32, height: i32) {
    DataFolder::open("..\\DATA");
    gdi::set_font_folder(&DataFolder::path("FONTS"));
    PerformanceOptions::with_enum_values(|values| values.borrow_mut().fill(1.0));
    let config = ClientConfig::current();
    config.debug_option_values.borrow_mut().fill(1);
    config.display.width.set(width as u32);
    config.display.height.set(height as u32);
    DisplayManager::set_screen_width(width);
    DisplayManager::set_screen_height(height);
    Timing::initialize();
    GameRandom::seed(1);
    let factory: Rc<dyn ArchetypeIClientObjectFactory> = ArchetypeClientFactory::instance();
    assert!(
        DataConfig::startup("Liberty.ini", Some(&factory), None),
        "the data loads"
    );
    RichText::add_text_module("Text\\Resources.txt");
    Chat::register_styles();
    ClientMain::load_data("Liberty.ini");
    WindowManager::initialize(width, height);
    InterfaceSound::startup();
    RichTextLayout::initialize(height);
    RichTextLayout::reinitialize_fonts();
    GdiTextContext::set_image_root("..\\DATA".to_string());
    LocationController::instance().startup();
}
