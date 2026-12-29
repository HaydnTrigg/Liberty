use crate::GameRandom;
use crate::common::BehaviorOfferKind;
use crate::common::CharacterBehaviorDescription;
use crate::common::FormattedText;
use crate::common::NicknameId;
use crate::common::OfferResponseType;
use crate::common::Posture;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::SequenceScriptType;
use crate::common::StringId;
use crate::content::BribeOffer;
use crate::content::KnowRecord;
use crate::content::MissionCreateInfo;
use crate::content::OfferReputationLevel;
use crate::content::ReputationInstance;
use crate::content::RumorRecord;
use crate::content::ScriptSegment;
use crate::content::VisitedMissionState;
use crate::content::bases::Character;
use crate::content::bases::GenericScripts;
use crate::content::bases::MissionOffer;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::DestroyMissionInfo;
use crate::content::random_missions::MissionDifficulty;
use crate::content::random_missions::RandomMissionInfo;
use crate::server::BarLines;
use crate::server::Reputations;
use crate::server::SessionSettings;
use crate::server::bases::Gameflow;
use crate::server::players::Player;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::rc::Rc;

pub struct CharacterScripts;

impl CharacterScripts {
    const IDS_KNOWLEDGE_INFORMATION: StringId = StringId(16126);
    const IDS_KNOWLEDGE_OFFER: StringId = StringId(16125);
    pub fn add_script_string(
        behavior: &Rc<CharacterBehaviorDescription>,
        script: Option<&str>,
        r#type: SequenceScriptType,
    ) {
        if let Some(script) = script
            && !script.is_empty()
        {
            behavior.add_string(Some(script), r#type);
        }
    }
    pub fn add_script(
        behavior: &Rc<CharacterBehaviorDescription>,
        segment: ScriptSegment,
        character: &Rc<Character>,
        posture: Posture,
        r#type: SequenceScriptType,
    ) {
        CharacterScripts::add_script_string(
            behavior,
            GenericScripts::get(
                segment,
                character.gender.get(),
                posture,
                character.voice.get(),
            )
            .as_deref(),
            r#type,
        );
    }
    pub fn start_character_script(character: &Rc<Character>) {
        if character.placement.get() != -1 {
            character.set_behavior(CharacterScripts::create_character_script(character));
        }
    }
    fn random_percent() -> u32 {
        GameRandom::next(101) as u32
    }
    fn is_dealer(fixture_type: &str) -> bool {
        eq_ignore_case("trader", fixture_type)
            || eq_ignore_case("shipdealer", fixture_type)
            || eq_ignore_case("equipment", fixture_type)
    }
    fn is_bartender(fixture_type: &str) -> bool {
        eq_ignore_case("bartender", fixture_type)
    }
    fn add_first_meeting_scripts(
        behavior: &Rc<CharacterBehaviorDescription>,
        character: &Rc<Character>,
        posture: Posture,
        fixture_type: &str,
    ) {
        if CharacterScripts::is_bartender(fixture_type) {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::W01bB,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::W03bB,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::W04bP,
                character,
                posture,
                SequenceScriptType::Next,
            );

            let news = CharacterScripts::random_percent() < 25;
            if SessionSettings::current().bar_lines == BarLines::SinglePlayer && news {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D01aN,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D02aP,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D04bB,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D05aP,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            } else {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D01aN,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D02aPm,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            }

            if CharacterScripts::random_percent() < 20 {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::W02aF,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            }
        } else if !CharacterScripts::is_dealer(fixture_type) {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::W01cG,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::W04cP,
                character,
                posture,
                SequenceScriptType::Next,
            );

            let news = CharacterScripts::random_percent() < 25;
            if SessionSettings::current().bar_lines == BarLines::SinglePlayer && news {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D01aN,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D02aP,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D04aG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D05aP,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            } else {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D01aN,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D02aPm,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            }

            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D06aG,
                character,
                posture,
                SequenceScriptType::Next,
            );

