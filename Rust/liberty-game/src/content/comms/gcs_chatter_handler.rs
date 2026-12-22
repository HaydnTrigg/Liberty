use crate::common::ObjectId;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcShip;
use crate::content::VectorSet;
use crate::content::comms::GcsChatterEvent;
use crate::content::comms::GcsChatterTopic;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsHandler;
use crate::content::comms::GcsHandlerBase;
use crate::content::comms::GcsHandlers;
use crate::content::comms::GcsSettings;
use crate::content::players::ContentPlayer;
use crate::game_random::GameRandom;
use crate::server::ControllerMessage;
use crate::server::messages::HeartbeatMessage;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsChatterHandler {
    pub this: Weak<Self>,
    pub base: GcsHandlerBase,
}

impl GcsChatterHandler {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsHandlerBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsHandler for GcsChatterHandler {
    fn gcs_handler_base(&self) -> &GcsHandlerBase {
        &self.base
    }
    fn gcs_handler_rc(&self) -> Rc<dyn GcsHandler> {
        self.rc()
    }
    fn handle(&self, message: &Rc<dyn ControllerMessage>) {
        if !(message.clone() as Rc<dyn Any>).is::<HeartbeatMessage>() {
            return;
        }

        let talked: Rc<VectorSet<Rc<ContentPlayer>>> = VectorSet::new();
        let players = ContentModule::current()
            .players
            .borrow()
            .values()
            .cloned()
            .collect::<Vec<_>>();
        for player in players {
            if !player.has_ship()
                || talked.contains(&player)
                || !GameRandom::chance(GcsHandlers::CHATTER_CHANCE)
            {
                continue;
            }

            let ship = player.required_ship();
            if !GcsSettings::can_send_line(
                GcsEventKind::Chatter,
                ship.get_system().as_ref(),
                ObjectId::none(),
                ship.get_id(),
            ) {
                continue;
            }

            let system = ship.required_system();
            let ships = system.ships.borrow().clone();
            let mut candidates: Vec<Rc<NpcShip>> = Vec::new();
            for npc in ships {
                if npc.is_space_pop()
                    && !NpcDirectivesBase::is_follower(&npc.npc_directives_rc())
                    && !npc.is_in_combat()
                {
                    candidates.push(npc);
                }
            }

            let mut partner: Option<Rc<NpcShip>> = None;
            let position = ship.get_position();
            while partner.is_none() && !candidates.is_empty() {
                let candidate_index = GameRandom::index(candidates.len() as i32) as usize;
                let npc_position = candidates[candidate_index].get_position();
                if (position - npc_position).magnitude_squared()
                    < GcsHandlers::CHATTER_DISTANCE_SQUARED
                    && !GcsHandlers::is_group_in_combat(&candidates[candidate_index])
                {
                    partner = Some(candidates[candidate_index].clone());
                    let others = ContentModule::current()
                        .players
                        .borrow()
                        .values()
                        .cloned()
                        .collect::<Vec<_>>();
                    for other in others {
                        if !talked.contains(&other)
                            && other.has_ship()
                            && (other.required_ship().get_position() - npc_position)
                                .magnitude_squared()
                                < GcsHandlers::CHATTER_DISTANCE_SQUARED
                        {
                            talked.add_unique(&other);
                        }
                    }
                } else {
                    candidates.remove(candidate_index);
                }
            }

            let Some(partner) = partner else {
                continue;
            };

            GcsSettings::add_history(GcsEventKind::Chatter, partner.get_id(), ship.get_id());

            let event = GcsChatterEvent::new(Some(&system), partner);
            if GameRandom::chance(GcsHandlers::CHATTER_RUMOR_CHANCE) {
                event.topic.set(GcsChatterTopic::Rumor);
            } else if GameRandom::chance(GcsHandlers::CHATTER_WING_CHANCE) {
                event.topic.set(GcsChatterTopic::WingStatus);
            } else {
                event.topic.set(GcsChatterTopic::SmallTalk);
            }
            ContentModule::current()
                .gcs_manager
                .handle(&(event as Rc<dyn GcsEvent>));
        }
    }
}
