use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::DirectiveKind;
use crate::server::GotoType;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetDirectivePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub kind: Cell<DirectiveKind>,
    pub dock_use_index: Cell<bool>,
    pub delay_time: Cell<f32>,
    pub dock_target: Cell<ObjectId>,
    pub dock_direction_ring: Cell<ObjectId>,
    pub dock_index: Cell<i32>,
    pub pace_object: Cell<ObjectId>,
    pub pace_near_distance: Cell<f32>,
    pub pace_far_distance: Cell<f32>,
    pub follow_target: Cell<ObjectId>,
    pub follow_distance: Cell<f32>,
    pub follow_offset: Cell<Vector>,
    pub follow_max_range: Cell<f32>,
    pub goto_type: Cell<GotoType>,
    pub goto_position: Cell<Vector>,
    pub goto_target: Cell<ObjectId>,
    pub goto_spline0: Cell<Vector>,
    pub goto_spline1: Cell<Vector>,
    pub goto_spline2: Cell<Vector>,
    pub goto_spline3: Cell<Vector>,
    pub goto_range: Cell<f32>,
    pub goto_thrust: Cell<f32>,
    pub goto_keep_moving: Cell<bool>,
    pub goto_force_cruise: Cell<bool>,
    pub goto_no_cruise: Cell<bool>,
    pub goto_no_avoidance: Cell<bool>,
}

impl SetDirectivePacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::SetDirective),
            kind: Cell::new(Default::default()),
            dock_use_index: Cell::new(Default::default()),
            delay_time: Cell::new(Default::default()),
            dock_target: Cell::new(Default::default()),
            dock_direction_ring: Cell::new(Default::default()),
            dock_index: Cell::new(-1),
            pace_object: Cell::new(Default::default()),
            pace_near_distance: Cell::new(Default::default()),
            pace_far_distance: Cell::new(Default::default()),
            follow_target: Cell::new(Default::default()),
            follow_distance: Cell::new(Default::default()),
            follow_offset: Cell::new(Default::default()),
            follow_max_range: Cell::new(Default::default()),
            goto_type: Cell::new(Default::default()),
            goto_position: Cell::new(Default::default()),
            goto_target: Cell::new(Default::default()),
            goto_spline0: Cell::new(Default::default()),
            goto_spline1: Cell::new(Default::default()),
            goto_spline2: Cell::new(Default::default()),
            goto_spline3: Cell::new(Default::default()),
            goto_range: Cell::new(Default::default()),
            goto_thrust: Cell::new(Default::default()),
            goto_keep_moving: Cell::new(Default::default()),
            goto_force_cruise: Cell::new(Default::default()),
            goto_no_cruise: Cell::new(Default::default()),
            goto_no_avoidance: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for SetDirectivePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.kind, |value| self.transfer_enum(value));
        transfer_cell(&self.dock_use_index, |value| self.transfer_bool(value));
        transfer_cell(&self.delay_time, |value| self.transfer_f32(value));
        transfer_cell(&self.dock_target, |value| self.transfer_id(value));
        transfer_cell(&self.dock_direction_ring, |value| self.transfer_id(value));
        transfer_cell(&self.dock_index, |value| self.transfer_i32(value));
        transfer_cell(&self.pace_object, |value| self.transfer_id(value));
        transfer_cell(&self.pace_near_distance, |value| self.transfer_f32(value));
        transfer_cell(&self.pace_far_distance, |value| self.transfer_f32(value));
        transfer_cell(&self.follow_target, |value| self.transfer_id(value));
        transfer_cell(&self.follow_distance, |value| self.transfer_f32(value));
        transfer_cell(&self.follow_offset, |value| self.transfer_vector(value));
        transfer_cell(&self.follow_max_range, |value| self.transfer_f32(value));
        transfer_cell(&self.goto_type, |value| self.transfer_enum(value));
        transfer_cell(&self.goto_position, |value| self.transfer_vector(value));
        transfer_cell(&self.goto_target, |value| self.transfer_id(value));
        transfer_cell(&self.goto_spline0, |value| self.transfer_vector(value));
        transfer_cell(&self.goto_spline1, |value| self.transfer_vector(value));
        transfer_cell(&self.goto_spline2, |value| self.transfer_vector(value));
        transfer_cell(&self.goto_spline3, |value| self.transfer_vector(value));
        transfer_cell(&self.goto_range, |value| self.transfer_f32(value));
        transfer_cell(&self.goto_thrust, |value| self.transfer_f32(value));
        transfer_cell(&self.goto_keep_moving, |value| self.transfer_bool(value));
        transfer_cell(&self.goto_force_cruise, |value| self.transfer_bool(value));
        transfer_cell(&self.goto_no_cruise, |value| self.transfer_bool(value));
        transfer_cell(&self.goto_no_avoidance, |value| self.transfer_bool(value));
    }
}
