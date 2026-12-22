use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_game::common::BaseId;
use liberty_game::common::CensusWriter;
use liberty_game::common::ClientId;
use liberty_game::common::Costume;
use liberty_game::common::IMessageHandler;
use liberty_game::common::IdString;
use liberty_game::common::MessageHandlerState;
use liberty_game::common::MessageRouter;
use liberty_game::common::ObjectId;
use liberty_game::common::StateMachineMessage;
use liberty_game::common::StateMachineMessageBase;
use liberty_game::common::SystemId;
use liberty_game::common::TimeoutStateMessage;
use liberty_game::content::ContentCensus;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::GameSupport;
use liberty_game::content::NpcCharacter;
use liberty_game::content::NpcCharacterBase;
use liberty_game::content::SceneInfo;
use liberty_game::content::SceneStringId;
use liberty_game::content::StoryState;
use liberty_game::content::StoryStates;
use liberty_game::content::TimerMessageRouter;
use liberty_game::content::VectorSet;
use liberty_game::content::bases::BaseInfo;
use liberty_game::content::bases::BaseSupport;
use liberty_game::content::docking::GateLocks;
use liberty_game::content::players::ContentPlayerStats;
use liberty_game::server::GameApi;
use liberty_game::server::ServerModule;
use liberty_game::server::bases::BaseDatabase;
use liberty_game::server::bases::Gameflow;
use liberty_game::server::messages::TimerExpiredMessage;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

const SCENE_FILES: &str = r"MISSIONS\M01A\m000_s002xe_li01_01_nrml.ini MISSIONS\M01A\m001a_s003x_li01_01_nrml.ini MISSIONS\M01A\m001a_s004x_li01_01_nrml.ini MISSIONS\M01A\m001a_s005a_li01_01_offer.ini MISSIONS\M01A\m001a_s005d_li01_01_reoffer.ini MISSIONS\M01A\m001a_s006x_li01_02_nrml.ini MISSIONS\M02\m002_s009a_li01_01_offer.ini MISSIONS\M02\m002_s009d_li01_01_reoffer.ini MISSIONS\M02\m002_s010x_li01_01_nrml.ini MISSIONS\M02\m002_s011x_li01_03_nrml.ini MISSIONS\M03\m003_s012xa_li01_01_nrml.ini MISSIONS\M03\m003_s012xb_li01_01_nrml.ini MISSIONS\M03\m003_s014a_li02_02_offer.ini MISSIONS\M03\m003_s014d_li02_02_reoffer.ini MISSIONS\M03\m003_s015x_li02_02_nrml.ini MISSIONS\M04\m004_s019a_li01_01_offer.ini MISSIONS\M04\m004_s019d_li01_01_reoffer.ini MISSIONS\M04\m004_s020x_li01_04_nrml.ini MISSIONS\M04\m004_s021x_br04_01_nrml.ini MISSIONS\M05\m005_s026a_br03_01_offer.ini MISSIONS\M05\m005_s026d_br03_01_reoffer.ini MISSIONS\M05\m005_s027xa_bw01_01_nrml.ini MISSIONS\M05\m005_s027xb_bw01_01_nrml.ini MISSIONS\M05\m005_s027xc_bw01_01_nrml.ini MISSIONS\M05\m005_s028x_bw01_05_nrml.ini MISSIONS\M05\m005_s029x_br04_01_nrml.ini MISSIONS\M06\m006_s032a_br05_01_offer.ini MISSIONS\M06\m006_s032d_br05_01_reoffer.ini MISSIONS\M06\m006_s033x_br05_01_nrml.ini MISSIONS\M06\m006_s034x_br05_02_nrml.ini MISSIONS\M07\m007_s037a_br04_01_offer.ini MISSIONS\M07\m007_s037d_br04_01_reoffer.ini MISSIONS\M07\m007_s038xa_bw08_01_nrml.ini MISSIONS\M07\m007_s038xb_bw08_01_nrml.ini MISSIONS\M07\m007_s039x_ku03_01_nrml.ini MISSIONS\M08\m008_s045a_ku01_05_offer.ini MISSIONS\M08\m008_s045d_ku01_05_reoffer.ini MISSIONS\M08\m008_s046x_ku06_01_nrml.ini MISSIONS\M09\m009_s050a_ku06_01_bar_offer.ini MISSIONS\M09\m009_s050d_ku06_01_bar_reoffer.ini MISSIONS\M09\m009_s051xa_ku07_01_nrml.ini MISSIONS\M09\m009_s051xb_ku07_01_nrml.ini MISSIONS\M09\m009_s051xc_ku07_01_nrml.ini MISSIONS\M09\m009_s052x_ku06_01_nrml.ini MISSIONS\M10\dummy_test.ini MISSIONS\M10\m010_s055a_ku06_01_offer.ini MISSIONS\M10\m010_s055d_ku06_01_reoffer.ini MISSIONS\M10\m010_s059x_rh01_01_nrml.ini MISSIONS\M10\m010_s062x_rh04_01_nrml.ini MISSIONS\M10\m010_s063x_rh04_05_nrml.ini MISSIONS\M10\m010_s064x_rh02_07_nrml.ini MISSIONS\M11\m011_s067a_iw02_03_offer.ini MISSIONS\M11\m011_s067d_iw02_03_reoffer.ini MISSIONS\M11\m011_s068x_li01_12_nrml.ini MISSIONS\M11\m011_s069x_li05_01_nrml.ini MISSIONS\M11\m011_s070x_li01_15_nrml.ini MISSIONS\M12\dummy_test.ini MISSIONS\M12\m012_s071a_st02_01_offer.ini MISSIONS\M12\m012_s071d_st02_01_reoffer.ini MISSIONS\M13\m013_endgame_st03b_nrml.ini MISSIONS\M13\m013_s072aa_st01_01_nrml.ini MISSIONS\M13\m013_s072ab_st01_01_offer.ini MISSIONS\M13\m013_s072bb_st01_01_nrml.ini MISSIONS\M13\m013_s072d_st01_01_reoffer.ini MISSIONS\M13\m013_s074x_st01_01_nrml.ini MISSIONS\M13\m013_s075x_st01_02_nrml.ini MISSIONS\M13\m013_s076xa_li01_01_nrml.ini MISSIONS\M13\m013_s076xb_li01_01_nrml.ini";

