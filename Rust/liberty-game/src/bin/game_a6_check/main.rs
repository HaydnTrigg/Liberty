#![allow(non_snake_case)]

mod dump;
mod special;

use dump::*;
use liberty_engine::components::EngineHost;
use liberty_engine::meshes::MeshBoundsComponent;
use liberty_engine::scene::EngineArchetypeRef;
use liberty_engine::scene::EngineInstanceRef;
use liberty_engine::scene::IEngineComponent;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::text::TextLibrary;
use liberty_files::utf::UtfEntry;
use liberty_game::GameRandom;
use liberty_game::common::Archetype;
use liberty_game::common::BaseDataList;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::FuseDatabaseBase;
use liberty_game::common::GameConstants;
use liberty_game::common::GoodList;
use liberty_game::common::Loadout;
use liberty_game::common::NewCharacterOptions;
use liberty_game::common::NicknameId;
use liberty_game::common::PetalDatabase;
use liberty_game::common::Reputation;
use liberty_game::common::RtcSlider;
use liberty_game::common::Universe;
use liberty_game::common::WeaponModifierDatabase;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::Formation;
use liberty_game::content::LootProperties;
use liberty_game::content::MissionCreateParametersBase;
use liberty_game::content::NpcShipArchetype;
use liberty_game::content::PhantomLoot;
use liberty_game::content::ShipClasses;
use liberty_game::content::VoiceProperties;
use liberty_game::content::bases::BaseInfo;
use liberty_game::content::bases::GenericScripts;
use liberty_game::content::bases::News;
use liberty_game::content::messages::EncounterLaunchedMessage;
use liberty_game::content::messages::MissionStartMessage;
use liberty_game::content::mission_scripts::MissionBase;
use liberty_game::content::mission_scripts::mission_base_ead_ini;
use liberty_game::content::missions::*;
use liberty_game::content::personalities::Pilots;
use liberty_game::content::players::ContentPlayer;
use liberty_game::content::players::ContentPlayerStats;
use liberty_game::content::space::VoiceLines;
use liberty_game::content::systems::SystemInfo;
use liberty_game::content::systems::SystemPaths;
use liberty_game::server::ControllerMessage;
use liberty_game::server::ControllerMessageBase;
use liberty_game::server::ControllersCreateParameters;
use liberty_game::server::DialogButton;
use liberty_game::server::ServerModule;
use liberty_game::server::messages::*;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use std::cell::Cell;
use std::panic::AssertUnwindSafe;
use std::rc::Rc;

const TABLES: [&str; 7] = [
    "Resources.txt",
    "InfoCards.txt",
    "MiscText.txt",
    "NameResources.txt",
    "EquipResources.txt",
    "OfferBribeResources.txt",
    "MiscTextInfo2.txt",
];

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

const CLIENT: u32 = 1;

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 4 && arguments.len() != 5 {
        eprintln!(
            "usage: game-a6-check <data folder> <exe folder> <output folder> [<sections|all>]"
        );
        std::process::exit(2);
    }
    let (data, exe, output) = (&arguments[1], &arguments[2], &arguments[3]);
    let sections = arguments
        .get(4)
        .cloned()
        .unwrap_or_else(|| "all".to_string());
    let wanted = |name: &str| {
        sections == "all"
            || sections
                .split(',')
                .any(|item| item.eq_ignore_ascii_case(name))
    };
    Log::set_max_severity(LogSeverity::Fatal);
    std::panic::set_hook(Box::new(|info| eprintln!("panic: {}", info)));
    DataFolder::open(data);
    let engine = SceneEngine::new();
    engine.add_component(Rc::new(ServerRenderManager {
        bounds: MeshBoundsComponent::new(),
    }));
    EngineHost::set_engine(engine);
    for name in TABLES {
        TextLibrary::add_module(&format!("Text\\{name}"));
    }
    load(&FileSystem::join(exe, "Liberty.ini"));
    load_content();
    ServerModule::load();
    special::register_message_types();
    let client = ClientId::new(CLIENT);
    ContentModule::current()
        .players
        .borrow_mut()
        .insert(client, ContentPlayer::new(client));

    let mut out = String::new();
    if wanted("scripts") {
        scripts(&mut out);
    }
    if wanted("run") {
        run(&mut out);
    }
    if wanted("start") {
        start(&mut out);
    }
    FileSystem::write_all_bytes(&FileSystem::join(output, "a6.txt"), out.as_bytes())
        .expect("cannot write the dump");
}

