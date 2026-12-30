use liberty_engine::scene::EngineInstance;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::ActionDatabase;
use liberty_game::common::AmbientScriptDescription;
use liberty_game::common::AmbientScriptInfo;
use liberty_game::common::AmbientScriptProperties;
use liberty_game::common::AnimationDatabase;
use liberty_game::common::AnimationDatabaseManualChannel;
use liberty_game::common::AnimationDatabaseManualChannelBase;
use liberty_game::common::BaseId;
use liberty_game::common::BehaviorOfferKind;
use liberty_game::common::CharacterBehaviorDescription;
use liberty_game::common::CharacterDescription;
use liberty_game::common::CharacterProperties;
use liberty_game::common::ClientId;
use liberty_game::common::Costume;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::CostumePart;
use liberty_game::common::DirectiveInfo;
use liberty_game::common::DirectiveInfoKind;
use liberty_game::common::FormattedText;
use liberty_game::common::ISave;
use liberty_game::common::MissionVendorAcceptance;
use liberty_game::common::MissionVendorOfferDescription;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::NewCharacterOptions;
use liberty_game::common::NewsBroadcastDescription;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::NewsIcon;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectAction;
use liberty_game::common::ObjectActionBase;
use liberty_game::common::OfferResponseType;
use liberty_game::common::PlayerTradeOffer;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupCallback;
use liberty_game::common::ReputationGroupCallbackBase;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationRelation;
use liberty_game::common::ReputationVibe;
use liberty_game::common::ReputationVibeNames;
use liberty_game::common::RoomId;
use liberty_game::common::RtcSlider;
use liberty_game::common::SequenceScriptType;
use liberty_game::common::Side;
use liberty_game::common::StringId;
use liberty_game::common::ThornRenderType;
use liberty_game::common::ThornScripts;
use liberty_game::content::MissionKind;
use liberty_thorn::ThornCompoundEntity;
use std::cell::Cell;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

const THORN_FILES: [&str; 10] = [
    "SCRIPTS\\STORY\\s055fa_fidget_juni_bw_02_bar_01.thn",
    "SCRIPTS\\VENDORS\\li_bartender_fidget.thn",
    "SCRIPTS\\VENDORS\\li_host_fidget.thn",
    "SCRIPTS\\BASES\\br_02_equipment_hardpoint_01.thn",
    "SCRIPTS\\BASES\\ku_02_cityscape_launch_01.thn",
    "MISSIONS\\M04\\m04_02.thn",
    "MISSIONS\\M12\\m12_osiris.thn",
    "MISSIONS\\gcs_tester_stand_male.thn",
    "SCRIPTS\\missing_script.thn",
    "",
];

const USER_KEYS: [&str; 7] = [
    "category",
    "priority",
    "nofog",
    "main_object",
    "running_lights",
    "actor",
    "no_fog",
];

struct Collect {
    this: Weak<Self>,
    base: ReputationGroupCallbackBase,
    groups: RefCell<Vec<ReputationGroupId>>,
    limit: usize,
}

impl ReputationGroupCallback for Collect {
    fn reputation_group_callback_base(&self) -> &ReputationGroupCallbackBase {
        &self.base
    }
    fn reputation_group_callback_rc(&self) -> Rc<dyn ReputationGroupCallback> {
        self.this.upgrade().expect("collect")
    }
    fn process(&self, group: ReputationGroupId) -> bool {
        self.groups.borrow_mut().push(group);
        self.groups.borrow().len() < self.limit
    }
}

struct TestSave {
    log: RefCell<String>,
}

impl ISave for TestSave {
    fn file(&self) -> String {
        String::new()
    }
    fn write_header(&self, name: Option<&str>) {
        let _ = writeln!(self.log.borrow_mut(), "[{}]", name.unwrap_or("null"));
    }
    fn write_float(&self, key: Option<&str>, value: f32) {
        let _ = writeln!(
            self.log.borrow_mut(),
            "{} = f{:08x}",
            key.unwrap_or("null"),
            value.to_bits()
        );
    }
    fn write_uint(&self, key: Option<&str>, value: u32) {
        let _ = writeln!(
            self.log.borrow_mut(),
            "{} = u{value}",
            key.unwrap_or("null")
        );
    }
    fn write_int(&self, key: Option<&str>, value: i32) {
        let _ = writeln!(
            self.log.borrow_mut(),
            "{} = i{value}",
            key.unwrap_or("null")
        );
    }
    fn write_string(&self, key: Option<&str>, value: Option<&str>) {
        let _ = writeln!(
            self.log.borrow_mut(),
            "{} = {}",
            key.unwrap_or("null"),
            value.unwrap_or("null")
        );
    }
    fn write_line(&self, text: Option<&str>) {
        let _ = writeln!(self.log.borrow_mut(), "{}", text.unwrap_or("null"));
    }
}

struct TestAction {
    this: Weak<Self>,
    base: ObjectActionBase,
    id: String,
    remaining: Cell<i32>,
    log: Rc<RefCell<String>>,
}

impl ObjectAction for TestAction {
    fn object_action_base(&self) -> &ObjectActionBase {
        &self.base
    }
    fn object_action_rc(&self) -> Rc<dyn ObjectAction> {
        self.this.upgrade().expect("action")
    }
    fn update(&self, _delta: f32) -> bool {
        self.remaining.set(self.remaining.get() - 1);
        let _ = write!(
            self.log.borrow_mut(),
            " U{}{}",
            self.id,
            self.remaining.get()
        );
        self.remaining.get() > 0
    }
    fn get_id(&self) -> Option<String> {
        Some(self.id.clone())
    }
    fn destruct(&self) {}
    fn delete(&self) {
        let _ = write!(self.log.borrow_mut(), " D{}", self.id);
    }
}

