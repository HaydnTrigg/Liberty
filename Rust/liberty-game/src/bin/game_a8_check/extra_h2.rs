use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::Costume;
use liberty_game::common::GoodId;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::RoomId;
use liberty_game::common::SystemId;
use liberty_game::content::ArrivalMethod;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::ControlledObjectAttacker;
use liberty_game::content::ControlledObjectComm;
use liberty_game::content::CountedReference;
use liberty_game::content::CountedSet;
use liberty_game::content::Difficulty;
use liberty_game::content::DirectiveList;
use liberty_game::content::Formation;
use liberty_game::content::FormationShip;
use liberty_game::content::GoodCount;
use liberty_game::content::GuideBehavior;
use liberty_game::content::GuideWaypoint;
use liberty_game::content::LabelObjects;
use liberty_game::content::MissionAmbientScene;
use liberty_game::content::MissionFormation;
use liberty_game::content::MissionInvulnerable;
use liberty_game::content::MissionLoot;
use liberty_game::content::MissionLootBase;
use liberty_game::content::MissionReputationChangeRequest;
use liberty_game::content::MissionRtc;
use liberty_game::content::MissionShip;
use liberty_game::content::MissionShipBase;
use liberty_game::content::MissionSolar;
use liberty_game::content::MissionSolarBase;
use liberty_game::content::MissionStoredEncounter;
use liberty_game::content::MissionVibe;
use liberty_game::content::NameLimits;
use liberty_game::content::NpcMission;
use liberty_game::content::NpcObjectInfo;
use liberty_game::content::NpcShipArchetype;
use liberty_game::content::NpcShipInfo;
use liberty_game::content::PathDirection;
use liberty_game::content::ScanCargo;
use liberty_game::content::SolarFormation;
use liberty_game::content::SolarKind;
use liberty_game::content::SpaceNpc;
use liberty_game::content::SystemPatrolPath;
use liberty_game::content::VectorSet;
use liberty_game::content::VectorSets;
use liberty_game::content::WeightedList;
use liberty_game::content::directives::*;
use liberty_game::content::meta_behaviors::*;
use liberty_game::server::ShipAiDirectivePriority;
use liberty_game::server::ShipAiFollowDirective;
use liberty_game::server::ShipAiGotoDirective;
use liberty_game::server::ShipAiGuideDirective;
use liberty_game::server::ShipAiSetZoneBehaviorParameters;
use std::any::Any;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

macro_rules! line {
    ($out:expr, $($arg:tt)*) => {{
        let _ = write!($out, $($arg)*);
        $out.push('\n');
    }};
}

fn f(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn v(value: Vector) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

fn m(value: Matrix3) -> String {
    format!(
        "{} {} {} {} {} {} {} {} {}",
        f(value.m00),
        f(value.m01),
        f(value.m02),
        f(value.m10),
        f(value.m11),
        f(value.m12),
        f(value.m20),
        f(value.m21),
        f(value.m22)
    )
}

fn b(value: bool) -> &'static str {
    if value { "1" } else { "0" }
}

fn cs_bool(value: bool) -> &'static str {
    if value { "True" } else { "False" }
}

fn o(value: ObjectId) -> String {
    format!("{:08x}", value.value)
}

fn join<T: std::fmt::Display>(values: impl IntoIterator<Item = T>) -> String {
    values
        .into_iter()
        .map(|value| value.to_string())
        .collect::<Vec<_>>()
        .join(" ")
}

const DIRECTIVE_TEXT: &str = "[ObjList]
nickname = h2_list
Avoidance = true
Avoidance = FALSE
BreakFormation = x
CancelObjective = x
Delay = 12.5
Idle = x
Dock = Li01_01_Base, li01_ring_2, pace_obj, 100, 200
Dock = Li01_01_Base, NONE
Dock = Li01_01_Base
InstantTradelane = ring_a, ring_b
InstantTradelane = ring_a
Follow = target_ship, 500, 1, 2, 3, 900
Follow = target_ship, -1
GotoShip = goto_cruise, target_ship, 300.5, true, 80, pace_ship, 10, 20, 0.5, 1003
GotoShip = goto_no_cruise, target_ship, 300, false
GotoSpline = goto, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 100, true, 50, pace, 1, 2, 3, 4
GotoSpline = goto_no_cruise, 1.5, 2.5, 3.5, 4, 5, 6, 7, 8, 9, 10, 11, 12, 100, false
GotoVec = goto_cruise, 100, 200, 300, 250, true, 60, pace_ship, 11, 22, 0.25, 1004
GotoVec = goto, -100, -200, -300, 250, false
Face = OBJECT, target_ship, true
Face = OBJECT, target_ship
Face = POINT, 1.25, 2.5, 3.75, false
Face = OTHER, 1, 2, 3
Launch = Li01_01_Base, 2, moor_large
Launch = Li01_01_Base, 1, nothing
MakeNewFormation = diamond_formation, a, ADD_FOLLOWERS, b, c
MakeNewFormation = no_such_formation, a, b
FollowPlayer = y_formation, a, b, c, d, e, f, g, h
FollowPlayer = no_such_formation, a
SetPriority = NORMAL
SetPriority = ALWAYS_EXECUTE
SetPriority = other
SetLifeTime = 300
StayInRange = 1.5, 2, 3, 4, 5, 6, false
StayInRange = 1, 2, 3, 400, true
StayInRange = some_object, 500
StayOutOfRange = 10, 20, 30, 40
StayOutOfRange = some_object, 700, false
Trail = trail_ship, 300
WaitForPlayerManeuver = dock
Guide = guide_object, 1, 2, 3, goto_cruise, 4, 5, 6, 7, true, 80, 9, 10, true, 0, 11.5, 12.5, 13.5, 14.5, 1005
Guide = guide_object, 1, 2, 3, goto, 4, 5, 6, 7, false, 80, 9, 10
GuideShip = guided, 1, 2, 3, goto_no_cruise, object, 6, true, 8, 9, 10, false, 0, 11.5, 12.5, 13.5, 14.5, 1006
GuideShip = guided, 1, 2, 3, goto, object, 6, false, 8, 9, 10
Unknown = 1, 2";

const BEHAVIOR_TEXT: &str = "[MetaBehavior]
nickname = h2_behaviors
system = li01
MB_GOTOGUIDE = target_a, 1.5, 2.5, 3.5, 100, 200, 300, 450, false, NORMAL
MB_GOTOGUIDE = target_b, 1, 2, 3, 4, 5, 6, 7, true, ALWAYS_EXECUTE
MB_GOTOGUIDE = target_c, 1, 2, 3, 4, 5, 6, 7
MB_GOTOGUIDE = target_d, 1, 2, 3, 4, 5, 6, 7, true, other
mb_dockguide = dock_target, 10.5, 20, 30, Li01_01_Base, 250.5
MB_OTHER = x";

const ARCHETYPE_TEXT: &str = "[NPCShipArch]
nickname = h2_level_a
level = d12
[NPCShipArch]
nickname = h2_level_b
level = abc
[NPCShipArch]
nickname = h2_level_c
level = d99999999999
[NPCShipArch]
nickname = h2_level_d
level = 7x8
[NPCShipArch]
nickname = h2_level_e
level = 2147483647
[NPCShipArch]
nickname = h2_level_f
level = d2147483648
[NPCShipArch]
nickname = h2_level_g
level = \u{663}4";