fn parameters() -> Rc<dyn ControllersCreateParameters> {
    let parameters = MissionCreateParametersBase::new_rc();
    parameters.client.set(ClientId::new(CLIENT));
    parameters
}

const NAMES: [&str; 14] = [
    "Mission_01a",
    "Mission_01b",
    "Mission_02",
    "Mission_03",
    "Mission_04",
    "Mission_05",
    "Mission_06",
    "Mission_07",
    "Mission_08",
    "Mission_09",
    "Mission_10",
    "Mission_11",
    "Mission_12",
    "Mission_13",
];

type MissionDump = (Rc<dyn MissionBase>, Box<dyn Fn(&mut String)>);

fn create(index: usize) -> MissionDump {
    let id = 1000 + index as u32;
    let parameters = parameters();
    macro_rules! make {
        ($t:ident, $d:ident) => {{
            let mission = $t::new(id, Some(&parameters));
            let copy = mission.clone();
            (
                mission as Rc<dyn MissionBase>,
                Box::new(move |o: &mut String| $d(&copy, o)) as Box<dyn Fn(&mut String)>,
            )
        }};
    }
    match index {
        0 => make!(Mission01a, s_Mission01a),
        1 => make!(Mission01b, s_Mission01b),
        2 => make!(Mission02, s_Mission02),
        3 => make!(Mission03, s_Mission03),
        4 => make!(Mission04, s_Mission04),
        5 => make!(Mission05, s_Mission05),
        6 => make!(Mission06, s_Mission06),
        7 => make!(Mission07, s_Mission07),
        8 => make!(Mission08, s_Mission08),
        9 => make!(Mission09, s_Mission09),
        10 => make!(Mission10, s_Mission10),
        11 => make!(Mission11, s_Mission11),
        12 => make!(Mission12, s_Mission12),
        _ => make!(Mission13, s_Mission13),
    }
}

fn dialogs(out: &mut String) {
    let dialogs: Vec<(u32, Rc<liberty_game::content::Dialog>)> = ContentModule::current()
        .dialogs
        .borrow()
        .iter()
        .map(|(key, dialog)| (*key, dialog.clone()))
        .collect();
    for (key, dialog) in dialogs {
        out.push_str(&format!("dialog {} ", key));
        s_Dialog(&dialog, out);
        out.push('\n');
    }
    ContentModule::current().dialogs.borrow_mut().clear();
}

fn scripts(out: &mut String) {
    for (index, name) in NAMES.iter().enumerate() {
        out.push_str(&format!("== script {}\n", name));
        GameRandom::seed(17 + index as i32);
        let result = std::panic::catch_unwind(AssertUnwindSafe(|| create(index)));
        match result {
            Ok((_, dump)) => {
                let mut text = String::new();
                dump(&mut text);
                out.push_str(&text);
                out.push('\n');
                dialogs(out);
                out.push_str(&format!("random {}\n", GameRandom::next(1000000)));
            }
            Err(_) => out.push_str("failed\n"),
        }
    }
}

const SCRIPT: &str = "[Trigger]
nickname = T_Start
InitState = ACTIVE
Cnd_True = no_params
Act_ActTrig = T_Timer
Act_ActTrig = T_Watch
Act_ActTrig = T_Base
Act_ActTrig = T_Twice
Act_SetTitle = 1234

[Trigger]
nickname = T_Twice
Cnd_True = no_params
Act_ActTrig = T_Complete
Act_ActTrig = T_Timer

[Trigger]
nickname = T_Timer
Cnd_Timer = 2, 4, RUN_ON_BASE
Act_ActTrig = T_Repeat
Act_DeactTrig = T_Never
Act_DeactTrig = T_Base

[Trigger]
nickname = T_Repeat
Cnd_Timer = 1.5, 1.5, RUN_ON_BASE
repeatable = true
Act_DebugMsg = repeat

[Trigger]
nickname = T_Watch
Cnd_WatchTrigger = T_Timer, COMPLETE
Act_ActTrig = T_Popup
Act_ActTrig = T_Off

[Trigger]
nickname = T_Off
Cnd_WatchTrigger = T_Never, OFF
Act_ActTrig = T_Encounter

[Trigger]
nickname = T_Popup
Cnd_PopUpDialog = YES
Act_ActTrig = T_Response

[Trigger]
nickname = T_Response
Cnd_MsnResponse = reject
Act_DeactTrig = T_Repeat
Act_ActTrig = T_Comm

[Trigger]
nickname = T_Base
Cnd_BaseEnter = ANY
Act_ActTrig = T_Never