const TIME_BITS: [u32; 25] = [
    0x00000000, 0x80000000, 0x3c000000, 0x3cc00000, 0x350637bd, 0x33d6bf95, 0x35c9539c, 0x3f000000,
    0x40200000, 0x3dcccccd, 0x3f800004, 0x47f12065, 0x449a522b, 0x4b800000, 0x501502f9, 0x7f7fffff,
    0x00000001, 0xbfc00000, 0xb4d6bf95, 0xb50637bd, 0x49742400, 0x3506370d, 0x7fc00000, 0x7f800000,
    0xff800000,
];

const ROOM_NAMES: [&str; 7] = [
    "Bar",
    "Trader",
    "Equipment",
    "ShipDealer",
    "Deck",
    "Planetscape",
    "Cityscape",
];

const STORY_NAMES: [&str; 48] = [
    "base_0_rank",
    "mission_01a_loaded",
    "mission_01a_accepted",
    "mission_01b_loaded",
    "mission_01b_accepted",
    "freetime_01_02",
    "mission_02_loaded",
    "mission_02_accepted",
    "freetime_02_03",
    "mission_03_loaded",
    "mission_03_accepted",
    "freetime_03_04",
    "mission_04_loaded",
    "mission_04_accepted",
    "freetime_04_05",
    "mission_05_loaded",
    "mission_05_accepted",
    "freetime_05_06",
    "mission_06_loaded",
    "mission_06_accepted",
    "freetime_06_07",
    "mission_07_loaded",
    "mission_07_accepted",
    "freetime_07_08",
    "mission_08_loaded",
    "mission_08_accepted",
    "freetime_08_09",
    "mission_09_loaded",
    "mission_09_accepted",
    "freetime_09_10",
    "mission_10_loaded",
    "mission_10_accepted",
    "freetime_10_11",
    "mission_11_loaded",
    "mission_11_accepted",
    "freetime_11_12",
    "mission_12_loaded",
    "mission_12_accepted",
    "freetime_12_13",
    "mission_13_loaded",
    "mission_13_accepted",
    "mission_end",
    "MISSION_END",
    "Freetime_06_07",
    "mission_06",
    "",
    " base_0_rank",
    "mission_end ",
];