const SOLAR_TEXT: &str = "[SolarFormation]
nickname = h2_solar_a
type = defensive_outpost_formation
pos = MANDATORY, killable_neutral, 1.5, 2.5, 3.5, 1, 0.5, 0.25, 0.125
pos = optional, background_solar, 10, 20, 30
pos = optional, unknown_kind, 10, 20, 30, 0, 0, 0, 0
[Other]
nickname = h2_skip
[SolarFormation]
nickname = h2_solar_b
type = unknown_type
pos = mandatory, defensive_solar, 1, 2, 3, 0.7071, 0, 0.7071, 0";

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    if wanted("h2_misc") {
        misc(out);
    }
    if wanted("h2_formation") {
        formations(out);
    }
    if wanted("h2_solar") {
        solar(out);
    }
    if wanted("h2_missions") {
        missions(out);
    }
    if wanted("h2_directives") {
        directives(out);
    }
    if wanted("h2_behaviors") {
        behaviors(out);
    }
    if wanted("h2_npcinfo") {
        npc_info(out);
    }
    if wanted("h2_path") {
        paths(out);
    }
    if wanted("h2_records") {
        records(out);
    }
    if wanted("h2_create") {
        create(out);
    }
}

fn text(text: &str) -> IniReader {
    let mut ini = IniReader::new();
    ini.open_text(text.as_bytes());
    ini
}

fn misc(out: &mut String) {
    out.push_str("[h2_misc]\n");
    let texts = [
        "",
        "abc",
        "abcdefghij",
        "héllo wörld",
        "日本語のテキスト",
        "a😀b😀c😀",
        "😀😀😀😀",
        "x😀",
    ];
    for text in texts {
        for limit in [0, 1, 2, 3, 4, 5, 8, 47] {
            line!(
                out,
                "cut {} [{}]",
                limit,
                NameLimits::cut(Some(text), limit).unwrap_or_default()
            );
        }
    }
    line!(
        out,
        "cut null {}",
        cs_bool(NameLimits::cut(None, 3).is_none())
    );

    for value in [
        -5.0f32,
        -0.0,
        0.0,
        50.5,
        100.0,
        100.5,
        f32::from_bits(0xffc00000),
        f32::INFINITY,
        f32::NEG_INFINITY,
    ] {
        line!(out, "clamp {} {}", f(value), f(Difficulty::clamp(value)));
    }

    for name in [
        "trade",
        "patrol_path",
        "nothing",
        "wander",
        "goto_guide",
        "dock_guide",
        "patrol_guide",
        "",
        "Trade",
        "other",
    ] {
        line!(
            out,
            "type [{}] {}",
            name,
            MetaBehaviorBase::get_type_by_name(name) as i32
        );
    }

    let counted: Rc<CountedSet<u32>> = CountedSet::new();
    for key in [5u32, 3, 5, 7, 3, 5, 9] {
        counted.r#use(&key);
        line!(
            out,
            "use {} count {} contains {}",
            key,
            counted.count(),
            b(counted.contains(&key))
        );
    }
    for key in [5u32, 3, 3, 3, 11, 5, 5, 7, 9] {
        let left = counted.release(&key);
        line!(
            out,
            "release {} {} count {} contains {}",
            key,
            left,
            counted.count(),
            b(counted.contains(&key))
        );
    }

    let first: Rc<VectorSet<u32>> = VectorSet::new();
    let second: Rc<VectorSet<u32>> = VectorSet::new();
    for value in [4u32, 1, 4, 9, 2, 1, 7] {
        first.add_unique(&value);
    }
    second.add_unique_values(&[7, 2, 2, 8, 4]);
    line!(out, "first {}", join(first.base.borrow().iter()));
    line!(out, "second {}", join(second.base.borrow().iter()));
    line!(
        out,
        "intersection {}",
        join(
            VectorSets::intersection(&first, &second)
                .base
                .borrow()
                .iter()
        )
    );
    line!(
        out,
        "intersection2 {}",
        join(
            VectorSets::intersection(&second, &first)
                .base
                .borrow()
                .iter()
        )
    );

    let cargo: Rc<VectorSet<Rc<ScanCargo>>> = VectorSet::new();
    for (archetype, level) in [(1u32, 1), (2, 1), (1, 1), (1, 2), (2, 1)] {
        let entry = ScanCargo::new();
        entry.archetype.set(ArchetypeId::new(archetype));
        entry.level.set(level);
        cargo.add_unique(&entry);
    }
    line!(
        out,
        "cargo {}",
        join(cargo.base.borrow().iter().map(|entry| format!(
            "{}/{}",
            entry.archetype.get().value,
            entry.level.get()
        )))
    );

    let labels = LabelObjects::new();
    labels.add(1, ObjectId::new(10));
    labels.add(1, ObjectId::new(11));
    labels.add(2, ObjectId::new(10));
    labels.add(1, ObjectId::new(10));
    labels.add(3, ObjectId::new(12));
    dump_labels(out, &labels);
    labels.remove(ObjectId::new(10));
    dump_labels(out, &labels);
    labels.remove(ObjectId::new(12));
    dump_labels(out, &labels);

    GameRandom::seed(31);
    let weighted: Rc<WeightedList<u32>> = WeightedList::new();
    line!(out, "pick empty {}", weighted.pick());
    weighted.base.borrow_mut().push((1, 0.0));
    line!(out, "pick zero {}", weighted.pick());
    weighted.base.borrow_mut().push((2, 1.5));
    weighted.base.borrow_mut().push((3, 0.25));
    weighted.base.borrow_mut().push((4, 3.0));
    weighted.base.borrow_mut().push((5, 0.0));
    for _ in 0..40 {
        line!(out, "pick {}", weighted.pick());
    }
    line!(out, "next {}", GameRandom::next(1000000));

    let mut ini = text(ARCHETYPE_TEXT);
    let archetypes: RefCell<BTreeMap<u32, Rc<NpcShipArchetype>>> = RefCell::new(BTreeMap::new());
    NpcShipArchetype::load_all(&mut ini, &archetypes);
    let archetypes = archetypes.into_inner();
    for archetype in archetypes.values() {
        line!(
            out,
            "level {:08x} {}",
            archetype.nickname.get().get_id(),
            archetype.level.get()
        );
    }
    let any = archetypes.values().next().cloned().unwrap();
    let found = NpcShipArchetype::find(any.nickname.get().get_id(), &archetypes);
    line!(
        out,
        "find {} {}",
        cs_bool(found.is_some_and(|found| Rc::ptr_eq(&found, &any))),
        cs_bool(NpcShipArchetype::find(1, &archetypes).is_none())
    );

    let all = ContentModule::current()
        .npc_ship_archetypes
        .borrow()
        .clone();
    for archetype in all.values().take(50) {
        let found = NpcShipArchetype::find_by_ship(archetype.ship_archetype.get(), &all);
        line!(
            out,
            "by_ship {:08x} {}",
            archetype.ship_archetype.get().value,
            found.map_or("none".to_string(), |found| format!(
                "{:08x}",
                found.nickname.get().get_id()
            ))
        );
    }
}