[Trigger]
nickname = T_Encounter
Cnd_EncLaunched = wing_a
Act_SetOffer = 4321

[Trigger]
nickname = T_Comm
Cnd_CommComplete = some_line
Act_ActTrig = T_Late
Act_ActTrig = T_Missing

[Trigger]
nickname = T_Late
Cnd_Timer = 0.75, 3, RUN_ON_BASE
Act_DeactTrig = T_Late

[Trigger]
nickname = T_Never
InitState = INACTIVE
Cnd_True = no_params

[Trigger]
nickname = T_Complete
InitState = COMPLETE
Cnd_True = no_params

[Trigger]
nickname = T_Start
Cnd_Timer = 99
";

const TRIGGERS: [&str; 14] = [
    "T_Start",
    "T_Twice",
    "T_Timer",
    "T_Repeat",
    "T_Watch",
    "T_Off",
    "T_Popup",
    "T_Response",
    "T_Base",
    "T_Encounter",
    "T_Comm",
    "T_Late",
    "T_Never",
    "T_Complete",
];

fn state(out: &mut String, step: &str, mission: &Rc<dyn MissionBase>) {
    let base = mission.mission_base_base();
    out.push_str(&format!(
        "{} time={} state={} new={}",
        step,
        special::f(base.script_time.get()),
        base.state.get().0,
        base.new_state.get().0
    ));
    let active: Vec<String> = base
        .active_triggers
        .values()
        .iter()
        .map(|(key, _)| name_of(*key))
        .collect();
    out.push_str(&format!(" active=[{}]", active.join(",")));
    let pending: Vec<String> = base
        .pending_triggers
        .borrow()
        .keys()
        .map(|key| name_of(*key))
        .collect();
    out.push_str(&format!(" pending=[{}]", pending.join(",")));
    out.push_str(" states=");
    for name in TRIGGERS {
        let trigger = base
            .triggers
            .borrow()
            .get(&NicknameId::create(Some(name)))
            .cloned();
        match trigger {
            Some(trigger) => out.push_str(&format!("{}:{} ", name, trigger.state.get() as i32)),
            None => out.push_str(&format!("{}:- ", name)),
        }
    }
    let title = mission.mission_base().mission_title.string_id.get().0;
    let offer = mission.mission_base().mission_offer.string_id.get().0;
    out.push_str(&format!("title={} offer={}\n", title, offer));
}

fn name_of(id: u32) -> String {
    TRIGGERS
        .iter()
        .find(|name| NicknameId::create(Some(name)) == id)
        .map_or_else(|| format!("#{}", id), |name| name.to_string())
}

fn send(
    out: &mut String,
    step: &str,
    mission: &Rc<dyn MissionBase>,
    message: Rc<dyn ControllerMessage>,
) {
    let result = std::panic::catch_unwind(AssertUnwindSafe(|| mission.on_message(&message)));
    if result.is_err() {
        out.push_str(&format!("{} failed\n", step));
    }
    state(out, step, mission);
}

fn heartbeat(seconds: f32) -> Rc<dyn ControllerMessage> {
    Rc::new_cyclic(|this| HeartbeatMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
        seconds,
    })
}

fn run_mission() -> Rc<dyn MissionBase> {
    let (mission, _) = create(2);
    mission.reset_triggers();
    mission
        .mission_base_base()
        .start_triggers
        .borrow_mut()
        .clear();
    let mut ini = IniReader::new();
    ini.open_text(SCRIPT.as_bytes());
    mission_base_ead_ini(&*mission, &mut ini);
    ini.close();
    mission
}

fn trigger_list(out: &mut String, mission: &Rc<dyn MissionBase>) {
    let mut text = String::new();
    for (key, trigger) in mission.mission_base_base().triggers.borrow().iter() {
        text.push_str(&format!("trigger {} ", name_of(*key)));
        s_MissionTrigger(trigger, &mut text);
        text.push('\n');
    }
    out.push_str(&text);
}

fn restore(out: &mut String, saved: &str) {
    let mission = run_mission();
    let mut ini = IniReader::new();
    let text = format!("[MissionState]\r\n{}", saved);
    ini.open_text(text.as_bytes());
    let result = std::panic::catch_unwind(AssertUnwindSafe(|| mission.load_ini_reader(&mut ini)));
    if result.is_err() {
        out.push_str("load failed\n");
    }
    state(out, "loaded", &mission);
    trigger_list(out, &mission);
    let start: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| MissionStartMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
    });
    send(out, "restart", &mission, start);
    for step in 0..3 {
        send(out, &format!("restored{}", step), &mission, heartbeat(0.5));
    }
}

