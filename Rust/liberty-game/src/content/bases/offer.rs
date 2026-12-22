use crate::common::OfferResponseType;
use crate::common::StringId;
use crate::content::BribeOffer;
use crate::content::IReferenceCounted;
use crate::content::KnowRecord;
use crate::content::MissionCreateInfo;
use crate::content::ReputationInstance;
use crate::content::bases::BaseSupport;
use crate::content::bases::Character;
use crate::content::bases::IOfferContent;
use crate::content::bases::MissionOffer;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::Empathy;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ControllersPriority;
use crate::server::messages::MissionResponseMessage;
use crate::server::players::Player;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Offer {
    pub this: Weak<Self>,
    pub content: RefCell<Option<Rc<dyn IOfferContent>>>,
}

impl Offer {
    pub const MISSION_OFFER_WEIGHT: f32 = 30.0;
    pub const BRIBE_OFFER_WEIGHT: f32 = 20.0;
    pub const KNOWLEDGE_OFFER_WEIGHT: f32 = 15.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            content: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn copy_from(&self, other: &Rc<Offer>) {
        self.clear();
        let content = other.content.borrow().clone();
        *self.content.borrow_mut() = content.clone();
        if let Some(counted) = content.as_ref().and_then(reference_counted) {
            counted.add_reference();
        }
    }
    pub fn clear(&self) {
        let content = self.content.borrow().clone();
        if let Some(counted) = content.as_ref().and_then(reference_counted) {
            counted.release();
        }
        *self.content.borrow_mut() = None;
    }
    pub fn accept(&self, player: &Rc<ContentPlayer>, character: &Rc<Character>) -> bool {
        let mut accepted = true;

        let content = self.content.borrow().clone();
        if let Some(content) = content {
            let content = content as Rc<dyn Any>;
            if let Some(bribe) = content.downcast_ref::<BribeOffer>() {
                let mut cash = 0;
                Player::inspect_cash(player.client, &mut cash);
                if cash as u32 >= bribe.cost.get() {
                    Player::adjust_cash(player.client, (bribe.cost.get() as i32).wrapping_neg());
                    Empathy::apply_bribe(
                        player.get_reputation(),
                        bribe.reputation.get(),
                        bribe.faction.get(),
                        true,
                    );
                    BaseSupport::notify_bribe(player);
                } else {
                    accepted = false;
                }
            } else if let Some(mission) = content.downcast_ref::<MissionOffer>() {
                if player.get_group_mission() != 0 {
                    accepted = false;
                } else {
                    let parameters = mission.base.parameters.borrow().clone();
                    let controller = Controllers::create(
                        "content.dll",
                        Some(&mission.controller_name()),
                        parameters.as_ref(),
                        ControllersPriority::PriorityAboveNormal,
                    );
                    player.start_mission(
                        controller,
                        player.required_base().base_2,
                        character.nickname.get(),
                        false,
                        StringId::None,
                    );

                    let message = MissionResponseMessage::new();
                    message.id.set(controller);
                    message.r#type.set(OfferResponseType::None);
                    message.accepted.set(true);
                    message.client.set(player.client);
                    Controllers::send_message(controller, &(message as Rc<dyn ControllerMessage>));
                }
            } else if let Some(know) = content.downcast_ref::<KnowRecord>() {
                let mut cash = 0;
                Player::inspect_cash(player.client, &mut cash);
                if cash as u32 >= know.cost.get() {
                    Player::adjust_cash(player.client, (know.cost.get() as i32).wrapping_neg());
                    player.learn(know.knowledge.get());
                } else {
                    accepted = false;
                }
            }
        }

        accepted
    }
}

pub(crate) fn reference_counted(
    content: &Rc<dyn IOfferContent>,
) -> Option<Rc<dyn IReferenceCounted>> {
    let content = content.clone() as Rc<dyn Any>;
    let content = match content.downcast::<BribeOffer>() {
        Ok(bribe) => return Some(bribe),
        Err(content) => content,
    };
    match content.downcast::<MissionOffer>() {
        Ok(mission) => Some(mission),
        Err(_) => None,
    }
}