fn dump_labels(out: &mut String, labels: &Rc<LabelObjects>) {
    for label in 0..4u32 {
        let mut objects = Vec::new();
        let mut node = labels.first(label);
        while let Some(current) = node {
            objects.push(o(current.value()));
            node = current.next();
        }
        line!(
            out,
            "label {} {} [{}]",
            label,
            labels.count(label),
            objects.join(" ")
        );
    }
}

fn formations(out: &mut String) {
    out.push_str("[h2_formation]\n");
    for (id, formation) in Formation::census() {
        let count = formation.positions.borrow().len() as u32;
        line!(out, "formation {:08x} {}", id, count);
        for index in 0..=count {
            let mut position = Vector::new(9.0, 9.0, 9.0);
            let mut orientation = Matrix3::identity();
            formation.get_placement(index, &mut position, &mut orientation);
            line!(
                out,
                "  {} {} {} {} {}",
                index,
                b(formation.is_player_position(index)),
                v(formation.get_position(index)),
                v(position),
                m(orientation)
            );
        }
    }
}

fn solar(out: &mut String) {
    out.push_str("[h2_solar]\n");
    let mut ini = IniReader::new();
    ContentData::open_ini(Some("RandomMissions\\SolarFormations.ini"), &mut ini);
    SolarFormation::read_all(&mut ini);
    ini.close();
    let mut extra = text(SOLAR_TEXT);
    SolarFormation::read_all(&mut extra);
    for (id, formation) in SolarFormation::get_all() {
        line!(
            out,
            "solar {:08x} {:08x} {} {}",
            id,
            formation.nickname.get().get_id(),
            formation.r#type.get() as i32,
            formation.get_count()
        );
        for index in 0..=formation.get_count() as u32 {
            match formation.get_entry(index) {
                None => line!(out, "  {} none", index),
                Some(entry) => line!(
                    out,
                    "  {} {} {} {} {}",
                    index,
                    b(entry.required),
                    entry.kind as i32,
                    v(entry.transform.translation),
                    m(entry.transform.orientation)
                ),
            }
        }
        let optional: Rc<VectorSet<SolarKind>> = VectorSet::new();
        let required: Rc<VectorSet<SolarKind>> = VectorSet::new();
        formation.get_optional_kinds(&optional);
        formation.get_required_kinds(&required);
        line!(
            out,
            "  kinds [{}] [{}]",
            join(optional.base.borrow().iter().map(|kind| *kind as i32)),
            join(required.base.borrow().iter().map(|kind| *kind as i32))
        );
    }
}

const MISSION_FILES: [&str; 14] = [
    "M01A\\m01a.ini",
    "M01B\\m01b.ini",
    "M02\\m02.ini",
    "M03\\m03.ini",
    "M04\\m04.ini",
    "M05\\m05.ini",
    "M06\\m06.ini",
    "M07\\m07.ini",
    "M08\\m08.ini",
    "M09\\m09.ini",
    "M10\\m10.ini",
    "M11\\m11.ini",
    "M12\\m12.ini",
    "M13\\m13.ini",
];

fn missions(out: &mut String) {
    out.push_str("[h2_missions]\n");
    for file in MISSION_FILES {
        let mut ini = IniReader::new();
        let opened = ContentData::open_ini(Some(&format!("missions\\{file}")), &mut ini);
        line!(out, "file {} {}", file, b(opened));
        read_sections(out, &mut ini);
        ini.close();
    }
}

fn read_sections(out: &mut String, ini: &mut IniReader) {
    while ini.read_header() {
        if ini.is_header("ObjList") {
            let directives = DirectiveList::new();
            let mut nickname = IdString::new();
            NpcDirectiveBase::read_objective_list(ini, &directives, &mut nickname);
            let list = directives.base.borrow().clone();
            line!(out, "objlist {:08x} {}", nickname.get_id(), list.len());
            for directive in &list {
                dump_directive(out, directive);
            }
            let copy = DirectiveList::duplicate(&directives);
            let copy_list = copy.base.borrow().clone();
            line!(
                out,
                "  copy {} {}",
                copy_list.len(),
                b(copy_list.is_empty() || Rc::ptr_eq(&copy_list[0], &list[0]))
            );
        } else if ini.is_header("MetaBehavior") {
            let mut definitions: Vec<Rc<dyn MetaBehaviorDefinition>> = Vec::new();
            let mut nickname = IdString::new();
            MetaBehaviorBase::read_definitions(ini, &mut definitions, &mut nickname);
            line!(
                out,
                "behaviors {:08x} {}",
                nickname.get_id(),
                definitions.len()
            );
            for definition in &definitions {
                dump_definition(out, definition);
            }
        } else if ini.is_header("NPC") {
            let npc = SpaceNpc::new();
            let mut nickname = IdString::new();
            SpaceNpc::read(&mut nickname, &npc, ini);
            let costume = npc.costume.borrow().clone();
            line!(
                out,
                "npc {:08x} {:08x} {} {:08x} {:08x} costume {:08x} {:08x} {:08x} {:08x} [{}]",
                nickname.get_id(),
                npc.affiliation.get().value,
                npc.individual_name.get().0,
                npc.npc_ship_archetype.get().get_id(),
                npc.voice.get(),
                costume.head,
                costume.body,
                costume.left_hand,
                costume.right_hand,
                join(
                    costume
                        .accessories()
                        .iter()
                        .map(|accessory| format!("{accessory:08x}"))
                )
            );
            let copy = SpaceNpc::new();
            copy.copy_from(&npc);
            line!(
                out,
                "  copy {:08x} {} {:08x} {:08x} {}",
                copy.affiliation.get().value,
                copy.individual_name.get().0,
                copy.npc_ship_archetype.get().get_id(),
                copy.voice.get(),
                b(Costume::is_equal(
                    &copy.costume.borrow(),
                    &npc.costume.borrow()
                ))
            );
        }
    }
}

const DIRECTIVE_TYPES: [NpcDirectiveType; 24] = [
    NpcDirectiveType::Avoidance,
    NpcDirectiveType::Delay,
    NpcDirectiveType::Idle,
    NpcDirectiveType::GotoShip,
    NpcDirectiveType::GotoSpline,
    NpcDirectiveType::GotoPosition,
    NpcDirectiveType::Trail,
    NpcDirectiveType::Follow,
    NpcDirectiveType::Guide,
    NpcDirectiveType::GuideShip,
    NpcDirectiveType::Face,
    NpcDirectiveType::SetLifeTime,
    NpcDirectiveType::SetPriority,
    NpcDirectiveType::StayInRange,
    NpcDirectiveType::StayOutOfRange,
    NpcDirectiveType::MakeNewFormation,
    NpcDirectiveType::FollowPlayer,
    NpcDirectiveType::BreakFormation,
    NpcDirectiveType::CancelObjective,
    NpcDirectiveType::Dock,
    NpcDirectiveType::InstantTradelane,
    NpcDirectiveType::Launch,
    NpcDirectiveType::WaitForPlayerManeuver,
    NpcDirectiveType::TractorBeam,
];