thread_local! {
    static SERVER_LOADED: Cell<bool> = const { Cell::new(false) };
    static BASES_LOADED: Cell<bool> = const { Cell::new(false) };
}

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    if wanted("h3_bases") {
        bases(out);
    }
    if wanted("h3_scenes") {
        scenes(out);
    }
    if wanted("h3_story") {
        story(out);
    }
    if wanted("h3_gates") {
        gates(out);
    }
    if wanted("h3_stats") {
        stats(out);
    }
    if wanted("h3_f6") {
        fixed_six(out);
    }
    if wanted("h3_money") {
        money(out);
    }
    if wanted("h3_placements") {
        placements(out);
    }
    if wanted("h3_time") {
        time(out);
    }
    if wanted("h3_router") {
        router(out);
    }
}

fn line(out: &mut String, text: &str) {
    out.push_str(text);
    out.push('\n');
}

fn f(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn d(value: f64) -> String {
    format!("{:016x}", value.to_bits())
}

fn b(value: bool) -> &'static str {
    if value { "True" } else { "False" }
}

fn join<T>(items: impl IntoIterator<Item = T>, format: impl Fn(T) -> String) -> String {
    items.into_iter().map(format).collect::<Vec<_>>().join(" ")
}

pub(crate) fn all_bases() -> Vec<Rc<BaseInfo>> {
    ContentModule::current()
        .base_infos
        .borrow()
        .values()
        .cloned()
        .collect()
}

fn ensure_server() {
    if SERVER_LOADED.with(|loaded| loaded.replace(true)) {
        return;
    }
    ServerModule::load();
    BaseDatabase::get().load();
    for info in all_bases() {
        BaseDatabase::get().enter_base(info.base_2);
    }
}

pub(crate) fn ensure_bases() {
    ensure_server();
    if BASES_LOADED.with(|loaded| loaded.replace(true)) {
        return;
    }
    for info in all_bases() {
        info.load(None);
    }
}

fn costume(costume: &Costume) -> String {
    format!(
        "{:08x} {:08x} {:08x} {:08x} [{}]",
        costume.head,
        costume.body,
        costume.left_hand,
        costume.right_hand,
        join(costume.accessories(), |id| format!("{:08x}", id))
    )
}

