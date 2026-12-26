use crate::Scenario;
use crate::out::b;
use crate::out::d;
use crate::out::f;
use crate::out::line;
use crate::out::scenario;
use crate::out::t;
use crate::out::text;
use crate::out::v;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::ClientId;
use liberty_game::common::Costume;
use liberty_game::common::FormattedText;
use liberty_game::common::Gender;
use liberty_game::common::MissionVendorOfferDescription;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::CountedReference;
use liberty_game::content::IReferenceCounted;
use liberty_game::content::MissionCreationResult;
use liberty_game::content::MissionCreator;
use liberty_game::content::MissionParameters;
use liberty_game::content::SolarKind;
use liberty_game::content::StoryState;
use liberty_game::content::VectorSet;
use liberty_game::content::VoiceFlags;
use liberty_game::content::encounters::BattleEncounterDescription;
use liberty_game::content::encounters::EncounterDescription;
use liberty_game::content::encounters::EncounterRuleTable;
use liberty_game::content::encounters::EncounterShipGroups;
use liberty_game::content::encounters::EncounterText;
use liberty_game::content::players::ContentPlayer;
use liberty_game::content::random_missions::DestroyMissionCreator;
use liberty_game::content::random_missions::DestroyMissionInfo;
use liberty_game::content::random_missions::Empathy;
use liberty_game::content::random_missions::FactionNames;
use liberty_game::content::random_missions::FactionProperties;
use liberty_game::content::random_missions::MissionDifficulty;
use liberty_game::content::random_missions::RandomMissionInfo;
use liberty_game::content::random_missions::VignetteDecisionTree;
use liberty_game::content::random_missions::VignetteGenerator;
use liberty_game::content::random_missions::VignetteNode;
use liberty_game::content::random_missions::VignetteParameters;
use liberty_game::content::random_missions::VignetteShipChoice;
use liberty_game::content::random_missions::VignetteTables;
use liberty_game::content::random_missions::VignetteTreePath;
use liberty_game::content::random_missions::ZoneList;
use liberty_game::content::systems::SystemInfo;
use liberty_game::server::ControllersCreateParameters;
use liberty_game::server::ServerModule;
use liberty_game::server::space::StarSystems;
use liberty_game::server::space::StarSystemsZoneEnumerator;
use liberty_game::server::space::Zones;
use std::any::Any;
use std::rc::Rc;

const CLIENT: u32 = 7;

fn ensure_server() {
    if !ServerModule::is_loaded() {
        ServerModule::load();
    }
}

fn ensure_feelings() {
    thread_local! {
        static LOADED: std::cell::Cell<bool> = const { std::cell::Cell::new(false) };
    }
    if LOADED.with(|loaded| loaded.replace(true)) {
        return;
    }
    let mut ini = IniReader::new();
    if ContentData::open_ini(Some("InitialWorld.ini"), &mut ini) {
        Reputation::load_feelings(&mut ini);
        ini.close();
    }
}

fn ensure_player() -> Rc<ContentPlayer> {
    let client = ClientId::new(CLIENT);
    let module = ContentModule::current();
    let existing = module.players.borrow().get(&client).cloned();
    if let Some(player) = existing {
        return player;
    }
    let player = ContentPlayer::new(client);
    module.players.borrow_mut().insert(client, player.clone());
    player
}

fn tree() -> Rc<VignetteDecisionTree> {
    let generator = ContentModule::current()
        .vignette_generator
        .borrow()
        .clone()
        .expect("no vignette generator");
    (generator as Rc<dyn Any>)
        .downcast::<VignetteDecisionTree>()
        .expect("not a decision tree")
}

fn groups() -> Vec<ReputationGroupId> {
    FactionProperties::get_groups().base.borrow().clone()
}

fn ids(values: &[u32]) -> String {
    values
        .iter()
        .map(|value| format!("{value:08x}"))
        .collect::<Vec<_>>()
        .join(",")
}

fn group_ids(set: &Rc<VectorSet<ReputationGroupId>>) -> String {
    set.base
        .borrow()
        .iter()
        .map(|value| format!("{:08x}", value.value))
        .collect::<Vec<_>>()
        .join(",")
}

fn encounter_text(value: &Rc<dyn EncounterText>) -> String {
    let base = value.encounter_text_base();
    let parameters: Vec<String> = base
        .parameters
        .borrow()
        .iter()
        .map(|parameter| (*parameter as i32).to_string())
        .collect();
    format!("{} [{}]", base.string_id.get().0, parameters.join(","))
}