fn directives(out: &mut String) {
    out.push_str("[h2_directives]\n");
    read_sections(out, &mut text(DIRECTIVE_TEXT));
    for r#type in DIRECTIVE_TYPES {
        let directive = NpcDirectiveBase::create(r#type);
        line!(out, "create {}", r#type as i32);
        if let Some(directive) = directive {
            dump_directive(out, &directive);
        }
    }
    let delay: Rc<dyn NpcDirective> = NpcDirectiveBase::create_with_priority(
        NpcDirectiveType::Delay,
        ShipAiDirectivePriority::MayFight,
    );
    dump_directive(out, &delay);
    let dock = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_dock_directive_directive_priority(NpcDirectiveType::Dock, ShipAiDirectivePriority::MayFight);
    dock.set_target(ObjectId::new(77), ObjectId::new(88));
    dump_directive(out, &(dock as Rc<dyn NpcDirective>));
    let go = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoShip, ShipAiDirectivePriority::MayFight);
    go.set_target(ObjectId::new(5), 123.5, 0.5);
    dump_directive(out, &(go as Rc<dyn NpcDirective>));
    let go = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoPosition, ShipAiDirectivePriority::HoldFire);
    go.set_target_vector_f32_f32_object_id_bool_bool(
        Vector::new(1.5, 2.5, 3.5),
        50.0,
        -1.0,
        ObjectId::new(9),
        true,
        false,
    );
    dump_directive(out, &(go as Rc<dyn NpcDirective>));
    let go = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoSpline, ShipAiDirectivePriority::HoldFire);
    go.set_target_vector_f32_f32_object_id_bool_bool(
        Vector::new(1.5, 2.5, 3.5),
        50.0,
        -1.0,
        ObjectId::none(),
        false,
        true,
    );
    dump_directive(out, &(go as Rc<dyn NpcDirective>));

    let kind = ShipAiGotoDirective::new();
    for name in ["goto_no_cruise", "GOTO_CRUISE", "goto"] {
        NpcDirectiveBase::read_goto_kind(name, &kind);
        line!(
            out,
            "kind {} {} {}",
            name,
            b(kind.no_cruise.get()),
            b(kind.force_cruise.get())
        );
    }
}

fn behaviors(out: &mut String) {
    out.push_str("[h2_behaviors]\n");
    read_sections(out, &mut text(BEHAVIOR_TEXT));
    let parameters = MetaBehaviorParameters::new_type_owner(MetaBehaviorType::Wander, None);
    let route = &parameters.route;
    line!(
        out,
        "parameters {} {} {} {} {} {}",
        parameters.base.r#type.get() as i32,
        b(parameters.base.owner.borrow().is_none()),
        route.r#type.get().0,
        route.patrol.path_start.get(),
        route.patrol.path_end.get(),
        route.patrol.path_direction.get().0
    );
    let other = MetaBehaviorRoute::new();
    other.r#type.set(ArrivalMethod::TradeLane);
    other.ring.set(ObjectId::new(3));
    other.next_ring.set(ObjectId::new(4));
    other.home.set(ObjectId::new(5));
    other.patrol.path_start.set(2);
    other.patrol.path_end.set(6);
    other.patrol.path_direction.set(PathDirection::Backward);
    route.copy_from(&other);
    line!(
        out,
        "route {} {} {} {} {} {} {}",
        route.r#type.get().0,
        o(route.ring.get()),
        o(route.next_ring.get()),
        o(route.home.get()),
        route.patrol.path_start.get(),
        route.patrol.path_end.get(),
        route.patrol.path_direction.get().0
    );
}

fn dump_definition(out: &mut String, definition: &Rc<dyn MetaBehaviorDefinition>) {
    let any = definition.clone() as Rc<dyn Any>;
    let name = if any.is::<DockGuideDefinition>() {
        "DockGuideDefinition"
    } else if any.is::<GotoGuideDefinitionBase>() {
        "GotoGuideDefinition"
    } else {
        "MetaBehaviorDefinition"
    };
    line!(
        out,
        "  definition {} {} [{}]",
        name,
        definition.meta_behavior_info_base().r#type.get() as i32,
        definition.line()
    );
    let info: Rc<dyn MetaBehaviorInfo> = definition.clone();
    if let Some(guide) = goto_guide_definition_of(&info) {
        let base = guide.goto_guide_definition_base();
        line!(
            out,
            "    {} {} {} {} {} [{}] {}",
            base.priority.get().0,
            base.waypoints.borrow().len(),
            v(base.offset.get()),
            v(base.destination.get()),
            f(base.radius.get()),
            guide.target(),
            b(base.lead.get())
        );
    }
    if let Ok(dock) = any.downcast::<DockGuideDefinition>() {
        line!(out, "    dock {}", o(dock.dock_target.get()));
    }
}

fn goto_operation(operation: &ShipAiGotoDirective) -> String {
    format!(
        "goto {} {} {} {} [{}] {} {} {} {} {} {} {} {} {} {}",
        operation.base.fire_weapons.get().0,
        operation.goto_type.get() as i32,
        v(operation.position.get()),
        o(operation.target.get()),
        operation
            .spline
            .points
            .borrow()
            .iter()
            .map(|point| v(*point))
            .collect::<Vec<_>>()
            .join(" "),
        f(operation.range.get()),
        f(operation.thrust.get()),
        b(operation.keep_moving.get()),
        b(operation.force_cruise.get()),
        b(operation.no_cruise.get()),
        o(operation.pace_object.get()),
        f(operation.pace_near_distance.get()),
        f(operation.pace_far_distance.get()),
        f(operation.pace_speed_ratio.get()),
        b(operation.no_avoidance.get())
    )
}

fn follow_operation(operation: &ShipAiFollowDirective) -> String {
    format!(
        "follow {} {} {} {} {}",
        operation.base.fire_weapons.get().0,
        o(operation.target.get()),
        f(operation.distance.get()),
        v(operation.offset.get()),
        f(operation.max_range.get())
    )
}

fn zone_parameters(parameters: &ShipAiSetZoneBehaviorParameters) -> String {
    format!(
        "zone {} {} {} {} {} {} {} {}",
        parameters.base.fire_weapons.get().0,
        parameters.zone_type.get() as i32,
        parameters.mode.get() as i32,
        v(parameters.position.get()),
        o(parameters.object.get()),
        v(parameters.corner.get()),
        v(parameters.opposite_corner.get()),
        f(parameters.radius.get())
    )
}

fn guide_operation(operation: &ShipAiGuideDirective) -> String {
    format!(
        "guide {} {} {} {} {} {} {} {} {}",
        operation.base.fire_weapons.get().0,
        b(operation.lead.get()),
        f(operation.period.get()),
        f(operation.max_angle.get()),
        f(operation.max_closing.get()),
        f(operation.min_closing.get()),
        f(operation.range),
        goto_operation(&operation.goto),
        follow_operation(&operation.follow)
    )
}

fn formation_info(formation: &Option<Rc<Formation>>, members: &[String]) -> String {
    format!(
        "{} [{}]",
        formation
            .as_ref()
            .map_or("none".to_string(), |formation| format!(
                "{:08x}",
                formation.id.get().get_id()
            )),
        members.join(" ")
    )
}