fn bases(out: &mut String) {
    line(out, "[h3_bases]");
    ensure_bases();
    for info in all_bases() {
        let offers = info.offers.get();
        line(
            out,
            &format!(
                "base {:08x} load {} local {:08x} offers {} {} prefix {}",
                info.base_2.value,
                info.load_count.get(),
                info.local_faction.get().value,
                offers.min_offers,
                offers.max_offers,
                info.comm_referrable_state.message_id_prefix.borrow()
            ),
        );
        for (faction, weight) in info.factions.base.borrow().iter() {
            line(
                out,
                &format!(
                    " faction {:08x} weight {} npcs [{}]",
                    faction.faction.get().value,
                    f(*weight),
                    join(faction.npcs.base.borrow().iter(), |npc| format!(
                        "{:08x}",
                        npc
                    ))
                ),
            );
            for (mission, mission_weight) in faction.missions.base.borrow().iter() {
                line(
                    out,
                    &format!(
                        "  mission {} {} {} {}",
                        mission.r#type.borrow(),
                        f(mission.min_difficulty.get()),
                        f(mission.max_difficulty.get()),
                        f(*mission_weight)
                    ),
                );
            }
        }
        for (key, npc) in info.npcs.borrow().iter() {
            let base = &npc.base;
            line(
                out,
                &format!(
                    " npc {:08x} nick {:08x} name {} aff {:08x} voice {:08x} costume {}",
                    key,
                    base.nickname.get().id,
                    base.individual_name.get().0,
                    base.affiliation.get().value,
                    base.voice.get(),
                    costume(&base.costume.borrow())
                ),
            );
            for mission in npc.missions.borrow().iter() {
                line(
                    out,
                    &format!(
                        "  misn {} {} {}",
                        mission.r#type.borrow(),
                        f(mission.min_difficulty.get()),
                        f(mission.max_difficulty.get())
                    ),
                );
            }
            for bribe in npc.bribes.borrow().iter() {
                line(
                    out,
                    &format!(
                        "  bribe {:08x} {} {}",
                        bribe.faction.get().value,
                        bribe.cost.get(),
                        bribe.text_id.get().0
                    ),
                );
            }
            for know in npc.knows.borrow().iter() {
                line(
                    out,
                    &format!(
                        "  know {} {} {} {}",
                        know.cost.get(),
                        know.knowledge.get().0,
                        know.text.get().0,
                        know.reputation_level.get().0
                    ),
                );
            }
            for rumor in npc.rumors.borrow().iter() {
                line(
                    out,
                    &format!(
                        "  rumor {} {} {} [{}]",
                        rumor.first_story_state.get().0,
                        rumor.last_story_state.get().0,
                        rumor.reputation_level.get().0,
                        join(rumor.texts.borrow().iter(), |text| text.0.to_string())
                    ),
                );
            }
            for room in npc.rooms.borrow().iter() {
                line(out, &format!("  room {:08x}", room.value));
            }
        }
        for room in info.mission_rooms.borrow().iter() {
            line(
                out,
                &format!(
                    " mroom {:08x} density {}",
                    room.room.get().value,
                    room.character_density.get()
                ),
            );
            for fixture in room.fixtures.borrow().iter() {
                let npc = fixture
                    .npc
                    .borrow()
                    .as_ref()
                    .map_or(0, |npc| npc.base.nickname.get().id);
                line(
                    out,
                    &format!(
                        "  fixture {:08x} {} {} {}",
                        npc,
                        fixture.placement.get(),
                        fixture.name(),
                        fixture.r#type()
                    ),
                );
            }
        }
        line(
            out,
            &format!(
                " rooms {} scenes {}",
                info.rooms.borrow().len(),
                info.running_scenes.borrow().len()
            ),
        );
    }

    for info in all_bases() {
        info.load(None);
    }
    line(
        out,
        &format!(
            "loads [{}]",
            join(all_bases(), |info| info.load_count.get().to_string())
        ),
    );
    for info in all_bases() {
        info.unload();
    }
    line(
        out,
        &format!(
            "after unload [{}]",
            join(all_bases(), |info| format!(
                "{}/{}/{}",
                info.load_count.get(),
                info.npcs.borrow().len(),
                info.mission_rooms.borrow().len()
            ))
        ),
    );
    for info in all_bases() {
        info.unload();
    }
    line(
        out,
        &format!(
            "after unload2 [{}]",
            join(all_bases(), |info| format!(
                "{}/{}/{}",
                info.load_count.get(),
                info.npcs.borrow().len(),
                info.mission_rooms.borrow().len()
            ))
        ),
    );
    BASES_LOADED.with(|loaded| loaded.set(false));
    ensure_bases();

    let path = FileSystem::join(&std::env::temp_dir().to_string_lossy(), "h3_mbase_rs.txt");
    let census = CensusWriter::create(&path).expect("cannot create the census");
    ContentCensus::write_sections(&census, &["mbase"]);
    census.close();
    let text = String::from_utf8_lossy(
        &FileSystem::read_all_bytes(&path).expect("cannot read the census"),
    )
    .into_owned();
    for census_line in text.split("\r\n") {
        if !census_line.is_empty() {
            line(out, &format!("mbase {}", census_line));
        }
    }
    let _ = FileSystem::delete_file(&path);
}