struct TestChannel {
    this: Weak<Self>,
    base: AnimationDatabaseManualChannelBase,
}

impl AnimationDatabaseManualChannel for TestChannel {
    fn animation_database_manual_channel_base(&self) -> &AnimationDatabaseManualChannelBase {
        &self.base
    }
    fn animation_database_manual_channel_rc(&self) -> Rc<dyn AnimationDatabaseManualChannel> {
        self.this.upgrade().expect("channel")
    }
    fn update(&self, _delta: f32) {}
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
}

fn bits(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn optional(text: Option<&str>) -> String {
    match text {
        Some(text) => format!("\"{text}\""),
        None => "null".to_string(),
    }
}

fn flat(text: &Rc<FormattedText>) -> String {
    let size = text.get_flattened_size();
    let mut buffer = vec![0u8; size as usize];
    let written = text.flatten(&mut buffer, size);
    buffer[..written.max(0) as usize]
        .iter()
        .map(|byte| format!("{byte:02x}"))
        .collect()
}

fn madlib(id: u32, number: u32) -> Rc<FormattedText> {
    let text = FormattedText::new();
    text.begin_mad_lib(StringId(id));
    text.append_int(number);
    text
}

fn groups(limit: usize) -> Vec<ReputationGroupId> {
    let collect = Rc::new_cyclic(|this| Collect {
        this: this.clone(),
        base: ReputationGroupCallbackBase::new(),
        groups: RefCell::new(Vec::new()),
        limit,
    });
    let callback: Rc<dyn ReputationGroupCallback> = collect.clone();
    Reputation::enumerate(&callback);
    collect.groups.borrow().clone()
}

fn vibe_dump(id: i32) -> String {
    let mut affiliation = ReputationGroupId::new(7);
    let mut rank = 99;
    let mut count = 99;
    let mut relations = vec![ReputationRelation::default(); 64];
    let first = FormattedText::new();
    let second = FormattedText::new();
    let mut name: Option<String> = Some("unset".to_string());
    ReputationVibe::get(
        id,
        &mut affiliation,
        &mut rank,
        &mut count,
        &mut relations,
        ReputationVibeNames {
            first: &first,
            second: &second,
        },
        &mut name,
    );
    let relations: Vec<String> = relations[..count.min(64) as usize]
        .iter()
        .map(|relation| format!("{:08x}={}", relation.group.value, bits(relation.feelings)))
        .collect();
    let mut info = StringId(5);
    ReputationVibe::get_infocard(id, &mut info);
    let mut player_affiliation = ReputationGroupId::new(7);
    let ok = ReputationVibe::get_affiliation(id, &mut player_affiliation, true);
    format!(
        "aff={:08x} rank={rank} count={count} [{}] first={} second={} name={} info={} client={} notplayer={}/{:08x}",
        affiliation.value,
        relations.join(","),
        flat(&first),
        flat(&second),
        optional(name.as_deref()),
        info.0,
        ReputationVibe::get_client_id(id).value,
        ok as i32,
        player_affiliation.value
    )
}

fn dump_reputation(out: &mut String) {
    let _ = writeln!(out, "CHARACTERS reputation");
    let all = groups(usize::MAX);
    let _ = writeln!(
        out,
        "R groups {} first3 {:?}",
        all.len(),
        groups(3)
            .iter()
            .map(|group| group.value)
            .collect::<Vec<u32>>()
    );
    let mut ini = IniReader::new();
    let opened = ini.open(&DataFolder::path("InitialWorld.ini"));
    Reputation::load_feelings(&mut ini);
    let _ = writeln!(out, "R feelings opened={}", opened as i32);
    for &group in &all {
        let mut nickname = "unset".to_string();
        Reputation::get_nickname(&mut nickname, group);
        let feelings = Reputation::group_feelings(group);
        let listed: Vec<String> = feelings
            .iter()
            .flatten()
            .map(|(other, feeling)| format!("{:08x}={}", other.value, bits(*feeling)))
            .collect();
        let _ = writeln!(
            out,
            "R {:08x} {nickname} id={:08x} name={} short={} info={} story={} [{}]",
            group.value,
            Reputation::get_id(&nickname).value,
            Reputation::get_name(group).0,
            Reputation::get_short_name(group).0,
            Reputation::get_info_card(group).0,
            Reputation::is_story_faction(group) as i32,
            listed.join(",")
        );
    }
    let probe: Vec<ReputationGroupId> = all
        .iter()
        .copied()
        .take(12)
        .chain([ReputationGroupId::none(), ReputationGroupId::new(12345)])
        .collect();
    for &from in &probe {
        let line: Vec<String> = probe
            .iter()
            .map(|&towards| {
                let mut feelings = 9.0;
                let ok = Reputation::get_feelings_towards(from, towards, &mut feelings);
                format!("{}{}", ok as i32, bits(feelings))
            })
            .collect();
        let _ = writeln!(out, "R towards {:08x} {}", from.value, line.join(" "));
    }
    let _ = writeln!(
        out,
        "R get_id empty={:08x} missing={:08x}",
        Reputation::get_id("").value,
        Reputation::get_id("no_such_group").value
    );
    let save = Rc::new(TestSave {
        log: RefCell::new(String::new()),
    });
    let dynamic_save: Rc<dyn ISave> = save.clone();
    Reputation::save(&dynamic_save);
    let saved = save.log.borrow().clone();
    let _ = write!(out, "{saved}");
    Reputation::free_feelings();
    let _ = writeln!(
        out,
        "R freed {}",
        Reputation::group_feelings(all[0]).map_or(-1, |feelings| feelings.len() as i32)
    );
    let mut again = IniReader::new();
    again.open_text(saved.as_bytes());
    Reputation::load_feelings(&mut again);
    let restored: usize = all
        .iter()
        .map(|&group| Reputation::group_feelings(group).map_or(0, |feelings| feelings.len()))
        .sum();
    let _ = writeln!(out, "R restored {restored}");
    let mut empty = IniReader::new();
    empty.open_text(
        b"[Group]\nnickname = li_n_grp\n[Group]\nnickname = no_such_group\nrep = 0.5, li_n_grp\n",
    );
    Reputation::load_feelings(&mut empty);

    for value in [
        -2.0f32,
        -1.0,
        -0.99999,
        -0.6,
        -0.005,
        -0.004999,
        -1e-9,
        0.0,
        1e-9,
        0.004999,
        0.005,
        0.12345,
        0.6,
        0.999,
        1.0,
        1.5,
        f32::NAN,
    ] {
        let _ = writeln!(
            out,
            "R round {} clamp={} round={}",
            bits(value),
            bits(Reputation::clamp_feelings(value)),
            bits(Reputation::round_attitude(value))
        );
    }

    let g = |index: usize| all[index % all.len()];
    Reputation::begin_static_vibes();
    let _ = writeln!(
        out,
        "V alloc {} {} {} {} {}",
        ReputationVibe::alloc(5) as i32,
        ReputationVibe::alloc(3) as i32,
        ReputationVibe::alloc(5) as i32,
        ReputationVibe::alloc(-1) as i32,
        ReputationVibe::alloc(9) as i32
    );
    ReputationVibe::set(
        3,
        g(1),
        2,
        2,
        &[
            ReputationRelation {
                group: g(2),
                feelings: 0.25,
            },
            ReputationRelation {
                group: g(3),
                feelings: -0.75,
            },
        ],
        ReputationVibeNames {
            first: &madlib(10, 1),
            second: &madlib(11, 2),
        },
        "static three",
    );
    Reputation::end_static_vibes();
    let _ = writeln!(
        out,
        "V static count={} verify={}{}{}{}",
        ReputationVibe::count(),
        ReputationVibe::verify(3) as i32,
        ReputationVibe::verify(5) as i32,
        ReputationVibe::verify(9) as i32,
        ReputationVibe::verify(4) as i32
    );
    for id in [100, 101, 102, 103] {
        ReputationVibe::alloc(id);
    }
    ReputationVibe::ensure_exists(104);
    ReputationVibe::ensure_exists(3);
    ReputationVibe::set_client_id(101, ClientId::new(2));
    ReputationVibe::set_client_id(3, ClientId::new(9));
    ReputationVibe::set(
        100,
        g(4),
        7,
        3,
        &[
            ReputationRelation {
                group: g(1),
                feelings: 0.5,
            },
            ReputationRelation {
                group: ReputationGroupId::new(54321),
                feelings: 1.0,
            },
            ReputationRelation {
                group: g(5),
                feelings: -0.7,
            },
        ],
        ReputationVibeNames {
            first: &madlib(20, 3),
            second: &madlib(21, 4),
        },
        "A very long vibe name that is cut",
    );
    ReputationVibe::set(
        101,
        g(6),
        1,
        1,
        &[ReputationRelation {
            group: g(6),
            feelings: 0.95,
        }],
        ReputationVibeNames {
            first: &madlib(30, 5),
            second: &madlib(31, 6),
        },
        "player",
    );
    ReputationVibe::set(
        -1,
        g(6),
        1,
        0,
        &[],
        ReputationVibeNames {
            first: &madlib(30, 5),
            second: &madlib(31, 6),
        },
        "minus",
    );
    ReputationVibe::set_infocard(100, StringId(4242));
    for id in [3, 5, 9, 100, 101, 102, 104, 555] {
        let _ = writeln!(out, "V {id} {}", vibe_dump(id));
    }
    let attitude_pairs = [
        (100, 101),
        (101, 100),
        (100, 3),
        (3, 100),
        (102, 103),
        (100, 555),
        (555, 100),
    ];
    let attitudes = |out: &mut String, label: &str| {
        for (from, towards) in attitude_pairs {
            let mut attitude = 9.0;
            let ok = ReputationVibe::attitude_towards(from, towards, &mut attitude);
            let mut forward = 9.0;
            let mut back = 9.0;
            let symmetric = ReputationVibe::attitude_towards_symmetrical(
                from,
                towards,
                &mut forward,
                &mut back,
            );
            let mut group_feelings = 9.0;
            let group_ok =
                ReputationVibe::get_group_feelings_towards(towards, g(1), &mut group_feelings);
            let _ = writeln!(
                out,
                "V {label} {from}->{towards} {}{} {}{}/{} {}{}",
                ok as i32,
                bits(attitude),
                symmetric as i32,
                bits(forward),
                bits(back),
                group_ok as i32,
                bits(group_feelings)
            );
        }
    };
    attitudes(out, "attitude");
    let _ = writeln!(
        out,
        "V adjust {} {} {}",
        ReputationVibe::adjust_attitude(100, 101, 0.3) as i32,
        ReputationVibe::adjust_attitude(100, 101, -0.2) as i32,
        ReputationVibe::adjust_attitude(100, 555, 0.1) as i32
    );
    ReputationVibe::adjust_attitude(3, 100, 0.4);
    attitudes(out, "adjusted");
    let _ = writeln!(
        out,
        "V set_feelings {} {} {} {}",
        ReputationVibe::set_group_feelings_towards(101, g(7), 0.97) as i32,
        ReputationVibe::set_group_feelings_towards(101, g(6), 0.1) as i32,
        ReputationVibe::set_group_feelings_towards(100, g(8), -0.4) as i32,
        ReputationVibe::set_group_feelings_towards(555, g(8), -0.4) as i32
    );
    let _ = writeln!(out, "V after feelings 100 {}", vibe_dump(100));
    let _ = writeln!(out, "V after feelings 101 {}", vibe_dump(101));
    let _ = writeln!(
        out,
        "V affiliation {} {} {}",
        ReputationVibe::set_affiliation(100, g(9), true) as i32,
        ReputationVibe::set_affiliation(100, ReputationGroupId::new(54321), true) as i32,
        ReputationVibe::set_affiliation(555, g(9), true) as i32
    );
    ReputationVibe::set_affiliation(101, g(10), true);
    ReputationVibe::set_affiliation(102, g(11), false);
    ReputationVibe::set_group_feelings_towards(101, g(12), 0.99);
    attitudes(out, "server");
    ReputationVibe::set_attitude_towards_player(100, 0.42);
    Side::Client.run(|| {
        for id in [3, 100, 101, 102, 103] {
            ReputationVibe::alloc(id);
        }
        ReputationVibe::set_attitude_towards_player(100, 0.42);
        attitudes(out, "client");
        Reputation::free_dynamic_vibes();
    });
    let changed: Vec<String> = Reputation::get_changed_affiliation_client_map()
        .iter()
        .flatten()
        .map(|(client, group)| format!("{}={:08x}", client.value, group.value))
        .collect();
    let _ = writeln!(out, "V changed [{}]", changed.join(","));
    let mut rank = 7;
    let _ = writeln!(
        out,
        "V rank {} {} {}",
        ReputationVibe::set_rank(100, 44) as i32,
        ReputationVibe::get_rank(100, &mut rank) as i32,
        rank
    );
    let mut missing_rank = 7;
    let _ = writeln!(
        out,
        "V rank missing {} {} {}",
        ReputationVibe::set_rank(555, 44) as i32,
        ReputationVibe::get_rank(555, &mut missing_rank) as i32,
        missing_rank
    );
    ReputationVibe::set_name(100, &madlib(40, 7), &madlib(41, 8), None);
    let first = FormattedText::new();
    let second = FormattedText::new();
    let mut name: Option<String> = None;
    let named = ReputationVibe::get_name(100, &first, &second, &mut name);
    let _ = writeln!(
        out,
        "V name {} {} {} {}",
        named as i32,
        flat(&first),
        flat(&second),
        optional(name.as_deref())
    );
    ReputationVibe::set_name(
        100,
        &madlib(40, 7),
        &madlib(41, 8),
        Some("exactly twenty-three ch"),
    );
    let _ = writeln!(out, "V renamed {}", vibe_dump(100));
    ReputationVibe::free(101);
    ReputationVibe::free(3);
    let _ = writeln!(
        out,
        "V freed count={} {}",
        ReputationVibe::count(),
        vibe_dump(100)
    );
    Reputation::free_dynamic_vibes();
    let _ = writeln!(
        out,
        "V dynamic freed count={} 3={}",
        ReputationVibe::count(),
        vibe_dump(3)
    );
    Reputation::free_static_vibes();
    let _ = writeln!(out, "V static freed count={}", ReputationVibe::count());
    Reputation::with_changed_affiliations(|changed| changed.borrow_mut().clear());
}

fn costume_text(costume: &Costume) -> String {
    let accessories: Vec<String> = costume
        .accessories()
        .iter()
        .map(|id| format!("{id:08x}"))
        .collect();
    format!(
        "{:08x}/{:08x}/{:08x}/{:08x} [{}]",
        costume.head,
        costume.body,
        costume.left_hand,
        costume.right_hand,
        accessories.join(",")
    )
}

fn dump_costumes(out: &mut String) {
    let _ = writeln!(out, "CHARACTERS costumes");
    let Some(descriptions) = CostumeDescriptions::get() else {
        let _ = writeln!(out, "C none");
        return;
    };
    let ids: Vec<u32> = descriptions.costumes.borrow().keys().copied().collect();
    for id in &ids {
        let mut costume = Costume::new();
        descriptions.get_costume_id(*id as i32, &mut costume);
        let gender = descriptions.get_costume_gender(&costume);
        let found = descriptions.find_costume_id(Some(&id.to_string()));
        let mesh = descriptions.get_part_mesh(CostumePart::Body, costume.body);
        let _ = writeln!(
            out,
            "C {id:08x} {} gender={} found={found:08x} mesh={} equal={}",
            costume_text(&costume),
            gender as i32,
            optional(mesh.as_deref()),
            Costume::is_equal(&costume, &costume.clone()) as i32
        );
    }
    let mut missing = Costume::new();
    missing.add_accessory(5);
    descriptions.get_costume(Some("no_such_costume"), &mut missing);
    let _ = writeln!(out, "C missing {}", costume_text(&missing));
    for name in ["123", "0", "abc", "-5", "  42", "li_n_grp", ""] {
        let _ = writeln!(
            out,
            "C name {name:?} {:08x}",
            CostumeDescriptions::name_to_id(Some(name))
        );
    }
    let _ = writeln!(
        out,
        "C name null {:08x}",
        CostumeDescriptions::name_to_id(None)
    );
    for name in [
        Some("body"),
        Some("HEAD"),
        Some("lefthand"),
        Some("RightHand"),
        Some("x"),
        None,
    ] {
        let _ = writeln!(
            out,
            "C part {} {}",
            optional(name),
            CostumeDescriptions::try_get_part(name).map_or(-1, |part| part as i32)
        );
    }
    let mut first = Costume::new();
    first.head = 1;
    first.body = 2;
    let mut second = first.clone();
    let _ = writeln!(
        out,
        "C eq {} {}",
        (first == second) as i32,
        Costume::is_equal(&first, &second) as i32
    );
    second.add_accessory(9);
    let _ = writeln!(
        out,
        "C eq {} {}",
        (first == second) as i32,
        Costume::is_equal(&first, &second) as i32
    );
    first.set_accessories(&[9]);
    let _ = writeln!(
        out,
        "C eq {} {} parts={},{},{},{}",
        (first == second) as i32,
        Costume::is_equal(&first, &second) as i32,
        first.part(CostumePart::Body),
        first.part(CostumePart::Head),
        first.part(CostumePart::LeftHand),
        first.part(CostumePart::RightHand)
    );
    first.set_accessories(&[]);
    let _ = writeln!(
        out,
        "C cleared {} count={}",
        costume_text(&first),
        first.accessory_count()
    );
    let animations = descriptions.animations.borrow().clone();
    let _ = writeln!(
        out,
        "C animations {} preloads {} tables {}",
        animations.len(),
        descriptions.preloads.borrow().len(),
        descriptions.switch_tables.borrow().len()
    );
    for (index, parts) in descriptions.bodyparts.borrow().iter().enumerate() {
        for (id, part) in parts.iter().take(5) {
            let named = descriptions.find_bodypart_name(
                match index {
                    0 => CostumePart::Body,
                    1 => CostumePart::Head,
                    2 => CostumePart::LeftHand,
                    _ => CostumePart::RightHand,
                },
                Some(&part.get_name()),
            );
            let _ = writeln!(
                out,
                "C part {index} {id:08x} {} {} table={}",
                part.get_name(),
                optional(part.get_mesh().as_deref()),
                named.is_some() as i32
            );
        }
    }
    for (id, accessory) in descriptions.accessories.borrow().iter().take(5) {
        let _ = writeln!(
            out,
            "C accessory {id:08x} crc={:08x} {} found={}",
            accessory.get_name_crc(),
            optional(accessory.get_mesh().as_deref()),
            descriptions.find_accessory(*id).is_some() as i32
        );
    }
}

fn dump_new_characters(out: &mut String) {
    let _ = writeln!(out, "CHARACTERS newchar");
    let database = NewCharacterOptions::with_the_database(|database| database.borrow().clone());
    for faction in database.factions() {
        let packages: Vec<String> = faction
            .packages
            .borrow()
            .iter()
            .map(|id| {
                format!(
                    "{id:08x}:{}",
                    database
                        .find_package(*id)
                        .map_or(-1, |package| package.money.get())
                )
            })
            .collect();
        let pilots: Vec<String> = faction
            .pilots
            .borrow()
            .iter()
            .map(|id| {
                format!(
                    "{id:08x}:{}",
                    database
                        .find_pilot(*id)
                        .map_or("none".to_string(), |pilot| pilot.voice.borrow().clone())
                )
            })
            .collect();
        let bases: Vec<String> = faction
            .bases
            .borrow()
            .iter()
            .map(|id| {
                format!(
                    "{:08x}:{}",
                    id.value,
                    database
                        .find_base(*id)
                        .map_or("none".to_string(), |base| base.nickname.borrow().clone())
                )
            })
            .collect();
        let _ = writeln!(
            out,
            "N {:08x} found={} {} [{}] [{}] [{}]",
            faction.id.get(),
            database.find_faction(faction.id.get()).is_some() as i32,
            faction.reputation_group.borrow(),
            packages.join(","),
            pilots.join(","),
            bases.join(",")
        );
    }
    let _ = writeln!(
        out,
        "N missing {} {} {} {}",
        database.find_faction(1).is_some() as i32,
        database.find_package(1).is_some() as i32,
        database.find_pilot(1).is_some() as i32,
        database.find_base(BaseId::new(1)).is_some() as i32
    );
}

fn dump_rtc_slider(out: &mut String) {
    let _ = writeln!(out, "CHARACTERS rtc slider");
    let keys: Vec<u32> =
        RtcSlider::with_settings(|settings| settings.borrow().keys().copied().collect());
    for &key in &keys {
        let setting = RtcSlider::find_setting(key).expect("setting");
        let _ = writeln!(
            out,
            "S {key:08x} {} below={}",
            bits(setting.threshold),
            setting.enabled_below_threshold as i32
        );
    }
    for slider in [0.0f32, 0.1, 0.25, 0.3, 0.5, 0.75, 0.9, 1.0] {
        RtcSlider::set_slider(slider);
        let enabled: String = keys
            .iter()
            .map(|&key| (RtcSlider::is_enabled_name_crc(key) as i32).to_string())
            .collect();
        let _ = writeln!(
            out,
            "S slider {} {enabled} fps={} named={}{}{}",
            bits(slider),
            bits(RtcSlider::get_fps_cap()),
            RtcSlider::is_enabled(Some("fps_20_cap")) as i32,
            RtcSlider::is_enabled(Some("missing_setting")) as i32,
            RtcSlider::is_enabled_name_crc(0) as i32
        );
    }
    RtcSlider::set_slider(0.0);
    let _ = writeln!(out, "S default {}", bits(RtcSlider::get_default_fps_cap()));
}

fn dump_thorn(out: &mut String) {
    let _ = writeln!(out, "CHARACTERS thorn");
    for file in THORN_FILES {
        let Some(script) = ThornScripts::load(Some(file)) else {
            let _ = writeln!(out, "T {file:?} none");
            continue;
        };
        let entities = script.entities();
        let _ = writeln!(out, "T {file:?} entities={}", entities.len());
        let mut actors: Vec<String> = Vec::new();
        for entity in &entities {
            let base = entity.base();
            let render = ThornScripts::get_render_type(entity);
            let mut values = Vec::new();
            for key in USER_KEYS {
                let mut float = 7.5f32;
                let has_float = ThornScripts::get_user_float(entity, key, &mut float);
                let mut int = 7;
                let has_int = ThornScripts::get_user_int(entity, key, &mut int);
                if has_float || has_int {
                    values.push(format!("{key}={}/{}", bits(float), int));
                }
            }
            if let Some(actor) = base.user_string("actor")
                && !actors.contains(&actor)
            {
                actors.push(actor);
            }
            let floor = entity
                .downcast_ref::<ThornCompoundEntity>()
                .map_or("-".to_string(), |compound| {
                    bits(compound.floor_height.get())
                });
            let position = base.position.get();
            let label = base.label.borrow().clone();
            let required = if label.is_some() {
                ThornScripts::require_label(entity)
            } else {
                "-".to_string()
            };
            let _ = writeln!(
                out,
                "T  {} {} type={} render={} pos={},{},{} floor={floor} [{}]",
                optional(label.as_deref()),
                required,
                base.entity_type.get().0,
                match render {
                    ThornRenderType::Model => 0,
                    ThornRenderType::StarSphere => 1,
                    ThornRenderType::Backdrop => 2,
                },
                bits(position.x),
                bits(position.y),
                bits(position.z),
                values.join(" ")
            );
        }
        let mut names: Vec<Option<String>> = vec![
            None,
            Some("player".to_string()),
            Some("PLAYER".to_string()),
            Some("nobody".to_string()),
        ];
        names.extend(actors.into_iter().map(Some));
        for name in names {
            let csys = ThornScripts::get_actor_csys(Some(&script), name.as_deref());
            let position = csys.position.get();
            let orientation = csys.orientation.get();
            let _ = writeln!(
                out,
                "T  actor {} {},{},{} {},{},{}",
                optional(name.as_deref()),
                bits(position.x),
                bits(position.y),
                bits(position.z),
                bits(orientation.x_axis.x),
                bits(orientation.y_axis.y),
                bits(orientation.z_axis.x)
            );
        }
    }
    let csys = ThornScripts::get_actor_csys(None, Some("x"));
    let _ = writeln!(
        out,
        "T null {} {}",
        bits(csys.position.get().x),
        bits(csys.orientation.get().x_axis.x)
    );
}

fn dump_descriptions(out: &mut String) {
    let _ = writeln!(out, "CHARACTERS descriptions");
    let news = NewsBroadcastDescription::new();
    let _ = writeln!(
        out,
        "D news cleared {:08x} {} {} {} {} {} {}",
        news.base_2.get().value,
        news.breaking.get() as i32,
        news.autoselect.get() as i32,
        news.icon.get().0,
        flat(&news.headline),
        optional(news.logo.borrow().as_deref()),
        optional(news.audio.borrow().as_deref())
    );
    news.base_2.set(BaseId::new(0x1234));
    news.breaking.set(true);
    news.icon.set(NewsIcon(3));
    news.category.copy_from(&madlib(1, 1));
    news.headline.copy_from(&madlib(2, 2));
    news.text.copy_from(&madlib(3, 3));
    *news.audio.borrow_mut() = Some("news_audio".to_string());
    let properties = NewsBroadcastProperties::new();
    let _ = writeln!(
        out,
        "D news default {:08x} {:08x} logo={}",
        properties.get_key(),
        properties.base_2.get().value,
        optional(properties.get_logo_texture().as_deref())
    );
    properties.initialize(&news);
    let copy = NewsBroadcastProperties::duplicate(&properties);
    let _ = writeln!(
        out,
        "D news {:08x} {:08x} {} {} {} {} {} {} logo={} audio={:08x}",
        copy.get_key(),
        copy.base_2.get().value,
        copy.breaking.get() as i32,
        copy.autoselect.get() as i32,
        copy.icon.get().0,
        flat(&copy.category),
        flat(&copy.headline),
        flat(&copy.text),
        optional(copy.get_logo_texture().as_deref()),
        copy.audio.get()
    );
    *news.logo.borrow_mut() = Some("logo".to_string());
    properties.initialize(&news);
    let _ = writeln!(
        out,
        "D news logo {}",
        optional(properties.get_logo_texture().as_deref())
    );
    news.clear();
    let _ = writeln!(
        out,
        "D news recleared {:08x} {}",
        news.base_2.get().value,
        flat(&news.text)
    );
    properties.delete();

    let offer = MissionVendorOfferDescription::new();
    let _ = writeln!(
        out,
        "D offer cleared {:08x} {} {} {} {} client={}",
        offer.base_2.get().value,
        offer.offer_id.get(),
        offer.response_type.get() as i32,
        offer.mission_type.get().0,
        offer.reward.get(),
        offer.client.get().value
    );
    offer.base_2.set(BaseId::new(77));
    offer.offer_id.set(12);
    offer.response_type.set(OfferResponseType::Vendor);
    offer.reward.set(5000);
    offer.title.copy_from(&madlib(5, 5));
    let vendor = MissionVendorProperties::new();
    let _ = writeln!(
        out,
        "D vendor default {:08x} {:08x} {}",
        vendor.get_key(),
        vendor.base_2.get().value,
        optional(vendor.get_icon_texture().as_deref())
    );
    for kind in 0..8 {
        offer.mission_type.set(MissionKind(kind));
        vendor.initialize(&offer);
        let copy = MissionVendorProperties::duplicate(&vendor);
        let _ = writeln!(
            out,
            "D vendor {kind} {:08x} {:08x} {} {} {} {} {} icon={}",
            copy.get_key(),
            copy.base_2.get().value,
            copy.offer_id.get(),
            copy.response_type.get() as i32,
            copy.mission_type.get().0,
            copy.reward.get(),
            flat(&copy.title),
            optional(copy.get_icon_texture().as_deref())
        );
    }
    vendor.delete();
    let acceptance = MissionVendorAcceptance::new();
    let other = MissionVendorAcceptance::new();
    other.mission.set(9);
    other.accepted.set(true);
    other.text.copy_from(&madlib(6, 6));
    let _ = writeln!(
        out,
        "D acceptance default {:08x} {:08x} {}",
        acceptance.mission.get(),
        acceptance.base_2.get().value,
        acceptance.accepted.get() as i32
    );
    acceptance.copy_from(&other);
    let _ = writeln!(
        out,
        "D acceptance {:08x} {:08x} {} {}",
        acceptance.mission.get(),
        acceptance.base_2.get().value,
        acceptance.accepted.get() as i32,
        flat(&acceptance.text)
    );

    let ambient = AmbientScriptDescription::new();
    let _ = writeln!(
        out,
        "D ambient description {:08x} {} {} {}",
        ambient.room.get().value,
        ambient.r#type as i32,
        optional(ambient.name.borrow().as_deref()),
        ambient.client.get().value
    );
    ambient.room.set(RoomId::new(0x55));
    *ambient.name.borrow_mut() = Some("ambient script".to_string());
    let script = AmbientScriptProperties::new();
    let _ = writeln!(
        out,
        "D ambient default {:08x} {} {} {:?}",
        script.get_key(),
        script.r#type.get() as i32,
        script.r#loop.get() as i32,
        script.name.borrow()
    );
    script.initialize(&ambient);
    let copy = AmbientScriptProperties::duplicate(&script);
    let _ = writeln!(
        out,
        "D ambient {:08x} {:08x} {} {} {:?}",
        copy.get_key(),
        copy.room.get().value,
        copy.r#type.get() as i32,
        copy.r#loop.get() as i32,
        copy.name.borrow()
    );
    let info = AmbientScriptInfo::new();
    let _ = writeln!(
        out,
        "D ambient info {} {} {}",
        info.r#type.get() as i32,
        optional(info.name.borrow().as_deref()),
        info.priority.get()
    );
    *info.name.borrow_mut() = Some("x".to_string());
    info.priority.set(4);
    info.delete();
    let _ = writeln!(
        out,
        "D ambient info deleted {} {}",
        optional(info.name.borrow().as_deref()),
        info.priority.get()
    );

    let character = CharacterDescription::new();
    let _ = writeln!(
        out,
        "D character description {:08x} {:08x} {} {} {}",
        character.location.get().value,
        character.affiliation.get().value,
        character.behavior.get(),
        character.client.get().value,
        costume_text(&character.costume.borrow())
    );
    character.location.set(RoomId::new(0x99));
    character.individual_name.set(StringId(1234));
    *character.posture.borrow_mut() = Some("sitlow".to_string());
    *character.placement_name.borrow_mut() = Some("chair_01".to_string());
    character.voice.set(NicknameId::create(Some("voice")));
    character.behavior.set(3);
    character.costume.borrow_mut().head = 0x11;
    character.costume.borrow_mut().add_accessory(0x22);
    let properties = CharacterProperties::new();
    let _ = writeln!(
        out,
        "D character default {:08x} {} {} {} {}",
        properties.get_key(),
        properties.occupancy.get() as i32,
        properties.posture.get() as i32,
        properties.behavior.get(),
        properties.individual_name.get().0
    );
    properties.initialize(&character);
    properties.name.borrow_mut().push_str("named");
    let copy = CharacterProperties::duplicate(&properties);
    let _ = writeln!(
        out,
        "D character {:08x} {} {:08x} {} {:08x} {:?} {:?} {} {} {} {:?} {} {:08x}",
        copy.get_key(),
        copy.client.get().value,
        copy.room.get().value,
        copy.individual_name.get().0,
        copy.affiliation.get().value,
        copy.name.borrow(),
        copy.placement.borrow(),
        copy.occupancy.get() as i32,
        copy.posture.get() as i32,
        costume_text(&copy.costume.borrow()),
        copy.script.borrow(),
        copy.behavior.get(),
        copy.voice.get()
    );

    let behavior = CharacterBehaviorDescription::new();
    let strings = |behavior: &CharacterBehaviorDescription| -> String {
        let types: Vec<String> = behavior
            .string_types
            .borrow()
            .iter()
            .take(4)
            .map(|kind| (*kind as i32).to_string())
            .collect();
        let texts: Vec<String> = behavior
            .strings
            .borrow()
            .iter()
            .take(4)
            .map(|text| optional(text.as_deref()))
            .collect();
        format!(
            "{} [{}] [{}]",
            behavior.string_count.get(),
            texts.join(","),
            types.join(",")
        )
    };
    let _ = writeln!(
        out,
        "D behavior {:08x} {} {} {} {:08x} {:08x} {} {} {} {} {} {} {} {}",
        behavior.location.get().value,
        behavior.place_entities.get() as i32,
        behavior.autoplay.get() as i32,
        behavior.skippable.get() as i32,
        behavior.relocate_location.get().value,
        behavior.start_room.get().value,
        behavior.bind_character.get() as i32,
        behavior.character_count.get(),
        behavior.offer_kind.get() as i32,
        behavior.user.get(),
        behavior.response_type.get() as i32,
        behavior.rtc.get(),
        behavior.client.get().value,
        strings(&behavior)
    );
    behavior.add_string(Some("first"), SequenceScriptType::Offer);
    behavior.add_string(None, SequenceScriptType::Accepted);
    behavior.add_string(Some("third"), SequenceScriptType::Information);
    behavior.offer_kind.set(BehaviorOfferKind::Rumor);
    let _ = writeln!(out, "D behavior strings {}", strings(&behavior));
    behavior.clear();
    let _ = writeln!(
        out,
        "D behavior cleared {} {}",
        strings(&behavior),
        behavior.offer_kind.get() as i32
    );

    let directive = DirectiveInfo::new();
    let other = DirectiveInfo::new();
    other.kind.set(DirectiveInfoKind::Maneuver);
    let _ = writeln!(
        out,
        "D directive {} {} {}",
        directive.kind.get() as i32,
        directive.fire_weapons.get().0,
        directive.behavior.get().0
    );
    directive.copy_from(&other);
    let _ = writeln!(
        out,
        "D directive copied {} {} {}",
        directive.kind.get() as i32,
        directive.fire_weapons.get().0,
        directive.behavior.get().0
    );

    let trade = PlayerTradeOffer::new();
    let _ = writeln!(
        out,
        "D trade {} {} {}",
        trade.get_target_player_id().value,
        trade.get_money_offered(),
        trade.accepted.get() as i32
    );
    trade.set_target_player_id(ClientId::new(3));
    trade.set_money_offered(1500);
    let _ = writeln!(
        out,
        "D trade {} {} same={}",
        trade.get_target_player_id().value,
        trade.get_money_offered(),
        Rc::ptr_eq(&trade.get_equipment(), &trade.equipment) as i32
    );
}

fn dump_databases(out: &mut String) {
    let _ = writeln!(out, "CHARACTERS databases");
    let log = Rc::new(RefCell::new(String::new()));
    let database = ActionDatabase::new();
    for (id, lifetime) in [("a", 1), ("b", 3), ("c", 2), ("d", 1), ("e", 4)] {
        let action: Rc<dyn ObjectAction> = Rc::new_cyclic(|this| TestAction {
            this: this.clone(),
            base: ObjectActionBase::new(),
            id: id.to_string(),
            remaining: Cell::new(lifetime),
            log: log.clone(),
        });
        database.add(Some(&action));
    }
    database.add(None);
    let _ = writeln!(
        out,
        "A count {} find b={} z={} null={}",
        database.get_action_count(),
        database.find(Some("b")).is_some() as i32,
        database.find(Some("z")).is_some() as i32,
        database.find(None).is_some() as i32
    );
    for round in 0..3 {
        log.borrow_mut().clear();
        database.update(0.5);
        let _ = writeln!(
            out,
            "A update {round} count={}{}",
            database.get_action_count(),
            log.borrow()
        );
    }
    log.borrow_mut().clear();
    database.remove(database.find(Some("e")).as_ref());
    database.remove(None);
    let _ = writeln!(
        out,
        "A removed count={}{}",
        database.get_action_count(),
        log.borrow()
    );
    log.borrow_mut().clear();
    database.delete();
    let _ = writeln!(
        out,
        "A deleted count={}{}",
        database.get_action_count(),
        log.borrow()
    );

    let channel: Rc<dyn AnimationDatabaseManualChannel> = Rc::new_cyclic(|this| TestChannel {
        this: this.clone(),
        base: AnimationDatabaseManualChannelBase::new(),
    });
    AnimationDatabase::add(channel.clone());
    let listed = channel
        .animation_database_manual_channel_base()
        .listed
        .get();
    AnimationDatabase::remove(Some(&channel));
    AnimationDatabase::remove(None);
    AnimationDatabase::add_script(None);
    AnimationDatabase::remove_script(None);
    AnimationDatabase::update(0.25);
    let _ = writeln!(
        out,
        "A animation listed={} entry={} scripts={} channels={}",
        listed as i32,
        channel
            .animation_database_manual_channel_base()
            .entry
            .borrow()
            .is_some() as i32,
        AnimationDatabase::with_scripts(|scripts| scripts.borrow().len()),
        AnimationDatabase::with_channels(|channels| channels.borrow().len())
    );
}

pub fn dump(out: &mut String) {
    dump_reputation(out);
    dump_costumes(out);
    dump_new_characters(out);
    dump_rtc_slider(out);
    dump_thorn(out);
    dump_descriptions(out);
    dump_databases(out);
}