fn costume(value: &Costume) -> String {
    format!(
        "{:08x} {:08x} {:08x} {:08x}",
        value.head, value.body, value.left_hand, value.right_hand
    )
}

fn rm_tables(out: &mut String) {
    scenario(out, "rm-tables");
    for entry in MissionDifficulty::census_rank_difficulties() {
        line(
            out,
            &format!("rank {} {}", entry.story_state.0, f(entry.difficulty)),
        );
    }
    let module = ContentModule::current();
    for (rank, values) in module.rank_difficulty.borrow().iter() {
        let values: Vec<String> = values.iter().map(|value| f(*value)).collect();
        line(out, &format!("npc_rank {} {}", rank, values.join(" ")));
    }
    for (difficulty, money) in module.difficulty_money.borrow().iter() {
        line(out, &format!("money {} {}", f(*difficulty), money));
    }
    let empathy = module.empathy.borrow().clone();
    for (group, entry) in empathy.iter() {
        let events: Vec<String> = entry
            .events
            .borrow()
            .iter()
            .map(|value| f(*value))
            .collect();
        let rates: Vec<String> = entry
            .rates
            .borrow()
            .iter()
            .map(|rate| format!("{:08x}:{}", rate.group.get().value, f(rate.rate.get())))
            .collect();
        line(
            out,
            &format!(
                "empathy {:08x} {} | {}",
                group.value,
                events.join(" "),
                rates.join(" ")
            ),
        );
    }
    for group in groups() {
        let mut resentful = [ReputationGroupId::none(); 5];
        Empathy::get_resentful_groups(group, &mut resentful, 5);
        let resentful: Vec<String> = resentful
            .iter()
            .map(|value| format!("{:08x}", value.value))
            .collect();
        line(
            out,
            &format!("resentful {:08x} {}", group.value, resentful.join(" ")),
        );
        for event in 0..4 {
            let event = [
                liberty_game::content::EmpathyEvent::ObjectDestruction,
                liberty_game::content::EmpathyEvent::Success,
                liberty_game::content::EmpathyEvent::Failure,
                liberty_game::content::EmpathyEvent::Abortion,
            ][event];
            line(
                out,
                &format!(
                    " event {} {}",
                    event as i32,
                    f(Empathy::get_for_event(group, event))
                ),
            );
        }
        if let Some(properties) = FactionProperties::find(group) {
            let formations: Vec<String> = properties
                .formations
                .borrow()
                .iter()
                .map(|(key, value)| format!("{key:08x}:{value:08x}"))
                .collect();
            let goods: Vec<String> = properties
                .goods
                .borrow()
                .iter()
                .map(|good| format!("{:08x}", good.value))
                .collect();
            line(
                out,
                &format!(
                    " props {} {} {} {} {} {} {} | {} | {} | {}",
                    properties.jump_preference.get().0,
                    properties.legality.get() as i32,
                    b(properties.singular.get()),
                    properties.mc_costume.get(),
                    f(properties.scan.chance.get()),
                    b(properties.scan.announce.get()),
                    properties.scan.cargo.base.borrow().len(),
                    ids(&properties.npc_ships.borrow()),
                    ids(&properties.voices.borrow()),
                    formations.join(" ")
                ),
            );
            line(out, &format!(" goods {}", goods.join(" ")));
            for value in properties.costumes.borrow().iter() {
                line(out, &format!(" costume {}", costume(value)));
            }
        }
        if let Some(names) = FactionNames::find(group) {
            let texts: Vec<String> = names
                .texts
                .borrow()
                .iter()
                .map(|value| value.0.to_string())
                .collect();
            let ranks: Vec<String> = names
                .rank_designations
                .borrow()
                .iter()
                .map(|value| value.0.to_string())
                .collect();
            let ranges = |range: &Rc<liberty_game::content::random_missions::NameRange>| -> String {
                let parts: Vec<String> = range
                    .ranges
                    .borrow()
                    .iter()
                    .map(|(first, last)| format!("{}-{}", first.0, last.0))
                    .collect();
                format!("{}:{}", range.count.get(), parts.join(","))
            };
            line(
                out,
                &format!(
                    " names {:08x} {} {} {} {} {} | {} | {}",
                    names.group.get().value,
                    names.short_name.get().0,
                    names.large_ship_designation.get().0,
                    names.first_middle_rank.get(),
                    names.first_high_rank.get(),
                    ranks.join(","),
                    texts.join(","),
                    b(names.male_names.empty())
                ),
            );
            line(
                out,
                &format!(
                    " ranges {} {} {} {} {}",
                    ranges(&names.female_names),
                    ranges(&names.male_names),
                    ranges(&names.last_names),
                    ranges(&names.formation_designations),
                    ranges(&names.large_ship_names)
                ),
            );
            for rank in [-1, 0, 1, 5, 10, 15, 20, 30] {
                line(
                    out,
                    &format!(
                        " rank_desig {} {}",
                        rank,
                        names.get_rank_designation(rank).0
                    ),
                );
            }
            for index in 0..8 {
                line(out, &format!(" text {} {}", index, names.get_text(index).0));
            }
        }
    }
}

