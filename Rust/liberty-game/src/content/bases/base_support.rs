use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::IdString;
use crate::common::OfferResponseType;
use crate::common::RoomId;
use crate::common::StringId;
use crate::content::BasePop;
use crate::content::BaseVisit;
use crate::content::CharacterScripts;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::ObjectIds;
use crate::content::RumorRecord;
use crate::content::VendorMissions;
use crate::content::bases::BaseInfo;
use crate::content::bases::Character;
use crate::content::bases::GenericScripts;
use crate::content::bases::News;
use crate::content::bases::Offer;
use crate::content::content_object_destruct;
use crate::content::messages::MissionStartedMessage;
use crate::content::messages::RumorHeardMessage;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ControllersPriority;
use crate::server::bases::Gameflow;
use crate::server::messages::BaseEnterMessage;
use crate::server::messages::BaseExitMessage;
use crate::server::messages::ClientMessage;
use crate::server::messages::GameflowObjectSelectedMessage;
use crate::server::messages::LocationEnterMessage;
use crate::server::messages::MissionResponseMessage;
use crate::server::players::Player;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BaseSupport {
    pub this: Weak<Self>,
    pub base: ContentObjectBase,
}

impl BaseSupport {
    pub const NAME: &str = "BaseSupport";
    pub const MISSION_ALREADY_TAKEN_TEXT: StringId = StringId(1840);
    pub fn new() -> Rc<Self> {
        let support = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ContentObjectBase::new(),
        });
        GenericScripts::load(Some("scripts\\gcs\\genericScripts.ini"));
        support
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_npc_placements(location: RoomId, placements: &mut Vec<i32>) {
        let count = Gameflow::get_character_placement_count(location);
        for placement_index in 0..count {
            let name: Vec<u16> = Gameflow::get_character_placement_name(location, placement_index)
                .unwrap_or_default()
                .encode_utf16()
                .collect();
            let mut matched_parts = 0;
            let mut start = index_of_any_except_separator(&name);
            while start != -1 {
                let offset = index_of_any_separator(&name[start as usize..]);
                let end = if offset == -1 { -1 } else { start + offset };
                let part = String::from_utf16_lossy(
                    &name[start as usize..if end == -1 { name.len() } else { end as usize }],
                );
                start = end;

                match matched_parts {
                    0 => {
                        if eq_ignore_case(&part, "zg") {
                            matched_parts = 1;
                        }
                    }
                    1 => {
                        if eq_ignore_case(&part, "npc") {
                            matched_parts = 2;
                        }
                    }
                    2 => {
                        if matches!(
                            part.chars()
                                .next()
                                .expect("Index was outside the bounds of the array."),
                            'm' | 'M'
                        ) {
                            matched_parts = 3;
                        }
                    }
                    3 if eq_ignore_case(&part, "a") => {
                        matched_parts = 4;
                        placements.push(placement_index);
                    }
                    _ => {}
                }

                if start != -1 {
                    let offset = index_of_any_except_separator(&name[start as usize..]);
                    start = if offset == -1 { -1 } else { start + offset };
                }
            }
        }
    }
    pub fn notify_bribe(player: &Rc<ContentPlayer>) {
        let visit = ContentModule::current()
            .base_visits
            .borrow()
            .get(&player.client)
            .cloned();
        if let Some(visit) = visit {
            VendorMissions::clear_offers(&visit);
            VendorMissions::load_offers(&player.required_base(), &visit, player);
        }
    }
    pub fn restart_room_scripts(player: Option<&Rc<ContentPlayer>>) {
        let Some(player) = player else {
            return;
        };
        let Some(base) = player.get_base() else {
            return;
        };
        let Some(room) = base.find_room(player.room_id.get()) else {
            return;
        };

        let characters = room.characters.borrow().clone();
        for character in &characters {
            CharacterScripts::start_character_script(character);
        }
    }
    pub fn share_rumor(player: &Rc<ContentPlayer>, character: &Rc<Character>, text: StringId) {
        let Some(room) = player.required_base().find_room(player.room_id.get()) else {
            return;
        };

        let characters = room.characters.borrow().clone();
        for room_character in &characters {
            let content = room_character.offer.content.borrow().clone();
            if let Some(rumor) =
                content.and_then(|content| (content as Rc<dyn Any>).downcast::<RumorRecord>().ok())
                && rumor.texts.borrow()[0] == text
            {
                if !Rc::ptr_eq(room_character, character) {
                    room_character.set_offer(&Offer::new());
                }
                CharacterScripts::start_character_script(room_character);
            }
        }
    }
}

fn index_of_any_except_separator(name: &[u16]) -> i32 {
    name.iter()
        .position(|unit| *unit != b'\\' as u16 && *unit != b'/' as u16)
        .map_or(-1, |index| index as i32)
}

fn index_of_any_separator(name: &[u16]) -> i32 {
    name.iter()
        .position(|unit| *unit == b'\\' as u16 || *unit == b'/' as u16)
        .map_or(-1, |index| index as i32)
}

fn location_enter_or_mission_started_client(message: &Rc<dyn Any>) -> Option<ClientId> {
    if let Some(location) = message.downcast_ref::<LocationEnterMessage>() {
        return Some(location.client_message_base().client.get());
    }
    message
        .downcast_ref::<MissionStartedMessage>()
        .map(|started| started.client_message_base().client.get())
}

