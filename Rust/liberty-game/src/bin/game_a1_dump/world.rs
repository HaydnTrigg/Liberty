use liberty_files::ini::IniReader;
use liberty_game::MD5Hash;
use liberty_game::common::CacheString;
use liberty_game::common::CharacterId;
use liberty_game::common::Crc;
use liberty_game::common::Crc16;
use liberty_game::common::DataFiles;
use liberty_game::common::GameConstants;
use liberty_game::common::IdMaker;
use liberty_game::common::IdString;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::IniText;
use liberty_game::common::PlayerAccount;
use liberty_game::common::StringCache;
use liberty_game::common::Timing;
use liberty_game::common::UniqueCacheString;
use std::fmt::Write as _;

const NAMES: [&str; 12] = [
    "",
    "a",
    "Li01",
    "li01",
    "LI01_01_Base",
    "fire_dry",
    "Spaceflight",
    "\u{e9}t\u{e9}",
    "x\u{100}y",
    "co_gun_01",
    "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
    "zone_li01_\u{263a}_test",
];

fn escape(text: &str) -> String {
    let mut out = String::new();
    for unit in text.encode_utf16() {
        if (0x20..0x7F).contains(&unit) && unit != b'\\' as u16 {
            out.push(unit as u8 as char);
        } else {
            let _ = write!(out, "\\u{:04x}", unit);
        }
    }
    out
}

pub fn dump(out: &mut String) {
    let _ = writeln!(out, "[world]");
    let crc = Crc::new();
    let maker = IdMaker::get_instance();
    for name in NAMES {
        let _ = writeln!(
            out,
            "id {} crc={:08x} crc16={:04x} static={:08x} idstring={}",
            escape(name),
            crc.compute(name),
            Crc16::make_id(name),
            maker.create_static_id(Some(name)),
            IdString::new_name(Some(name)).get_string()
        );
    }
    let _ = writeln!(out, "id null static={:08x}", maker.create_static_id(None));
    for index in 0..4 {
        let _ = writeln!(
            out,
            "object id {} = {:08x}",
            index,
            maker.allocate_object_id().value
        );
    }

    let first = CacheString::new_text(Some("Cached_Text"));
    let second = CacheString::new_text(Some("cached_text"));
    let unique = UniqueCacheString::new_text(Some("cached_TEXT"));
    let _ = writeln!(
        out,
        "cache {} {} {} empty={} bottom={} top={}",
        first,
        second,
        unique,
        CacheString::new().value().is_empty(),
        StringCache::pool_bottom() > 0,
        StringCache::pool_top() > 0
    );

    for name in ["", "Player", "player", "a\0b", "\u{e9}\u{263a}x"] {
        let id = CharacterId::new_name(Some(name));
        let _ = writeln!(
            out,
            "character {} file={} valid={} bytes={:?} cmp_player={} eq_player={}",
            escape(name),
            escape(&id.file_name()),
            id.is_valid(),
            id.get_bytes(),
            id.compare_to(&CharacterId::new_name(Some("PLAYER"))),
            id == CharacterId::new_name(Some("PLAYER"))
        );
    }
    let long: String = std::iter::repeat_n('q', 600).collect();
    let _ = writeln!(
        out,
        "character long length={}",
        CharacterId::new_name(Some(&long)).file_name().len()
    );
    let _ = writeln!(
        out,
        "character bytes {}",
        escape(&CharacterId::from_bytes(&[0x41, 0xE9, 0x00, 0x42]).file_name())
    );

    let text = "line one\r\nline two\rthree\n\nfour that is long enough to be cut by the size\r\n\u{1a}after the end";
    for size in [2, 5, 16, 200] {
        let lines = DataFiles::read_text_lines(text, size);
        let _ = writeln!(
            out,
            "lines {} {}",
            size,
            lines
                .iter()
                .map(|line| escape(line))
                .collect::<Vec<_>>()
                .join("|")
        );
    }
    let mut content = String::new();
    let found = DataFiles::read(Some("constants.ini"), &mut content);
    let _ = writeln!(
        out,
        "read constants.ini found={} length={}",
        found,
        content.encode_utf16().count()
    );
    let found = DataFiles::read(Some("no such file.ini"), &mut content);
    let _ = writeln!(out, "read missing found={} length={}", found, content.len());

    for text in ["1, 2.5, -3e2, abc", " 7 ,8", "", "0x10, 1.5e-3"] {
        let _ = writeln!(
            out,
            "initext {} number={:016x} field0={} field1={} field2={:016x}",
            escape(text),
            IniText::parse_number(text).to_bits(),
            escape(&IniText::field(text, 0).unwrap_or_default()),
            escape(&IniText::field(text, 1).unwrap_or_default()),
            IniText::field_number(text, 2).to_bits()
        );
    }
    let mut ini = IniReader::new();
    if ini.open_text(b"[a]\nv = 1.5, -2, 3e1\n") && ini.read_header() && ini.read_value() {
        let vector = ini.get_vector();
        let _ = writeln!(
            out,
            "vector {:08x} {:08x} {:08x} number {:016x}",
            vector.x.to_bits(),
            vector.y.to_bits(),
            vector.z.to_bits(),
            ini.get_number(1).to_bits()
        );
    }

    let account = PlayerAccount::new();
    let _ = writeln!(
        out,
        "account empty name={} verify={}",
        account.get_account_name_string().unwrap_or_default(),
        account.verify_account()
    );
    let name = MD5Hash::new();
    PlayerAccount::add_string(&name, "player key text");
    name.compute_value();
    let signature = MD5Hash::new();
    PlayerAccount::add_string(&signature, &name.as_string());
    signature.compute_value();
    account.load_account_from_strings(&name.as_string(), &signature.as_string());
    let _ = writeln!(
        out,
        "account name={} sig={} verify={} server={}",
        account.get_account_name_string().unwrap_or_default(),
        account
            .get_account_name_signature_string()
            .unwrap_or_default(),
        account.verify_account(),
        account.get_server_signature("0123456789abcdef0123456789abcdef")
    );
    account.load_account_from_strings(&name.as_string(), &name.as_string());
    let _ = writeln!(out, "account bad verify={}", account.verify_account());
    let raw = MD5Hash::new();
    PlayerAccount::add_string(&raw, "machine");
    raw.compute_value();
    let raw_key = raw.as_string();
    let check = MD5Hash::new();
    PlayerAccount::add_string(&check, &raw_key);
    check.compute_value();
    let check_text: Vec<char> = check.as_string().chars().collect();
    let key = format!(
        "{}-{}",
        raw_key,
        check_text[check_text.len() - 4..]
            .iter()
            .collect::<String>()
    );
    let _ = writeln!(
        out,
        "key {} valid={} short={} wrong={}",
        key,
        PlayerAccount::is_key_valid(&key),
        PlayerAccount::is_key_valid("abc"),
        PlayerAccount::is_key_valid(&key.replace('-', "+"))
    );

    Timing::update_global_time(1.25);
    Timing::update_global_time(0.5);
    let _ = writeln!(
        out,
        "timing global {:016x}",
        Timing::get_global_time().to_bits()
    );

    let _ = writeln!(
        out,
        "constants fire_failed={:08x} jettison={:08x} death_comm={:08x} spaceflight={:08x} ammo={} velocity={:08x}",
        GameConstants::fire_failed_sound().get_id(),
        GameConstants::cargo_jettisoned_sound().get_id(),
        GameConstants::death_comm_fuse().get_id(),
        GameConstants::spaceflight_location_id().value,
        GameConstants::max_player_ammo(),
        GameConstants::jettisoned_cargo_velocity().to_bits()
    );
}