            let faction = ContentPlayer::require(character.client.get())
                .required_base()
                .local_faction
                .get();
            if faction == character.affiliation.get() {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D07aG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            } else {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D07bG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            }
        }
    }
    fn add_approach_scripts(
        behavior: &Rc<CharacterBehaviorDescription>,
        character: &Rc<Character>,
        posture: Posture,
    ) {
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::A01aG,
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::A02dG,
            character,
            posture,
            SequenceScriptType::Next,
        );
    }
    fn add_hostile_scripts(
        behavior: &Rc<CharacterBehaviorDescription>,
        character: &Rc<Character>,
        posture: Posture,
        meetings: i32,
    ) {
        if meetings == 0 {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::A01aG,
                character,
                posture,
                SequenceScriptType::Next,
            );
        }
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::A02cG,
            character,
            posture,
            SequenceScriptType::Next,
        );
        if meetings != 0 {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::A03aG,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::A04aG,
                character,
                posture,
                SequenceScriptType::Next,
            );
        }
    }
    fn add_repeat_scripts(
        behavior: &Rc<CharacterBehaviorDescription>,
        character: &Rc<Character>,
        posture: Posture,
        meetings: i32,
    ) {
        if character.talk_count.get() != 0 {
            CharacterScripts::add_script(
                behavior,
                if SessionSettings::current().bar_lines == BarLines::SinglePlayer {
                    ScriptSegment::D01fG
                } else {
                    ScriptSegment::D01fGm
                },
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D02dP,
                character,
                posture,
                SequenceScriptType::Next,
            );
        } else if SessionSettings::current().bar_lines == BarLines::Multiplayer {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D01kGm,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D05bP,
                character,
                posture,
                SequenceScriptType::Next,
            );
        } else if meetings > 1 {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D01kG,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D05bP,
                character,
                posture,
                SequenceScriptType::Next,
            );
        } else {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D01hG,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D02eP,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D03aN,
                character,
                posture,
                SequenceScriptType::Next,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D05bP,
                character,
                posture,
                SequenceScriptType::Next,
            );
        }
    }
    fn add_meeting_scripts(
        behavior: &Rc<CharacterBehaviorDescription>,
        character: &Rc<Character>,
        posture: Posture,
        meetings: i32,
    ) -> bool {
        let fixture_type = character.fixture();
        if CharacterScripts::is_dealer(&fixture_type) {
            return true;
        }

        if CharacterScripts::is_bartender(&fixture_type) {
            CharacterScripts::add_repeat_scripts(behavior, character, posture, meetings);
            return true;
        }

        let player = ContentPlayer::require(character.client.get());
        let mut mission_state = VisitedMissionState::None;
        player.get_vnpc_state(
            player.required_base().base_2,
            character.nickname.get(),
            &mut mission_state,
        );

        if mission_state == VisitedMissionState::None {
            CharacterScripts::add_repeat_scripts(behavior, character, posture, meetings);
        } else if mission_state == VisitedMissionState::Running {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::D01dG,
                character,
                posture,
                SequenceScriptType::Next,
            );
            return false;
        } else if SessionSettings::current().bar_lines == BarLines::SinglePlayer {
            if mission_state == VisitedMissionState::Succeeded {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D01cG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D05bP,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            } else {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D01bG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::D02bP,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            }
        }
        true
    }
    fn describe_bribe(text: &Rc<FormattedText>, bribe: &Rc<BribeOffer>) {
        text.begin_mad_lib(bribe.text_id.get());
        text.append_reputation_group(bribe.faction.get());
        text.append_int(bribe.cost.get());

        let resentful_groups = bribe.resentful_groups.borrow().clone();
        let mut faction_index = 0;
        while faction_index < 3 && resentful_groups[faction_index] != ReputationGroupId::none() {
            text.append_reputation_group(resentful_groups[faction_index]);
            faction_index += 1;
        }
    }
    fn describe_knowledge(behavior: &Rc<CharacterBehaviorDescription>, know: &Rc<KnowRecord>) {
        behavior
            .offer_information
            .begin_mad_lib(CharacterScripts::IDS_KNOWLEDGE_INFORMATION);
        behavior
            .offer_information
            .append_string(know.knowledge.get());

        behavior
            .offer_text
            .begin_mad_lib(CharacterScripts::IDS_KNOWLEDGE_OFFER);
        behavior.offer_text.append_string(know.text.get());
        behavior.offer_text.append_int(know.cost.get());
    }
    fn add_bribe_scripts(
        character: &Rc<Character>,
        behavior: &Rc<CharacterBehaviorDescription>,
        posture: Posture,
        bribe: &Rc<BribeOffer>,
    ) {
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F01fG,
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F02aP,
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::C01aR,
            character,
            posture,
            SequenceScriptType::Offer,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F07aP,
            character,
            posture,
            SequenceScriptType::Accepted,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F07cP,
            character,
            posture,
            SequenceScriptType::Declined,
        );

        let mut cash = 0;
        Player::inspect_cash(character.client.get(), &mut cash);

        let cannot_pay = (cash as u32) < bribe.cost.get();
        CharacterScripts::add_script(
            behavior,
            if cannot_pay {
                ScriptSegment::F08dR
            } else {
                ScriptSegment::F10aR
            },
            character,
            posture,
            SequenceScriptType::Accepted,
        );
        CharacterScripts::add_script(
            behavior,
            if SessionSettings::current().bar_lines == BarLines::SinglePlayer {
                ScriptSegment::F10bR
            } else {
                ScriptSegment::F10bRm
            },
            character,
            posture,
            SequenceScriptType::Declined,
        );
        CharacterScripts::describe_bribe(&behavior.offer_text, bribe);
    }
    fn add_knowledge_scripts(
        character: &Rc<Character>,
        behavior: &Rc<CharacterBehaviorDescription>,
        posture: Posture,
        know: &Rc<KnowRecord>,
    ) {
        CharacterScripts::add_script(
            behavior,
            if CharacterScripts::is_bartender(&character.fixture()) {
                ScriptSegment::F01bB
            } else {
                ScriptSegment::F01eG
            },
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F02aP,
            character,
            posture,
            SequenceScriptType::Next,
        );

        let level = know.reputation_level.get();
        if level == OfferReputationLevel::Level0 || level == OfferReputationLevel::Level1 {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F03aR,
                character,
                posture,
                SequenceScriptType::Next,
            );
        } else if level == OfferReputationLevel::Level2 {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F03bR,
                character,
                posture,
                SequenceScriptType::Next,
            );
        } else if level == OfferReputationLevel::Level3 {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F03cR,
                character,
                posture,
                SequenceScriptType::Next,
            );
        }
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::C01aR,
            character,
            posture,
            SequenceScriptType::Offer,
        );

        let mut cash = 0;
        Player::inspect_cash(character.client.get(), &mut cash);
        if (cash as u32) < know.cost.get() {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F08dR,
                character,
                posture,
                SequenceScriptType::Accepted,
            );
        } else {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::C01aR,
                character,
                posture,
                SequenceScriptType::Information,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F09bP,
                character,
                posture,
                SequenceScriptType::Accepted,
            );
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F10aR,
                character,
                posture,
                SequenceScriptType::Accepted,
            );
        }
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F07bP,
            character,
            posture,
            SequenceScriptType::Declined,
        );
        CharacterScripts::add_script(
            behavior,
            if SessionSettings::current().bar_lines == BarLines::SinglePlayer {
                ScriptSegment::F10bR
            } else {
                ScriptSegment::F10bRm
            },
            character,
            posture,
            SequenceScriptType::Declined,
        );
        CharacterScripts::describe_knowledge(behavior, know);
    }
    fn add_rumor_scripts(
        character: &Rc<Character>,
        behavior: &Rc<CharacterBehaviorDescription>,
        posture: Posture,
        rumor: &Rc<RumorRecord>,
    ) {
        CharacterScripts::add_script(
            behavior,
            if CharacterScripts::is_bartender(&character.fixture()) {
                ScriptSegment::F01aB
            } else {
                ScriptSegment::F01dG
            },
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F02aP,
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F08bR,
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::C01aR,
            character,
            posture,
            SequenceScriptType::Offer,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F09bP,
            character,
            posture,
            SequenceScriptType::Next,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F10aR,
            character,
            posture,
            SequenceScriptType::Next,
        );

        let texts = rumor.texts.borrow().clone();
        behavior.offer_information.begin_mad_lib(texts[0]);

        let mut text_index = 1;
        while text_index < texts.len() && texts[text_index] != StringId::None {
            behavior.offer_information.append_string(texts[text_index]);
            text_index += 1;
        }
    }
    fn add_offer_scripts(
        character: &Rc<Character>,
        behavior: &Rc<CharacterBehaviorDescription>,
        posture: Posture,
        player: &Rc<ContentPlayer>,
        met_before: bool,
    ) {
        let content = character
            .offer
            .content
            .borrow()
            .clone()
            .map(|content| content as Rc<dyn Any>);
        let content = match content.map(|content| content.downcast::<MissionOffer>()) {
            Some(Ok(mission)) => {
                CharacterScripts::add_mission_scripts(
                    character, behavior, posture, player, &mission,
                );
                return;
            }
            Some(Err(content)) => Some(content),
            None => None,
        };
        let content = match content.map(|content| content.downcast::<BribeOffer>()) {
            Some(Ok(bribe)) => {
                CharacterScripts::add_bribe_scripts(character, behavior, posture, &bribe);
                behavior.offer_kind.set(BehaviorOfferKind::Bribe);
                return;
            }
            Some(Err(content)) => Some(content),
            None => None,
        };
        let content = match content.map(|content| content.downcast::<KnowRecord>()) {
            Some(Ok(know)) => {
                CharacterScripts::add_knowledge_scripts(character, behavior, posture, &know);
                behavior.offer_kind.set(BehaviorOfferKind::Information);
                return;
            }
            Some(Err(content)) => Some(content),
            None => None,
        };
        if let Some(Ok(rumor)) = content.map(|content| content.downcast::<RumorRecord>()) {
            CharacterScripts::add_rumor_scripts(character, behavior, posture, &rumor);
            behavior.offer_kind.set(BehaviorOfferKind::Rumor);
            return;
        }

        let fixture_type = character.fixture();
        if CharacterScripts::is_bartender(&fixture_type) {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::A02eB,
                character,
                posture,
                SequenceScriptType::Next,
            );
        } else if !CharacterScripts::is_dealer(&fixture_type) {
            if !met_before {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::A01aG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            }
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::A02aG,
                character,
                posture,
                SequenceScriptType::Next,
            );
        }
    }
    fn create_behavior(behavior: &Rc<CharacterBehaviorDescription>) -> u32 {
        if behavior.string_count.get() == 0 {
            return Character::NO_BEHAVIOR;
        }
        Gameflow::character_behavior_create(behavior)
    }
    fn create_character_script(character: &Rc<Character>) -> u32 {
        let fixture_type = character.fixture();

        let behavior = CharacterBehaviorDescription::new();
        behavior.location.set(character.location.get());
        behavior.autoplay.set(false);
        behavior.skippable.set(true);
        behavior.bind_character.set(true);
        behavior.place_entities.set(false);
        behavior.character_count.set(0);
        behavior.relocate_location.set(RoomId::none());
        behavior.start_room.set(RoomId::none());
        behavior
            .offer_kind
            .set(if CharacterScripts::is_dealer(&fixture_type) {
                BehaviorOfferKind::Rumor
            } else {
                BehaviorOfferKind::Blowoff
            });
        behavior.user.set(character.handle.get());
        behavior.response_type.set(OfferResponseType::Character);
        behavior.client.set(character.client.get());

        let player = ContentPlayer::require(character.client.get());

        let mut posture = Posture::Stand;
        Gameflow::get_character_placement_posture(
            character.location.get(),
            character.placement.get(),
            &mut posture,
        );

        let meetings =
            player.get_meeting_count(player.required_base().base_2, character.nickname.get().id);

        let mut reputation = 0.0f32;
        Reputations::get_reputation_group_feelings(
            player.get_reputation(),
            character.affiliation.get(),
            &mut reputation,
        );
        let friendly = reputation >= 0.0;

        if meetings == 0 {
            CharacterScripts::add_first_meeting_scripts(
                &behavior,
                character,
                posture,
                &fixture_type,
            );
        }

        let mut silent = false;
        if friendly {
            if meetings != 0 {
                silent =
                    !CharacterScripts::add_meeting_scripts(&behavior, character, posture, meetings);
            } else if character.offer.content.borrow().is_some()
                && CharacterScripts::random_percent() < 20
                && !CharacterScripts::is_dealer(&fixture_type)
                && !CharacterScripts::is_bartender(&fixture_type)
            {
                CharacterScripts::add_approach_scripts(&behavior, character, posture);
            }
            if !silent {
                CharacterScripts::add_offer_scripts(
                    character,
                    &behavior,
                    posture,
                    &player,
                    meetings != 0,
                );
            }
        } else if !CharacterScripts::is_dealer(&fixture_type)
            && !CharacterScripts::is_bartender(&fixture_type)
        {
            CharacterScripts::add_hostile_scripts(&behavior, character, posture, meetings);
        } else {
            if meetings != 0 {
                silent =
                    !CharacterScripts::add_meeting_scripts(&behavior, character, posture, meetings);
            }
            if !silent {
                CharacterScripts::add_offer_scripts(
                    character,
                    &behavior,
                    posture,
                    &player,
                    meetings != 0,
                );
            }
        }

        CharacterScripts::create_behavior(&behavior)
    }
    pub fn add_mission_scripts(
        character: &Rc<Character>,
        behavior: &Rc<CharacterBehaviorDescription>,
        posture: Posture,
        player: &Rc<ContentPlayer>,
        offer: &Rc<MissionOffer>,
    ) {
        behavior.offer_kind.set(BehaviorOfferKind::Mission);
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F01jG,
            character,
            posture,
            SequenceScriptType::Next,
        );

        if !NicknameId::is_null(player.mission.get()) {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F04fG,
                character,
                posture,
                SequenceScriptType::Next,
            );
            return;
        }

        let text = FormattedText::new();

        if offer.required_creator().accept(&text) {
            CharacterScripts::add_mission_accept_scripts(
                character, behavior, posture, player, offer,
            );
            return;
        }

        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F04aG,
            character,
            posture,
            SequenceScriptType::Next,
        );
    }
    fn add_mission_accept_scripts(
        character: &Rc<Character>,
        behavior: &Rc<CharacterBehaviorDescription>,
        posture: Posture,
        player: &Rc<ContentPlayer>,
        offer: &Rc<MissionOffer>,
    ) {
        let parameters = offer
            .base
            .parameters
            .borrow()
            .clone()
            .expect("The mission has no parameters.");
        let info = (parameters as Rc<dyn Any>)
            .downcast::<DestroyMissionInfo>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));

        if SessionSettings::current().bar_lines == BarLines::Multiplayer {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F06aP,
                character,
                posture,
                SequenceScriptType::Next,
            );
        } else {
            CharacterScripts::add_script(
                behavior,
                ScriptSegment::F04gP,
                character,
                posture,
                SequenceScriptType::Next,
            );

            let difficulty = MissionDifficulty::compare_to_player(
                player,
                info.random_mission_info_base().difficulty.get(),
            );
            if difficulty < 0 {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::F05aG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            } else if difficulty == 0 {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::F05bG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            } else {
                CharacterScripts::add_script(
                    behavior,
                    ScriptSegment::F05cG,
                    character,
                    posture,
                    SequenceScriptType::Next,
                );
            }
        }

        CharacterScripts::add_script(
            behavior,
            ScriptSegment::C01aR,
            character,
            posture,
            SequenceScriptType::Offer,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F07aP,
            character,
            posture,
            SequenceScriptType::Accepted,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F10aR,
            character,
            posture,
            SequenceScriptType::Accepted,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F07cP,
            character,
            posture,
            SequenceScriptType::Declined,
        );
        CharacterScripts::add_script(
            behavior,
            if SessionSettings::current().bar_lines == BarLines::SinglePlayer {
                ScriptSegment::F10bR
            } else {
                ScriptSegment::F10bRm
            },
            character,
            posture,
            SequenceScriptType::Declined,
        );
        CharacterScripts::add_script(
            behavior,
            ScriptSegment::F04fG,
            character,
            posture,
            SequenceScriptType::Group,
        );
        behavior
            .offer_text
            .copy_from(&info.random_mission_info_base().text);
    }
}
