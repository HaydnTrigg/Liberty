use crate::out::Out;
use crate::out::b;
use crate::out::f;
use crate::out::m;
use crate::out::v;
use liberty_engine::components::EngineHost;
use liberty_engine::meshes::MeshBoundsComponent;
use liberty_engine::scene::EngineArchetypeRef;
use liberty_engine::scene::EngineInstanceRef;
use liberty_engine::scene::IEngineComponent;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::utf::UtfEntry;
use liberty_game::Text;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeEquippedObject;
use liberty_game::common::BaseData;
use liberty_game::common::BaseDataList;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::CollisionGroupState;
use liberty_game::common::Costume;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GameConstants;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::HardpointType;
use liberty_game::common::ISave;
use liberty_game::common::IdString;
use liberty_game::common::Loadout;
use liberty_game::common::Reputation;
use liberty_game::common::Universe;
use liberty_game::server::CharacterData;
use liberty_game::server::CharacterSetCharacterInfo;
use liberty_game::server::bases::BaseDatabase;
use liberty_game::server::bases::Gameflow;
use liberty_game::server::bases::IdAllocator;
use liberty_game::server::bases::Markets;
use liberty_game::server::bases::ServerBaseInfo;
use liberty_game::server::players::Account;
use liberty_game::server::players::CostumeReader;
use liberty_game::server::players::ListKind;
use liberty_game::server::players::PlayerData;
use liberty_game::server::players::PlayerDatabase;
use liberty_game::server::players::PlayerFiles;
use liberty_game::server::players::SaveGameWriter;
use liberty_game::server::players::save_stamp_file_time;
use liberty_platform::DotNetRandom;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use std::rc::Rc;

const ROOT: &str = "A:/LibertyWork/rust/target-a5-h3/a5-players-rs";

fn hex(bytes: &[u8]) -> String {
    bytes.iter().map(|byte| format!("{:02X}", byte)).collect()
}

fn units(text: &str) -> String {
    text.encode_utf16()
        .map(|unit| format!("{:04X}", unit))
        .collect::<Vec<_>>()
        .join(" ")
}

fn opt(text: &Option<String>) -> String {
    match text {
        Some(text) => format!("[{}]", units(text)),
        None => "null".to_string(),
    }
}

fn os(text: Option<&str>) -> String {
    text.map_or("null".to_string(), |text| format!("\"{}\"", text))
}

fn path(name: &str) -> String {
    format!("{}/{}", ROOT, name)
}

fn write(name: &str, bytes: &[u8]) -> String {
    let file = path(name);
    FileSystem::write_all_bytes(&file, bytes).unwrap();
    file
}

fn names() -> Vec<String> {
    let mut long = String::new();
    for index in 0..300 {
        long.push(char::from(b'A' + (index % 26) as u8));
    }
    vec![
        "".to_string(),
        "Trent".to_string(),
        "TRENT".to_string(),
        "trent".to_string(),
        "\u{dc}n\u{ef}c\u{f6}d\u{e9}".to_string(),
        "\u{65e5}\u{672c}\u{8a9e}".to_string(),
        "A-Z mix 123_~!".to_string(),
        long,
    ]
}

