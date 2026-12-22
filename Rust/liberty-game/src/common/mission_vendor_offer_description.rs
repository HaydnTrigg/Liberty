use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::OfferResponseType;
use crate::content::MissionKind;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionVendorOfferDescription {
    pub this: Weak<Self>,
    pub base_2: Cell<BaseId>,
    pub offer_id: Cell<u32>,
    pub response_type: Cell<OfferResponseType>,
    pub mission_type: Cell<MissionKind>,
    pub destination: Rc<FormattedText>,
    pub title: Rc<FormattedText>,
    pub text: Rc<FormattedText>,
    pub reward: Cell<u32>,
    pub client: Cell<ClientId>,
}

impl MissionVendorOfferDescription {
    pub fn new() -> Rc<Self> {
        let description = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_2: Cell::new(BaseId::default()),
            offer_id: Cell::new(0),
            response_type: Cell::new(OfferResponseType::default()),
            mission_type: Cell::new(MissionKind::default()),
            destination: FormattedText::new(),
            title: FormattedText::new(),
            text: FormattedText::new(),
            reward: Cell::new(0),
            client: Cell::new(ClientId::default()),
        });
        description.clear();
        description
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.base_2.set(BaseId::none());
        self.offer_id.set(0);
        self.response_type.set(OfferResponseType::None);
        self.mission_type.set(MissionKind::KillShips);
        self.destination.clear();
        self.title.clear();
        self.text.clear();
        self.reward.set(0);
        self.client.set(ClientId::all());
    }
}