fn dump_node(out: &mut String, node: &Rc<VignetteNode>) {
    let data = &node.data;
    let difficulty = data.difficulty.get();
    let ranges: Vec<String> = node
        .ranges
        .ranges
        .borrow()
        .iter()
        .map(|range| format!("{}:{}", f(range.low), f(range.high)))
        .collect();
    line(
        out,
        &format!(
            "node {:08x} {:08x} p[{}] c[{}] {} w {} d {}:{} z {} r {}",
            node.id.get(),
            node.nickname.get().id,
            ids(&node.parents.borrow()),
            ids(&node.children.borrow()),
            b(node.implemented.get()),
            f(data.weight.get()),
            f(difficulty.low),
            f(difficulty.high),
            data.zone_types.get().0,
            ranges.join(" ")
        ),
    );
    line(
        out,
        &format!(" offer_groups {}", group_ids(&data.offer_groups)),
    );
    line(
        out,
        &format!(" hostile_groups {}", group_ids(&data.hostile_groups)),
    );
    for text in data.offer_texts.borrow().iter() {
        let lines: Vec<String> = text
            .lines
            .borrow()
            .iter()
            .map(|offer| {
                let parameters: Vec<String> = offer
                    .parameters
                    .borrow()
                    .iter()
                    .map(|parameter| (*parameter as i32).to_string())
                    .collect();
                format!(
                    "{}/{}/{}",
                    offer.string_id.get().0,
                    offer.grammatical_number.get() as i32,
                    parameters.join(",")
                )
            })
            .collect();
        line(
            out,
            &format!(" offer {} {}", b(text.append_mode.get()), lines.join(" ")),
        );
    }
    for (kind, value) in data.objective_texts.base.borrow().iter() {
        line(
            out,
            &format!(" objective {} {}", *kind as i32, encounter_text(value)),
        );
    }
    line(
        out,
        &format!(
            " failure {} reward {}",
            encounter_text(&data.failure_text),
            encounter_text(&data.reward_text)
        ),
    );
    for comm in data.comm_sequence.borrow().iter() {
        let lines: Vec<String> = comm
            .lines
            .borrow()
            .iter()
            .map(|(speaker, text)| format!("{}:{}", *speaker as i32, text))
            .collect();
        line(
            out,
            &format!(
                " comm {} {} {} {} {}",
                comm.event.get() as i32,
                comm.audience.get() as i32,
                f(comm.min_delay.get()),
                f(comm.max_delay.get()),
                lines.join(" | ")
            ),
        );
    }
}

fn rm_tree(out: &mut String) {
    scenario(out, "rm-tree");
    let tree = tree();
    line(
        out,
        &format!(
            "tree {} root {:08x} leaves {}",
            b(tree.built.get()),
            tree.root.get(),
            ids(&tree.leaves.borrow())
        ),
    );
    let nodes: Vec<Rc<VignetteNode>> = tree.nodes.borrow().values().cloned().collect();
    for node in nodes {
        dump_node(out, &node);
    }
}

fn difficulties() -> Vec<f32> {
    let mut values = vec![
        -1.0, 0.0, 0.01, 0.1, 0.25, 0.5, 0.75, 0.9, 0.900376, 0.95, 1.0, 1.5, 2.0, 3.0, 4.5, 6.0,
        8.0, 10.0, 12.5, 15.0, 20.0, 25.0, 30.0, 40.0, 50.0, 64.0, 80.0, 99.0, 100.0, 150.0,
    ];
    for index in 0..40 {
        values.push(index as f32 * 2.7 + 0.13);
    }
    values
}