fn load_specific_npcs() {
    let module = ContentModule::current();
    if !module.npc_characters.borrow().is_empty() {
        return;
    }
    let mut ini = IniReader::new();
    ContentData::open_ini(Some("missions\\specific_npc.ini"), &mut ini);
    while ini.read_header() {
        if ini.is_header("NPC") {
            let npc: Rc<dyn NpcCharacter> = NpcCharacterBase::new_rc();
            let mut nickname = IdString::new();
            NpcCharacterBase::read(&mut nickname, &npc, &mut ini);
            module
                .npc_characters
                .borrow_mut()
                .entry(nickname.id)
                .or_insert(npc);
        }
    }
}

fn scenes(out: &mut String) {
    line(out, "[h3_scenes]");
    ensure_server();
    load_specific_npcs();
    let characters = ContentModule::current().npc_characters.borrow().clone();
    for (key, npc) in &characters {
        let base = npc.npc_character_base();
        line(
            out,
            &format!(
                "specific {:08x} name {} aff {:08x} voice {:08x} costume {}",
                key,
                base.individual_name.get().0,
                base.affiliation.get().value,
                base.voice.get(),
                costume(&base.costume.borrow())
            ),
        );
    }
    for file in SCENE_FILES.split(' ') {
        let scene = SceneInfo::new();
        let loaded = scene.load(file);
        line(
            out,
            &format!(
                "scene {} {} loc {:08x} base {:08x} auto {} text {} mtext {} reloc {:08x} start {:08x} rtc {:08x}",
                file,
                b(loaded),
                scene.location.get().value,
                scene.base_2.get().value,
                b(scene.autoplay.get()),
                scene.text.get().0,
                scene.mission_text.get().0,
                scene.relocate_location.get().value,
                scene.start_room.get().value,
                scene.rtc.get()
            ),
        );
        line(
            out,
            &format!(
                " reserved [{}]",
                join(scene.reserved_placements.borrow().iter(), |spot| spot
                    .to_string())
            ),
        );
        for string in scene.strings.borrow().iter() {
            line(
                out,
                &format!(" string {} {}", string.id.get() as i32, string.text()),
            );
        }
        for actor in scene.actors.borrow().iter() {
            let npc = actor
                .npc
                .borrow()
                .as_ref()
                .map_or(0, |npc| npc.npc_character_base().nickname.get().id);
            line(
                out,
                &format!(
                    " actor {} npc {:08x} {} {}",
                    actor.fixture(),
                    npc,
                    actor.placement.get(),
                    actor.posture.borrow()
                ),
            );
        }
        for id in [
            SceneStringId::Greet,
            SceneStringId::Walkup,
            SceneStringId::Action,
            SceneStringId::Offer,
            SceneStringId::Decision,
            SceneStringId::Accept,
            SceneStringId::Decline,
        ] {
            line(
                out,
                &format!(
                    " get {} {}",
                    id as i32,
                    scene.get_string(id).as_deref().unwrap_or("<null>")
                ),
            );
        }
    }
}

fn story(out: &mut String) {
    line(out, "[h3_story]");
    for name in STORY_NAMES {
        let mut state = StoryState(99);
        let found = StoryStates::find(name, &mut state);
        line(out, &format!("find '{}' {} {}", name, b(found), state.0));
    }
}

fn ini_text(text: &str) -> IniReader {
    let mut ini = IniReader::new();
    ini.open_text(&liberty_platform::latin1_bytes(text));
    ini
}

fn save_text(save: impl FnOnce(&mut String)) -> String {
    let mut text = String::new();
    save(&mut text);
    text.replace("\r\n", "|")
}

