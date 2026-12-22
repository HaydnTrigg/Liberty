use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;

use liberty_audio::AudioEngine;
use liberty_client::audio::ClientSoundManager;
use liberty_client::bases::{CharacterScripts, LocationController, LocationMarket};
use liberty_client::common::DisplayMode;
use liberty_client::images::{BigImage, BigImageBase, BigImageUv};
use liberty_client::remote_server::RemoteGameServer;
use liberty_client::{
    ClientConfig, ClientMain, CommandLine, DALibrary, ListServer, LoginManager, PerformanceOptions,
    ServerInfo,
};
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::{Matrix3, Vector};
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_game::GameRandom;
use liberty_game::common::{BaseDataList, CensusWriter, DataConfig, GoodList};
use liberty_graphics::PipelineTexture;
use liberty_network::Guid;
use liberty_platform::EaxEnvironment;
use liberty_platform::interop::Rect;

fn real(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn vector(value: Vector) -> String {
    format!("{} {} {}", real(value.x), real(value.y), real(value.z))
}

fn open_data(out: &mut String) -> bool {
    EngineHost::set_engine(SceneEngine::new());
    DataFolder::open("..\\DATA");
    let started = DataConfig::startup("Liberty.ini", None, None);
    writeln!(out, "data {started}").unwrap();
    started
}

pub fn config(output: &str, out: &mut String) -> bool {
    let config = ClientConfig::current();
    config.load();
    let display = &config.display;
    writeln!(
        out,
        "display {} {} {} {} {} {} {} {} {}",
        display.width.get(),
        display.height.get(),
        display.color_bpp.get(),
        display.depth_bpp.get(),
        display.stencil_bpp.get(),
        display.present_interval.get(),
        display.buffer_count.get(),
        display.flip.get(),
        display.window_mode.get().name()
    )
    .unwrap();
    let path = FileSystem::join(output, "config-census.txt");
    let census = CensusWriter::create(&path).expect("no census");
    ClientConfig::write_census(&census);
    census.close();
    out.push_str(&String::from_utf8_lossy(
        &FileSystem::read_all_bytes(&path).unwrap(),
    ));

    let lines = [
        "",
        "-w",
        "  -w\t+q  ",
        "-p2303 -s127.0.0.1:2302",
        "\"-s[::1]:2302\" -G --no-sound",
        "--NO-SOUND -P0 -p99999",
        "-shost.example:15053 -s10.0.0.1 -s -x plain -",
        "a b c d e f g h i j k l m n o p q r s t",
        "-s\"127.0.0.1:2302\" \"two words\" un\"closed quote",
    ];
    for text in lines {
        LoginManager::create();
        ClientMain::set_muted(false);
        ClientMain::set_zero_difficulty_scale(false);
        RemoteGameServer::set_source_port(0);
        let command_line = CommandLine::new();
        command_line.parse(text);
        ClientMain::parse_options(&command_line);
        writeln!(
            out,
            "line [{text}] {:?}",
            command_line
                .words
                .borrow()
                .iter()
                .map(|word| word.to_string())
                .collect::<Vec<_>>()
        )
        .unwrap();
        let manager = LoginManager::instance();
        let servers: Vec<String> = manager
            .address_servers
            .borrow()
            .iter()
            .map(|server| format!("{}|{:?}", server.address.borrow(), server.ports.borrow()))
            .collect();
        writeln!(
            out,
            "  muted {} difficulty {} source {} servers {}",
            ClientMain::muted(),
            ClientMain::zero_difficulty_scale(),
            RemoteGameServer::source_port(),
            servers.join(" ")
        )
        .unwrap();
        LoginManager::destroy();
    }

    LoginManager::create();
    ListServer::load_settings("Liberty.ini");
    LoginManager::with_list_server_address(|cell| {
        writeln!(out, "list server {}", cell.borrow()).unwrap()
    });
    ListServer::with_local_server_dll(|cell| {
        writeln!(out, "local server {}", cell.borrow()).unwrap()
    });
    let manager = LoginManager::instance();
    writeln!(
        out,
        "account {} character {}",
        manager.account_name.borrow(),
        manager.character_name.borrow()
    )
    .unwrap();
    manager.set_character_name("A name that is longer than twenty-three units");
    writeln!(out, "character {}", manager.character_name.borrow()).unwrap();

    for version in [(0, 7, 0), (1, 0, 1254), (300, 256, 70000)] {
        writeln!(
            out,
            "version {:08x}",
            ClientMain::make_version(version.0, version.1, version.2)
        )
        .unwrap();
    }

    let sequences: [&[&str]; 8] = [
        &["10.0.0.1"],
        &["10.0.0.1", "2001:db8::1"],
        &["2001:db8::1", "10.0.0.1"],
        &["::ffff:10.0.0.1", "2001:db8::1"],
        &["10.0.0.1", "10.0.0.2"],
        &["host.example"],
        &["", "10.0.0.1", ""],
        &["10.0.0.1", "2001:db8::1", "10.0.0.3"],
    ];
    for sequence in sequences {
        let server = ServerInfo::new();
        for address in sequence {
            server.set_address(address.to_string());
        }
        let copy = ServerInfo::duplicate(&server);
        writeln!(
            out,
            "address {} fallback {} hosts {}",
            copy.address.borrow(),
            copy.fallback_address.borrow(),
            copy.hosts().join("|")
        )
        .unwrap();
    }

    let addresses = [
        "10.0.0.1",
        "10.0.0.2",
        "192.168.0.1",
        "2001:db8::1",
        "::1",
        "::ffff:10.0.0.1",
    ];
    for first in addresses {
        let row: Vec<String> = addresses
            .iter()
            .map(|second| {
                LoginManager::compare_addresses(first, second)
                    .signum()
                    .to_string()
            })
            .collect();
        writeln!(out, "compare {first} {}", row.join(" ")).unwrap();
    }

    let same = |guid: u128, key: &str, id: u32, address: &str, port: u32| {
        let server = ServerInfo::new();
        server.guid.set(Guid::from_u128(guid));
        *server.key.borrow_mut() = key.to_string();
        server.id.set(id);
        server.set_address(address.to_string());
        server.port.set(port);
        server
    };
    let servers = [
        same(0, "", 0, "", 0),
        same(1, "", 0, "10.0.0.1", 2302),
        same(1, "k", 5, "10.0.0.2", 2302),
        same(0, "k", 5, "", 0),
        same(0, "k", 6, "10.0.0.2", 2302),
        same(0, "", 6, "10.0.0.2", 0),
    ];
    for first in &servers {
        let row: Vec<String> = servers
            .iter()
            .map(|second| (LoginManager::same_server(first, second) as u8).to_string())
            .collect();
        writeln!(out, "same {}", row.join(" ")).unwrap();
    }
    LoginManager::destroy();
    true
}

pub fn images(out: &mut String) -> bool {
    for size in [0, 1, 2, 3, 4, 5, 255, 256, 257, 1023, 1024, 1 << 30] {
        writeln!(out, "power {size} {}", BigImage::next_power_of_two(size)).unwrap();
    }
    let rectangles = [
        (0, 0, 10, 10),
        (10, 0, 0, 10),
        (0, 10, 10, 0),
        (10, 10, 0, 0),
        (5, 0, 5, 10),
        (0, 5, 10, 5),
        (3, 7, 250, 180),
        (200, 10, 700, 500),
    ];
    for (left, top, right, bottom) in rectangles {
        let mut rectangle = Rect {
            left,
            top,
            right,
            bottom,
        };
        let valid = BigImage::normalize_rectangle(&mut rectangle);
        writeln!(
            out,
            "rectangle {valid} {} {} {} {}",
            rectangle.left, rectangle.top, rectangle.right, rectangle.bottom
        )
        .unwrap();
    }
    for (width, height, max_width, max_height) in [
        (640, 480, 256, 256),
        (1024, 768, 256, 256),
        (300, 200, 1024, 1024),
        (512, 512, 256, 128),
    ] {
        let columns = (width as u32).div_ceil(max_width);
        let rows = (height as u32).div_ceil(max_height);
        let image = BigImage::new();
        image.width.set(width);
        image.height.set(height);
        image.max_width.set(max_width);
        image.max_height.set(max_height);
        image.column_count.set(columns);
        image.row_count.set(rows);
        *image.uvs.borrow_mut() = vec![BigImageUv::default(); (columns * rows * 4) as usize];
        *image.textures.borrow_mut() = vec![PipelineTexture::none(); (columns * rows) as usize];
        for row in 0..rows {
            for column in 0..columns {
                let tile = image.get_tile(column, row, 2, width * 2);
                writeln!(
                    out,
                    "tile {column} {row} {} {} {} {} {}",
                    tile.width, tile.height, tile.offset, tile.full_width, tile.full_height
                )
                .unwrap();
            }
        }
        let drawn = Rc::new(RefCell::new(String::new()));
        let sink = drawn.clone();
        *image.render_callback.borrow_mut() =
            Some(Rc::new(move |_, color, rectangle, coordinates| {
                let uvs: Vec<String> = coordinates
                    .iter()
                    .map(|uv| format!("{} {}", real(uv.u), real(uv.v)))
                    .collect();
                writeln!(
                    sink.borrow_mut(),
                    "  {color:08x} {} {} {} {} | {}",
                    real(rectangle.left.get()),
                    real(rectangle.bottom.get()),
                    real(rectangle.right.get()),
                    real(rectangle.top.get()),
                    uvs.join(" ")
                )
                .unwrap();
            }));
        let destination = Rect {
            left: 13,
            top: 17,
            right: 813,
            bottom: 617,
        };
        image.render_rects(None, destination);
        image.set_alpha(0.37);
        image.set_color(&mut Vector::new(0.25, 0.5, 1.0));
        for (left, top, right, bottom) in rectangles {
            if right.max(left) > width || top.max(bottom) > height {
                continue;
            }
            writeln!(sink_line(&drawn), " source {left} {top} {right} {bottom}").unwrap();
            image.render_rects(
                Some(Rect {
                    left,
                    top,
                    right,
                    bottom,
                }),
                destination,
            );
        }
        writeln!(out, "image {width} {height} {max_width} {max_height}").unwrap();
        out.push_str(&drawn.borrow());
    }
    true
}

fn sink_line(sink: &Rc<RefCell<String>>) -> std::cell::RefMut<'_, String> {
    sink.borrow_mut()
}