fn rm_math(out: &mut String) {
    scenario(out, "rm-math");
    for difficulty in difficulties() {
        line(
            out,
            &format!(
                "diff {} reward {} level {}",
                f(difficulty),
                VignetteTables::get_mission_reward(difficulty),
                f(VignetteDecisionTree::difficulty_level(difficulty))
            ),
        );
    }
    for state in 0..80 {
        line(
            out,
            &format!(
                "rank_state {} {}",
                state,
                f(MissionDifficulty::find_rank_difficulty(StoryState(state)))
            ),
        );
    }
    for value in [
        -2.0f32, -1.0, -0.95, -0.9, -0.5, 0.0, 0.3, 0.9, 0.900001, 0.95, 1.0, 3.0,
    ] {
        line(
            out,
            &format!("clamp {} {}", f(value), f(Empathy::clamp_reputation(value))),
        );
    }
    GameRandom::seed(5);
    let curves: Vec<String> = (0..40)
        .map(|_| d(f64::from(MissionDifficulty::random_curve())))
        .collect();
    line(out, &format!("curve {}", curves.join(" ")));
}

fn rm_choices(out: &mut String) {
    scenario(out, "rm-choices");
    GameRandom::seed(7);
    for group in groups() {
        let mut parts = Vec::new();
        for difficulty in [
            0.2f32, 0.6, 1.0, 1.7, 2.5, 4.0, 6.0, 9.0, 14.0, 20.0, 30.0, 45.0, 70.0,
        ] {
            let choice = VignetteShipChoice::new_rank_count(-5, -5);
            VignetteTables::pick_ship_choice(&choice, difficulty, group);
            parts.push(format!("{}x{}", choice.rank.get(), choice.count.get()));
        }
        line(
            out,
            &format!("choice {:08x} {}", group.value, parts.join(" ")),
        );
    }
    GameRandom::seed(17);
    let kinds_list: [&[SolarKind]; 6] = [
        &[],
        &[SolarKind::Big],
        &[SolarKind::Defensive],
        &[SolarKind::Big, SolarKind::Defensive],
        &[SolarKind::Defensive, SolarKind::Big],
        &[SolarKind::KillableNeutral],
    ];
    for kinds in kinds_list {
        let set = VectorSet::new();
        for kind in kinds {
            set.add_unique(kind);
        }
        let picks: Vec<String> = (0..6)
            .map(|_| match VignetteTables::pick_solar_formation(&set) {
                Some(formation) => format!("{:08x}", formation.nickname.get().id),
                None => "none".to_string(),
            })
            .collect();
        line(
            out,
            &format!("solar_formation {} {}", kinds.len(), picks.join(" ")),
        );
    }
    GameRandom::seed(13);
    for group in groups() {
        let Some(properties) = FactionProperties::find(group) else {
            continue;
        };
        let mut voices = Vec::new();
        for flags in [VoiceFlags::Male, VoiceFlags::Female, VoiceFlags::None] {
            let mut voice: u32 = 0xdead;
            properties.pick_voice(flags, &mut voice);
            voices.push(format!("{voice:08x}"));
        }
        let mut gender = Gender::None;
        properties.pick_gender(&mut gender);
        let mut male = Costume::new();
        properties.pick_costume(Gender::Male, &mut male);
        let mut female = Costume::new();
        properties.pick_costume(Gender::Female, &mut female);
        let mut formation: u32 = 0xbeef;
        properties.get_formation(
            liberty_game::content::ShipClasses::fighters(),
            &mut formation,
        );
        line(
            out,
            &format!(
                "picks {:08x} {} {} {:08x} | {} | {}",
                group.value,
                voices.join(" "),
                gender as i32,
                formation,
                costume(&male),
                costume(&female)
            ),
        );
    }
}

