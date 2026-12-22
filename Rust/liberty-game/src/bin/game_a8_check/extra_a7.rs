use liberty_game::GameRandom;
use liberty_game::common::ClientId;
use liberty_game::common::FormattedText;
use liberty_game::common::ReputationGroupId;
use liberty_game::content::BribeOffer;
use liberty_game::content::KnowRecord;
use liberty_game::content::ReputationScale;
use liberty_game::content::RumorRecord;
use liberty_game::content::StoryState;
use liberty_game::content::bases::MissionOffer;
use liberty_game::content::bases::Offer;
use liberty_game::content::players::ContentPlayer;
use liberty_game::content::random_missions::Empathy;
use liberty_game::server::Reputations;
use std::any::Any;
use std::fmt::Write;

fn f(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn groups_of(list: &[ReputationGroupId]) -> String {
    list.iter()
        .map(|group| format!("{:08x}", group.value))
        .collect::<Vec<_>>()
        .join(" ")
}

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    if wanted("a7_offers") {
        offers(out);
    }
}

fn offers(out: &mut String) {
    out.push_str("[a7_offers]\n");
    super::extra_h3::ensure_bases();
    GameRandom::seed(61);
    let bases = super::extra_h3::all_bases();
    let mut groups: Vec<ReputationGroupId> = Vec::new();
    for base in bases.iter() {
        for npc in base.npcs.borrow().values() {
            let mut candidates = vec![npc.base.affiliation.get()];
            candidates.extend(npc.bribes.borrow().iter().map(|bribe| bribe.faction.get()));
            for group in candidates {
                if !groups.contains(&group) {
                    groups.push(group);
                }
            }
        }
    }
    let _ = writeln!(out, "groups {} [{}]", groups.len(), groups_of(&groups));
    for group in groups.iter() {
        let mut names = [ReputationGroupId::none(); 3];
        Empathy::get_resentful_groups(*group, &mut names, 3);
        let mut two = [ReputationGroupId::none(); 2];
        Empathy::get_resentful_groups(*group, &mut two, 2);
        let _ = writeln!(
            out,
            "resentful {:08x} [{}] [{}]",
            group.value,
            groups_of(&names),
            groups_of(&two)
        );
    }
    let player = ContentPlayer::new(ClientId::new(1));
    let mut vibe = 0;
    Reputations::alloc(&mut vibe, &FormattedText::new(), &FormattedText::new());
    player.base.reputation.set(vibe);
    let _ = writeln!(
        out,
        "player vibe {} {}",
        (player.base.reputation.get() >= 0) as i32,
        player.next_offer.get()
    );
    for (index, level) in [-0.95f32, -0.4, 0.0, 0.25, 0.59, 0.61, 0.95]
        .into_iter()
        .enumerate()
    {
        for (group_index, group) in groups.iter().enumerate() {
            let feeling = if group_index % 3 == index % 3 {
                level
            } else {
                -level * 0.5
            };
            Reputations::set_reputation(vibe, *group, feeling);
        }
        player.story_state.set(StoryState((index as i32) * 7));
        let bribes: Vec<String> = groups
            .iter()
            .map(|group| {
                f(Empathy::get_bribe_reputation(
                    vibe,
                    *group,
                    ReputationScale::FRIENDLY,
                ))
            })
            .collect();
        let _ = writeln!(
            out,
            "level {} {} bribe [{}]",
            index,
            f(level),
            bribes.join(" ")
        );
        for base in bases.iter() {
            for npc in base.npcs.borrow().values() {
                if npc.bribes.borrow().is_empty()
                    && npc.knows.borrow().is_empty()
                    && npc.rumors.borrow().is_empty()
                    && npc.missions.borrow().is_empty()
                {
                    continue;
                }
                let offer = Offer::new();
                npc.make_offer(&offer, &player);
                let content = offer.content.borrow().clone();
                let text = match content {
                    None => "none".to_string(),
                    Some(content) => {
                        let any = content as std::rc::Rc<dyn Any>;
                        if let Ok(bribe) = any.clone().downcast::<BribeOffer>() {
                            format!(
                                "bribe {:08x} {} {} {} [{}]",
                                bribe.faction.get().value,
                                bribe.cost.get(),
                                f(bribe.reputation.get()),
                                bribe.text_id.get().0,
                                groups_of(&bribe.resentful_groups.borrow())
                            )
                        } else if let Ok(know) = any.clone().downcast::<KnowRecord>() {
                            format!(
                                "know {} {} {} {}",
                                know.cost.get(),
                                know.knowledge.get().0,
                                know.text.get().0,
                                know.reputation_level.get().0
                            )
                        } else if let Ok(rumor) = any.clone().downcast::<RumorRecord>() {
                            format!(
                                "rumor {} {} {} [{}]",
                                rumor.first_story_state.get().0,
                                rumor.last_story_state.get().0,
                                rumor.reputation_level.get().0,
                                rumor
                                    .texts
                                    .borrow()
                                    .iter()
                                    .map(|text| text.0.to_string())
                                    .collect::<Vec<_>>()
                                    .join(" ")
                            )
                        } else if any.clone().downcast::<MissionOffer>().is_ok() {
                            "mission".to_string()
                        } else {
                            "other".to_string()
                        }
                    }
                };
                let _ = writeln!(
                    out,
                    " {:08x} {:08x} {}",
                    base.base_2.value,
                    npc.base.nickname.get().id,
                    text
                );
            }
        }
    }
    Reputations::free(vibe);
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}