fn dump_directive(out: &mut String, directive: &Rc<dyn NpcDirective>) {
    let mut dump = String::new();
    directive.dump(&mut dump);
    let any = directive.clone() as Rc<dyn Any>;
    macro_rules! try_type {
        ($($type:ident => |$d:ident| $body:expr),* $(,)?) => {
            'found: {
                $(if let Some($d) = any.downcast_ref::<$type>() {
                    break 'found (stringify!($type), $body);
                })*
                ("NpcDirective", "none".to_string())
            }
        };
    }
    let (name, fields) = try_type!(
        NpcAvoidanceDirective => |d| format!("flag {} {} {}", d.parameters.base.fire_weapons.get().0, d.parameters.flag.get() as i32, b(d.parameters.value.get())),
        NpcBreakFormationDirective => |_d| "none".to_string(),
        NpcCancelObjectiveDirective => |_d| "none".to_string(),
        NpcDelayDirective => |d| format!("delay {} {}", d.operation.base.fire_weapons.get().0, f(d.operation.time.get())),
        NpcDockDirective => |d| format!(
            "dock {} {} {} {} {} {} {} {} {} [{}]",
            d.operation.base.fire_weapons.get().0,
            o(d.operation.target.get()),
            o(d.operation.direction_ring.get()),
            b(d.operation.use_index.get()),
            d.operation.index.get(),
            o(d.operation.pace_object.get()),
            f(d.operation.pace_near_distance.get()),
            f(d.operation.pace_far_distance.get()),
            f(d.operation.pace_speed_ratio.get()),
            d.pace_name.borrow()
        ),
        NpcFaceDirective => |d| format!("face {} {} {} {} {} [{}]", d.operation.base.fire_weapons.get().0, d.operation.face_type.get() as i32, o(d.operation.target.get()), v(d.operation.position.get()), b(d.operation.engine_kill.get()), d.target_name.borrow()),
        NpcFollowObjectDirective => |d| format!("{} {} [{}]", follow_operation(&d.operation), d.report.get().0, d.target_name.borrow()),
        NpcFollowPlayerDirective => |d| format!("follow_player {}", formation_info(&d.formation.borrow(), &d.members.borrow())),
        NpcGotoPositionDirective => |d| format!("{} {} [{}]", goto_operation(&d.base.operation), d.base.report.get().0, d.pace_name.borrow()),
        NpcGotoShipDirective => |d| format!("{} {} [{}] [{}]", goto_operation(&d.base.operation), d.base.report.get().0, d.target_name.borrow(), d.pace_name.borrow()),
        NpcGotoSplineDirective => |d| format!("{} {} [{}]", goto_operation(&d.base.operation), d.base.report.get().0, d.pace_name.borrow()),
        NpcGuideDirective => |d| format!("{} {} [{}]", guide_operation(&d.operation), d.report.get().0, d.object_name.borrow()),
        NpcGuideShipDirective => |d| format!("{} {} [{}] [{}]", guide_operation(&d.operation), d.report.get().0, d.object_name.borrow(), d.guided_name.borrow()),
        NpcIdleDirective => |d| format!("idle {}", d.operation.base.fire_weapons.get().0),
        NpcInstantTradelaneDirective => |d| format!("lane {} {} {}", d.operation.base.fire_weapons.get().0, o(d.operation.target.get()), o(d.operation.next_ring.get())),
        NpcLaunchDirective => |d| format!("launch {} {} {} {}", d.operation.base.fire_weapons.get().0, o(d.operation.target.get()), d.operation.index.get(), d.operation.terminal.get() as i32),
        NpcMakeNewFormationDirective => |d| format!("make_formation {} {}", formation_info(&d.formation.borrow(), &d.members.borrow()), b(d.add_followers.get())),
        NpcSetLifeTimeDirective => |d| format!("life {}", d.life_time.get()),
        NpcSetPriorityDirective => |d| format!("priority {}", d.priority.get().0),
        NpcStayInRangeDirective => |d| format!("{} [{}]", zone_parameters(&d.parameters), d.target_name.borrow()),
        NpcStayOutOfRangeDirective => |d| format!("{} [{}]", zone_parameters(&d.parameters), d.target_name.borrow()),
        NpcTractorBeamDirective => |d| format!("tractor {} {}", d.operation.base.fire_weapons.get().0, o(d.operation.target.get())),
        NpcTrailDirective => |d| format!("trail {} {} {} [{}]", d.operation.base.fire_weapons.get().0, o(d.operation.target.get()), f(d.operation.distance.get()), d.target_name.borrow()),
        NpcWaitForPlayerManeuverDirective => |d| format!("wait {} [{}] [{}]", d.operation.base.fire_weapons.get().0, d.operation.maneuver.borrow().as_deref().unwrap_or("<null>"), d.maneuver.borrow()),
    );
    line!(
        out,
        "  {} {} [{}] dump [{}]",
        name,
        directive.get_directive_type() as i32,
        directive.source_line(),
        dump.replace('\r', "\\r").replace('\n', "\\n")
    );
    line!(out, "    {}", fields);
}

fn npc_info(out: &mut String) {
    out.push_str("[h2_npcinfo]\n");
    let all = ContentModule::current()
        .npc_ship_archetypes
        .borrow()
        .clone();
    let mut previous: Option<Rc<NpcShipArchetype>> = None;
    for archetype in all.values() {
        let info = NpcShipInfo::new();
        NpcShipInfo::apply_archetype(&info, Some(archetype), None, None);
        dump_info(
            out,
            &format!("{:08x}", archetype.nickname.get().get_id()),
            &info,
        );
        if let Some(previous) = &previous {
            let given = NpcShipInfo::new();
            given.set_nickname("h2_given".to_string());
            NpcShipInfo::apply_archetype(
                &given,
                Some(archetype),
                Some(previous.pilot.get()),
                Some(IdString::new_name(Some("leader_job"))),
            );
            dump_info(out, "  given", &given);
            let copy = NpcShipInfo::duplicate(&given);
            dump_info(out, "  copy", &copy);
        }
        let found =
            NpcShipInfo::set_archetype(&NpcShipInfo::new(), archetype.nickname.get().get_id());
        line!(out, "  set {}", b(found));
        previous = Some(archetype.clone());
    }
    line!(
        out,
        "set_missing {}",
        b(NpcShipInfo::set_archetype(&NpcShipInfo::new(), 12345))
    );
    NpcShipInfo::apply_archetype(&NpcShipInfo::new(), None, None, None);
}