pub fn run(out: &mut Out) {
    let _ = FileSystem::delete_directory(ROOT, true);
    FileSystem::create_directory(ROOT).unwrap();

    if out.scenario("players.reflect") {
        for value in [0u32, 1, 0x80, 0x12345678, 0xFFFFFFFF, 0x8005] {
            let line: Vec<String> = [0, 1, 8, 16, 31, 32]
                .iter()
                .map(|&count| format!("{:08X}", PlayerFiles::reflect(value, count)))
                .collect();
            out.line(&format!("{:08X}: {}", value, line.join(" ")));
        }
    }

    if out.scenario("players.crc_table") {
        let table = PlayerFiles::make_crc_table();
        for row in table.chunks(8) {
            out.line(
                &row.iter()
                    .map(|value| format!("{:08X}", value))
                    .collect::<Vec<_>>()
                    .join(" "),
            );
        }
    }

    if out.scenario("players.name_checksum") {
        let mut random = DotNetRandom::new(7);
        let mut inputs: Vec<Vec<u8>> = vec![
            vec![],
            vec![0],
            b"a".to_vec(),
            b"abc".to_vec(),
            vec![0xFF; 5],
        ];
        for length in [1, 2, 17, 300] {
            inputs.push((0..length).map(|_| random.next_max(256) as u8).collect());
        }
        for input in inputs {
            out.line(&format!(
                "{} -> {:08X}",
                input.len(),
                PlayerFiles::name_checksum(&input)
            ));
        }
    }

    if out.scenario("players.scramble_mask") {
        for key in [
            "",
            PlayerFiles::NAME_KEY,
            "a",
            "\u{e9}",
            "\u{65e5}\u{672c}",
            PlayerFiles::SAVE_GAME_KEY,
        ] {
            out.line(&format!(
                "[{}] -> {:04X}",
                units(key),
                PlayerFiles::scramble_mask(key)
            ));
        }
    }

    if out.scenario("players.encode_name") {
        for name in names() {
            out.line(&format!(
                "[{}] -> {}",
                units(&name),
                PlayerFiles::encode_name(&name)
            ));
        }
    }

    if out.scenario("players.ascii_lower") {
        for name in names() {
            out.line(&units(&PlayerFiles::ascii_lower(&name)));
        }
    }

    if out.scenario("players.scramble") {
        for key in [PlayerFiles::NAME_KEY, "x"] {
            for name in ["", "Trent", "Name With Spaces", "\u{e9}\u{e8}"] {
                let scrambled = PlayerFiles::scramble(name, key);
                let back = PlayerFiles::unscramble(&scrambled, key);
                out.line(&format!(
                    "[{}] -> [{}] back {}",
                    units(name),
                    units(&scrambled),
                    b(back == name)
                ));
            }
        }
    }

    if out.scenario("players.make_path") {
        let parts = [None, Some(""), Some("dir"), Some("dir\\"), Some("C:\\a\\b")];
        let files = [None, Some(""), Some("name"), Some("\\name"), Some("x.y")];
        let extensions = [None, Some(""), Some("fl")];
        for directory in parts {
            for file in files {
                let line: Vec<String> = extensions
                    .iter()
                    .map(|&extension| PlayerFiles::make_path(directory, file, extension))
                    .collect();
                out.line(&line.join(" | "));
            }
        }
    }

    if out.scenario("players.get_character_file") {
        for name in names() {
            out.line(&PlayerFiles::get_character_file("", &name));
            out.line(&PlayerFiles::get_character_file("Accts\\folder", &name));
        }
    }

    if out.scenario("players.text_mode_bytes") {
        let inputs: Vec<Vec<u8>> = vec![
            vec![],
            b"a\r\nb".to_vec(),
            b"a\r\n".to_vec(),
            b"a\r".to_vec(),
            b"\r\r\n\n".to_vec(),
            b"ab\x1acd\r\n".to_vec(),
            b"\x1a\r\n".to_vec(),
            b"a\r\x1a\nb".to_vec(),
            vec![0, 13, 10, 13, 13, 10, 255],
        ];
        for input in inputs {
            let mut bytes = input.clone();
            out.line(&format!(
                "{} -> {}",
                hex(&input),
                hex(&PlayerFiles::text_mode_bytes(&mut bytes))
            ));
        }
    }

    if out.scenario("players.read_save_game") {
        let mut random = DotNetRandom::new(11);
        let mut encrypted = b"FLS1".to_vec();
        encrypted.extend((0..300).map(|_| random.next_max(256) as u8));
        let cases: Vec<(&str, Option<Vec<u8>>)> = vec![
            ("missing", None),
            ("empty", Some(vec![])),
            ("short", Some(b"FL".to_vec())),
            ("tag", Some(b"FLS1".to_vec())),
            ("fls1", Some(encrypted)),
            ("flsg", Some(b"FLSGabcdef".to_vec())),
            (
                "text",
                Some(b"[Player]\r\nname = 41\r\n\x1atrailing".to_vec()),
            ),
            ("lower", Some(b"fls1abc".to_vec())),
        ];
        for (name, bytes) in cases {
            let file = match bytes {
                Some(bytes) => write(&format!("save_{}.fl", name), &bytes),
                None => path("save_missing.fl"),
            };
            match PlayerFiles::read_save_game(&file) {
                Some(text) => out.line(&format!("{}: {} {}", name, text.len(), hex(&text))),
                None => out.line(&format!("{}: null", name)),
            }
        }
    }

    if out.scenario("players.read_account_name_file") {
        let cases: Vec<(&str, Vec<u8>)> = vec![
            (
                "plain",
                Text::to_utf16(&PlayerFiles::scramble("Trent", PlayerFiles::NAME_KEY)),
            ),
            (
                "nul",
                Text::to_utf16(&PlayerFiles::scramble("Trent\0junk", PlayerFiles::NAME_KEY)),
            ),
            ("odd", vec![0x41, 0x00, 0x42]),
            ("empty", vec![]),
        ];
        for (name, bytes) in cases {
            let file = write(&format!("name_{}", name), &bytes);
            out.line(&format!(
                "{}: {}",
                name,
                opt(&PlayerFiles::read_account_name_file(&file))
            ));
        }
        out.line(&format!(
            "missing: {}",
            opt(&PlayerFiles::read_account_name_file(&path("name_missing")))
        ));
    }

    if out.scenario("players.account") {
        let cases: Vec<(&str, Option<String>, bool, bool)> = vec![
            ("acct_plain", Some("Trent".to_string()), false, false),
            ("acct_nul", Some("Juni\0rest".to_string()), true, false),
            ("acct_admin", Some("Admin".to_string()), false, true),
            ("acct_none", None, true, true),
        ];
        for (folder, name, banned, admin) in cases {
            let directory = path(folder);
            FileSystem::create_directory(&directory).unwrap();
            if let Some(name) = &name {
                FileSystem::write_all_bytes(
                    &format!("{}/name", directory),
                    &Text::to_utf16(&PlayerFiles::scramble(name, PlayerFiles::NAME_KEY)),
                )
                .unwrap();
            }
            if banned {
                FileSystem::write_all_bytes(&format!("{}/banned", directory), b"").unwrap();
            }
            if admin {
                FileSystem::write_all_bytes(&format!("{}/admin", directory), b"").unwrap();
            }
            let account = Account::new();
            account.initialize_from_folder(Some(&directory));
            out.line(&format!(
                "{}: name [{}] enabled {} admin {} locked {}",
                folder,
                units(&account.name.borrow()),
                b(account.enabled.get()),
                b(account.administrator.get()),
                b(account.locked)
            ));
        }
    }

    if out.scenario("players.list_folder") {
        let directory = path("list");
        FileSystem::create_directory(&directory).unwrap();
        for file in [
            "a.fl",
            "B.FL",
            "c.txt",
            ".hidden.fl",
            "d.flx",
            "e.fl.bak",
            "noext",
        ] {
            FileSystem::write_all_bytes(&format!("{}/{}", directory, file), b"x").unwrap();
        }
        for folder in ["Folder1", ".dotfolder", "sub.fl"] {
            FileSystem::create_directory(&format!("{}/{}", directory, folder)).unwrap();
        }
        let queries: Vec<(Option<&str>, Option<&str>, ListKind)> = vec![
            (Some("*"), Some("fl"), ListKind::All),
            (Some("*"), Some("fl"), ListKind::Files),
            (Some("*"), Some("fl"), ListKind::Folders),
            (Some("*"), None, ListKind::All),
            (Some("*"), None, ListKind::Files),
            (Some("*"), None, ListKind::Folders),
            (Some("?.fl"), None, ListKind::All),
            (Some("a"), Some("fl"), ListKind::All),
        ];
        for (name, extension, kind) in queries {
            let found = PlayerFiles::list_folder(Some(&directory), name, extension, kind);
            out.line(&format!(
                "{} {} {}: {}",
                os(name),
                os(extension),
                kind as i32,
                found.join(",")
            ));
        }
        out.line(&format!(
            "missing: {}",
            PlayerFiles::list_folder(Some(&path("nothing")), Some("*"), None, ListKind::All).len()
        ));
        out.line(&format!(
            "null: {}",
            PlayerFiles::list_folder(None, None, None, ListKind::All).len()
        ));
    }

    if out.scenario("players.save_game_writer") {
        let file = path("writer.fl");
        let writer = SaveGameWriter::open(&file).expect("open");
        writer.write_header(Some("Player"));
        writer.write_header(None);
        for value in [
            0.0f32,
            -0.0,
            1.0,
            -0.5,
            1e-7,
            123456.79,
            0.1,
            1234567.0,
            12345678.0,
            f32::MAX,
            f32::MIN_POSITIVE,
            f32::from_bits(0xFFC00000),
            f32::from_bits(0x7FC00000),
            f32::INFINITY,
            f32::NEG_INFINITY,
            0.8,
            57.295776,
        ] {
            writer.write_float(Some("float"), value);
        }
        writer.write_uint(Some("uint"), 0);
        writer.write_uint(Some("uint"), u32::MAX);
        writer.write_int(Some("int"), i32::MIN);
        writer.write_int(Some("int"), -1);
        writer.write_int(None, 5);
        writer.write_string(Some("text"), Some("plain"));
        writer.write_string(Some("latin"), Some("caf\u{e9} \u{ff}"));
        writer.write_string(Some("wide"), Some("\u{20ac} \u{65e5} \u{1f600}"));
        writer.write_string(None, None);
        writer.write_string(Some("multi"), Some("a\nb"));
        writer.write_line(Some("line\nwith\r\nbreaks"));
        writer.write_line(None);
        writer.write_line(Some(""));
        writer.write_data(b"raw\ndata\r\nend\nIGNORED", 13);
        writer.write_data(b"", 0);
        let failed = writer.failed();
        writer.write_string(Some("after"), Some("flush"));
        writer.close();
        let after_close = writer.failed();
        writer.close();
        let bytes = FileSystem::read_all_bytes(&file).unwrap();
        out.line(&format!(
            "failed {} after_close {}",
            b(failed),
            b(after_close)
        ));
        out.line(&format!("{} {}", bytes.len(), hex(&bytes)));
        let empty = path("writer_empty.fl");
        let writer = SaveGameWriter::open(&empty).expect("open");
        writer.close();
        out.line(&format!(
            "empty {}",
            FileSystem::read_all_bytes(&empty).unwrap().len()
        ));
        out.line(&format!(
            "directory {}",
            b(SaveGameWriter::open(ROOT).is_some())
        ));
    }

    if out.scenario("players.account_string") {
        let long: String = (0..40)
            .map(|index| char::from(b'a' + (index % 26) as u8))
            .collect();
        for text in [
            None,
            Some(""),
            Some("SERVER"),
            Some(long.as_str()),
            Some("\u{e9}\u{20ac}x"),
            Some("a\0b"),
        ] {
            out.line(&hex(&PlayerDatabase::account_string_bytes(text)));
        }
        let inputs: Vec<Vec<u8>> = vec![
            vec![],
            vec![0],
            b"abc".to_vec(),
            b"ab\0cd".to_vec(),
            vec![0xE9, 0x80, 0xFF, 0x41],
            vec![0x41; 36],
        ];
        for input in inputs {
            out.line(&units(&PlayerDatabase::account_string(&input)));
        }
    }

    if out.scenario("players.read_character_name") {
        let database = PlayerDatabase::new();
        let cases: Vec<(&str, &[u8])> = vec![
            ("noplayer", b"[Other]\r\nname = 41\r\n"),
            (
                "comment",
                b"[Player]\r\n/* = 1\r\nname = 41\r\n*/ = 1\r\nrank = 2\r\n",
            ),
            (
                "nested",
                b"[Player]\r\n/* = 1\r\n/* = 1\r\n*/ = 1\r\nname = 41\r\n*/ = 1\r\n",
            ),
            ("empty", b""),
            (
                "noname",
                b"[Player]\r\nrank = 3\r\n[Player]\r\nmoney = 4\r\n",
            ),
        ];
        for (name, bytes) in cases {
            let file = write(&format!("character_{}.fl", name), bytes);
            out.line(&format!(
                "{}: [{}]",
                name,
                units(&database.read_character_name(&file))
            ));
        }
        out.line(&format!(
            "missing: [{}]",
            units(&database.read_character_name(&path("character_missing.fl")))
        ));
    }

    if out.scenario("players.narrow") {
        for text in [
            None,
            Some(""),
            Some("abc"),
            Some("a\0b"),
            Some("\u{e9}\u{20ac}\u{65e5}"),
            Some("\u{1f600}x"),
        ] {
            out.line(&units(&PlayerData::narrow(text)));
        }
    }

    if out.scenario("players.hardpoint_classes") {
        let shields = PlayerData::shield_classes();
        let guns = PlayerData::gun_classes();
        out.line(
            &shields
                .iter()
                .map(|value| (*value as i32).to_string())
                .collect::<Vec<_>>()
                .join(","),
        );
        out.line(
            &guns
                .iter()
                .map(|value| (*value as i32).to_string())
                .collect::<Vec<_>>()
                .join(","),
        );
        let mut probes: Vec<HardpointType> = shields.clone();
        probes.extend(guns.iter().copied());
        for probe in probes {
            out.line(&format!(
                "{} {} {}",
                probe as i32,
                PlayerData::get_hardpoint_type_index(&shields, probe),
                PlayerData::get_hardpoint_type_index(&guns, probe)
            ));
        }
    }

    if out.scenario("players.save_file_name") {
        for name in [None, Some(""), Some("Restart"), Some("AutoSave")] {
            out.line(&PlayerData::save_file_name(name));
        }
        for (file, name) in [
            (None, Some("Restart")),
            (Some("restart.fl"), Some("Restart")),
            (Some("RESTART.FL"), Some("Restart")),
            (Some("Restart.fl "), Some("Restart")),
            (Some("autosave.fl"), Some("AutoSave")),
            (Some(".fl"), None),
            (Some("x.fl"), Some("Restart")),
        ] {
            out.line(&format!(
                "{} {} {}",
                os(file),
                os(name),
                b(PlayerData::is_save_file(file, name))
            ));
        }
    }

    if out.scenario("players.save_stamp") {
        let times = [
            (2003, 3, 4, 12, 34, 56, 789),
            (1601, 1, 1, 0, 0, 0, 0),
            (1970, 1, 1, 0, 0, 0, 0),
            (2024, 2, 29, 23, 59, 59, 999),
            (2100, 3, 1, 1, 2, 3, 4),
            (9999, 12, 31, 23, 59, 59, 999),
        ];
        for (year, month, day, hour, minute, second, millisecond) in times {
            let file_time =
                save_stamp_file_time(year, month, day, hour, minute, second, millisecond);
            out.line(&format!(
                "{:016X} {},{}",
                file_time,
                (file_time >> 32) as u32,
                file_time as u32
            ));
        }
    }

    if out.scenario("bases.id_allocator") {
        let allocator = IdAllocator::new();
        let first: Vec<String> = (0..5).map(|_| allocator.allocate().to_string()).collect();
        out.line(&first.join(","));
        allocator.free(3);
        allocator.free(1);
        allocator.free(5000);
        allocator.free(4096);
        let second: Vec<String> = (0..3).map(|_| allocator.allocate().to_string()).collect();
        out.line(&second.join(","));
        let mut last = 0;
        let mut count = 0;
        loop {
            let id = allocator.allocate();
            if id < 0 {
                break;
            }
            last = id;
            count += 1;
        }
        out.line(&format!(
            "filled {} last {} next {}",
            count,
            last,
            allocator.allocate()
        ));
        allocator.free(0);
        allocator.free(4095);
        allocator.free(2);
        let third: Vec<String> = (0..4).map(|_| allocator.allocate().to_string()).collect();
        out.line(&third.join(","));
        let mut random = DotNetRandom::new(3);
        let mut sequence = Vec::new();
        for _ in 0..40 {
            allocator.free(random.next_max(4096) as u32);
            allocator.free(random.next_max(4096) as u32);
            sequence.push(allocator.allocate().to_string());
        }
        out.line(&sequence.join(","));
    }

    if out.scenario("bases.client_ids") {
        let mut clients = Vec::new();
        let mut results = Vec::new();
        for value in [1u32, 2, 1, 3, 0, 0] {
            results.push(
                b(BaseDatabase::add_client_id(
                    &mut clients,
                    ClientId::new(value),
                ))
                .to_string(),
            );
        }
        out.line(&results.join(","));
        BaseDatabase::remove_client_id(&mut clients, ClientId::new(1));
        BaseDatabase::remove_client_id(&mut clients, ClientId::new(9));
        BaseDatabase::remove_client_id(&mut clients, ClientId::new(0));
        out.line(
            &clients
                .iter()
                .map(|client| client.to_string())
                .collect::<Vec<_>>()
                .join(","),
        );
    }

    if out.scenario("bases.markets_invalid") {
        let mut count = 7;
        Markets::get_commodities_for_sale_count(BaseId::none(), &mut count);
        out.line(&format!("for sale count {}", count));
        count = 7;
        Markets::get_commodities_in_demand_count(BaseId::none(), &mut count);
        out.line(&format!("in demand count {}", count));
        let mut goods = [GoodId::new(5); 3];
        count = 3;
        Markets::get_commodities_for_sale(BaseId::none(), &mut goods, &mut count);
        Markets::get_commodities_in_demand(BaseId::none(), &mut goods, &mut count);
        out.line(&format!("list count {} first {}", count, goods[0]));
        let mut minimum = 9;
        Markets::get_min_inventory(BaseId::new(1234), GoodId::none(), &mut minimum);
        Markets::get_min_inventory(BaseId::none(), GoodId::new(1234), &mut minimum);
        out.line(&format!("minimum {}", minimum));
        out.line(&format!(
            "find market {}",
            b(Gameflow::find_market(BaseId::none()).is_some())
        ));
    }

    if out.scenario("bases.gameflow_destroy_noops") {
        let mut character = 0u32;
        Gameflow::character_destroy(&mut character);
        let mut behavior = u32::MAX;
        Gameflow::character_behavior_destroy(&mut behavior);
        let mut script = u32::MAX;
        Gameflow::ambient_script_destroy(&mut script);
        let mut offer = u32::MAX;
        Gameflow::mission_vendor_offer_destroy(&mut offer);
        let mut news = u32::MAX;
        Gameflow::news_broadcast_destroy(&mut news);
        out.line(&format!(
            "{} {} {} {} {}",
            character, behavior, script, offer, news
        ));
    }

    let explicit = |name: &str| std::env::args().any(|argument| argument == name);
    let data_scenarios = [
        "bases_data",
        "players_costume",
        "players_character",
        "players_listing",
    ];
    if data_scenarios.iter().any(|name| explicit(name)) {
        load_data();
    }
    if explicit("bases_data") && out.scenario("bases_data") {
        bases_data(out);
    }
    if explicit("players_costume") && out.scenario("players_costume") {
        players_costume(out);
    }
    if explicit("players_character") && out.scenario("players_character") {
        players_character(out);
    }
    if explicit("players_listing") && out.scenario("players_listing") {
        players_listing(out);
    }
}