fn rm_names(out: &mut String) {
    scenario(out, "rm-names");
    GameRandom::seed(11);
    for group in groups() {
        let Some(names) = FactionNames::find(group) else {
            continue;
        };
        let mut parts = Vec::new();
        if !names.male_names.empty() && !names.last_names.empty() {
            for index in 0..6 {
                let (first, last) = names.pick_name(Gender::Male, index % 2 == 0);
                parts.push(format!("m{}/{}", first.0, last.0));
            }
        }
        if !names.female_names.empty() && !names.last_names.empty() {
            for index in 0..4 {
                let (first, last) = names.pick_name(Gender::Female, index != 1);
                parts.push(format!("f{}/{}", first.0, last.0));
            }
        }
        if !names.last_names.empty() {
            for _ in 0..3 {
                parts.push(format!("l{}", names.pick_last_name(Gender::Male, true).0));
            }
        }
        if !names.formation_designations.empty() {
            for index in 0..5 {
                let mut designation = StringId(9);
                let mut number = -3;
                names.pick_formation(&mut designation, &mut number, index != 2);
                parts.push(format!("w{}/{}", designation.0, number));
            }
        }
        if !names.large_ship_names.empty() {
            for index in 0..4 {
                let mut name = StringId(9);
                names.pick_large_ship_name(&mut name, index != 3);
                parts.push(format!("s{}", name.0));
            }
        }
        line(
            out,
            &format!(
                "names {:08x} {} used {} {} {}",
                group.value,
                parts.join(" "),
                names.names_used.count(),
                names.formations_used.count(),
                names.large_ships_used.count()
            ),
        );
    }
    for group in groups() {
        let Some(names) = FactionNames::find(group) else {
            continue;
        };
        if !names.last_names.empty() && !names.male_names.empty() {
            let (first, last) = names.pick_name(Gender::Male, true);
            names.release_name(first, last, true);
            names.release_name(first, last, true);
        }
        if !names.formation_designations.empty() {
            names.use_formation(StringId(77), 3);
            names.release_formation(StringId(77), 3, true);
        }
        line(
            out,
            &format!(
                "released {:08x} {} {} {}",
                group.value,
                names.names_used.count(),
                names.formations_used.count(),
                names.large_ships_used.count()
            ),
        );
    }
}

fn dump_table(out: &mut String, label: &str, table: &Rc<EncounterRuleTable>) {
    let entries: Vec<String> = table
        .base
        .borrow()
        .iter()
        .map(|(kind, objective)| match objective {
            Some(objective) => {
                let text: Rc<dyn EncounterText> = objective.clone();
                format!(
                    "{}={}/{}",
                    *kind as i32,
                    objective.get_kind() as i32,
                    encounter_text(&text)
                )
            }
            None => format!("{}=null", *kind as i32),
        })
        .collect();
    line(out, &format!("  table {} {}", label, entries.join(" ")));
}

fn dump_groups(out: &mut String, label: &str, groups: &Rc<EncounterShipGroups>) {
    for group in groups.base.borrow().iter() {
        let system = group
            .system
            .borrow()
            .as_ref()
            .map_or(SystemId::none(), |system| system.get_id());
        line(
            out,
            &format!(
                "  {} group {} {} {} {} {} {} {:08x} {:08x}",
                label,
                b(group.required.get()),
                b(group.ends_ship_objectives.get()),
                group.spawn_kind.get() as i32,
                group.spawn_value.get(),
                t(group.transform.get()),
                f(group.attitude.get()),
                group.formation.get().id,
                system.value
            ),
        );
        for ship in group.ships.borrow().iter() {
            let name = ship.name.borrow().as_ref().map_or("-".to_string(), |name| {
                format!(
                    "{} {} {}",
                    text(&name.name),
                    text(&name.call_sign),
                    name.gender.get() as i32
                )
            });
            line(
                out,
                &format!(
                    "   ship {} {} {:08x} {:08x} {} {} {}",
                    ship.base.nickname.borrow(),
                    b(ship.base.random_name.get()),
                    ship.npc.affiliation.get().value,
                    ship.npc.npc_ship_archetype.get().id,
                    b(ship.is_target.get()),
                    ship.role.get() as i32,
                    name
                ),
            );
            for part in ship.parts.borrow().iter() {
                let loot = &part.base.loot;
                let critical = part
                    .critical_loot
                    .borrow()
                    .as_ref()
                    .map_or(-1, |critical| critical.description_index.get());
                line(
                    out,
                    &format!(
                        "    part {} {} {} {:08x} {} {} {} {:08x} {} {}",
                        part.kind.get() as i32,
                        part.goal.get() as i32,
                        critical,
                        loot.archetype_id.get().value,
                        loot.count.get(),
                        f(loot.hit_points_fraction.get()),
                        b(loot.can_ai_tractor.get()),
                        loot.system.get().value,
                        b(part.base.relative_position.get()),
                        v(part.base.relative_offset.get())
                    ),
                );
            }
        }
    }
}