impl ContentObject for BaseSupport {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        if let Some(client) = location_enter_or_mission_started_client(&any) {
            BaseSupport::restart_room_scripts(ContentPlayer::find(client).as_ref());
        } else if let Some(arguments) = any.downcast_ref::<BaseEnterMessage>() {
            let client = arguments.client_message_base().client.get();
            let player = ContentPlayer::require(client);
            let base = BaseInfo::require(arguments.base.base_2);
            let mut ship = ArchetypeId::none();
            Player::get_ship_id(client, &mut ship);

            let visit = BaseVisit::new();
            if ship != ArchetypeId::none() {
                VendorMissions::load_offers(&base, &visit, &player);
            }
            News::add_base_news(&visit, base.base_2, &player);
            ContentModule::current()
                .base_visits
                .borrow_mut()
                .entry(client)
                .or_insert(visit);
        } else if let Some(arguments) = any.downcast_ref::<BaseExitMessage>() {
            let client = arguments.client_message_base().client.get();
            let base = BaseInfo::find(arguments.base.base_2);
            let module = ContentModule::current();
            let visit = module.base_visits.borrow().get(&client).cloned();
            if let Some(visit) = visit {
                let news = visit.news.borrow().clone();
                for item in &news {
                    let mut handle = *item;
                    Gameflow::news_broadcast_destroy(&mut handle);
                }
                visit.news.borrow_mut().clear();
                VendorMissions::clear_offers(&visit);
                module.base_visits.borrow_mut().shift_remove(&client);
            } else {
                Log::warning("BaseSupport: a player leaves a base he did not enter");
            }

            if let Some(base) = base {
                if BasePop::has_characters(client) {
                    Log::warning(
                        "BaseSupport: a player leaves a base with his bar characters still there",
                    );
                }
                base.unload();
            }
        } else if let Some(arguments) = any.downcast_ref::<GameflowObjectSelectedMessage>() {
            let client = arguments.client_message_base().client.get();
            let Some(player) = ContentPlayer::find(client) else {
                return;
            };
            let base = player.get_base();
            let mut character: Option<Rc<Character>> = None;
            let Some(base) =
                base.filter(|base| base.find_character(&mut character, arguments.object.get()))
            else {
                return;
            };
            let character = character.expect("character");

            player.meet(base.base_2, character.nickname.get());
            character.add_talk();
            let content = character.offer.content.borrow().clone();
            if let Some(rumor) =
                content.and_then(|content| (content as Rc<dyn Any>).downcast::<RumorRecord>().ok())
            {
                let text = rumor.texts.borrow()[0];
                player.learn(text);

                let heard = RumorHeardMessage::new();
                heard.client.set(client);
                *heard.fixture.borrow_mut() = character.fixture();
                Controllers::send_message(ObjectIds::ALL, &(heard as Rc<dyn ControllerMessage>));
                BaseSupport::share_rumor(&player, &character, text);
            } else {
                BaseSupport::restart_room_scripts(Some(&player));
            }
        } else if let Some(response) = any.downcast_ref::<MissionResponseMessage>() {
            if !response.accepted.get() {
                return;
            }

            let client = response.client.get();
            let Some(player) = ContentPlayer::find(client) else {
                return;
            };

            if response.r#type.get() == OfferResponseType::Vendor {
                let visit = ContentModule::current()
                    .base_visits
                    .borrow()
                    .get(&client)
                    .cloned();
                let Some(visit) = visit else {
                    return;
                };
                let offers = visit.offers.borrow().clone();
                for offer in &offers {
                    if offer.id.get() != response.id.get() {
                        continue;
                    }

                    let text = FormattedText::new();
                    let mut accepted = false;
                    if player.get_group_mission() == 0 {
                        accepted = offer.info.required_creator().accept(&text);
                        if accepted {
                            let parameters = offer
                                .info
                                .mission_create_info_base()
                                .parameters
                                .borrow()
                                .clone();
                            let controller = Controllers::create(
                                "content.dll",
                                Some(&offer.info.controller_name()),
                                parameters.as_ref(),
                                ControllersPriority::PriorityAboveNormal,
                            );

                            let no_npc = IdString::new();
                            player.start_mission(
                                controller,
                                BaseId::none(),
                                no_npc,
                                false,
                                StringId::None,
                            );

                            let start = MissionResponseMessage::new();
                            start.id.set(response.id.get());
                            start.r#type.set(response.r#type.get());
                            start.accepted.set(response.accepted.get());
                            start.client.set(client);
                            Controllers::send_message(
                                controller,
                                &(start as Rc<dyn ControllerMessage>),
                            );
                        }
                    } else {
                        text.begin_mad_lib(BaseSupport::MISSION_ALREADY_TAKEN_TEXT);
                    }

                    Gameflow::mission_vendor_acceptance(
                        offer.handle.get(),
                        accepted,
                        &text,
                        client,
                    );
                    if accepted {
                        let mut handle = offer.handle.get();
                        Gameflow::mission_vendor_offer_destroy(&mut handle);
                        offer.handle.set(handle);
                        offer.info.required_creator().release();
                        let mut visit_offers = visit.offers.borrow_mut();
                        if let Some(index) = visit_offers
                            .iter()
                            .position(|candidate| Rc::ptr_eq(candidate, offer))
                        {
                            visit_offers.remove(index);
                        }
                    }
                    break;
                }
            } else if response.r#type.get() == OfferResponseType::Character {
                let room = player
                    .get_base()
                    .and_then(|base| base.find_room(player.room_id.get()));
                let Some(room) = room else {
                    return;
                };
                let characters = room.characters.borrow().clone();
                for room_character in &characters {
                    if room_character.handle.get() == response.id.get()
                        && room_character.offer.accept(&player, room_character)
                    {
                        room_character.set_behavior(Character::NO_BEHAVIOR);
                        room_character.set_offer(&Offer::new());
                    }
                }
            }

            BaseSupport::restart_room_scripts(Some(&player));
        }
    }
    fn destruct(&self) {
        GenericScripts::clear();
        content_object_destruct(self);
    }
}