struct ServerRenderManager {
    bounds: MeshBoundsComponent,
}

impl IEngineComponent for ServerRenderManager {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, root: &UtfEntry) {
        self.bounds.create_archetype(archetype, root);
    }
    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        self.bounds.destroy_archetype(archetype);
    }
    fn create_instance(&self, instance: &EngineInstanceRef) {
        self.bounds.create_instance(instance);
    }
}

const EXE: &str = "A:/Liberty/Exe-rustref-game-a5-x64-Release";

fn load_data() {
    Log::set_max_severity(LogSeverity::Fatal);
    DataFolder::open("A:/Liberty/DATA");
    let engine = SceneEngine::new();
    engine.add_component(Rc::new(ServerRenderManager {
        bounds: MeshBoundsComponent::new(),
    }));
    EngineHost::set_engine(engine);
    let mut ini = IniReader::new();
    assert!(ini.open(&FileSystem::join(EXE, "Liberty.ini")));
    while ini.read_header() {
        if !ini.is_header("Data") {
            continue;
        }
        while ini.read_value() {
            let value = ini.value();
            if ini.is_value("universe") {
                Universe::startup(Some(&value));
            } else if ini.is_value("constants") {
                GameConstants::read(Some(&value));
            } else if ini.is_value("equipment") {
                Archetype::load_equipment(&DataFolder::path(&value), false, None);
            } else if ini.is_value("solar") {
                Archetype::load_solar(&DataFolder::path(&value), false, None);
            } else if ini.is_value("ships") {
                Archetype::load_ships(&DataFolder::path(&value), false, None);
            } else if ini.is_value("loadouts") {
                Loadout::load(&DataFolder::path(&value));
            } else if ini.is_value("bodyparts") {
                CostumeDescriptions::load_bodypart_file(&DataFolder::path(&value));
            } else if ini.is_value("costumes") {
                CostumeDescriptions::load_costume_file(&DataFolder::path(&value));
            } else if ini.is_value("bases") {
                BaseDataList::load_bases();
            } else if ini.is_value("goods") {
                GoodList::load(Some(&value));
            } else if ini.is_value("markets") {
                BaseDataList::load_markets(Some(&value));
            } else if ini.is_value("Groups") {
                Reputation::startup(&DataFolder::path(&value));
            }
        }
    }
}