fn dump_encounter(out: &mut String, description: &Rc<dyn EncounterDescription>) {
    let base = description.encounter_description_base();
    let system = base
        .system
        .borrow()
        .as_ref()
        .map_or(SystemId::none(), |system| system.get_id());
    line(
        out,
        &format!(
            " encounter {} {} {} {} {:08x} {:08x} {} {} {} {} {} {:08x}",
            base.kind as i32,
            base.mc_costume.get(),
            base.voice.get(),
            base.offer_base.get().value,
            base.offer_group.get().value,
            base.enemy_group.get().value,
            f(base.level.get()),
            base.reward.get(),
            f(base.reputation_hit.get()),
            f(base.reputation_reward.get()),
            base.mission_type.get().0,
            system.value
        ),
    );
    line(out, &format!("  title {}", text(&base.title)));
    line(
        out,
        &format!(
            "  reward {} failure {}",
            encounter_text(&base.reward_text),
            encounter_text(&base.failure_text)
        ),
    );
    let Ok(battle) = (description.clone() as Rc<dyn Any>).downcast::<BattleEncounterDescription>()
    else {
        return;
    };
    let npc = &battle.npc;
    line(
        out,
        &format!(
            "  npc {} {} {} {:08x}",
            text(&npc.name),
            text(&npc.call_sign),
            npc.gender.get() as i32,
            npc.affiliation.get().value
        ),
    );
    let spawner = battle.spawner.encounter_spawner_base();
    line(out, &format!("  spawner {}", b(spawner.active.get())));
    for condition in spawner.conditions.borrow().iter() {
        let lines: Vec<String> = condition
            .base
            .base
            .lines
            .borrow()
            .iter()
            .map(|comm| {
                let any: Rc<dyn Any> = comm.clone();
                match any.downcast::<liberty_game::content::encounters::EncounterCommLine>() {
                    Ok(comm) => format!(
                        "{}>{}:{}",
                        comm.speaker.get() as i32,
                        comm.audience.get() as i32,
                        comm.line.borrow()
                    ),
                    Err(_) => "?".to_string(),
                }
            })
            .collect();
        line(
            out,
            &format!(
                "  condition {} {} {} {}",
                condition.event.get() as i32,
                f(condition.delay.get()),
                b(condition.started.get()),
                lines.join(" | ")
            ),
        );
    }
    dump_table(out, "spawner", &spawner.table);
    dump_table(out, "pre", &battle.pre_battle.base.base.table);
    dump_table(out, "solars", &battle.main_solars.base.table);
    dump_table(
        out,
        "main",
        &battle.main_battle.battle_ship_spawner_base().base.table,
    );
    line(
        out,
        &format!(
            "  pre {} {} {} {}",
            b(battle.pre_battle.base.base.active.get()),
            v(battle.pre_battle.base.position.get()),
            battle.pre_battle.end_kind.get() as i32,
            battle.pre_battle.end_value.get()
        ),
    );
    dump_groups(out, "pre", &battle.pre_battle.base.groups);
    line(
        out,
        &format!(
            "  solars {} {}",
            b(battle.main_solars.base.active.get()),
            v(battle.main_solars.position.get())
        ),
    );
    for group in battle.main_solars.groups.borrow().iter() {
        let solar = &group.base;
        let killable = group
            .solar
            .borrow()
            .as_ref()
            .map_or(0, |solar| solar.nickname.get().id);
        line(
            out,
            &format!(
                "   solar {} {:08x} {} {:08x} {:08x} {} {} {} {} {} {:08x} {:08x}",
                solar.name.borrow(),
                solar.faction.get().value,
                t(solar.transform.get()),
                solar.archetype.get().value,
                solar.loadout.get(),
                b(solar.has_pilot.get()),
                f(group.attitude.get()),
                b(group.is_target.get()),
                group.hit_points.get(),
                group.kind.get() as i32,
                group.system.get().value,
                killable
            ),
        );
    }
    let main = battle.main_battle.battle_ship_spawner_base();
    line(
        out,
        &format!(
            "  main {} {}",
            b(main.base.active.get()),
            v(main.position.get())
        ),
    );
    dump_groups(out, "main", &main.groups);
}

fn path_text(path: &Rc<VignetteTreePath>) -> String {
    path.base
        .borrow()
        .iter()
        .map(|step| if *step { '1' } else { '0' })
        .collect()
}

fn mission_zones(system: &Rc<SystemInfo>) -> Vec<u32> {
    let zones = ZoneList::new();
    let enumerator: Rc<dyn StarSystemsZoneEnumerator> = zones.clone();
    StarSystems::enumerate_zones(system.get_id(), &enumerator);
    let list = zones.zones.borrow().clone();
    list.into_iter()
        .filter(|zone| {
            system
                .find_zone(*zone)
                .is_some_and(|found| found.lawful_missions.get() || found.unlawful_missions.get())
        })
        .collect()
}

