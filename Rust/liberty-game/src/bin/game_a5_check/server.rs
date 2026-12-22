use crate::out::Out;
use crate::out::b;
use crate::out::f;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_game::common::ClientId;
use liberty_game::common::ObjectId;
use liberty_game::common::TerminalType;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::FaceType;
use liberty_game::common::ai::StateGraphList;
use liberty_game::server::AiFlag;
use liberty_game::server::ChatId;
use liberty_game::server::Controllers;
use liberty_game::server::FixedField;
use liberty_game::server::GroupMessage;
use liberty_game::server::GroupMessageType;
use liberty_game::server::ObjectiveState;
use liberty_game::server::Reputations;
use liberty_game::server::ServerChat;
use liberty_game::server::ServerModule;
use liberty_game::server::ShipAi;
use liberty_game::server::ShipAiCancelDirective;
use liberty_game::server::ShipAiDelayDirective;
use liberty_game::server::ShipAiDockDirective;
use liberty_game::server::ShipAiFaceDirective;
use liberty_game::server::ShipAiFollowDirective;
use liberty_game::server::ShipAiGotoDirective;
use liberty_game::server::ShipAiGuideDirective;
use liberty_game::server::ShipAiLaunchDirective;
use liberty_game::server::ShipAiOperation;
use liberty_game::server::ShipAiOperationType;
use liberty_game::server::ShipAiPersonality;
use liberty_game::server::ShipAiPersonalityToughnessType;
use liberty_game::server::ShipAiSetFlagParameters;
use liberty_game::server::ShipAiSetPersonalityParameters;
use liberty_game::server::ShipAiSetZoneBehaviorParameters;
use liberty_game::server::ShipAiWaitForPlayerManeuverDirective;
use liberty_game::server::StateGraphs;
use liberty_game::server::StateGraphsGraphType;
use liberty_game::server::ZoneMode;
use liberty_platform::DotNetRandom;
use std::rc::Rc;

pub fn run(out: &mut Out) {
    chat_commands(out);
    objective_states(out);
    chat_ids(out);
    group_messages(out);
    fixed_fields(out);
    personality_defaults(out);
    personality_copy(out);
    personality_values(out);
    directive_validation(out);
    directive_behaviors(out);
    reputation_ids(out);
    controller_modules(out);
    state_graphs(out);
}

pub fn decode(text: &str) -> String {
    let units: Vec<u16> = text.encode_utf16().collect();
    let mut result: Vec<u16> = Vec::new();
    let mut index = 0;
    while index < units.len() {
        if units[index] == b'\\' as u16
            && index + 5 < units.len()
            && units[index + 1] == b'u' as u16
        {
            let hex = String::from_utf16_lossy(&units[index + 2..index + 6]);
            result.push(u16::from_str_radix(&hex, 16).unwrap());
            index += 6;
        } else {
            result.push(units[index]);
            index += 1;
        }
    }
    String::from_utf16_lossy(&result)
}

pub fn escape(text: &str) -> String {
    let mut result = String::new();
    for unit in text.encode_utf16() {
        if (0x21..=0x7E).contains(&unit) && unit != b'\\' as u16 {
            result.push(unit as u8 as char);
        } else {
            result.push_str(&format!("\\u{:04X}", unit));
        }
    }
    result
}

const CHAT_LINES: &[&str] = &[
    "echo hello",
    "echo  two  spaces",
    "echo\\u0009tab",
    "echo\\u00A0nbsp",
    "echo\\u0085nel",
    "echo\\u180Emongolian",
    "echo\\uFEFFbom",
    "echo\\u2003em",
    "echo\\u3000ideo",
    "echo\\u2028ls",
    "echo\\u000Bvt",
    "echo\\u001Cfs",
    "echo\\u000Anl",
    "echo\\u000D\\u000Acrlf",
    "echo",
    "echo ",
    "echo  ",
    "invite Bob",
    "i Bob",
    "invitex",
    "i",
    "join Alice smith",
    "j  x",
    "jx",
    "leave",
    "lv",
    "leavefoo",
    "lvl",
    "le",
    "universe hi there",
    "u hi",
    "un hi",
    "system s",
    "s x",
    "local l",
    "l x",
    "group g",
    "g x",
    "groupie",
    "echo multi\\u000Aline",
    "Echo upper",
    " echo lead",
    "echo \\u00E9 \\u00FC \\u4E2D\\u6587",
    "g\\u000C ff",
    "invite\\u0020\\u0020",
    "echo x\\u000A",
    "",
];

fn chat_commands(out: &mut Out) {
    if !out.scenario("chat_commands") {
        return;
    }
    let commands = ServerChat::with_commands(|cell| cell.borrow().clone());
    out.line(&format!("count={}", commands.len()));
    for line in CHAT_LINES {
        let text = decode(line);
        let mut found = String::from("none");
        for index in (0..commands.len()).rev() {
            if let Some(captures) = commands[index].0.captures(&text) {
                let groups: Vec<String> = (0..captures.len())
                    .map(|group| escape(captures.get(group).map_or("", |found| found.as_str())))
                    .collect();
                found = format!("{} [{}]", index, groups.join("|"));
                break;
            }
        }
        out.line(&format!("{} -> {}", escape(&text), found));
    }
}

fn objective_states(out: &mut Out) {
    if !out.scenario("objective_states") {
        return;
    }
    for number in [
        0u32, 1, 2, 3, 4, 8, 9, 10, 15, 16, 0x1F, 0x20, 0x40, 0x80, 0x100, 0x1FF, 0x200, 0x2A5,
        0xFFFF, 0xFFFFFFFF,
    ] {
        let state = ObjectiveState::from_number(number);
        out.line(&format!(
            "{:08X} kind={} {}{}{}{}{} -> {:08X}",
            number,
            state.kind.0,
            b(state.queued),
            b(state.logged),
            b(state.queue_again),
            b(state.queue_reset),
            b(state.repeat_changes),
            state.to_number()
        ));
    }
}