fn bases_data(out: &mut Out) {
    let bases = BaseDataList::required().bases.borrow().clone();
    out.line(&format!("bases {}", bases.len()));
    for data in bases {
        let base = ServerBaseInfo::new(data.clone());
        let for_sale = base.get_for_sale_count();
        let in_demand = base.get_in_demand_count();
        let mut goods = vec![GoodId::none(); 64];
        let mut count = 64;
        base.get_for_sale(&mut goods, &mut count);
        let sold: Vec<String> = goods[..count as usize]
            .iter()
            .map(|good| good.to_string())
            .collect();
        let mut few = vec![GoodId::none(); 3];
        let mut few_count = 3;
        base.get_in_demand(&mut few, &mut few_count);
        out.line(&format!(
            "{} rooms {} sale {} demand {} sold [{}] first demand {} [{}]",
            base.get_id(),
            base.get_rooms().len(),
            for_sale,
            in_demand,
            sold.join(","),
            few_count,
            few[..few_count as usize]
                .iter()
                .map(|good| good.to_string())
                .collect::<Vec<_>>()
                .join(",")
        ));
        let market: Vec<GoodId> = data.market.borrow().keys().copied().collect();
        let mut prices = Vec::new();
        for good in market.iter().take(12) {
            prices.push(format!(
                "{}:{}:{}",
                good,
                f(base.get_price(*good)),
                base.get_min_inventory(*good)
            ));
        }
        prices.push(format!(
            "x:{}:{}",
            f(base.get_price(GoodId::new(1))),
            base.get_min_inventory(GoodId::new(1))
        ));
        out.line(&format!("  {}", prices.join(" ")));
        for room in base.get_rooms() {
            room.get_data().load();
            let count = room.get_placement_count();
            let mut found = Vec::new();
            for index in 0..count {
                let name = room.get_data().placements.get(index).name.borrow().clone();
                let upper = name.as_ref().map(|name| name.to_uppercase());
                found.push(format!(
                    "{}/{}",
                    room.find_placement(name.as_deref()),
                    room.find_placement(upper.as_deref())
                ));
            }
            out.line(&format!(
                "  room {} placements {} [{}] missing {} null {} bad {} {} start {}",
                room.get_id(),
                count,
                found.join(","),
                room.find_placement(Some("no_such_placement")),
                room.find_placement(None),
                b(room.get_placement(-1).is_some()),
                b(room.get_placement(count).is_some()),
                room.get_start_room()
            ));
        }
    }
}