fn rm_vignettes(out: &mut String) {
    scenario(out, "rm-vignettes");
    ensure_server();
    ensure_feelings();
    let tree = tree();
    let systems: Vec<Rc<SystemInfo>> = SystemInfo::get_all().values().cloned().collect();
    let factions = groups();
    let mut case: i32 = 0;
    for system in systems {
        system.load(false);
        let zones = mission_zones(&system);
        for (zone_index, zone) in zones.iter().enumerate() {
            if zone_index % 3 != 0 {
                continue;
            }
            case = case.wrapping_add(1);
            GameRandom::seed(case.wrapping_mul(7919));
            let found = system.find_zone(*zone).expect("zone");
            let lawful = found.lawful_missions.get();
            let offer = factions[GameRandom::index(factions.len() as i32) as usize];
            let mut population = None;
            Zones::get_population(*zone, &mut population);
            let enemies = VectorSet::new();
            if let Some(population) = &population {
                DestroyMissionCreator::add_enemy_groups(population, offer, &enemies);
            }
            let enemy_list = enemies.base.borrow().clone();
            let enemy = if enemy_list.is_empty() {
                factions[GameRandom::index(factions.len() as i32) as usize]
            } else {
                enemy_list[GameRandom::element_index(&enemy_list) as usize]
            };
            let difficulty = GameRandom::next_single() * 40.0 + 0.5;
            let parameters = VignetteParameters::new();
            parameters.offer_group.set(offer);
            parameters.enemy_group.set(enemy);
            parameters
                .reward
                .set(VignetteTables::get_mission_reward(difficulty).max(1));
            parameters.reputation_reward.set(0.15);
            parameters.reputation_hit.set(-0.15);
            parameters
                .offer_base
                .set(liberty_game::common::BaseId { value: 0x1234 });
            parameters.difficulty.set(difficulty);
            parameters.zone.set(*zone);
            parameters.position.set(Zones::get_position(*zone));
            parameters.player.set(ClientId::new(CLIENT));
            parameters.system.set(system.get_id());
            let description: Rc<CountedReference<dyn EncounterDescription>> =
                CountedReference::new();
            let path = VignetteTreePath::new();
            let created = tree.create(&parameters, &description, &path);
            let population_count = population
                .as_ref()
                .map_or(-1, |population| population.base.borrow().len() as i32);
            line(
                out,
                &format!(
                    "case {} {:08x} {:08x} {} {:08x} {:08x} {} {} {} path {} pop {} enemies {}",
                    case,
                    system.get_id().value,
                    zone,
                    b(lawful),
                    offer.value,
                    enemy.value,
                    f(difficulty),
                    parameters.reward.get(),
                    b(created),
                    path_text(&path),
                    population_count,
                    enemy_list.len()
                ),
            );
            if let Some(encounter) = description.object.borrow().clone() {
                dump_encounter(out, &encounter);
            }
            description.release();
            line(out, &format!(" after {}", GameRandom::next(1000000)));
        }
    }
    line(
        out,
        &format!(
            "counts {} {}",
            ContentModule::current().vignette_ship_count.get(),
            ContentModule::current().vignette_solar_count.get()
        ),
    );
}

fn dump_info(out: &mut String, info: &Rc<DestroyMissionInfo>) {
    let base = info.random_mission_info_base();
    line(
        out,
        &format!(
            " info {} {:08x} {:08x} {:08x} {} {} {} {} {} {} {} {} {} {:08x} {} seed {} path {} encounters {}",
            base.player.get().value,
            base.system.get().value,
            base.offer_group.get().value,
            base.enemy_group.get().value,
            base.offer_base.get().value,
            base.reward.get(),
            f(base.reputation_reward.get()),
            f(base.reputation_hit.get()),
            f(base.time_limit),
            f(base.difficulty.get()),
            base.jump_preference.get().0,
            v(info.objective_position.get()),
            info.reference_count(),
            info.objective_zone.get(),
            info.encounters.borrow().len(),
            info.random_seed.get(),
            path_text(&info.tree_path),
            info.encounters.borrow().len()
        ),
    );
    line(out, &format!(" text {}", text(&base.text)));
    for encounter in info.encounters.borrow().iter() {
        dump_encounter(out, &encounter.required());
    }
}