fn gate_state(out: &mut String, label: &str) {
    let one = VectorSet::new();
    GateLocks::get_locked_gates(ClientId::new(1), &one);
    let two = VectorSet::new();
    GateLocks::get_locked_gates(ClientId::new(2), &two);
    line(
        out,
        &format!(
            "{} gates1 [{}] gates2 [{}]",
            label,
            join(one.base.borrow().iter(), |gate| gate.value.to_string()),
            join(two.base.borrow().iter(), |gate| gate.value.to_string())
        ),
    );
    for gate in [0u32, 5, 123, 456, 789, 999, 4294967295] {
        line(
            out,
            &format!(
                "{} {} locked1 {} locked2 {} denied {}",
                label,
                gate,
                b(GateLocks::is_gate_locked(
                    ClientId::new(1),
                    ObjectId::new(gate)
                )),
                b(GateLocks::is_gate_locked(
                    ClientId::new(2),
                    ObjectId::new(gate)
                )),
                b(GateLocks::is_dock_denied(ObjectId::new(gate)))
            ),
        );
    }
    line(
        out,
        &format!("{} save {}", label, save_text(GateLocks::save)),
    );
}

fn gates(out: &mut String) {
    line(out, "[h3_gates]");
    gate_state(out, "empty");
    let mut ini = ini_text(
        "[locked_gates]\r\nlocked_gate = 123\r\nnpc_locked_gate = 456\r\nlocked_gate = 789\r\nnpc_locked_gate = 456\r\nnpc_locked_gate = 999\r\n[other]\r\nlocked_gate = 5\r\n[Locked_Gates]\r\nlocked_gate = -1\r\nlocked_gate = 123\r\nbogus = 1\r\n",
    );
    GateLocks::load(&mut ini);
    gate_state(out, "loaded");
    GateLocks::lock_gate(ClientId::new(2), ObjectId::new(5));
    GateLocks::lock_gate(ClientId::new(1), ObjectId::new(5));
    GateLocks::lock_gate(ClientId::new(2), ObjectId::new(123));
    gate_state(out, "locked");
    GateLocks::unlock_gate_for_npcs(ObjectId::new(456));
    GateLocks::unlock_gate_for_npcs(ObjectId::new(1));
    GateLocks::unlock_gate(ClientId::new(2), ObjectId::new(5));
    gate_state(out, "unlock5");
    GateLocks::unlock_gate(ClientId::new(1), ObjectId::none());
    gate_state(out, "unlockall1");
    GateLocks::lock_gate(ClientId::new(2), ObjectId::new(77));
    GateLocks::unlock_gate(ClientId::all(), ObjectId::new(77));
    GateLocks::unlock_gate(ClientId::all(), ObjectId::new(5));
    gate_state(out, "unlockclients");
    GateLocks::unlock_gate(ClientId::new(2), ObjectId::none());
    GateLocks::unlock_gate_for_npcs(ObjectId::new(999));
    gate_state(out, "cleared");
}

fn stats(out: &mut String) {
    line(out, "[h3_stats]");
    let stats = ContentPlayerStats::new();
    line(
        out,
        &format!("empty {}", save_text(|text| stats.save(text))),
    );
    let mut ini = ini_text(
        "[mPlayer]\r\nship_type_killed = 100, 3\r\nship_type_killed = 50, 7\r\nship_type_killed = 100, 9\r\nship_type_killed = -5, 2\r\nrm_completed = 2, 4\r\nrm_completed = 7, 1\r\nrm_completed = 2, 8\r\nrm_completed = 300, 2\r\ntotal_time_played = 1234.5678\r\nsys_visited = 11\r\nsys_visited = 11\r\nsys_visited = -3\r\nbase_visited = 22\r\nholes_visited = 33\r\nholes_visited = 34\r\nholes_visited = 33\r\nunknown = 1\r\n",
    );
    while ini.read_header() {
        while ini.read_value() {
            stats.read_value(&mut ini);
        }
    }
    line(out, &format!("read {}", save_text(|text| stats.save(text))));
    let mut freeport = SystemId::none();
    GameApi::get_system_id(&mut freeport, Some("FP7_system"));
    let mut liberty = SystemId::none();
    GameApi::get_system_id(&mut liberty, Some("Li01"));
    stats.visit_system(freeport);
    stats.visit_system(liberty);
    stats.visit_system(liberty);
    stats.visit_base(BaseId::new(22));
    stats.visit_base(BaseId::new(23));
    stats.visit_hole(ObjectId::new(35));
    line(
        out,
        &format!(
            "visited {:08x} {:08x} {}",
            freeport.value,
            liberty.value,
            save_text(|text| stats.save(text))
        ),
    );
    for point in ContentPlayerStats::census_toughness_scale() {
        line(out, &format!("tough {} {}", point.worth, point.rank));
    }
}