pub fn audio(out: &mut String) -> bool {
    writeln!(out, "dacom {}", DALibrary::set_configuration()).unwrap();
    let engine = AudioEngine::start(true);
    let manager = ClientSoundManager::new();
    ClientSoundManager::set_current(Some(manager.clone()));
    writeln!(
        out,
        "available {} engine {engine}",
        ClientSoundManager::is_available()
    )
    .unwrap();
    let dump = |manager: &ClientSoundManager, out: &mut String| {
        let (environment, volume, decay, damping) = manager.get_master_reverb();
        writeln!(
            out,
            "reverb {} {} {} {}",
            environment.0,
            real(volume),
            real(decay),
            real(damping)
        )
        .unwrap();
        let ear = manager.get_ear_orientation();
        writeln!(
            out,
            "ear {} | {} | {}",
            vector(ear.get_i()),
            vector(ear.get_j()),
            vector(ear.get_k())
        )
        .unwrap();
        writeln!(
            out,
            "position {} playing {}",
            vector(manager.get_ear_position()),
            manager.get_playing_sound_count()
        )
        .unwrap();
    };
    dump(&manager, out);
    writeln!(out, "startup {} {}", manager.startup(), manager.startup()).unwrap();
    dump(&manager, out);
    let mut orientation = Matrix3::default();
    orientation.set_i(Vector::new(0.6, 0.0, -0.8));
    orientation.set_j(Vector::new(0.0, 1.0, 0.0));
    orientation.set_k(Vector::new(0.8, 0.0, 0.6));
    manager.set_ear_orientation(orientation);
    manager.set_ear_position(Vector::new(1.5, -2.25, 3.0));
    manager.set_ear_velocity(Vector::new(4.0, 5.0, 6.0));
    manager.set_master_reverb(EaxEnvironment(3), 0.5, 1.25, 0.75);
    dump(&manager, out);
    manager.shutdown();
    ClientSoundManager::set_current(None);
    AudioEngine::stop();
    engine
}

