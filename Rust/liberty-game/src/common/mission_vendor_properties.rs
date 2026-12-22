use crate::common::BaseId;
use crate::common::FormattedText;
use crate::common::MissionVendorOfferDescription;
use crate::common::OfferResponseType;
use crate::content::MissionKind;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionVendorProperties {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub base_2: Cell<BaseId>,
    pub offer_id: Cell<u32>,
    pub response_type: Cell<OfferResponseType>,
    pub mission_type: Cell<MissionKind>,
    pub destination: Rc<FormattedText>,
    pub title: Rc<FormattedText>,
    pub text: Rc<FormattedText>,
    pub reward: Cell<u32>,
}

impl MissionVendorProperties {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(0xFFFFFFFF),
            base_2: Cell::new(BaseId::none()),
            offer_id: Cell::new(0),
            response_type: Cell::new(OfferResponseType::None),
            mission_type: Cell::new(MissionKind::default()),
            destination: FormattedText::new(),
            title: FormattedText::new(),
            text: FormattedText::new(),
            reward: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_key(&self) -> u32 {
        self.id.get()
    }
    pub fn destruct(&self) {
        self.text.delete();
        self.title.delete();
        self.destination.delete();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn duplicate(&self) -> Rc<MissionVendorProperties> {
        let copy = MissionVendorProperties::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<MissionVendorProperties>) {
        self.id.set(other.id.get());
        self.base_2.set(other.base_2.get());
        self.offer_id.set(other.offer_id.get());
        self.response_type.set(other.response_type.get());
        self.mission_type.set(other.mission_type.get());
        self.destination.copy_from(&other.destination);
        self.title.copy_from(&other.title);
        self.text.copy_from(&other.text);
        self.reward.set(other.reward.get());
    }
    pub fn initialize(&self, description: &Rc<MissionVendorOfferDescription>) {
        self.id.set((-1i32) as u32);
        self.base_2.set(description.base_2.get());
        self.offer_id.set(description.offer_id.get());
        self.response_type.set(description.response_type.get());
        self.mission_type.set(description.mission_type.get());
        self.destination.copy_from(&description.destination);
        self.title.copy_from(&description.title);
        self.text.copy_from(&description.text);
        self.reward.set(description.reward.get());
    }
    pub fn get_icon_texture(&self) -> Option<String> {
        let kind = self.mission_type.get();
        let texture = if kind == MissionKind::KillShips {
            "MIS_destroy"
        } else if kind == MissionKind::DestroyInstallation {
            "MIS_destroyinstallation"
        } else if kind == MissionKind::Assassinate {
            "MIS_assassinate"
        } else if kind == MissionKind::DestroyContraband {
            "MIS_destroycontraband"
        } else if kind == MissionKind::CapturePrisoner {
            "MIS_bountyoffer"
        } else if kind == MissionKind::TractorLoot {
            "MIS_retrievemissingitem"
        } else {
            return None;
        };
        Some(texture.to_string())
    }
}