fn first_names() -> Vec<(String, Vec<String>)> {
    let mut ini = IniReader::new();
    assert!(ini.open(&DataFolder::path("characters\\bodyparts.ini")));
    let mut found: Vec<(String, Vec<String>)> = Vec::new();
    while ini.read_header() {
        let header = ini.header().to_lowercase();
        while ini.read_value() {
            if ini.is_value("nickname") {
                let value = ini.value();
                match found.iter_mut().find(|(name, _)| *name == header) {
                    Some((_, list)) => list.push(value),
                    None => found.push((header.clone(), vec![value])),
                }
            }
        }
    }
    found
}

fn costume_text(costume: &Costume) -> String {
    format!(
        "{} {} {} {} [{}]",
        costume.head,
        costume.body,
        costume.left_hand,
        costume.right_hand,
        costume
            .accessories()
            .iter()
            .map(|id| id.to_string())
            .collect::<Vec<_>>()
            .join(",")
    )
}

fn names_of(found: &[(String, Vec<String>)], header: &str) -> Vec<String> {
    found
        .iter()
        .find(|(name, _)| name == header)
        .map(|(_, list)| list.clone())
        .unwrap_or_default()
}

fn players_costume(out: &mut Out) {
    let found = first_names();
    for (header, list) in &found {
        out.line(&format!("{} {}", header, list.len()));
    }
    let mut lines = String::from("[Player]\n");
    for (key, header) in [
        ("body", "body"),
        ("head", "head"),
        ("lefthand", "lefthand"),
        ("righthand", "righthand"),
        ("com_body", "body"),
        ("com_head", "head"),
    ] {
        if let Some(name) = names_of(&found, header).first() {
            lines.push_str(&format!("{} = {}\n", key, name));
        }
    }
    lines.push_str("body = no_such_body\nhair = something\nBODY = upper\ncostume = trent\ncom_costume = no_such_costume\nunknown = 1\ncom_unknown = 2\n");
    for name in names_of(&found, "accessory").iter().take(10) {
        lines.push_str(&format!("accessory = {}\n", name));
    }
    lines.push_str("accessory = no_such_accessory\n");
    let mut ini = IniReader::new();
    ini.open_text(lines.as_bytes());
    let mut comm = Costume::new();
    let mut base = Costume::new();
    while ini.read_header() {
        while ini.read_value() {
            let comm_read = CostumeReader::new(&mut comm).read(&mut ini, Some("com_"));
            let base_read = if comm_read {
                false
            } else {
                CostumeReader::new(&mut base).read(&mut ini, None)
            };
            out.line(&format!(
                "{} = {}: {} {} | {} | {}",
                ini.name(),
                ini.value(),
                b(comm_read),
                b(base_read),
                costume_text(&comm),
                costume_text(&base)
            ));
        }
    }
}

