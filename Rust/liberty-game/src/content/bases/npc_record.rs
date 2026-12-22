use crate::GameRandom;
use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::IdString;
use crate::common::RoomId;
use crate::common::WeightedVector;
use crate::content::BribeOffer;
use crate::content::BribeRecord;
use crate::content::Difficulty;
use crate::content::KnowRecord;
use crate::content::MissionCreateInfo;
use crate::content::MissionCreateInfoBase;
use crate::content::NpcCharacter;
use crate::content::NpcCharacterBase;
use crate::content::NpcMission;
use crate::content::ReputationInstance;
use crate::content::ReputationScale;
use crate::content::RumorRecord;
use crate::content::TraderCargo;
use crate::content::VendorMissions;
use crate::content::bases::IOfferContent;
use crate::content::bases::MissionOffer;
use crate::content::bases::Offer;
use crate::content::bases::OfferType;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::Empathy;
use crate::server::Reputations;
use crate::server::bases::Gameflow;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcRecord {
    pub this: Weak<Self>,
    pub base: NpcCharacterBase,
    pub missions: RefCell<Vec<Rc<NpcMission>>>,
    pub bribes: RefCell<Vec<Rc<BribeRecord>>>,
    pub knows: RefCell<Vec<Rc<KnowRecord>>>,
    pub rumors: RefCell<Vec<Rc<RumorRecord>>>,
    pub rooms: RefCell<Vec<RoomId>>,
}

