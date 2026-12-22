use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientRoot;
use liberty_game::common::ArchetypeRoot;
use std::rc::Rc;

pub struct ClientObjects;

pub trait ClientObjectsTrait {
    fn require_client_object<T: ArchetypeClientRoot + ?Sized + 'static>(&self) -> Rc<T>;
}

impl ClientObjectsTrait for Rc<dyn ArchetypeRoot> {
    fn require_client_object<T: ArchetypeClientRoot + ?Sized + 'static>(&self) -> Rc<T> {
        ArchetypeClient::cast_object::<T>(&self.required_client_object())
            .expect("Unable to cast the client object.")
    }
}
