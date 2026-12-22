use crate::GameRandom;
use crate::common::BaseId;
use crate::common::MissionVendorOfferDescription;
use crate::common::OfferResponseType;
use crate::common::ReputationGroupId;
use crate::common::WeightedVector;
use crate::content::Attitude;
use crate::content::BaseFaction;
use crate::content::BaseVisit;
use crate::content::ContentModule;
use crate::content::Difficulty;
use crate::content::Factions;
use crate::content::MissionCreateInfo;
use crate::content::MissionCreateInfoBase;
use crate::content::MissionCreationResult;
use crate::content::MissionKind;
use crate::content::MissionParameters;
use crate::content::MissionVendorOffer;
use crate::content::NpcMission;
use crate::content::ReputationInstance;
use crate::content::bases::BaseInfo;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::MissionBoard;
use crate::content::random_missions::MissionDifficulty;
use crate::server::MissionVendorEmptyReason;
use crate::server::bases::Gameflow;
use liberty_platform::Log;
use std::rc::Rc;

pub struct VendorMissions;

impl VendorMissions {
    const FORCED_MISSION_TRIES: i32 = 2000;
    const NPC_MISSION_TRIES: i32 = 5;
    pub fn create_npc_mission(
        mission: &Rc<NpcMission>,
        player: &Rc<ContentPlayer>,
        base: BaseId,
        faction: ReputationGroupId,
        info: &Rc<dyn MissionCreateInfo>,
    ) -> bool {
        info.set_controller_name(mission.r#type.borrow().clone());
        let created = MissionBoard::create_mission_creator(info);

        let mut parameters = MissionParameters {
            client: player.client,
            base_2: base,
            faction,
            ..Default::default()
        };

        let mut result = MissionCreationResult::Created;
        for _attempt in 0..VendorMissions::NPC_MISSION_TRIES {
            parameters.difficulty = MissionDifficulty::for_player(
                player,
                mission.min_difficulty.get(),
                mission.max_difficulty.get(),
            );
            if parameters.difficulty == Difficulty::MINIMUM {
                return false;
            }

            result = create_parameters(info, parameters);
            if result == MissionCreationResult::Created
                || result == MissionCreationResult::NoEnemyFaction
                || result == MissionCreationResult::NoZone
            {
                break;
            }
        }

        created && result == MissionCreationResult::Created
    }
    pub fn load_offers(base: &Rc<BaseInfo>, visit: &Rc<BaseVisit>, player: &Rc<ContentPlayer>) {
        if let Some((forced_type, forced_seed)) = ContentModule::current().forced_mission.get() {
            VendorMissions::add_forced_offer(base, visit, player, forced_type, forced_seed);
            return;
        }

        let factions: Rc<WeightedVector<ReputationGroupId>> = WeightedVector::new();
        VendorMissions::get_factions(base, player, &factions);
        if factions.base.borrow().is_empty() {
            Gameflow::report_why_mission_vendor_empty(
                player.client,
                MissionVendorEmptyReason::NoFaction,
            );
            return;
        }

        let mut missions: Vec<Rc<dyn MissionCreateInfo>> = Vec::new();
        let offers = base.offers.get();
        let count = GameRandom::range(offers.min_offers, offers.max_offers) as i32;
        let reason = VendorMissions::pick_missions(&mut missions, player, base, &factions, count);
        Gameflow::report_why_mission_vendor_empty(player.client, reason);

        for mission in &missions {
            VendorMissions::add_offer(visit, player, mission);
        }
    }
    pub fn force_mission(r#type: MissionKind, seed: i32) {
        ContentModule::current()
            .forced_mission
            .set(Some((r#type, seed)));
    }
    fn add_forced_offer(
        base: &Rc<BaseInfo>,
        visit: &Rc<BaseVisit>,
        player: &Rc<ContentPlayer>,
        r#type: MissionKind,
        seed: i32,
    ) {
        let mut faction = base.find_faction(base.local_faction.get());
        if faction
            .as_ref()
            .is_none_or(|faction| faction.missions.base.borrow().is_empty())
        {
            faction = None;
            let mut weight = f32::MIN;
            for (entry, entry_weight) in base.factions.base.borrow().iter() {
                if !entry.missions.base.borrow().is_empty() && *entry_weight > weight {
                    faction = Some(entry.clone());
                    weight = *entry_weight;
                }
            }
        }
        let Some(faction) = faction else {
            Log::warning("VendorMissions: the base offers no missions");
            return;
        };
        let mission = faction.missions.base.borrow()[0].0.clone();
        GameRandom::seed(seed);
        MissionBoard::load_pending_system(player.required_system().get_id());
        for attempt in 0..VendorMissions::FORCED_MISSION_TRIES {
            let create: Rc<dyn MissionCreateInfo> = MissionCreateInfoBase::new_rc();
            create.set_controller_name(mission.r#type.borrow().clone());
            if !MissionBoard::create_mission_creator(&create) {
                break;
            }
            let high = if attempt < VendorMissions::FORCED_MISSION_TRIES / 4 {
                mission.max_difficulty.get()
            } else {
                net_max(mission.max_difficulty.get(), 1.0)
            };
            let parameters = MissionParameters {
                client: player.client,
                base_2: base.base_2,
                faction: faction.faction.get(),
                difficulty: mission.min_difficulty.get()
                    + (high - mission.min_difficulty.get()) * GameRandom::next_single(),
            };
            if create_parameters(&create, parameters) == MissionCreationResult::Created {
                let description = MissionVendorOfferDescription::new();
                let create_parameters = create
                    .mission_create_info_base()
                    .parameters
                    .borrow()
                    .clone();
                create
                    .required_creator()
                    .describe(create_parameters.as_ref(), &description);
                if description.mission_type.get() == r#type {
                    VendorMissions::add_offer(visit, player, &create);
                    break;
                }
            }
            create.required_creator().destroy_parameters();
            create.required_creator().release();
        }
        MissionBoard::unload_pending_systems();
    }
    pub fn clear_offers(visit: &Rc<BaseVisit>) {
        let offers = visit.offers.borrow().clone();
        for offer in &offers {
            let mut handle = offer.handle.get();
            Gameflow::mission_vendor_offer_destroy(&mut handle);
            offer.handle.set(handle);
            offer.info.required_creator().destroy_parameters();
            offer.info.required_creator().release();
        }
        visit.offers.borrow_mut().clear();
    }
    fn get_factions(
        base: &Rc<BaseInfo>,
        player: &Rc<ContentPlayer>,
        factions: &Rc<WeightedVector<ReputationGroupId>>,
    ) {
        let base_factions = base.factions.base.borrow().clone();
        for (faction, weight) in &base_factions {
            if *weight > 0.0 && !faction.missions.base.borrow().is_empty() {
                factions
                    .base
                    .borrow_mut()
                    .push((faction.faction.get(), *weight));
            }
        }

        factions.base.borrow_mut().retain(|(faction, _)| {
            let attitude = Factions::get_attitude_reputation_id(*faction, player.get_reputation());
            !(attitude != Attitude::Friendly && attitude != Attitude::Neutral)
        });
    }
    fn get_faction(base: &Rc<BaseInfo>, faction: ReputationGroupId) -> Rc<BaseFaction> {
        base.find_faction(faction)
            .expect("The base has no such faction.")
    }
    fn pick_missions(
        missions: &mut Vec<Rc<dyn MissionCreateInfo>>,
        player: &Rc<ContentPlayer>,
        base: &Rc<BaseInfo>,
        factions: &Rc<WeightedVector<ReputationGroupId>>,
        count: i32,
    ) -> MissionVendorEmptyReason {
        let mut count = count;
        let mut reason = MissionVendorEmptyReason::HasOffers;

        missions.reserve(count.max(0) as usize);
        if !factions.base.borrow().is_empty() {
            let tries: u32 = if 20u32 < 2u32.wrapping_mul(count as u32) {
                2u32.wrapping_mul(count as u32)
            } else {
                20
            };

            MissionBoard::load_pending_system(player.required_system().get_id());
            let mut tried: u32 = 0;
            while count != 0 && tried <= tries {
                let picked_faction = factions.pick();
                let faction = factions.base.borrow()[picked_faction as usize].0;
                let types = VendorMissions::get_faction(base, faction).missions.clone();
                let picked = types.pick();
                if picked == -1 {
                    tried = tried.wrapping_add(1);
                    continue;
                }
                let mission = types.base.borrow()[picked as usize].0.clone();

                let create: Rc<dyn MissionCreateInfo> = MissionCreateInfoBase::new_rc();
                create.set_controller_name(mission.r#type.borrow().clone());
                if !MissionBoard::create_mission_creator(&create) {
                    tried = tried.wrapping_add(1);
                    continue;
                }

                let parameters = MissionParameters {
                    client: player.client,
                    base_2: base.base_2,
                    faction,
                    difficulty: MissionDifficulty::for_player(
                        player,
                        mission.min_difficulty.get(),
                        mission.max_difficulty.get(),
                    ),
                };
                if parameters.difficulty == Difficulty::MINIMUM {
                    if reason == MissionVendorEmptyReason::HasOffers {
                        reason = MissionVendorEmptyReason::NoDifficulty;
                    }
                } else {
                    let result = create_parameters(&create, parameters);
                    if result == MissionCreationResult::NoZone {
                        reason = MissionVendorEmptyReason::NotCreated;
                    } else if result != MissionCreationResult::Created {
                        reason = MissionVendorEmptyReason::Failed;
                    }

                    if result == MissionCreationResult::Created {
                        missions.push(create);
                        count -= 1;
                        tried = tried.wrapping_add(1);
                        continue;
                    }
                }

                create.required_creator().destroy_parameters();
                create.required_creator().release();
                tried = tried.wrapping_add(1);
            }

            MissionBoard::unload_pending_systems();
        }

        if missions.is_empty() {
            reason
        } else {
            MissionVendorEmptyReason::HasOffers
        }
    }
    fn add_offer(
        visit: &Rc<BaseVisit>,
        player: &Rc<ContentPlayer>,
        info: &Rc<dyn MissionCreateInfo>,
    ) {
        let description = MissionVendorOfferDescription::new();
        let parameters = info.mission_create_info_base().parameters.borrow().clone();
        info.required_creator()
            .describe(parameters.as_ref(), &description);
        description.response_type.set(OfferResponseType::Vendor);
        description.offer_id.set(player.next_offer_id() as u32);

        let offer = MissionVendorOffer::new();
        offer
            .handle
            .set(Gameflow::mission_vendor_offer_create(&description));
        offer.id.set(description.offer_id.get());
        offer.info.copy_from(info);
        visit.offers.borrow_mut().push(offer);
    }
}

fn create_parameters(
    info: &Rc<dyn MissionCreateInfo>,
    parameters: MissionParameters,
) -> MissionCreationResult {
    let mut create_parameters = info.mission_create_info_base().parameters.borrow().clone();
    let result = info
        .required_creator()
        .create(parameters, &mut create_parameters);
    *info.mission_create_info_base().parameters.borrow_mut() = create_parameters;
    result
}

fn net_max(first: f32, second: f32) -> f32 {
    if first != second {
        if !first.is_nan() {
            return if second < first { first } else { second };
        }
        return first;
    }
    if second.is_sign_negative() {
        first
    } else {
        second
    }
}