fn dump_info(out: &mut String, name: &str, info: &Rc<NpcShipInfo>) {
    let personality = &info.personality;
    let base = &info.base;
    line!(
        out,
        "info {} [{}] {:08x} {:08x} [{}] {} {:08x} {} {} {} {} {:08x} {} {} {}",
        name,
        info.nickname(),
        info.loadout.get(),
        base.ship_archetype.get().value,
        join(
            base.members
                .base
                .borrow()
                .iter()
                .map(|member| format!("{member:08x}"))
        ),
        info.state_graph.get(),
        info.pilot.get().get_id(),
        info.level.get(),
        f(info.despawn_time.get()),
        f(info.despawn_timer.get()),
        info.dock_index.get(),
        base.formation_position.get(),
        base.leader.get(),
        base.priority.get().0,
        base.base.hit_points.get()
    );
    line!(
        out,
        "  personality {} {} {} {} {} {} {} {} {}",
        personality.gun.fire_style.get() as i32,
        f(personality.gun.gun_fire_interval_time.get()),
        f(personality.gun.gun_range_threshold.get()),
        personality.job.range_threshold.get(),
        f(personality.job.scan_chance.get()),
        f(personality.job.combat_drift_distance.get()),
        personality.job.field_targeting.get() as i32,
        f(personality.evade_dodge.evade_dodge_time.get()),
        f(personality
            .formation
            .force_attack_formation_active_time
            .get())
    );
}