fn fixed_six(out: &mut String) {
    line(out, "[h3_f6]");
    let stats = ContentPlayerStats::new();
    for bits in TIME_BITS {
        stats.total_time_played.set(f32::from_bits(bits));
        line(
            out,
            &format!("{:08x} {}", bits, save_text(|text| stats.save(text))),
        );
    }
}

fn money(out: &mut String) {
    line(out, "[h3_money]");
    for worth in [0u32, 500, 9999, 10000, 1000000, 4000000000] {
        for start in [0.0f32, 1000.5, 3.0e9] {
            for rank in [0u32, 3, 40] {
                for player_rank in [0i32, 1, 5, 39, 41] {
                    let mut next_worth = start;
                    let needed = ContentPlayerStats::get_money_needed(
                        worth,
                        &mut next_worth,
                        rank,
                        player_rank,
                    );
                    line(
                        out,
                        &format!(
                            "{} {} {} {} -> {} {}",
                            worth,
                            f(start),
                            rank,
                            player_rank,
                            needed,
                            f(next_worth)
                        ),
                    );
                }
            }
        }
    }
}

fn placements(out: &mut String) {
    line(out, "[h3_placements]");
    ensure_server();
    for info in all_bases() {
        for name in ROOM_NAMES {
            let room = Gameflow::find_location(info.base_2, Some(name));
            let mut placements = Vec::new();
            BaseSupport::get_npc_placements(room, &mut placements);
            let count = Gameflow::get_character_placement_count(room);
            line(
                out,
                &format!(
                    "{:08x} {} {:08x} count {} npc [{}]",
                    info.base_2.value,
                    name,
                    room.value,
                    count,
                    join(placements.iter(), |placement| placement.to_string())
                ),
            );
        }
    }
}

fn time(out: &mut String) {
    line(out, "[h3_time]");
    let values = [
        -1.0f64,
        0.0,
        -0.0,
        1.5,
        100.25,
        -3.75,
        1e300,
        -1e300,
        f64::NAN,
        f64::INFINITY,
        0.1,
        0.30000000000000004,
    ];
    for first in values {
        for second in values {
            line(
                out,
                &format!(
                    "{} {} {}",
                    d(first),
                    d(second),
                    d(GameSupport::get_time_difference(first, second))
                ),
            );
        }
    }
}

struct TestHandler {
    this: Weak<TestHandler>,
    name: &'static str,
    log: Rc<RefCell<String>>,
    state: Rc<MessageHandlerState>,
}

impl IMessageHandler for TestHandler {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        self.state.clone()
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        let mut log = self.log.borrow_mut();
        let Some(message) = message else {
            log.push_str(&format!(" {} null\n", self.name));
            return;
        };
        let any = message.clone() as Rc<dyn Any>;
        let name = if any.is::<TimeoutStateMessage>() {
            "TimeoutStateMessage"
        } else if any.is::<TimerExpiredStateProbe>() {
            "TimerExpiredStateProbe"
        } else {
            "other"
        };
        let _ = writeln!(
            log,
            " {} got {} time {} sender {} receiver {} state {}",
            self.name,
            name,
            f(message.delivery_time()),
            message.sender(),
            message.receiver(),
            message.delivery_state()
        );
    }
    fn get_id(&self) -> u32 {
        let handler: Rc<dyn IMessageHandler> = self.this.upgrade().expect("handler");
        <dyn IMessageHandler>::get_id_self(&handler)
    }
}