fn group_parts(ship: &str) -> Vec<String> {
    let Some(archetype) = Archetype::get_ship(Archetype::get_ship_id(IdString::from(ship))) else {
        return Vec::new();
    };
    let mut groups = Vec::new();
    archetype.get_undamaged_collision_group_list(&mut groups);
    groups
        .iter()
        .filter_map(|group| archetype.get_group_by_id(group.id))
        .map(|group| group.part.borrow().value())
        .collect()
}

fn item_text(list: &Rc<EquipmentItemList>) -> String {
    list.equip
        .borrow()
        .iter()
        .map(|item| {
            format!(
                "{}:{}:{}:{}:{}:{}:{}",
                item.get_id(),
                item.get_archetype_id(),
                item.get_hardpoint().value(),
                item.get_count(),
                f(item.get_status()),
                b(item.equipped.get()),
                b(item.temporary.get())
            )
        })
        .collect::<Vec<_>>()
        .join(" ")
}

fn groups_text(groups: &[CollisionGroupState]) -> String {
    groups
        .iter()
        .map(|group| format!("{}:{}", group.id, f(group.health)))
        .collect::<Vec<_>>()
        .join(" ")
}

fn character_file(name: &str, deck2: bool) -> String {
    let found = first_names();
    let parts = group_parts("li_elite");
    let base = Universe::get_base_id(Some("Li01_01_Base"));
    let mut text = String::from("[Other]\nname = 41\n[Player]\n");
    text.push_str(&format!(
        "name = {}\n",
        PlayerFiles::text_to_hex("Trent \u{e9}")
    ));
    text.push_str(&format!(
        "description = {}\n",
        PlayerFiles::text_to_hex("A save")
    ));
    text.push_str("descrip_strid = 1628\ntstamp = 30000000, 12345678\nrank = 7\nmoney = 1234.9\nsystem = Li01\nbase = Li01_01_Base\nlast_base = li01_02_base\n");
    let location = if deck2 {
        BaseData::make_location_id(base, Some("Deck2")).value
    } else {
        1234567
    };
    text.push_str(&format!("location = {}\n", location));
    text.push_str("group = li_n_grp\nrep_group = li_n_grp\nhouse = 0.5, li_n_grp\nhouse = -0.75, li_p_grp\nhouse = 0.25, no_such_group\nvoice = trent_voice\n");
    for (key, header) in [
        ("com_body", "body"),
        ("com_head", "head"),
        ("body", "body"),
        ("head", "head"),
        ("lefthand", "lefthand"),
        ("righthand", "righthand"),
    ] {
        if let Some(name) = names_of(&found, header).get(1) {
            text.push_str(&format!("{} = {}\n", key, name));
        }
    }
    if let Some(name) = names_of(&found, "accessory").first() {
        text.push_str(&format!("accessory = {}\n", name));
    }
    text.push_str("pos = 100.5, -20.25, 3000\nrotate = 10, 20, 30\nstarting_ring = Li01_Trade_Lane_Ring_1\ncollision_group = early, 0.5\nship_archetype = li_elite\nhull_status = 0.75\nbase_hull_status = 0.5\n");
    for (index, part) in parts.iter().enumerate() {
        text.push_str(&format!("collision_group = {}, 0.{}\n", part, index + 1));
        if index % 2 == 0 {
            text.push_str(&format!(
                "base_collision_group = {}, 0.{}5\n",
                part,
                index + 1
            ));
        }
    }
    text.push_str("collision_group = no_such_part, 0.5\n");
    text.push_str("equip = li_gun01_mark01, HpWeapon01, 0.5\nequip = li_gun01_mark01, HpWeapon02\nequip = ge_s_scanner_01, \ncargo = ge_s_battery_01, 10\ncargo = commodity_gold, 3, , 0.25, 1\nbase_equip = li_gun01_mark01, HpWeapon01\nbase_cargo = ge_s_repair_01, 5, , 0.25, 1\nequip = no_such_equipment, HpWeapon03\n");
    text.push_str("wg = 0, HpWeapon01, 1\nwg = 1, HpWeapon02\nvisit = 12345, 3\nvisit = 12345, 16\nvisit = 7, 255\ninterface = 3\n");
    text.push_str("log = 1001, 4, 5, 100, 0, 0, 33, 1, 1002, 1, 7, 100, 2, 9, 78, 3, 4, 83, 5\n");
    text.push_str("log = 1003, 9, 5, 100, 0, 6, 100\n");
    let mut nested = String::from("log = 2000, 1");
    for depth in 0..10 {
        nested.push_str(&format!(", 0, 33, {}, {}, 1", depth, 2001 + depth));
    }
    nested.push_str(", 1, 100, 0\n");
    text.push_str(&nested);
    text.push_str("/* = 1\nmoney = 5\n*/ = 1\n[Other]\nrank = 8\n");
    let bytes: Vec<u8> = text.replace('\n', "\r\n").bytes().collect();
    write(name, &bytes)
}

