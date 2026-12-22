use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::MissionVendorOfferDescription;
use crate::content::IReferenceCounted;
use crate::content::MissionCreationResult;
use crate::content::MissionParameters;
use crate::server::ControllersCreateParameters;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct MissionCreatorBase {
    pub reference_count: Cell<i32>,
}

impl MissionCreatorBase {
    pub fn new() -> Self {
        Self {
            reference_count: Cell::new(1),
        }
    }
}

pub trait MissionCreator: Any + IReferenceCounted {
    fn mission_creator_base(&self) -> &MissionCreatorBase;
    fn mission_creator_rc(&self) -> Rc<dyn MissionCreator>;
    fn create(
        &self,
        parameters: MissionParameters,
        create_parameters: &mut Option<Rc<dyn ControllersCreateParameters>>,
    ) -> MissionCreationResult;
    fn load(
        &self,
        ini: &mut IniReader,
        parameters: &mut Option<Rc<dyn ControllersCreateParameters>>,
        player: ClientId,
    ) -> bool;
    fn destroy_parameters(&self);
    fn describe(
        &self,
        parameters: Option<&Rc<dyn ControllersCreateParameters>>,
        description: &Rc<MissionVendorOfferDescription>,
    );
    fn accept(&self, text: &Rc<FormattedText>) -> bool;
    fn destruct(&self) {
        mission_creator_destruct(self)
    }
}

pub fn mission_creator_eference_count<This: MissionCreator + ?Sized>(this: &This) -> i32 {
    this.mission_creator_base().reference_count.get()
}

pub fn mission_creator_set_reference_count<This: MissionCreator + ?Sized>(this: &This, value: i32) {
    this.mission_creator_base().reference_count.set(value);
}

pub fn mission_creator_destruct<This: MissionCreator + ?Sized>(_this: &This) {}

pub fn mission_creator_delete<This: MissionCreator + ?Sized>(this: &This) {
    this.destruct()
}
