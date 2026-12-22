use crate::common::FormationRequestResult;
use crate::server::DockHostResponse;
use crate::server::space::ShipRequest;
use std::any::Any;

pub trait IRequestCallback: Any {
    fn dock_response(&self, _type: ShipRequest, _response: DockHostResponse, _port: i32) -> bool {
        false
    }
    fn formation_response(&self, _response: FormationRequestResult) -> bool {
        false
    }
}