fn run(out: &mut String) {
    out.push_str("== run\n");
    GameRandom::seed(5);
    let mission = run_mission();
    trigger_list(out, &mission);
    state(out, "read", &mission);
    let start: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| MissionStartMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
    });
    send(out, "start", &mission, start);
    for step in 0..6 {
        send(out, &format!("heartbeat{}", step), &mission, heartbeat(0.5));
    }
    let popup: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| PopUpDialogMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
        client: Cell::new(ClientId::new(CLIENT)),
        button: Cell::new(DialogButton::No),
    });
    send(out, "popup_no", &mission, popup);
    let popup: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| PopUpDialogMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
        client: Cell::new(ClientId::new(CLIENT)),
        button: Cell::new(DialogButton::Yes),
    });
    send(out, "popup_yes", &mission, popup);
    let response = MissionResponseMessage::new();
    response.id.set(mission.mission_base().id);
    response.client.set(ClientId::new(CLIENT));
    response.accepted.set(false);
    send(out, "reject", &mission, response);
    let wings: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| EncounterLaunchedMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
        wings: vec![
            NicknameId::create(Some("wing_b")),
            NicknameId::create(Some("wing_a")),
        ],
    });
    send(out, "launched", &mission, wings);
    let comm = CommCompleteMessage::new();
    comm.line
        .set(liberty_game::server::GameApi::get_nickname_id(Some(
            "some_line",
        )));
    send(out, "comm", &mission, comm);
    for step in 6..14 {
        send(
            out,
            &format!("heartbeat{}", step),
            &mission,
            heartbeat(0.25),
        );
    }
    let mut saved = String::new();
    let result =
        std::panic::catch_unwind(AssertUnwindSafe(|| mission.save_text_writer(&mut saved)));
    if result.is_err() {
        out.push_str("save failed\n");
    }
    out.push_str(&saved.replace("\r\n", "|"));
    out.push('\n');
    restore(out, &saved);
    for round in 0..2 {
        let popup: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| PopUpDialogMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            client: Cell::new(ClientId::new(CLIENT)),
            button: Cell::new(DialogButton::Yes),
        });
        send(out, &format!("popup_yes{}", round), &mission, popup);
        let response = MissionResponseMessage::new();
        response.id.set(mission.mission_base().id);
        response.client.set(ClientId::new(CLIENT));
        response.accepted.set(false);
        send(out, &format!("reject{}", round), &mission, response);
        let wings: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| EncounterLaunchedMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            wings: vec![NicknameId::create(Some("wing_a"))],
        });
        send(out, &format!("launched{}", round), &mission, wings);
        let comm = CommCompleteMessage::new();
        comm.line
            .set(liberty_game::server::GameApi::get_nickname_id(Some(
                "some_line",
            )));
        send(out, &format!("comm{}", round), &mission, comm);
        for step in 0..5 {
            send(
                out,
                &format!("heartbeat{}_{}", round, step),
                &mission,
                heartbeat(0.5),
            );
        }
    }
    let base_enter: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| BaseEnterMessage {
        this: this.clone(),
        base: PlayerBaseMessageBase {
            base: ClientMessageBase {
                base: ControllerMessageBase::new(),
                client: Cell::new(ClientId::new(CLIENT)),
            },
            base_2: BaseId::new(NicknameId::create(Some("Li01_01_Base"))),
        },
    });
    mission.activate_trigger(NicknameId::create(Some("T_Base")));
    send(out, "base_enter", &mission, base_enter);
    out.push_str(&format!("random {}\n", GameRandom::next(1000000)));
}

fn start(out: &mut String) {
    for (index, name) in NAMES.iter().enumerate() {
        out.push_str(&format!("== start {}\n", name));
        GameRandom::seed(31 + index as i32);
        let created = std::panic::catch_unwind(AssertUnwindSafe(|| create(index)));
        let Ok((mission, _)) = created else {
            out.push_str("create failed\n");
            continue;
        };
        ContentModule::current().dialogs.borrow_mut().clear();
        let start: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| MissionStartMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
        });
        let result = std::panic::catch_unwind(AssertUnwindSafe(|| mission.on_message(&start)));
        out.push_str(if result.is_err() {
            "start failed\n"
        } else {
            "started\n"
        });
        start_states(out, &mission);
        for step in 0..8 {
            let result =
                std::panic::catch_unwind(AssertUnwindSafe(|| mission.on_message(&heartbeat(1.0))));
            out.push_str(&format!(
                "heartbeat{} {}\n",
                step,
                if result.is_err() { "failed" } else { "ok" }
            ));
            start_states(out, &mission);
            if result.is_err() {
                break;
            }
        }
    }
}