pub fn bases(out: &mut String) -> bool {
    if !open_data(out) {
        return false;
    }
    CharacterScripts::load_script_paths();
    let scripts = CharacterScripts::instance();
    for path in scripts.paths.borrow().iter() {
        writeln!(out, "scripts {path}").unwrap();
    }
    CharacterScripts::load_default_scripts();
    for (id, script) in scripts.scripts.borrow().iter() {
        writeln!(
            out,
            "script {id:08x} {} {} {}",
            script.name.borrow(),
            script.path,
            script.reference_count.get()
        )
        .unwrap();
    }

    let controller = LocationController::instance();
    controller.startup();
    for entry in controller.bases.borrow().iter() {
        writeln!(
            out,
            "base {:08x} start {:08x}",
            entry.base_data.get_base_id().value,
            entry.base_data.start_location.get().value
        )
        .unwrap();
        for room in entry.rooms.borrow().iter() {
            let data = &room.room_data;
            data.load();
            writeln!(
                out,
                "  room {:08x} base {:08x} music {:08x} {} ambience {:08x} {} found {}",
                data.room_id.get().value,
                data.base_id.get().value,
                data.music.get().id,
                data.music_looped.get(),
                data.ambient_sound.get().id,
                data.ambient_sound_looped.get(),
                controller.is_room_loaded(data.room_id.get())
            )
            .unwrap();
        }
    }
    true
}

