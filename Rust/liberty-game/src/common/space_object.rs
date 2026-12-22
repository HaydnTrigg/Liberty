use crate::common::ClientId;
use crate::common::DockCancelReason;
use crate::common::IRequestCallback;
use crate::common::IWatchable;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReadOnlySpaceObjectBase;
use crate::common::StrafeDirection;
use crate::common::SystemId;
use crate::common::WatchableState;
use crate::common::Watcher;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;

pub struct SpaceObjectBase {
    pub base: ReadOnlySpaceObjectBase,
    pub watchable_state: Rc<WatchableState>,
}

impl SpaceObjectBase {
    pub fn new() -> Self {
        Self {
            base: ReadOnlySpaceObjectBase::new(),
            watchable_state: WatchableState::new(),
        }
    }
}

impl Default for SpaceObjectBase {
    fn default() -> Self {
        Self::new()
    }
}

pub type SpaceObjectWatcher = Rc<Watcher<Rc<dyn SpaceObject>>>;

pub trait SpaceObject: ReadOnlySpaceObject + IWatchable {
    fn space_object_base(&self) -> &SpaceObjectBase;
    fn space_object_rc(&self) -> Rc<dyn SpaceObject>;
    fn set_throttle(&self, throttle: f32);
    fn set_axis_throttle(&self, throttle: Vector);
    fn set_nudge_vector(&self, nudge: Vector);
    fn set_strafe_direction(&self, direction: StrafeDirection);
    fn set_formation_leader(&self, leader: Option<&Rc<dyn SpaceObject>>);
    fn set_formation_offset(&self, offset: Vector);
    fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>);
    fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>);
    fn get_formation_follower_count(&self) -> i32;
    fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>);
    fn set_follow_offset(&self, offset: Vector);
    fn add_follow_follower(&self, follower: &Rc<dyn SpaceObject>);
    fn remove_follow_follower(&self, follower: Option<&Rc<dyn SpaceObject>>);
    fn fire_weapons(&self, guns: &[u16], count: u32, target: Option<Vector>, client: ClientId);
    fn jettison_cargo(&self, id: u16, count: u32, client: ClientId);
    fn tractor_objects(&self, tractor: u16, objects: &[Rc<dyn SpaceObject>], client: ClientId);
    fn tractor_single(
        &self,
        tractor: u16,
        object: Option<&Rc<dyn SpaceObject>>,
        client: ClientId,
    ) -> ObjectResult;
    fn set_gun_target(
        &self,
        gun: u16,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    );
    fn set_target(
        &self,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    );
    fn toggle_item(&self, id: u16, activate: bool, client: ClientId);
    fn toggle_cruise(&self, activate: bool, disrupted: bool, client: ClientId);
    fn toggle_thrusters(&self, activate: bool, client: ClientId);
    fn use_item(&self, id: u16, count: u32, client: ClientId) -> ObjectResult;
    fn request_event(
        &self,
        r#type: ShipRequest,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        callback: Option<Rc<dyn IRequestCallback>>,
    );
    fn request_cancel(&self, r#type: ShipRequest, target: ObjectId);
    fn go_tradelane(
        &self,
        entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
        exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
        instant: bool,
    ) -> ObjectResult;
    fn stop_tradelane(&self);
    fn request_dock_cancel(&self, reason: DockCancelReason);
    fn report_launch_complete(&self, from: ObjectId);
    fn report_jump_in_complete(&self, system_id: SystemId);
}

pub fn space_object_watchable_state<This: SpaceObject + ?Sized>(this: &This) -> Rc<WatchableState> {
    this.space_object_base().watchable_state.clone()
}