fn chat_ids(out: &mut Out) {
    if !out.scenario("chat_ids") {
        return;
    }
    let ids = [
        ChatId::new(),
        ChatId::new_client(ClientId::new(5)),
        ChatId::new_client(ClientId::new(0x12345)),
        ChatId::new_number_is_channel(3, true),
        ChatId::new_number_is_channel(0x1234, false),
        ChatId::new_number_is_channel(0xFFFF, true),
        ChatId::console(),
        ChatId::universe(),
        ChatId::system(),
        ChatId::local(),
        ChatId::group(),
        ChatId::group_control(),
        ChatId::from(ClientId::new(7)),
    ];
    for (index, id) in ids.iter().enumerate() {
        let equal: Vec<String> = ids
            .iter()
            .map(|other| (if id == other { "1" } else { "0" }).to_string())
            .collect();
        out.line(&format!(
            "{} value={:08X} client={} channel={} eq={}",
            index,
            id.value(),
            id.client().value,
            b(id.is_channel),
            equal.join("")
        ));
    }
}

fn group_messages(out: &mut Out) {
    if !out.scenario("group_messages") {
        return;
    }
    for r#type in [0, 1, 2, 6, 17, 18, -1, 0x7FFFFFFF] {
        for client in [0u32, 1, 0xABCDEF01] {
            let bytes = GroupMessage {
                r#type: GroupMessageType(r#type),
                client: ClientId::new(client),
            }
            .to_bytes();
            let back = GroupMessage::from_bytes(&bytes);
            let hex: String = bytes.iter().map(|byte| format!("{:02X}", byte)).collect();
            out.line(&format!(
                "{} {} -> {} -> {} {}",
                r#type, client, hex, back.r#type.0, back.client.value
            ));
        }
    }
    let bytes = [1u8, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    let back = GroupMessage::from_bytes(&bytes);
    out.line(&format!("long -> {} {}", back.r#type.0, back.client.value));
}

fn fixed_fields(out: &mut Out) {
    if !out.scenario("fixed_fields") {
        return;
    }
    let cases: &[(&str, i32)] = &[
        ("abc", 2),
        ("abc\\u0000def", 10),
        ("", 5),
        ("abc", 0),
        ("ab\\u0000", 1),
        ("h\\u00E9llo", 3),
        ("\\u0000", 4),
        ("abcdef", 6),
        ("abcdef", 7),
        ("\\u4E2D\\u6587x", 2),
    ];
    for (text, limit) in cases {
        let decoded = decode(text);
        out.line(&format!(
            "{} {} -> {}",
            escape(&decoded),
            limit,
            escape(&FixedField::text(&decoded, *limit))
        ));
    }
}

fn personality_defaults(out: &mut Out) {
    if !out.scenario("personality_defaults") {
        return;
    }
    let personality = ShipAiPersonality::new();
    dump_personality(out, &personality);
}

fn personality_copy(out: &mut Out) {
    if !out.scenario("personality_copy") {
        return;
    }
    let source = ShipAiPersonality::new();
    let mut random = DotNetRandom::new(1234);
    source.gun.gun_fire_interval_time.set(random.next_single());
    source.evade_dodge.evade_dodge_style_weight.borrow_mut()[2] = random.next_single();
    source
        .buzz_head_toward
        .buzz_head_toward_style_weight
        .borrow_mut()[1] = random.next_single();
    source.job.attack_orders.borrow_mut()[3].distance = random.next_single();
    source.job.wanted_cargo.borrow_mut()[15] =
        liberty_game::common::ArchetypeId::new(random.next_int() as u32);
    source.job.wanted_cargo_count.set(random.next_max(16));
    source.job.range_threshold.set(2);
    source.formation.leader_makes_me_tougher.set(true);
    source.trail.trail_distance.set(-0.0);
    source
        .missile
        .missile_launch_range
        .set(f32::from_bits(0xFFC00000));
    let copy = ShipAiPersonality::duplicate(&source);
    dump_personality(out, &copy);
    let other = ShipAiPersonality::new();
    other.copy_from(&copy);
    out.line(&format!(
        "range={} {}",
        f(copy.get_range_threshold_value()),
        f(other.get_range_threshold_value())
    ));
}

fn personality_values(out: &mut Out) {
    if !out.scenario("personality_values") {
        return;
    }
    let personality = ShipAiPersonality::new();
    for threshold in [0, 1, 2, 3, -1] {
        personality.job.range_threshold.set(threshold);
        out.line(&format!(
            "range {} -> {}",
            threshold,
            f(personality.get_range_threshold_value())
        ));
    }
    for toughness in [
        ShipAiPersonalityToughnessType::Easiest,
        ShipAiPersonalityToughnessType::Easy,
        ShipAiPersonalityToughnessType::Equal,
        ShipAiPersonalityToughnessType::Hard,
        ShipAiPersonalityToughnessType::Hardest,
    ] {
        out.line(&format!(
            "toughness {} -> {}",
            toughness as i32,
            f(personality.get_toughness_ratio(toughness))
        ));
    }
}

fn validate(out: &mut Out, name: &str, operation: Rc<dyn ShipAiOperation>) {
    let base = operation.ship_ai_operation_base();
    out.line(&format!(
        "{} type={} fire={} valid={}",
        name,
        base.r#type.get() as i32,
        base.fire_weapons.get().0,
        b(operation.validate())
    ));
}

fn directive_validation(out: &mut Out) {
    if !out.scenario("directive_validation") {
        return;
    }
    let personality = ShipAiSetPersonalityParameters::new();
    validate(out, "personality", personality.clone());
    personality.state_graph.set(3);
    validate(out, "personality.graph", personality.clone());
    let zone = ShipAiSetZoneBehaviorParameters::new();
    validate(out, "zone", zone.clone());
    zone.mode.set(ZoneMode::KeepIn);
    validate(out, "zone.keep_in", zone.clone());
    zone.radius.set(5.0);
    validate(out, "zone.radius", zone.clone());
    zone.position.set(Vector::new(0.0, 0.0, 1e-30));
    validate(out, "zone.tiny", zone.clone());
    zone.position.set(Vector::new(0.0, 2.0, 0.0));
    validate(out, "zone.position", zone.clone());
    zone.object.set(ObjectId::new(9));
    zone.position.set(Vector::default());
    validate(out, "zone.object", zone.clone());
    let flag = ShipAiSetFlagParameters::new();
    validate(out, "flag", flag.clone());
    flag.flag.set(AiFlag::Maneuvers);
    validate(out, "flag.maneuvers", flag.clone());
    let goto = ShipAiGotoDirective::new();
    validate(out, "goto", goto.clone());
    goto.target.set(ObjectId::new(4));
    goto.position.set(Vector::new(1e-23, 0.0, 0.0));
    validate(out, "goto.target_tiny", goto.clone());
    goto.position.set(Vector::new(1.0, 0.0, 0.0));
    validate(out, "goto.target_position", goto.clone());
    goto.target.set(ObjectId::none());
    goto.range.set(-1.0);
    validate(out, "goto.range", goto.clone());
    goto.range.set(f32::from_bits(0xFFC00000));
    validate(out, "goto.nan", goto.clone());
    goto.force_cruise.set(true);
    goto.no_cruise.set(true);
    validate(out, "goto.cruise", goto.clone());
    goto.no_cruise.set(false);
    goto.pace_near_distance.set(600.0);
    validate(out, "goto.pace", goto.clone());
    let follow = ShipAiFollowDirective::new();
    validate(out, "follow", follow.clone());
    follow.target.set(ObjectId::new(1));
    validate(out, "follow.target", follow.clone());
    let face = ShipAiFaceDirective::new();
    validate(out, "face", face.clone());
    face.face_type.set(FaceType::Object);
    validate(out, "face.object", face.clone());
    face.face_type.set(FaceType::Position);
    validate(out, "face.position", face.clone());
    let dock = ShipAiDockDirective::new();
    validate(out, "dock", dock.clone());
    dock.target.set(ObjectId::new(2));
    validate(out, "dock.target", dock.clone());
    dock.use_index.set(true);
    validate(out, "dock.use_index", dock.clone());
    dock.index.set(0);
    dock.base
        .fire_weapons
        .set(liberty_game::server::ShipAiDirectivePriority::MayFight);
    let copy = ShipAiDockDirective::duplicate(&dock);
    validate(out, "dock.copy", copy.clone());
    out.line(&format!(
        "dock.copy fields {} {} {} {} {}",
        copy.target.get().value,
        b(copy.use_index.get()),
        copy.index.get(),
        f(copy.pace_near_distance.get()),
        f(copy.pace_far_distance.get())
    ));
    let launch = ShipAiLaunchDirective::new();
    validate(out, "launch", launch.clone());
    launch.target.set(ObjectId::new(2));
    launch.index.set(1);
    validate(out, "launch.index", launch.clone());
    launch.terminal.set(TerminalType::Berth);
    validate(out, "launch.terminal", launch.clone());
    let delay = ShipAiDelayDirective::new();
    validate(out, "delay", delay.clone());
    delay.time.set(-0.0);
    validate(out, "delay.negative_zero", delay.clone());
    delay.time.set(f32::from_bits(0xFFC00000));
    validate(out, "delay.nan", delay.clone());
    validate(out, "cancel", ShipAiCancelDirective::new());
    let wait = ShipAiWaitForPlayerManeuverDirective::new();
    out.line(&format!("wait type={}", wait.base.r#type.get() as i32));
    let guide = ShipAiGuideDirective::new();
    validate(out, "guide", guide.clone());
    guide.follow.target.set(ObjectId::new(3));
    validate(out, "guide.follow", guide.clone());
    out.line(&format!(
        "guide fields {} {} {} {} {} {}",
        b(guide.lead.get()),
        f(guide.period.get()),
        f(guide.max_angle.get()),
        f(guide.max_closing.get()),
        f(guide.min_closing.get()),
        f(guide.range)
    ));
    out.line(&format!(
        "goto fields {} {} {} {} {}",
        f(goto.thrust.get()),
        f(goto.pace_far_distance.get()),
        goto.goto_type.get() as i32,
        goto.spline.points.borrow().len(),
        f(goto.spline.points.borrow()[3].z)
    ));
}

fn directive_behaviors(out: &mut Out) {
    if !out.scenario("directive_behaviors") {
        return;
    }
    let types = [
        ShipAiOperationType::SetPersonality,
        ShipAiOperationType::SetZoneBehavior,
        ShipAiOperationType::SetFlag,
        ShipAiOperationType::DirectiveGoto,
        ShipAiOperationType::DirectiveFollow,
        ShipAiOperationType::DirectiveTrail,
        ShipAiOperationType::DirectiveStrafe,
        ShipAiOperationType::DirectiveFace,
        ShipAiOperationType::DirectiveTractorBeam,
        ShipAiOperationType::DirectiveDelay,
        ShipAiOperationType::DirectiveDock,
        ShipAiOperationType::DirectiveLaunch,
        ShipAiOperationType::DirectiveInstantTradelane,
        ShipAiOperationType::DirectiveFormation,
        ShipAiOperationType::DirectiveGuide,
        ShipAiOperationType::DirectiveWaitForPlayerManeuver,
        ShipAiOperationType::DirectiveIdle,
        ShipAiOperationType::DirectiveCancel,
    ];
    for r#type in types {
        let behavior: BehaviorType = ShipAi::directive_behavior(r#type);
        out.line(&format!("{} -> {}", r#type as i32, behavior.0));
    }
}

fn reputation_ids(out: &mut Out) {
    if !out.scenario("reputation_ids") {
        return;
    }
    let module = ServerModule::load();
    let mut ids = Vec::new();
    for _ in 0..5 {
        let mut id = 0;
        Reputations::allocate_id(&mut id);
        ids.push(id);
    }
    Reputations::free_id(ids[1]);
    Reputations::free_id(ids[3]);
    Reputations::free_id(-1);
    Reputations::free_id(4096);
    for _ in 0..3 {
        let mut id = 0;
        Reputations::allocate_id(&mut id);
        ids.push(id);
    }
    module.last_reputation_id.set(4094);
    for _ in 0..4 {
        let mut id = 0;
        Reputations::allocate_id(&mut id);
        ids.push(id);
    }
    out.line(&format!(
        "ids={:?} last={}",
        ids,
        module.last_reputation_id.get()
    ));
    for index in 0..Reputations::ID_COUNT as usize {
        module.reputation_ids.borrow_mut()[index] = true;
    }
    let mut id = 7;
    Reputations::allocate_id(&mut id);
    out.line(&format!(
        "full={} last={}",
        id,
        module.last_reputation_id.get()
    ));
    module.reputation_ids.borrow_mut()[100] = false;
    module.last_reputation_id.set(100);
    Reputations::allocate_id(&mut id);
    out.line(&format!(
        "only_last={} last={}",
        id,
        module.last_reputation_id.get()
    ));
    module.reputation_ids.borrow_mut()[101] = false;
    module.last_reputation_id.set(100);
    Reputations::allocate_id(&mut id);
    out.line(&format!(
        "next={} last={}",
        id,
        module.last_reputation_id.get()
    ));
    module.free();
}

fn controller_modules(out: &mut Out) {
    if !out.scenario("controller_modules") {
        return;
    }
    let cases: &[Option<&str>] = &[
        None,
        Some("Content"),
        Some("Content.dll"),
        Some("x\\CONTENT.DLL"),
        Some("a/b/content"),
        Some("content.dll.bak"),
        Some(""),
        Some("C:\\dir\\Content.dllx"),
        Some("C:Content.dll"),
        Some("dir\\"),
        Some("Contents.dll"),
    ];
    for case in cases {
        out.line(&format!(
            "{} -> {}",
            escape(case.unwrap_or("<null>")),
            b(Controllers::is_module(*case, "Content"))
        ));
    }
    let names = Controllers::with_priority_names(|cell| cell.borrow().clone());
    for name in names {
        out.line(&format!(
            "{} {}",
            name.name.clone().unwrap_or_default(),
            name.priority as i32
        ));
    }
}

pub fn dump_personality(out: &mut Out, p: &Rc<ShipAiPersonality>) {
    out.line(&format!(
        "evade_dodge.evade_activate_range={}",
        f(p.evade_dodge.evade_activate_range.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_style_weight={}",
        p.evade_dodge
            .evade_dodge_style_weight
            .borrow()
            .iter()
            .map(|x| f(*x))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_cone_angle={}",
        f(p.evade_dodge.evade_dodge_cone_angle.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_cone_angle_variance_percent={}",
        f(p.evade_dodge.evade_dodge_cone_angle_variance_percent.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_waggle_axis_cone_angle={}",
        f(p.evade_dodge.evade_dodge_waggle_axis_cone_angle.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_roll_angle={}",
        f(p.evade_dodge.evade_dodge_roll_angle.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_interval_time={}",
        f(p.evade_dodge.evade_dodge_interval_time.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_interval_time_variance_percent={}",
        f(p.evade_dodge
            .evade_dodge_interval_time_variance_percent
            .get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_distance={}",
        f(p.evade_dodge.evade_dodge_distance.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_time={}",
        f(p.evade_dodge.evade_dodge_time.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_slide_throttle={}",
        f(p.evade_dodge.evade_dodge_slide_throttle.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_turn_throttle={}",
        f(p.evade_dodge.evade_dodge_turn_throttle.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_corkscrew_turn_throttle={}",
        f(p.evade_dodge.evade_dodge_corkscrew_turn_throttle.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_corkscrew_roll_throttle={}",
        f(p.evade_dodge.evade_dodge_corkscrew_roll_throttle.get())
    ));
    out.line(&format!(
        "evade_dodge.evade_dodge_corkscrew_roll_flip_direction={}",
        b(p.evade_dodge
            .evade_dodge_corkscrew_roll_flip_direction
            .get())
    ));
    {
        let w = p.evade_dodge.evade_dodge_direction_weight.get();
        out.line(&format!(
            "evade_dodge.evade_dodge_direction_weight={} {} {} {}",
            f(w.left),
            f(w.right),
            f(w.up),
            f(w.down)
        ));
    }
    out.line(&format!(
        "evade_break.evade_break_time={}",
        f(p.evade_break.evade_break_time.get())
    ));
    out.line(&format!(
        "evade_break.evade_break_interval_time={}",
        f(p.evade_break.evade_break_interval_time.get())
    ));
    out.line(&format!(
        "evade_break.evade_break_afterburner_delay={}",
        f(p.evade_break.evade_break_afterburner_delay.get())
    ));
    out.line(&format!(
        "evade_break.evade_break_afterburner_delay_variance_percent={}",
        f(p.evade_break
            .evade_break_afterburner_delay_variance_percent
            .get())
    ));
    {
        let w = p.evade_break.evade_break_direction_weight.get();
        out.line(&format!(
            "evade_break.evade_break_direction_weight={} {} {} {}",
            f(w.left),
            f(w.right),
            f(w.up),
            f(w.down)
        ));
    }
    out.line(&format!(
        "evade_break.evade_break_roll_throttle={}",
        f(p.evade_break.evade_break_roll_throttle.get())
    ));
    out.line(&format!(
        "evade_break.evade_break_turn_throttle={}",
        f(p.evade_break.evade_break_turn_throttle.get())
    ));
    out.line(&format!(
        "evade_break.evade_break_style_weight={}",
        p.evade_break
            .evade_break_style_weight
            .borrow()
            .iter()
            .map(|x| f(*x))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!(
        "evade_break.evade_break_attempt_reverse_time={}",
        f(p.evade_break.evade_break_attempt_reverse_time.get())
    ));
    out.line(&format!(
        "evade_break.evade_break_reverse_distance={}",
        f(p.evade_break.evade_break_reverse_distance.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_max_time_to_head_away={}",
        f(p.buzz_head_toward.buzz_max_time_to_head_away.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_head_toward_style_weight={}",
        p.buzz_head_toward
            .buzz_head_toward_style_weight
            .borrow()
            .iter()
            .map(|x| f(*x))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_min_distance_to_head_toward={}",
        f(p.buzz_head_toward.buzz_min_distance_to_head_toward.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_min_distance_to_head_toward_variance_percent={}",
        f(p.buzz_head_toward
            .buzz_min_distance_to_head_toward_variance_percent
            .get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_head_toward_engine_throttle={}",
        f(p.buzz_head_toward.buzz_head_toward_engine_throttle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_head_toward_turn_throttle={}",
        f(p.buzz_head_toward.buzz_head_toward_turn_throttle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_head_toward_roll_throttle={}",
        f(p.buzz_head_toward.buzz_head_toward_roll_throttle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_head_toward_roll_flip_direction={}",
        b(p.buzz_head_toward
            .buzz_head_toward_roll_flip_direction
            .get())
    ));
    {
        let w = p.buzz_head_toward.buzz_dodge_direction_weight.get();
        out.line(&format!(
            "buzz_head_toward.buzz_dodge_direction_weight={} {} {} {}",
            f(w.left),
            f(w.right),
            f(w.up),
            f(w.down)
        ));
    }
    out.line(&format!(
        "buzz_head_toward.buzz_dodge_turn_throttle={}",
        f(p.buzz_head_toward.buzz_dodge_turn_throttle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_dodge_cone_angle={}",
        f(p.buzz_head_toward.buzz_dodge_cone_angle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_dodge_cone_angle_variance_percent={}",
        f(p.buzz_head_toward
            .buzz_dodge_cone_angle_variance_percent
            .get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_dodge_waggle_axis_cone_angle={}",
        f(p.buzz_head_toward.buzz_dodge_waggle_axis_cone_angle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_dodge_roll_angle={}",
        f(p.buzz_head_toward.buzz_dodge_roll_angle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_dodge_interval_time={}",
        f(p.buzz_head_toward.buzz_dodge_interval_time.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_dodge_interval_time_variance_percent={}",
        f(p.buzz_head_toward
            .buzz_dodge_interval_time_variance_percent
            .get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_slide_throttle={}",
        f(p.buzz_head_toward.buzz_slide_throttle.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_slide_interval_time={}",
        f(p.buzz_head_toward.buzz_slide_interval_time.get())
    ));
    out.line(&format!(
        "buzz_head_toward.buzz_slide_interval_time_variance_percent={}",
        f(p.buzz_head_toward
            .buzz_slide_interval_time_variance_percent
            .get())
    ));
    out.line(&format!(
        "buzz_pass_by.buzz_pass_by_style_weight={}",
        p.buzz_pass_by
            .buzz_pass_by_style_weight
            .borrow()
            .iter()
            .map(|x| f(*x))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!(
        "buzz_pass_by.buzz_distance_to_pass_by={}",
        f(p.buzz_pass_by.buzz_distance_to_pass_by.get())
    ));
    out.line(&format!(
        "buzz_pass_by.buzz_pass_by_time={}",
        f(p.buzz_pass_by.buzz_pass_by_time.get())
    ));
    out.line(&format!(
        "buzz_pass_by.buzz_drop_bomb_on_pass_by={}",
        b(p.buzz_pass_by.buzz_drop_bomb_on_pass_by.get())
    ));
    {
        let w = p.buzz_pass_by.buzz_break_direction_weight.get();
        out.line(&format!(
            "buzz_pass_by.buzz_break_direction_weight={} {} {} {}",
            f(w.left),
            f(w.right),
            f(w.up),
            f(w.down)
        ));
    }
    out.line(&format!(
        "buzz_pass_by.buzz_break_turn_throttle={}",
        f(p.buzz_pass_by.buzz_break_turn_throttle.get())
    ));
    out.line(&format!(
        "buzz_pass_by.buzz_pass_by_roll_throttle={}",
        f(p.buzz_pass_by.buzz_pass_by_roll_throttle.get())
    ));
    out.line(&format!(
        "trail.trail_lock_cone_angle={}",
        f(p.trail.trail_lock_cone_angle.get())
    ));
    out.line(&format!(
        "trail.trail_break_time={}",
        f(p.trail.trail_break_time.get())
    ));
    out.line(&format!(
        "trail.trail_min_no_lock_time={}",
        f(p.trail.trail_min_no_lock_time.get())
    ));
    out.line(&format!(
        "trail.trail_break_roll_throttle={}",
        f(p.trail.trail_break_roll_throttle.get())
    ));
    out.line(&format!(
        "trail.trail_break_afterburner={}",
        b(p.trail.trail_break_afterburner.get())
    ));
    out.line(&format!(
        "trail.trail_max_turn_throttle={}",
        f(p.trail.trail_max_turn_throttle.get())
    ));
    out.line(&format!(
        "trail.trail_distance={}",
        f(p.trail.trail_distance.get())
    ));
    out.line(&format!(
        "strafe.strafe_run_away_distance={}",
        f(p.strafe.strafe_run_away_distance.get())
    ));
    out.line(&format!(
        "strafe.strafe_attack_throttle={}",
        f(p.strafe.strafe_attack_throttle.get())
    ));
    out.line(&format!(
        "strafe.strafe_turn_throttle={}",
        f(p.strafe.strafe_turn_throttle.get())
    ));
    out.line(&format!(
        "engine_kill.engine_kill_search_time={}",
        f(p.engine_kill.engine_kill_search_time.get())
    ));
    out.line(&format!(
        "engine_kill.engine_kill_face_time={}",
        f(p.engine_kill.engine_kill_face_time.get())
    ));
    out.line(&format!(
        "engine_kill.engine_kill_use_afterburner={}",
        b(p.engine_kill.engine_kill_use_afterburner.get())
    ));
    out.line(&format!(
        "engine_kill.engine_kill_afterburner_time={}",
        f(p.engine_kill.engine_kill_afterburner_time.get())
    ));
    out.line(&format!(
        "engine_kill.engine_kill_max_target_distance={}",
        f(p.engine_kill.engine_kill_max_target_distance.get())
    ));
    out.line(&format!(
        "repair.use_shield_repair_pre_delay={}",
        f(p.repair.use_shield_repair_pre_delay.get())
    ));
    out.line(&format!(
        "repair.use_shield_repair_at_damage_percent={}",
        f(p.repair.use_shield_repair_at_damage_percent.get())
    ));
    out.line(&format!(
        "repair.use_shield_repair_post_delay={}",
        f(p.repair.use_shield_repair_post_delay.get())
    ));
    out.line(&format!(
        "repair.use_hull_repair_pre_delay={}",
        f(p.repair.use_hull_repair_pre_delay.get())
    ));
    out.line(&format!(
        "repair.use_hull_repair_at_damage_percent={}",
        f(p.repair.use_hull_repair_at_damage_percent.get())
    ));
    out.line(&format!(
        "repair.use_hull_repair_post_delay={}",
        f(p.repair.use_hull_repair_post_delay.get())
    ));
    out.line(&format!("gun.fire_style={}", p.gun.fire_style.get() as i32));
    out.line(&format!(
        "gun.gun_fire_interval_time={}",
        f(p.gun.gun_fire_interval_time.get())
    ));
    out.line(&format!(
        "gun.gun_fire_interval_variance_percent={}",
        f(p.gun.gun_fire_interval_variance_percent.get())
    ));
    out.line(&format!(
        "gun.gun_fire_burst_interval_time={}",
        f(p.gun.gun_fire_burst_interval_time.get())
    ));
    out.line(&format!(
        "gun.gun_fire_burst_interval_variance_percent={}",
        f(p.gun.gun_fire_burst_interval_variance_percent.get())
    ));
    out.line(&format!(
        "gun.gun_fire_no_burst_interval_time={}",
        f(p.gun.gun_fire_no_burst_interval_time.get())
    ));
    out.line(&format!(
        "gun.gun_fire_accuracy_cone_angle={}",
        f(p.gun.gun_fire_accuracy_cone_angle.get())
    ));
    out.line(&format!(
        "gun.gun_fire_accuracy_power={}",
        f(p.gun.gun_fire_accuracy_power.get())
    ));
    out.line(&format!(
        "gun.gun_fire_accuracy_power_npc={}",
        f(p.gun.gun_fire_accuracy_power_npc.get())
    ));
    out.line(&format!(
        "gun.gun_range_threshold={}",
        f(p.gun.gun_range_threshold.get())
    ));
    out.line(&format!(
        "gun.gun_range_threshold_variance_percent={}",
        f(p.gun.gun_range_threshold_variance_percent.get())
    ));
    out.line(&format!(
        "gun.gun_target_point_switch_time={}",
        f(p.gun.gun_target_point_switch_time.get())
    ));
    out.line(&format!(
        "gun.auto_turret_interval_time={}",
        f(p.gun.auto_turret_interval_time.get())
    ));
    out.line(&format!(
        "gun.auto_turret_burst_interval_time={}",
        f(p.gun.auto_turret_burst_interval_time.get())
    ));
    out.line(&format!(
        "gun.auto_turret_no_burst_interval_time={}",
        f(p.gun.auto_turret_no_burst_interval_time.get())
    ));
    out.line(&format!(
        "gun.auto_turret_burst_interval_variance_percent={}",
        f(p.gun.auto_turret_burst_interval_variance_percent.get())
    ));
    out.line(&format!(
        "mine.mine_launch_cone_angle={}",
        f(p.mine.mine_launch_cone_angle.get())
    ));
    out.line(&format!(
        "mine.mine_launch_range={}",
        f(p.mine.mine_launch_range.get())
    ));
    out.line(&format!(
        "missile.missile_launch_range={}",
        f(p.missile.missile_launch_range.get())
    ));
    out.line(&format!(
        "missile.missile_launch_interval_time={}",
        f(p.missile.missile_launch_interval_time.get())
    ));
    out.line(&format!(
        "missile.missile_launch_interval_variance_percent={}",
        f(p.missile.missile_launch_interval_variance_percent.get())
    ));
    out.line(&format!(
        "missile.missile_launch_cone_angle={}",
        f(p.missile.missile_launch_cone_angle.get())
    ));
    out.line(&format!(
        "missile.anti_cruise_missile_min_distance={}",
        f(p.missile.anti_cruise_missile_min_distance.get())
    ));
    out.line(&format!(
        "missile.anti_cruise_missile_max_distance={}",
        f(p.missile.anti_cruise_missile_max_distance.get())
    ));
    out.line(&format!(
        "missile.anti_cruise_missile_pre_fire_delay={}",
        f(p.missile.anti_cruise_missile_pre_fire_delay.get())
    ));
    out.line(&format!(
        "missile.anti_cruise_missile_interval_time={}",
        f(p.missile.anti_cruise_missile_interval_time.get())
    ));
    out.line(&format!(
        "damage_reaction.evade_break_damage_trigger_percent={}",
        f(p.damage_reaction.evade_break_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "damage_reaction.evade_dodge_more_damage_trigger_percent={}",
        f(p.damage_reaction
            .evade_dodge_more_damage_trigger_percent
            .get())
    ));
    out.line(&format!(
        "damage_reaction.drop_mines_damage_trigger_percent={}",
        f(p.damage_reaction.drop_mines_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "damage_reaction.drop_mines_damage_trigger_time={}",
        f(p.damage_reaction.drop_mines_damage_trigger_time.get())
    ));
    out.line(&format!(
        "damage_reaction.engine_kill_face_damage_trigger_percent={}",
        f(p.damage_reaction
            .engine_kill_face_damage_trigger_percent
            .get())
    ));
    out.line(&format!(
        "damage_reaction.engine_kill_face_damage_trigger_time={}",
        f(p.damage_reaction.engine_kill_face_damage_trigger_time.get())
    ));
    out.line(&format!(
        "damage_reaction.roll_damage_trigger_percent={}",
        f(p.damage_reaction.roll_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "damage_reaction.roll_damage_trigger_time={}",
        f(p.damage_reaction.roll_damage_trigger_time.get())
    ));
    out.line(&format!(
        "damage_reaction.afterburner_damage_trigger_percent={}",
        f(p.damage_reaction.afterburner_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "damage_reaction.afterburner_damage_trigger_time={}",
        f(p.damage_reaction.afterburner_damage_trigger_time.get())
    ));
    out.line(&format!(
        "damage_reaction.brake_reverse_damage_trigger_percent={}",
        f(p.damage_reaction.brake_reverse_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "damage_reaction.fire_missiles_damage_trigger_percent={}",
        f(p.damage_reaction.fire_missiles_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "damage_reaction.fire_missiles_damage_trigger_time={}",
        f(p.damage_reaction.fire_missiles_damage_trigger_time.get())
    ));
    out.line(&format!(
        "damage_reaction.fire_guns_damage_trigger_percent={}",
        f(p.damage_reaction.fire_guns_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "damage_reaction.fire_guns_damage_trigger_time={}",
        f(p.damage_reaction.fire_guns_damage_trigger_time.get())
    ));
    out.line(&format!(
        "missile_reaction.evade_break_missile_reaction_time={}",
        f(p.missile_reaction.evade_break_missile_reaction_time.get())
    ));
    out.line(&format!(
        "missile_reaction.evade_slide_missile_reaction_time={}",
        f(p.missile_reaction.evade_slide_missile_reaction_time.get())
    ));
    out.line(&format!(
        "missile_reaction.evade_afterburn_missile_reaction_time={}",
        f(p.missile_reaction
            .evade_afterburn_missile_reaction_time
            .get())
    ));
    out.line(&format!(
        "missile_reaction.evade_missile_distance={}",
        f(p.missile_reaction.evade_missile_distance.get())
    ));
    out.line(&format!(
        "countermeasure.countermeasure_active_time={}",
        f(p.countermeasure.countermeasure_active_time.get())
    ));
    out.line(&format!(
        "countermeasure.countermeasure_unactive_time={}",
        f(p.countermeasure.countermeasure_unactive_time.get())
    ));
    out.line(&format!(
        "formation.force_attack_formation_active_time={}",
        f(p.formation.force_attack_formation_active_time.get())
    ));
    out.line(&format!(
        "formation.force_attack_formation_unactive_time={}",
        f(p.formation.force_attack_formation_unactive_time.get())
    ));
    out.line(&format!(
        "formation.break_formation_damage_trigger_percent={}",
        f(p.formation.break_formation_damage_trigger_percent.get())
    ));
    out.line(&format!(
        "formation.break_formation_damage_trigger_time={}",
        f(p.formation.break_formation_damage_trigger_time.get())
    ));
    out.line(&format!(
        "formation.break_apart_formation_damage_trigger_percent={}",
        f(p.formation
            .break_apart_formation_damage_trigger_percent
            .get())
    ));
    out.line(&format!(
        "formation.break_apart_formation_damage_trigger_time={}",
        f(p.formation.break_apart_formation_damage_trigger_time.get())
    ));
    out.line(&format!(
        "formation.break_formation_missile_reaction_time={}",
        f(p.formation.break_formation_missile_reaction_time.get())
    ));
    out.line(&format!(
        "formation.break_apart_formation_missile_reaction_time={}",
        f(p.formation
            .break_apart_formation_missile_reaction_time
            .get())
    ));
    out.line(&format!(
        "formation.break_apart_formation_on_buzz_head_toward={}",
        b(p.formation.break_apart_formation_on_buzz_head_toward.get())
    ));
    out.line(&format!(
        "formation.break_formation_on_buzz_head_toward_time={}",
        f(p.formation.break_formation_on_buzz_head_toward_time.get())
    ));
    out.line(&format!(
        "formation.regroup_formation_on_buzz_head_toward={}",
        b(p.formation.regroup_formation_on_buzz_head_toward.get())
    ));
    out.line(&format!(
        "formation.break_apart_formation_on_buzz_pass_by={}",
        b(p.formation.break_apart_formation_on_buzz_pass_by.get())
    ));
    out.line(&format!(
        "formation.break_formation_on_buzz_pass_by_time={}",
        f(p.formation.break_formation_on_buzz_pass_by_time.get())
    ));
    out.line(&format!(
        "formation.regroup_formation_on_buzz_pass_by={}",
        b(p.formation.regroup_formation_on_buzz_pass_by.get())
    ));
    out.line(&format!(
        "formation.break_apart_formation_on_evade_dodge={}",
        b(p.formation.break_apart_formation_on_evade_dodge.get())
    ));
    out.line(&format!(
        "formation.break_formation_on_evade_dodge_time={}",
        f(p.formation.break_formation_on_evade_dodge_time.get())
    ));
    out.line(&format!(
        "formation.regroup_formation_on_evade_dodge={}",
        b(p.formation.regroup_formation_on_evade_dodge.get())
    ));
    out.line(&format!(
        "formation.break_apart_formation_on_evade_break={}",
        b(p.formation.break_apart_formation_on_evade_break.get())
    ));
    out.line(&format!(
        "formation.break_formation_on_evade_break_time={}",
        f(p.formation.break_formation_on_evade_break_time.get())
    ));
    out.line(&format!(
        "formation.regroup_formation_on_evade_break={}",
        b(p.formation.regroup_formation_on_evade_break.get())
    ));
    out.line(&format!(
        "formation.formation_exit_mode={}",
        p.formation.formation_exit_mode.get() as i32
    ));
    out.line(&format!(
        "formation.formation_exit_top_turn_break_away_throttle={}",
        f(p.formation
            .formation_exit_top_turn_break_away_throttle
            .get())
    ));
    out.line(&format!(
        "formation.formation_exit_roll_outrun_throttle={}",
        f(p.formation.formation_exit_roll_outrun_throttle.get())
    ));
    out.line(&format!(
        "formation.formation_exit_max_time={}",
        f(p.formation.formation_exit_max_time.get())
    ));
    out.line(&format!(
        "formation.leader_makes_me_tougher={}",
        b(p.formation.leader_makes_me_tougher.get())
    ));
    out.line(&format!(
        "job.range_threshold={}",
        p.job.range_threshold.get()
    ));
    out.line(&format!(
        "job.scene_toughness_threshold={}",
        p.job.scene_toughness_threshold.get() as i32
    ));
    out.line(&format!(
        "job.combat_drift_distance={}",
        f(p.job.combat_drift_distance.get())
    ));
    out.line(&format!(
        "job.attack_orders={}",
        p.job
            .attack_orders
            .borrow()
            .iter()
            .map(|o| format!(
                "{}/{}/{}{}{}{}",
                o.r#type as i32,
                f(o.distance),
                b(o.weapons.guns),
                b(o.weapons.guided),
                b(o.weapons.unguided),
                b(o.weapons.torpedo)
            ))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!(
        "job.attack_subtarget_order={}",
        p.job
            .attack_subtarget_order
            .borrow()
            .iter()
            .map(|x| (*x as i32).to_string())
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!(
        "job.wait_for_leader_target={}",
        b(p.job.wait_for_leader_target.get())
    ));
    out.line(&format!(
        "job.maximum_leader_target_distance={}",
        f(p.job.maximum_leader_target_distance.get())
    ));
    out.line(&format!(
        "job.field_targeting={}",
        p.job.field_targeting.get() as i32
    ));
    {
        let w = p.job.loot_preference.get();
        out.line(&format!(
            "job.loot_preference={} {} {}",
            b(w.commodities),
            b(w.equipment),
            b(w.potions)
        ));
    }
    out.line(&format!(
        "job.loot_flee_threshold={}",
        p.job.loot_flee_threshold.get() as i32
    ));
    out.line(&format!(
        "job.wanted_cargo_count={}",
        p.job.wanted_cargo_count.get()
    ));
    out.line(&format!(
        "job.wanted_cargo={}",
        p.job
            .wanted_cargo
            .borrow()
            .iter()
            .map(|x| x.value.to_string())
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!(
        "job.flee_scene_threat_style={}",
        p.job.flee_scene_threat_style.get() as i32
    ));
    out.line(&format!(
        "job.flee_when_hull_damaged_percent={}",
        f(p.job.flee_when_hull_damaged_percent.get())
    ));
    out.line(&format!(
        "job.flee_when_leader_flees_style={}",
        b(p.job.flee_when_leader_flees_style.get())
    ));
    out.line(&format!(
        "job.flee_no_weapons_style={}",
        b(p.job.flee_no_weapons_style.get())
    ));
    out.line(&format!(
        "job.allow_player_targeting={}",
        b(p.job.allow_player_targeting.get())
    ));
    out.line(&format!("job.scan_chance={}", f(p.job.scan_chance.get())));
    out.line(&format!(
        "job.force_attack_formation={}",
        b(p.job.force_attack_formation.get())
    ));
    out.line(&format!(
        "job.force_attack_formation_used={}",
        b(p.job.force_attack_formation_used.get())
    ));
}

fn state_graphs(out: &mut Out) {
    if !out.scenario("state_graphs") {
        return;
    }
    DataFolder::open("A:\\Liberty\\DATA");
    let file = StateGraphs::with_state_graph_file(|cell| cell.borrow().clone());
    StateGraphs::load_state_graphs(file.as_deref());
    let loaded = StateGraphList::with_loaded(|cell| cell.borrow().clone());
    out.line(&format!("count={}", loaded.count.get()));
    let graphs = loaded.graphs.borrow().clone();
    let mut names = Vec::new();
    for graph in &graphs {
        let mut hash: u32 = 2166136261;
        for row in graph.weights.borrow().iter() {
            for weight in row {
                for byte in weight.to_bits().to_le_bytes() {
                    hash = (hash ^ byte as u32).wrapping_mul(16777619);
                }
            }
        }
        let first: Vec<String> = graph.weights.borrow()[0]
            .iter()
            .take(4)
            .map(|weight| f(*weight))
            .collect();
        out.line(&format!(
            "{} {} kind={} hash={:08X} first={}",
            graph.id.get(),
            graph.name.borrow(),
            graph.kind.get() as i32,
            hash,
            first.join(" ")
        ));
        names.push(graph.name.borrow().clone());
    }
    names.push("missing".to_string());
    if let Some(first) = names.first().cloned() {
        names.push(first.to_lowercase());
    }
    for name in &names {
        out.line(&format!(
            "{} leader={} escort={}",
            name,
            StateGraphs::get_state_graph(Some(name), StateGraphsGraphType::Leader),
            StateGraphs::get_state_graph(Some(name), StateGraphsGraphType::Escort)
        ));
    }
    out.line(&format!(
        "null={}",
        StateGraphs::get_state_graph(None, StateGraphsGraphType::Leader)
    ));
    for id in -1..loaded.count.get() + 1 {
        out.line(&format!(
            "id {} leader={} escort={} found={}",
            id,
            StateGraphs::get_state_graph_id(id, StateGraphsGraphType::Leader),
            StateGraphs::get_state_graph_id(id, StateGraphsGraphType::Escort),
            b(StateGraphs::find_state_graph(id).is_some())
        ));
    }
    StateGraphs::free_state_graphs();
    let loaded = StateGraphList::with_loaded(|cell| cell.borrow().clone());
    out.line(&format!(
        "freed count={} graphs={}",
        loaded.count.get(),
        loaded.graphs.borrow().len()
    ));
}