pub fn market(out: &mut String) -> bool {
    if !open_data(out) {
        return false;
    }
    GameRandom::seed(12345);
    let bases = BaseDataList::required().bases.borrow().clone();
    for base in bases {
        writeln!(out, "base {:08x}", base.get_base_id().value).unwrap();
        let market = LocationMarket::new();
        market.init(base.price_variance.get(), Some(&base));
        for (id, good) in market.goods.borrow().iter() {
            writeln!(
                out,
                "  {:08x} count {} scale {} price {} level {} reputation {}",
                id.value,
                good.count.get(),
                real(good.price_scale.get()),
                real(market.get_price(*id)),
                real(market.get_required_level(*id)),
                real(market.get_required_reputation(*id))
            )
            .unwrap();
        }
    }
    writeln!(out, "goods {}", GoodList::get().goods.borrow().len()).unwrap();
    true
}

pub fn options(output: &str, out: &mut String) -> bool {
    const VALUES: [f32; 14] = [
        0.0, 1.0, 0.125, 0.375, 0.625, 0.005, 0.015, 0.745, 0.995, 0.999, 12.345, 100.0, 0.333,
        -1.0,
    ];
    let path = FileSystem::join(output, "options-census.txt");
    let callbacks = PerformanceOptions::with_callbacks(|cell| cell.borrow().clone());
    let dump = |out: &mut String| {
        let census = CensusWriter::create(&path).expect("no census");
        PerformanceOptions::write_census(&census);
        census.close();
        out.push_str(&String::from_utf8_lossy(
            &FileSystem::read_all_bytes(&path).unwrap(),
        ));
    };
    dump(out);
    ClientConfig::current().load();
    for round in 0..VALUES.len() {
        for (index, callback) in callbacks.iter().enumerate() {
            let base = callback.performance_options_callback_class_base();
            base.applied.set(VALUES[(index + round) % VALUES.len()]);
        }
        PerformanceOptions::save("C3Options.ini");
        let saved = FileSystem::read_all_bytes(&PerformanceOptions::get_path("C3Options.ini"))
            .expect("no options file");
        writeln!(
            out,
            "saved {round}\n{}",
            String::from_utf8_lossy(&saved).replace('\r', "\\r")
        )
        .unwrap();
        let text = String::from_utf8_lossy(&saved).replace("count=38", "count=37");
        FileSystem::write_all_bytes(
            &PerformanceOptions::get_path("C3Options.ini"),
            text.as_bytes(),
        )
        .unwrap();
        let mode = DisplayMode::new();
        writeln!(
            out,
            "loaded {}",
            PerformanceOptions::load("C3Options.ini", Some(&mode))
        )
        .unwrap();
        writeln!(
            out,
            "mode {} {} {} {}",
            mode.width.get(),
            mode.height.get(),
            mode.color_bpp.get(),
            mode.depth_bpp.get()
        )
        .unwrap();
        dump(out);
    }
    writeln!(
        out,
        "missing {}",
        PerformanceOptions::load("C3Missing.ini", None)
    )
    .unwrap();
    true
}