impl NpcRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcCharacterBase::new(),
            missions: RefCell::new(Vec::new()),
            bribes: RefCell::new(Vec::new()),
            knows: RefCell::new(Vec::new()),
            rumors: RefCell::new(Vec::new()),
            rooms: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn make_offer(&self, offer: &Rc<Offer>, player: &Rc<ContentPlayer>) {
        offer.clear();

        let choices: Rc<WeightedVector<OfferType>> = WeightedVector::new();
        if !self.missions.borrow().is_empty() {
            choices
                .base
                .borrow_mut()
                .push((OfferType::Mission, Offer::MISSION_OFFER_WEIGHT));
        }

        let affiliation = self.base.affiliation.get();
        let mut reputation = 0.0f32;
        Reputations::get_reputation_group_feelings(
            player.get_reputation(),
            affiliation,
            &mut reputation,
        );

        let bribes = self.bribes.borrow().clone();
        for bribe in &bribes {
            if bribe.is_available(player) {
                choices
                    .base
                    .borrow_mut()
                    .push((OfferType::Bribe, Offer::BRIBE_OFFER_WEIGHT));
                break;
            }
        }

        let knows = self.knows.borrow().clone();
        for know in &knows {
            if know.is_available(player, reputation) {
                choices
                    .base
                    .borrow_mut()
                    .push((OfferType::Knowledge, Offer::KNOWLEDGE_OFFER_WEIGHT));
                break;
            }
        }

        let rumors = self.rumors.borrow().clone();
        let mut best_rumor_weight: u32 = 0;
        for rumor in &rumors {
            let weight = rumor.get_weight(player, reputation);
            best_rumor_weight = if best_rumor_weight < weight {
                weight
            } else {
                best_rumor_weight
            };
        }
        if best_rumor_weight != 0 {
            choices
                .base
                .borrow_mut()
                .push((OfferType::Rumor, best_rumor_weight as f32));
        }

        if choices.base.borrow().is_empty() {
            return;
        }

        let picked = choices.pick();
        let choice = choices.base.borrow()[picked as usize].0;
        match choice {
            OfferType::Mission => {
                let missions = self.missions.borrow().clone();
                let mission_index = GameRandom::element_index(&missions);
                let mut ship = ArchetypeId::none();
                Player::get_ship_id(player.client, &mut ship);
                if mission_index == -1 || ship == ArchetypeId::none() {
                    return;
                }

                let info: Rc<dyn MissionCreateInfo> = MissionCreateInfoBase::new_rc();
                if VendorMissions::create_npc_mission(
                    &missions[mission_index as usize],
                    player,
                    player.required_base().base_2,
                    affiliation,
                    &info,
                ) {
                    *offer.content.borrow_mut() = Some(MissionOffer::new(&info));
                } else {
                    info.required_creator().destroy_parameters();
                    info.required_creator().release();
                }
            }
            OfferType::Bribe => {
                let mut candidates: Vec<Rc<BribeRecord>> = bribes
                    .iter()
                    .map(|record| BribeRecord::duplicate(record))
                    .collect();
                let mut picked = GameRandom::element_index(&candidates);
                while !candidates[picked as usize].is_available(player) {
                    candidates.remove(picked as usize);
                    picked = GameRandom::element_index(&candidates);
                }
                let bribe = candidates[picked as usize].clone();

                let bribe_offer = BribeOffer::new();
                bribe_offer.reputation.set(Empathy::get_bribe_reputation(
                    player.get_reputation(),
                    bribe.faction.get(),
                    ReputationScale::FRIENDLY,
                ));
                bribe_offer.cost.set(FloatConversion::float_to_int(
                    bribe.cost.get() as f32 * bribe_offer.reputation.get() * 10.0,
                ) as u32);
                bribe_offer
                    .cost
                    .set(TraderCargo::round_price(bribe_offer.cost.get()));
                bribe_offer.faction.set(bribe.faction.get());
                bribe_offer.text_id.set(bribe.text_id.get());
                Empathy::get_resentful_groups(
                    bribe_offer.faction.get(),
                    &mut bribe_offer.resentful_groups.borrow_mut(),
                    3,
                );
                *offer.content.borrow_mut() = Some(bribe_offer);
            }
            OfferType::Knowledge => {
                let mut candidates: Vec<Rc<KnowRecord>> = knows
                    .iter()
                    .map(|record| KnowRecord::duplicate(record))
                    .collect();
                let mut picked = GameRandom::element_index(&candidates);
                while !candidates[picked as usize].is_available(player, reputation) {
                    candidates.remove(picked as usize);
                    picked = GameRandom::element_index(&candidates);
                }

                let picked_know = candidates[picked as usize].clone();
                *offer.content.borrow_mut() = knows
                    .iter()
                    .find(|record| record.equal(&picked_know))
                    .map(|record| record.clone() as Rc<dyn IOfferContent>);
            }
            OfferType::Rumor => {
                let candidates: Rc<WeightedVector<Rc<RumorRecord>>> = WeightedVector::new();
                for rumor in &rumors {
                    let weight = rumor.get_weight(player, reputation);
                    if weight != 0 {
                        candidates
                            .base
                            .borrow_mut()
                            .push((rumor.clone(), weight as f32));
                    }
                }

                let picked = candidates.pick();
                let rumor = candidates.base.borrow()[picked as usize].0.clone();
                *offer.content.borrow_mut() = Some(rumor);
            }
        }
    }
    pub fn read_npc(
        nickname: &mut IdString,
        npc: &Rc<NpcRecord>,
        ini: &mut IniReader,
        base: BaseId,
    ) {
        while ini.read_value() {
            if npc.read_value(ini, nickname) {
                continue;
            }

            if ini.is_value("misn") {
                let mission = NpcMission::new();
                mission.set_type(Some(&ini.get_string(0)));
                mission
                    .min_difficulty
                    .set(Difficulty::clamp(ini.get_float(1)));
                mission
                    .max_difficulty
                    .set(Difficulty::clamp(ini.get_float(2)));
                npc.missions.borrow_mut().push(mission);
            } else if ini.is_value("bribe") {
                let bribe = BribeRecord::new();
                if bribe.read(ini) {
                    npc.bribes.borrow_mut().push(bribe);
                }
            } else if ini.is_value("know") {
                let know = KnowRecord::new();
                if know.read(ini) {
                    npc.knows.borrow_mut().push(know);
                }
            } else if ini.is_value("rumor") || ini.is_value("rumor_type2") {
                let rumor = RumorRecord::new();
                if rumor.read(ini) {
                    npc.rumors.borrow_mut().push(rumor);
                }
            } else if ini.is_value("room") {
                npc.rooms
                    .borrow_mut()
                    .push(Gameflow::find_location(base, Some(&ini.value())));
            }
        }
    }
}

impl NpcCharacter for NpcRecord {
    fn npc_character_base(&self) -> &NpcCharacterBase {
        &self.base
    }
    fn npc_character_rc(&self) -> Rc<dyn NpcCharacter> {
        self.rc()
    }
}