fn paths(out: &mut String) {
    out.push_str("[h2_path]\n");
    for point_count in [2, 3, 4, 6] {
        for r#loop in [false, true] {
            let path = Rc::new(SystemPatrolPath {
                this: Weak::new(),
                objects: VectorSet::new(),
                points: (0..point_count)
                    .map(|point| Vector::new(point as f32 * 100.0, 0.0, 0.0))
                    .collect(),
                zones: BTreeMap::new(),
                r#loop,
                is_trade_route: false,
            });
            let count = path.points.len() as i32;
            line!(out, "path {} {}", count, b(path.r#loop));
            for start in [0, count / 2, count - 1] {
                for end in [0, count - 1] {
                    for direction in [PathDirection::Forward, PathDirection::Backward] {
                        let parameters = MetaBehaviorParameters::new_type_owner(
                            MetaBehaviorType::PatrolPath,
                            None,
                        );
                        *parameters.route.patrol.path.borrow_mut() = Some(path.clone());
                        parameters.route.patrol.path_start.set(start);
                        parameters.route.patrol.path_end.set(end);
                        parameters.route.patrol.path_direction.set(direction);
                        let task = PathTask::new(&parameters);
                        let mut steps = String::new();
                        for _ in 0..count * 2 + 2 {
                            let _ = write!(
                                steps,
                                " {}/{}/{}",
                                task.target_point_index.get(),
                                task.direction.get().0,
                                task.get_points_left()
                            );
                            task.next_point();
                        }
                        task.turn(start);
                        let _ = write!(
                            steps,
                            " turn {}/{}/{}/{}",
                            task.end_point_index.get(),
                            task.direction.get().0,
                            task.state.get() as i32,
                            task.get_status() as i32
                        );
                        for _ in 0..count + 1 {
                            let _ = write!(
                                steps,
                                " {}/{}/{}",
                                task.target_point_index.get(),
                                task.direction.get().0,
                                task.get_points_left()
                            );
                            task.next_point();
                        }
                        let clone = PathTask::duplicate(&task);
                        let _ = write!(
                            steps,
                            " clone {}/{}/{}/{}",
                            clone.target_point_index.get(),
                            clone.end_point_index.get(),
                            clone.direction.get().0,
                            clone.state.get() as i32
                        );
                        line!(out, "  {} {} {}{}", start, end, direction.0, steps);
                    }
                }
            }
        }
    }
}

fn records(out: &mut String) {
    out.push_str("[h2_records]\n");
    let ship = MissionShipBase::new_rc();
    let ship_base = &ship.mission_ship_base();
    ship.set_nickname(
        "a_very_long_nickname_that_is_longer_than_forty_seven_characters_total".to_string(),
    );
    ship_base
        .npc_nickname
        .set(IdString::new_name(Some("npc_x")));
    ship_base.labels.borrow_mut().extend([1u32, 2, 3]);
    ship_base.jumper.set(true);
    ship_base
        .object_list_priority
        .set(ShipAiDirectivePriority::MayFight);
    ship_base.random_name.set(true);
    ship_base
        .initial_objectives
        .set(IdString::new_name(Some("objectives")));
    ship_base
        .initial_meta_behavior
        .set(IdString::new_name(Some("behavior")));
    ship_base.cargo.borrow_mut().push(GoodCount {
        id: GoodId::new(7),
        count: 3,
    });
    ship_base.hit_points.set(50);
    ship_base.radius.set(9.5);
    ship_base
        .objectives
        .base
        .borrow_mut()
        .push(NpcDirectiveBase::require(NpcDirectiveType::Idle));
    let ship_copy = MissionShip::clone(&*ship);
    let copy = ship_copy.mission_ship_base();
    let copy_cargo = copy.cargo.borrow().clone();
    line!(
        out,
        "ship [{}] {:08x} [{}] {} {} {} {} {:08x} {} {} {:08x} {} {} {} {} {} {}",
        ship_copy.nickname(),
        copy.npc_nickname.get().get_id(),
        join(copy.labels.borrow().iter()),
        b(copy.jumper.get()),
        b(copy.original_jump_flag.get()),
        copy.object_list_priority.get().0,
        b(copy.random_name.get()),
        copy.initial_objectives.get().get_id(),
        copy.objectives.base.borrow().len(),
        b(Rc::ptr_eq(
            &copy.objectives.base.borrow()[0],
            &ship_base.objectives.base.borrow()[0]
        )),
        copy.initial_meta_behavior.get().get_id(),
        copy_cargo.len(),
        copy_cargo[0].id.value,
        copy_cargo[0].count,
        copy.hit_points.get(),
        copy.initial_hit_points.get(),
        f(copy.radius.get())
    );
    let fresh = MissionShipBase::new_rc();
    line!(
        out,
        "ship_new [{}] {} {} {} {}",
        fresh.nickname(),
        fresh.object_list_priority.get().0,
        fresh.hit_points.get(),
        fresh.initial_hit_points.get(),
        f(fresh.radius.get())
    );
    ship.delete();
    line!(
        out,
        "ship_deleted {}",
        ship_base.objectives.base.borrow().len()
    );

    let loot = MissionLootBase::new_rc();
    loot.set_name("loot_name".to_string());
    loot.id.set(ObjectId::new(44));
    loot.loot.count.set(12);
    loot.loot.position.set(Vector::new(1.0, 2.0, 3.0));
    loot.set_relative_object("relative".to_string());
    loot.relative_offset.set(Vector::new(4.0, 5.0, 6.0));
    loot.relative_position.set(true);
    loot.labels.borrow_mut().extend([9u32, 8]);
    loot.is_mission_loot.set(true);
    let loot_copy = MissionLoot::clone(&*loot);
    let lc = loot_copy.mission_loot_base();
    line!(
        out,
        "loot [{}] {} {} {} {} [{}] {} {} [{}] {} {} {}",
        loot_copy.name(),
        o(lc.id.get()),
        lc.loot.count.get(),
        v(lc.loot.position.get()),
        b(lc.loot.can_ai_tractor.get()),
        loot_copy.relative_object(),
        v(lc.relative_offset.get()),
        b(lc.relative_position.get()),
        join(lc.labels.borrow().iter()),
        b(lc.is_mission_loot.get()),
        b(loot_copy.has_label(8)),
        b(loot_copy.has_label(7))
    );

    let formation = MissionFormation::new();
    line!(
        out,
        "formation_new {} {} {:08x} {}",
        f(formation.relative_distance.get()),
        formation.arrival_index.get(),
        formation.formation.get().get_id(),
        m(formation.transform.get().orientation)
    );
    formation.set_nickname("formation_name".to_string());
    formation.relative_angle.set(1.5);
    formation.set_relative_object("rel".to_string());
    formation.relative_distance.set(99.0);
    formation.relative_position.set(true);
    formation.has_orientation.set(true);
    formation.set_arrival_object("arrival".to_string());
    formation.arrival_object_id.set(ObjectId::new(5));
    formation.arrival_index.set(2);
    formation
        .formation
        .set(IdString::new_name(Some("diamond_formation")));
    formation.ships.borrow_mut().push(fresh.clone());
    formation.ships.borrow_mut().push(ship_copy.clone());
    let formation_copy = MissionFormation::duplicate(&formation);
    let copy_ships = formation_copy.ships.borrow().clone();
    let ships = formation.ships.borrow().clone();
    line!(
        out,
        "formation [{}] {} [{}] {} {} {} [{}] {} {} {:08x} {} {} [{}] {}",
        formation_copy.nickname(),
        f(formation_copy.relative_angle.get()),
        formation_copy.relative_object(),
        f(formation_copy.relative_distance.get()),
        b(formation_copy.relative_position.get()),
        b(formation_copy.has_orientation.get()),
        formation_copy.arrival_object(),
        o(formation_copy.arrival_object_id.get()),
        formation_copy.arrival_index.get(),
        formation_copy.formation.get().get_id(),
        copy_ships.len(),
        b(!std::ptr::addr_eq(
            Rc::as_ptr(&copy_ships[0]),
            Rc::as_ptr(&ships[0])
        )),
        copy_ships[1].nickname(),
        copy_ships[1]
            .mission_ship_base()
            .objectives
            .base
            .borrow()
            .len()
    );
    formation.copy_from(&formation);
    line!(out, "formation_self {}", formation.ships.borrow().len());

    let scene = MissionAmbientScene::new();
    line!(
        out,
        "scene_new {:08x} {:08x} {:08x}",
        scene.ambient_script.get(),
        scene.room.get().value,
        scene.base_2.get().value
    );
    scene.set_script("scripts\\some_script.thn".to_string());
    scene.room.set(RoomId::new(5));
    scene.base_2.set(BaseId::new(6));
    let scene_copy = MissionAmbientScene::duplicate(&scene);
    line!(
        out,
        "scene [{}] {:08x} {:08x} {:08x}",
        scene_copy.script(),
        scene_copy.ambient_script.get(),
        scene_copy.room.get().value,
        scene_copy.base_2.get().value
    );

    let vibe = MissionVibe::new_from_nickname_to_nickname_attitude(
        "from_nickname".to_string(),
        "to_nickname".to_string(),
        0.75,
    );
    line!(
        out,
        "vibe [{}] [{}] {} {} {}",
        vibe.from_nickname(),
        vibe.to_nickname(),
        vibe.from_reputation.get(),
        vibe.to_reputation.get(),
        f(vibe.attitude.get())
    );
    let rtc = MissionRtc::new();
    line!(out, "rtc {} [{}]", rtc.scene.get(), rtc.file());
    let invulnerable = MissionInvulnerable::new(
        "a_very_long_nickname_that_is_longer_than_forty_seven_characters_total".to_string(),
        0.5,
        true,
    );
    line!(
        out,
        "invulnerable [{}] {} {}",
        invulnerable.name(),
        f(invulnerable.max_hit_point_loss),
        b(invulnerable.allow_player_damage)
    );
    let request = MissionReputationChangeRequest::new();
    request.offered.set(true);
    request.system.set(SystemId::new(3));
    request.groups.add_unique(&ReputationGroupId::new(4));
    let request_copy = MissionReputationChangeRequest::new();
    request_copy.copy_from(&request);
    line!(
        out,
        "request {} {} {} [{}]",
        b(request_copy.offered.get()),
        b(request_copy.pending.get()),
        request_copy.system.get().value,
        join(
            request_copy
                .groups
                .base
                .borrow()
                .iter()
                .map(|group| group.value)
        )
    );
    request.copy_from(&request);
    line!(out, "request_self {}", request.groups.base.borrow().len());
    let solar = MissionSolarBase::new_rc();
    line!(
        out,
        "solar {} {:08x} {} {}",
        f(solar.radius.get()),
        solar.faction.get().value,
        solar.state.get() as i32,
        b(solar.has_label(1))
    );
    let stored = MissionStoredEncounter::new();
    line!(
        out,
        "stored {} {}",
        stored.leader.get(),
        stored.object_list_priority.get().0
    );
    let mission = NpcMission::new();
    mission.set_type(Some("a_type_name_that_is_long"));
    mission.min_difficulty.set(1.5);
    let mission_copy = NpcMission::duplicate(&mission);
    line!(
        out,
        "npc_mission [{}] {} {}",
        mission_copy.r#type.borrow(),
        f(mission_copy.min_difficulty.get()),
        f(mission_copy.max_difficulty.get())
    );

    let formation_ship = FormationShip::new();
    formation_ship.classes.add_unique_values(&[1, 2]);
    formation_ship
        .npc_ship_archetype
        .set(IdString::new_name(Some("arch")));
    formation_ship.pilot.set(IdString::new_name(Some("pilot")));
    formation_ship.min_count.set(2);
    formation_ship.max_count.set(5);
    formation_ship.make_class.add_unique(&9);
    formation_ship.difficulty.set(3);
    let formation_ship_copy = FormationShip::duplicate(&formation_ship);
    line!(
        out,
        "formation_ship [{}] {:08x} {:08x} {} {} [{}] {}",
        join(formation_ship_copy.classes.base.borrow().iter()),
        formation_ship_copy.npc_ship_archetype.get().get_id(),
        formation_ship_copy.pilot.get().get_id(),
        formation_ship_copy.min_count.get(),
        formation_ship_copy.max_count.get(),
        join(formation_ship_copy.make_class.base.borrow().iter()),
        formation_ship_copy.difficulty.get()
    );

    let waypoint =
        GuideWaypoint::new_start_end(Vector::new(1.0, 2.0, 3.0), Vector::new(4.0, 5.0, 6.0));
    waypoint.start_ring.set(ObjectId::new(7));
    let waypoint_copy = GuideWaypoint::duplicate(&waypoint);
    line!(
        out,
        "waypoint {} {} {} {} {}",
        waypoint_copy.kind.get() as i32,
        v(waypoint_copy.start.get()),
        v(waypoint_copy.end.get()),
        o(waypoint_copy.start_ring.get()),
        o(waypoint_copy.end_ring.get())
    );

    let comm = ControlledObjectComm::new();
    comm.id.set(3);
    comm.voice.set(4);
    comm.receiver.set(ObjectId::new(5));
    let comm_copy = ControlledObjectComm::duplicate(&comm);
    line!(
        out,
        "comm {} {} {} {}",
        comm_copy.id.get(),
        comm_copy.voice.get(),
        o(comm_copy.receiver.get()),
        b(!Rc::ptr_eq(&comm_copy, &comm))
    );
    let attacker = ControlledObjectAttacker::new();
    attacker.ship.set(ObjectId::new(5));
    attacker.anger.set(1.0);
    attacker.warned.set(true);
    attacker.clear();
    line!(
        out,
        "attacker {} {} {}",
        o(attacker.ship.get()),
        f(attacker.anger.get()),
        b(attacker.warned.get())
    );
}

fn behavior_name(behavior: &Rc<dyn MetaBehavior>) -> &'static str {
    let any = behavior.clone() as Rc<dyn Any>;
    if any.is::<NothingBehavior>() {
        "NothingBehavior"
    } else if any.is::<PatrolBehavior>() {
        "PatrolBehavior"
    } else if any.is::<WanderBehavior>() {
        "WanderBehavior"
    } else if any.is::<TradeBehavior>() {
        "TradeBehavior"
    } else if any.is::<GotoGuideBehaviorBase>() {
        "GotoGuideBehavior"
    } else if any.is::<DockGuideBehavior>() {
        "DockGuideBehavior"
    } else {
        "MetaBehavior"
    }
}