fn rm_offers(out: &mut String) {
    scenario(out, "rm-offers");
    ensure_server();
    ensure_feelings();
    let player = ensure_player();
    let bases: Vec<Rc<liberty_game::content::bases::BaseInfo>> = ContentModule::current()
        .base_infos
        .borrow()
        .values()
        .cloned()
        .collect();
    let mut case: i32 = 0;
    for (base_index, base) in bases.iter().enumerate() {
        if base_index % 2 != 0 {
            continue;
        }
        let mut system = SystemId::none();
        liberty_game::server::GameApi::get_system(&mut system, base.base_2);
        if SystemInfo::get(system).is_none() {
            continue;
        }
        player.set_system(system);
        let factions: Vec<ReputationGroupId> = base
            .factions
            .base
            .borrow()
            .iter()
            .map(|(faction, _)| faction.faction.get())
            .filter(|faction| FactionProperties::find(*faction).is_some())
            .collect();
        for faction in factions.iter().take(2) {
            for difficulty in [0.8f32, 6.0, 30.0] {
                case = case.wrapping_add(1);
                GameRandom::seed(case.wrapping_mul(104729));
                let creator = DestroyMissionCreator::new();
                let parameters = MissionParameters {
                    client: ClientId::new(CLIENT),
                    base_2: base.base_2,
                    faction: *faction,
                    difficulty,
                };
                let mut create_parameters: Option<Rc<dyn ControllersCreateParameters>> = None;
                let result = creator.create(parameters, &mut create_parameters);
                line(
                    out,
                    &format!(
                        "offer {} {} {:08x} {:08x} {} result {}",
                        case,
                        base.base_2.value,
                        system.value,
                        faction.value,
                        f(difficulty),
                        result as i32
                    ),
                );
                let info = create_parameters.clone().map(|parameters| {
                    (parameters as Rc<dyn Any>)
                        .downcast::<DestroyMissionInfo>()
                        .expect("info")
                });
                if let Some(info) = &info {
                    dump_info(out, info);
                    if result == MissionCreationResult::Created {
                        let description = MissionVendorOfferDescription::new();
                        creator.describe(create_parameters.as_ref(), &description);
                        line(
                            out,
                            &format!(
                                " describe {} {} {} {} | {} | {} | {}",
                                description.base_2.get().value,
                                description.mission_type.get().0,
                                description.reward.get(),
                                description.client.get().value,
                                text(&description.destination),
                                text(&description.title),
                                text(&description.text)
                            ),
                        );
                        let reason = FormattedText::new();
                        let accepted = creator.accept(&reason);
                        line(out, &format!(" accept {} {}", b(accepted), text(&reason)));
                        let mut saved = String::new();
                        info.save(&mut saved);
                        line(out, &format!(" save {}", saved.replace("\r\n", "|")));
                        let mut file = String::from("[RandomMission]\r\n");
                        file.push_str(&saved);
                        let mut ini = IniReader::new();
                        ini.open_text(file.as_bytes());
                        let loader = DestroyMissionCreator::new();
                        let mut loaded: Option<Rc<dyn ControllersCreateParameters>> = None;
                        let ok = loader.load(&mut ini, &mut loaded, ClientId::new(CLIENT));
                        line(out, &format!(" load {}", b(ok)));
                        if let Some(loaded_info) = loaded.map(|parameters| {
                            (parameters as Rc<dyn Any>)
                                .downcast::<DestroyMissionInfo>()
                                .expect("info")
                        }) {
                            dump_info(out, &loaded_info);
                        }
                        loader.release();
                    }
                }
                creator.release();
                line(
                    out,
                    &format!(
                        " after {} zones {}",
                        GameRandom::next(1000000),
                        ContentModule::current().objective_zones.base.borrow().len()
                    ),
                );
            }
        }
    }
    let mut unloaded: Vec<String> = ContentModule::current()
        .loaded_systems
        .borrow()
        .iter()
        .map(|system| format!("{:08x}", system.value))
        .collect();
    unloaded.sort();
    line(out, &format!("pending {}", unloaded.join(" ")));
    liberty_game::content::random_missions::MissionBoard::unload_pending_systems();
    line(
        out,
        &format!(
            "pending {}",
            ContentModule::current().loaded_systems.borrow().len()
        ),
    );
}

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    let scenarios: [Scenario; 6] = [
        ("rm-tables", rm_tables),
        ("rm-tree", rm_tree),
        ("rm-math", rm_math),
        ("rm-choices", rm_choices),
        ("rm-names", rm_names),
        ("rm-vignettes", rm_vignettes),
    ];
    for (name, run) in scenarios {
        if wanted(name) {
            run(out);
        }
    }
    if wanted("rm-offers") {
        rm_offers(out);
    }
}