struct TimerExpiredStateProbe {
    this: Weak<TimerExpiredStateProbe>,
    base: StateMachineMessageBase,
}

impl TimerExpiredStateProbe {
    fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineMessageBase::new(),
        })
    }
}

impl StateMachineMessage for TimerExpiredStateProbe {
    fn state_machine_message_base(&self) -> &StateMachineMessageBase {
        &self.base
    }
    fn state_machine_message_rc(&self) -> Rc<dyn StateMachineMessage> {
        self.this.upgrade().expect("message")
    }
    fn memberwise_clone(&self) -> Rc<dyn StateMachineMessage> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: self.base.clone(),
        })
    }
}

fn router(out: &mut String) {
    line(out, "[h3_router]");
    ensure_server();
    let router = TimerMessageRouter::new();
    let module = ContentModule::current();
    module.game_time.set(100.25);
    let log = Rc::new(RefCell::new(String::new()));
    let as_router: Rc<dyn MessageRouter> = router.clone();
    let first: Rc<dyn IMessageHandler> = Rc::new_cyclic(|this| TestHandler {
        this: this.clone(),
        name: "first",
        log: log.clone(),
        state: MessageHandlerState::new(&as_router),
    });
    <dyn IMessageHandler>::construct(&first);
    let second: Rc<dyn IMessageHandler> = Rc::new_cyclic(|this| TestHandler {
        this: this.clone(),
        name: "second",
        log: log.clone(),
        state: MessageHandlerState::new(&as_router),
    });
    <dyn IMessageHandler>::construct(&second);
    line(
        out,
        &format!(
            "ids {} {} timer {}",
            first.get_id(),
            second.get_id(),
            router.timer_id
        ),
    );
    router.send_message(
        &(TimeoutStateMessage::new() as Rc<dyn StateMachineMessage>),
        0.0,
        first.get_id(),
        second.get_id(),
        3,
    );
    router.send_message(
        &(TimerExpiredStateProbe::new() as Rc<dyn StateMachineMessage>),
        -1.0,
        second.get_id(),
        first.get_id(),
        -1,
    );
    router.send_message(
        &(TimeoutStateMessage::new() as Rc<dyn StateMachineMessage>),
        0.0,
        77,
        first.get_id(),
        0,
    );
    let delays = [5.0f32, 1.0, 3.0, 1.0, 0.5, 5.0, 0.001, 1.0e-9];
    for (index, delay) in delays.iter().enumerate() {
        let message: Rc<dyn StateMachineMessage> = if index % 2 == 0 {
            TimeoutStateMessage::new()
        } else {
            TimerExpiredStateProbe::new()
        };
        router.send_message(
            &message,
            *delay,
            if index % 3 == 0 {
                second.get_id()
            } else {
                first.get_id()
            },
            index as u32,
            index as i32,
        );
    }
    let wrong = TimerExpiredMessage::new();
    wrong.id.set(router.timer_id + 1);
    router.timer_expired(&wrong);
    out.push_str(&log.borrow());
    log.borrow_mut().clear();
    line(out, "wrong id done");
    <dyn IMessageHandler>::destruct(&second);
    for _ in 0..delays.len() {
        let expired = TimerExpiredMessage::new();
        expired.id.set(router.timer_id);
        router.timer_expired(&expired);
    }
    out.push_str(&log.borrow());
    line(
        out,
        &format!(
            "left {} found {} {} {}",
            router.messages.count(),
            b(router.find_handler(1).is_some()),
            b(router.find_handler(2).is_some()),
            b(router.find_handler(3).is_some())
        ),
    );
    <dyn IMessageHandler>::destruct(&first);
    router.delete();
    line(
        out,
        &format!(
            "router cleared {}",
            b(module.message_router.borrow().is_none())
        ),
    );
    module.game_time.set(0.0);
}