fn dump_guide(out: &mut String, guide: &GotoGuideBehaviorBase, line: String) {
    line!(
        out,
        "  guide [{}] {} {} {} [{}] {} {} {} {} {} {} {} {} {} {} {}",
        line,
        v(guide.offset),
        v(guide.destination.get()),
        f(guide.radius),
        guide.target_name.borrow(),
        o(guide.target.get()),
        b(guide.lead),
        guide.state.get() as i32,
        guide.last_state.get() as i32,
        guide.priority.0,
        guide.waypoints.borrow().len(),
        b(guide.directive.borrow().is_none()),
        f(guide.time_since_get_going_call.get()),
        guide.get_going_call_count.get(),
        b(guide.state_changed.get()),
        b(guide.node_end_called.get())
    );
}

fn dump_behavior(out: &mut String, name: &str, behavior: &Rc<dyn MetaBehavior>) {
    let mut home = ObjectId::new(1);
    let mut destination = ObjectId::new(2);
    let mut home_base = None;
    let mut destination_base = None;
    behavior.get_route(
        &mut home,
        &mut destination,
        &mut home_base,
        &mut destination_base,
    );
    line!(
        out,
        "behavior {} {} {} {} {} {} {} {} {} {}",
        name,
        behavior_name(behavior),
        behavior.get_behavior_type() as i32,
        b(behavior.is_done()),
        behavior.reference_count(),
        o(home),
        o(destination),
        b(home_base.is_none()),
        b(destination_base.is_none()),
        b(behavior.meta_behavior_base().owner().is_none())
    );
    let any = behavior.clone() as Rc<dyn Any>;
    if let Some(guide) = any.downcast_ref::<GotoGuideBehaviorBase>() {
        dump_guide(out, guide, guide.line());
    } else if let Some(dock) = any.downcast_ref::<DockGuideBehavior>() {
        dump_guide(out, &dock.base, dock.line());
        line!(out, "  dock {}", o(dock.dock_target));
    } else if let Some(patrol) = any.downcast_ref::<PatrolBehavior>() {
        let path = &patrol.path;
        let scan = &patrol.scan;
        line!(
            out,
            "  patrol {} {} {} {} {} {} {} {} {} {} {} {} {} {}",
            b(patrol.underway.get()),
            b(patrol.scan_enabled.get()),
            patrol.state.get() as i32,
            b(patrol.scan_active()),
            path.target_point_index.get(),
            path.end_point_index.get(),
            path.direction.get().0,
            scan.state.get() as i32,
            scan.scan_range.get(),
            scan.cargo_count.get(),
            f(scan.loot_timer.get()),
            b(scan.enabled.get()),
            b(scan.announce.get()),
            scan.get_status() as i32
        );
    } else if let Some(wander) = any.downcast_ref::<WanderBehavior>() {
        line!(
            out,
            "  wander {} {} {} {} {}",
            b(wander.directive.borrow().is_none()),
            wander.zone.as_ref().map_or(-1, |zone| zone.len() as i32),
            f(wander.radius.get()),
            f(wander.max_radius.get()),
            f(wander.height)
        );
    } else if let Some(nothing) = any.downcast_ref::<NothingBehavior>() {
        let delay = (nothing.directive.clone() as Rc<dyn Any>)
            .downcast::<NpcDelayDirective>()
            .ok()
            .unwrap();
        line!(
            out,
            "  nothing NpcDelayDirective {} {}",
            f(delay.operation.time.get()),
            delay.operation.base.fire_weapons.get().0
        );
    }
}

fn create(out: &mut String) {
    out.push_str("[h2_create]\n");
    for r#type in [
        MetaBehaviorType::Nothing,
        MetaBehaviorType::PatrolPath,
        MetaBehaviorType::Wander,
    ] {
        let parameters = MetaBehaviorParameters::new_type_owner(r#type, None);
        parameters.home.set(ObjectId::new(11));
        parameters.destination.set(ObjectId::new(12));
        *parameters.zone.borrow_mut() = Some(vec![5, 6]);
        let reference: Rc<CountedReference<dyn MetaBehavior>> = CountedReference::new();
        let info: Rc<dyn MetaBehaviorInfo> = parameters.clone();
        MetaBehaviorBase::create(&info, &reference);
        let created = reference.required();
        dump_behavior(out, &format!("{}", r#type as i32), &created);
        let clone = created.clone_behavior().unwrap();
        dump_behavior(out, "  clone", &clone);
        created.reset();
        dump_behavior(out, "  reset", &created);
        created.add_reference();
        line!(out, "  count {}", created.reference_count());
        reference.release();
        line!(
            out,
            "  released {} {}",
            created.reference_count(),
            b(reference.object.borrow().is_none())
        );
    }
    let mut ini = text(BEHAVIOR_TEXT);
    ini.read_header();
    let mut definitions: Vec<Rc<dyn MetaBehaviorDefinition>> = Vec::new();
    let mut nickname = IdString::new();
    MetaBehaviorBase::read_definitions(&mut ini, &mut definitions, &mut nickname);
    for definition in &definitions {
        if definition.meta_behavior_info_base().r#type.get() == MetaBehaviorType::DockGuide {
            continue;
        }
        let reference: Rc<CountedReference<dyn MetaBehavior>> = CountedReference::new();
        let info: Rc<dyn MetaBehaviorInfo> = definition.clone();
        MetaBehaviorBase::create(&info, &reference);
        let object = reference.object.borrow().clone();
        let Some(object) = object else {
            line!(out, "behavior none");
            continue;
        };
        dump_behavior(
            out,
            &format!(
                "{}",
                definition.meta_behavior_info_base().r#type.get() as i32
            ),
            &object,
        );
        dump_behavior(out, "  clone", &object.clone_behavior().unwrap());
        object.reset();
        dump_behavior(out, "  reset", &object);
    }
    let none: Rc<CountedReference<dyn MetaBehavior>> = CountedReference::new();
    let info: Rc<dyn MetaBehaviorInfo> = MetaBehaviorParameters::new();
    MetaBehaviorBase::create(&info, &none);
    line!(out, "create_none {}", b(none.object.borrow().is_none()));
}
