use crate::GameRandom;
use crate::common::ClientId;
use crate::common::RoomId;
use crate::common::WeightedVector;
use crate::content::BaseFaction;
use crate::content::CharacterInfo;
use crate::content::CharacterScripts;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::bases::BaseInfo;
use crate::content::bases::BaseSupport;
use crate::content::bases::Character;
use crate::content::bases::NpcRecord;
use crate::content::bases::Offer;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::MissionBoard;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::messages::ClientMessage;
use crate::server::messages::LocationEnterMessage;
use crate::server::messages::LocationExitMessage;
use crate::server::messages::LocationMessage;
use indexmap::IndexMap;
use liberty_platform::Log;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BasePop {
    pub this: Weak<Self>,
    pub base: ContentObjectBase,
    pub id: u32,
    pub characters: RefCell<IndexMap<ClientId, Vec<Rc<Character>>>>,
}

impl BasePop {
    pub const NAME: &str = "BasePop";
    pub fn new(id: u32) -> Rc<Self> {
        let pop = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ContentObjectBase::new(),
            id,
            characters: RefCell::new(IndexMap::new()),
        });
        Controllers::set_heartbeat_interval(pop.id, -1.0);

        let module = ContentModule::current();
        if module.base_pop.borrow().is_some() {
            Log::warning("BasePop: a second bar population");
        }
        *module.base_pop.borrow_mut() = Some(pop.clone());
        pop
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn has_characters(client: ClientId) -> bool {
        let pop = ContentModule::current().base_pop.borrow().clone();
        pop.is_some_and(|pop| pop.characters.borrow().contains_key(&client))
    }
    fn create_character(
        player: &Rc<ContentPlayer>,
        base: &Rc<BaseInfo>,
        location: RoomId,
        placement: i32,
        npc: &Rc<NpcRecord>,
    ) -> Rc<Character> {
        let info = CharacterInfo::new();
        info.individual_name.set(npc.base.individual_name.get());
        info.affiliation.set(npc.base.affiliation.get());
        info.client.set(player.client);
        info.location.set(location);
        info.placement.set(placement);
        *info.costume.borrow_mut() = npc.base.costume.borrow().clone();
        info.voice.set(npc.base.voice.get());
        info.nickname.set(npc.base.nickname.get());
        info.set_fixture(npc.base.nickname.get().get_string());

        let character = base.add_character(&info);

        let offer = Offer::new();
        npc.make_offer(&offer, player);
        character.set_offer(&offer);
        CharacterScripts::start_character_script(&character);

        offer.delete();
        character
    }
    fn populate(
        placements: &mut Vec<i32>,
        player: &Rc<ContentPlayer>,
        base: &Rc<BaseInfo>,
        location: RoomId,
        characters: &mut Vec<Rc<Character>>,
    ) {
        let mut count = 0;
        if let Some(room) = base.find_room(location) {
            count = room.count_characters(player.client);
        }

        let mut needed = base.get_room_density(location).wrapping_sub(count);
        if needed <= 0 || placements.is_empty() {
            return;
        }

        characters.reserve(needed as usize);

        let factions: Rc<WeightedVector<Rc<BaseFaction>>> = WeightedVector::new();
        let base_factions = base.factions.base.borrow().clone();
        for (faction, weight) in &base_factions {
            factions
                .base
                .borrow_mut()
                .push((BaseFaction::duplicate(faction), *weight));
        }
        let mut index = 0;
        while index < factions.base.borrow().len() {
            let (faction, weight) = factions.base.borrow()[index].clone();
            if weight <= 0.0 || faction.npcs.base.borrow().is_empty() {
                factions.base.borrow_mut().remove(index);
                continue;
            }

            faction.npcs.base.borrow_mut().retain(|npc| {
                let record = base.npcs.borrow().get(npc).cloned();
                record.is_some_and(|record| {
                    record.rooms.borrow().is_empty() || record.rooms.borrow().contains(&location)
                })
            });

            if faction.npcs.base.borrow().is_empty() {
                factions.base.borrow_mut().remove(index);
            } else {
                index += 1;
            }
        }

        while !factions.base.borrow().is_empty() && needed > 0 && !placements.is_empty() {
            let faction_index = factions.pick();
            let faction = factions.base.borrow()[faction_index as usize].0.clone();
            let npc_index = GameRandom::index_up_to(faction.npcs.base.borrow().len() as i32 - 1);
            let npc = faction.npcs.base.borrow()[npc_index as usize];
            let record = base
                .npcs
                .borrow()
                .get(&npc)
                .cloned()
                .expect("The given key was not present in the dictionary.");
            let placement_index = GameRandom::element_index(placements);

            characters.push(BasePop::create_character(
                player,
                base,
                location,
                placements[placement_index as usize],
                &record,
            ));
            placements.remove(placement_index as usize);
            needed -= 1;

            faction.npcs.base.borrow_mut().remove(npc_index as usize);
            if faction.npcs.base.borrow().is_empty() {
                factions.base.borrow_mut().remove(faction_index as usize);
            }
        }

        MissionBoard::unload_pending_systems();
    }
    fn free_placements(
        placements: &mut Vec<i32>,
        base: &Rc<BaseInfo>,
        player: &Rc<ContentPlayer>,
        location: RoomId,
    ) {
        let Some(room) = base.find_room(location) else {
            return;
        };

        placements.retain(|placement| {
            !(room.has_character(player.client, *placement)
                || room.has_user(player.client, *placement as u32))
        });
    }
}

impl ContentObject for BasePop {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        if let Some(arguments) = any.downcast_ref::<LocationExitMessage>() {
            let client = arguments.client_message_base().client.get();
            let released = self.characters.borrow().get(&client).cloned();
            if let Some(released) = released {
                let player = ContentPlayer::require(client);
                let base = player.required_base();
                for character in &released {
                    character.set_behavior(Character::NO_BEHAVIOR);

                    let offer = Offer::new();
                    character.set_offer(&offer);
                    offer.delete();
                    base.release_character(character, None);
                }
                self.characters.borrow_mut().shift_remove(&client);
            }
        } else if let Some(arguments) = any.downcast_ref::<LocationEnterMessage>() {
            let client = arguments.client_message_base().client.get();
            let Some(player) = ContentPlayer::find(client) else {
                return;
            };
            let Some(base) = player.get_base() else {
                return;
            };

            let location = arguments.location_message_base().location;
            let mut placements = Vec::new();
            BaseSupport::get_npc_placements(location, &mut placements);
            BasePop::free_placements(&mut placements, &base, &player, location);

            let mut characters = Vec::new();
            BasePop::populate(&mut placements, &player, &base, location, &mut characters);
            if !characters.is_empty() {
                self.characters
                    .borrow_mut()
                    .entry(client)
                    .or_insert(characters);
            }
        }
    }
}