fn start_states(out: &mut String, mission: &Rc<dyn MissionBase>) {
    {
        let base = mission.mission_base_base();
        let mut lines: Vec<String> = Vec::new();
        for (key, trigger) in base.triggers.borrow().iter() {
            lines.push(format!("{}:{}", key, trigger.state.get() as i32));
        }
        out.push_str(&format!("states {}\n", lines.join(" ")));
        let active: Vec<String> = base
            .active_triggers
            .values()
            .iter()
            .map(|(key, _)| key.to_string())
            .collect();
        out.push_str(&format!("active {}\n", active.join(" ")));
        let pending: Vec<String> = base
            .pending_triggers
            .borrow()
            .keys()
            .map(|key| key.to_string())
            .collect();
        out.push_str(&format!("pending {}\n", pending.join(" ")));
        out.push_str(&format!(
            "result {} {} {}\n",
            base.state.get().0,
            base.new_state.get().0,
            mission.mission_base().ended.get()
        ));
    }
}

fn read_ini(file: &str, reader: &mut dyn FnMut(&mut IniReader)) {
    let mut ini = IniReader::new();
    ContentData::open_ini(Some(file), &mut ini);
    reader(&mut ini);
    ini.close();
}

fn read_voices(ini: &mut IniReader) {
    VoiceLines::load_lengths(ini);
    ini.reset();
    VoiceProperties::load(ini);
}

fn load_content() {
    ContentModule::load();
    read_ini("audio\\voices_space_male.ini", &mut read_voices);
    read_ini("audio\\voices_space_female.ini", &mut read_voices);
    read_ini("audio\\voices_recognizable.ini", &mut read_voices);
    read_ini("missions\\voice_properties.ini", &mut VoiceProperties::load);
    read_ini("missions\\formations.ini", &mut |ini: &mut IniReader| {
        while ini.read_header() {
            if ini.is_header("Formation") {
                Formation::read(ini);
            }
        }
    });
    for file in [
        "missions\\pilots_population.ini",
        "missions\\pilots_story.ini",
    ] {
        read_ini(file, &mut Pilots::load);
    }
    for file in ["missions\\npcships.ini", "missions\\npcships_test.ini"] {
        read_ini(file, &mut |ini: &mut IniReader| {
            NpcShipArchetype::load_all(ini, &ContentModule::current().npc_ship_archetypes)
        });
    }
    read_ini("missions\\shipclasses.ini", &mut ShipClasses::load);
    read_ini("ships\\shiparch.ini", &mut ShipClasses::load_properties);
    read_ini("missions\\lootprops.ini", &mut |ini: &mut IniReader| {
        LootProperties::read_all(ini);
        ini.reset();
        PhantomLoot::read_all(ini);
    });
    GenericScripts::load_gcs_exclusions(Some("scripts\\GCS\\GCSExcl.ini"));
    read_ini(
        "missions\\PTough.ini",
        &mut ContentPlayerStats::read_toughness_scale,
    );
    read_ini("missions\\news.ini", &mut News::load);
    GenericScripts::load(Some("scripts\\gcs\\genericScripts.ini"));
    BaseInfo::load_all();
    SystemInfo::load_all();
    SystemPaths::initialize();
}

fn load(file: &str) {
    let mut ini = IniReader::new();
    if !ini.open(file) {
        panic!("cannot open {file}");
    }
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
            } else if ini.is_value("asteroids") {
                Archetype::load_asteroids(&DataFolder::path(&value), None);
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
            } else if ini.is_value("PetalDB") {
                PetalDatabase::load(Some(&value));
            } else if ini.is_value("Groups") {
                Reputation::startup(&DataFolder::path(&value));
            } else if ini.is_value("explosions") {
                Archetype::load_simples(&DataFolder::path(&value), false, None);
            } else if ini.is_value("fuses") {
                FuseDatabaseBase::add_fuse_ini_file(Some(&DataFolder::path(&value)));
            } else if ini.is_value("WeaponModDB") {
                WeaponModifierDatabase::load(&DataFolder::path(&value));
            } else if ini.is_value("NewCharDB") {
                let path = DataFolder::path(&value);
                NewCharacterOptions::with_the_database(|database| database.borrow().clone())
                    .load(&path);
            } else if ini.is_value("RtcSlider") {
                RtcSlider::load(&DataFolder::path(&value));
            }
        }
    }
}