fn players_character(out: &mut Out) {
    let player = PlayerData::new();
    for (name, deck2) in [("character_full.fl", false), ("character_deck2.fl", true)] {
        let file = character_file(name, deck2);
        let data = CharacterData::new();
        let found = player.read_character(&file, &data);
        out.line(&format!("{} found {}", name, b(found)));
        out.line(&format!("name [{}] description [{}] strid {} stamp {:016X} ship {} money {} hull {} base_hull {}", units(&data.name.borrow()), units(&data.description.borrow()), data.description_string_id.get().0, data.time_stamp.get(), data.ship_archetype.get(), data.money.get(), f(data.hull_status.get()), f(data.base_hull_status.get())));
        out.line(&format!("equipment {}", item_text(&data.equipment)));
        out.line(&format!(
            "base equipment {}",
            item_text(&data.base_equipment)
        ));
        out.line(&format!(
            "groups {}",
            groups_text(&data.collision_groups.borrow())
        ));
        out.line(&format!(
            "base groups {}",
            groups_text(&data.base_collision_groups.borrow())
        ));
        out.line(&format!(
            "base {} last {} room {} system {} pos {} orientation {} ring {} rank {}",
            data.base_2.get(),
            data.last_base.get(),
            data.room.get(),
            data.system.get(),
            v(data.position.get()),
            m(data.orientation.get()),
            data.starting_ring.get().get_id(),
            data.rank.get()
        ));
        out.line(&format!(
            "relations {} affiliation {}",
            data.relations
                .borrow()
                .iter()
                .map(|relation| format!("{}:{}", relation.group, f(relation.feelings)))
                .collect::<Vec<_>>()
                .join(" "),
            data.affiliation.get()
        ));
        out.line(&format!(
            "costumes {} | {} voice [{}]",
            costume_text(&data.comm_costume.borrow()),
            costume_text(&data.base_costume.borrow()),
            units(&data.voice.borrow())
        ));
        out.line(&format!(
            "weapon groups [{}] interface {} visits {}",
            units(&data.weapon_groups.borrow()),
            data.interface_state.get().0,
            data.visits
                .borrow()
                .iter()
                .map(|(id, visit)| format!("{}:{}", id, visit.0))
                .collect::<Vec<_>>()
                .join(" ")
        ));
        let log = data.mission_log.borrow().clone();
        for text in &log {
            let mut line = String::new();
            player.write_formatted_text(&mut line, text);
            out.line(&format!("log {}", line));
        }
        let writer_file = path(&format!("written_{}", name));
        let writer = SaveGameWriter::open(&writer_file).expect("open");
        let save: Rc<dyn ISave> = writer.clone();
        PlayerData::write_costume(&save, Some("com_"), &data.comm_costume.borrow().clone());
        PlayerData::write_costume(&save, Some(""), &data.base_costume.borrow().clone());
        PlayerData::write_equipment(&writer, &data.equipment, Some("cargo"), Some("equip"), true);
        PlayerData::write_equipment(
            &writer,
            &data.base_equipment,
            Some("base_cargo"),
            Some("base_equip"),
            false,
        );
        let ship = Archetype::get_ship(data.ship_archetype.get());
        let mut groups = data.collision_groups.borrow().clone();
        PlayerData::write_collision_groups(
            &writer,
            ship.as_ref(),
            &mut groups,
            Some("collision_group"),
            true,
        );
        let mut base_groups = data.base_collision_groups.borrow().clone();
        PlayerData::write_collision_groups(
            &writer,
            ship.as_ref(),
            &mut base_groups,
            Some("base_collision_group"),
            false,
        );
        PlayerData::write_collision_groups(&writer, None, &mut base_groups, Some("none"), false);
        writer.close();
        let bytes = FileSystem::read_all_bytes(&writer_file).unwrap();
        out.line(&format!("written {} {}", bytes.len(), hex(&bytes)));
        if let Some(ship) = &ship {
            let shields = PlayerData::shield_classes();
            let guns = PlayerData::gun_classes();
            out.line(&format!(
                "best {} {}",
                PlayerData::get_best_hardpoint_type(ship, &shields) as i32,
                PlayerData::get_best_hardpoint_type(ship, &guns) as i32
            ));
        }
        out.line(&format!(
            "count {} {}",
            PlayerData::count_items(
                &data.equipment,
                Archetype::get_equipment_id(IdString::from("li_gun01_mark01"))
            ),
            PlayerData::count_items(
                &data.equipment,
                Archetype::get_equipment_id(IdString::from("ge_s_battery_01"))
            )
        ));
    }
    let missing = CharacterData::new();
    out.line(&format!(
        "missing {}",
        b(player.read_character(&path("character_none.fl"), &missing))
    ));
}

fn players_listing(out: &mut Out) {
    let infos: Vec<(bool, bool, u32, u32)> = vec![
        (false, false, 1, 5),
        (true, false, 0, 0),
        (false, true, 0, 0),
        (false, false, 1, 6),
        (false, false, 2, 0),
        (true, true, 9, 9),
        (false, false, 1, 5),
    ];
    let made: Vec<Rc<CharacterSetCharacterInfo>> = infos
        .iter()
        .map(|&(restart, auto, high, low)| {
            let info = CharacterSetCharacterInfo::new();
            info.is_restart.set(restart);
            info.is_auto_save.set(auto);
            info.file_time_high.set(high);
            info.file_time_low.set(low);
            info
        })
        .collect();
    for first in &made {
        out.line(
            &made
                .iter()
                .map(|second| b(PlayerData::is_listed_before(first, second)).to_string())
                .collect::<Vec<_>>()
                .join(","),
        );
    }
}
