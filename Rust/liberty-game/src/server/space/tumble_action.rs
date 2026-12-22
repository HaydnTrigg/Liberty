use crate::GameRandom;
use crate::common::ClientId;
use crate::common::EquipType;
use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use crate::server::space::equipment_list;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TumbleAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub angular_drag_scale: Cell<f32>,
    pub turn_throttle_low: Cell<Vector>,
    pub turn_throttle_high: Cell<Vector>,
    pub throttle_low: Cell<f32>,
    pub throttle_high: Cell<f32>,
    pub engine_kill: Cell<bool>,
}

impl TumbleAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            angular_drag_scale: Cell::new(1.0),
            turn_throttle_low: Cell::new(Vector::default()),
            turn_throttle_high: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            throttle_low: Cell::new(0.0),
            throttle_high: Cell::new(0.0),
            engine_kill: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_tumble_action(&self, other: &Rc<TumbleAction>) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        self.angular_drag_scale.set(other.angular_drag_scale.get());
        self.throttle_low.set(other.throttle_low.get());
        self.throttle_high.set(other.throttle_high.get());
        self.engine_kill.set(other.engine_kill.get());
    }
}

impl FuseAction for TumbleAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = TumbleAction::new();
        action.copy_archetype_properties_tumble_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }

            if ini.is_value("ang_drag_scale") {
                self.angular_drag_scale.set(ini.get_float(0));
            } else if ini.is_value("turn_throttle_x") {
                let mut low = self.turn_throttle_low.get();
                low.x = ini.get_float(0);
                self.turn_throttle_low.set(low);
                let mut high = self.turn_throttle_high.get();
                high.x = ini.get_float(1);
                self.turn_throttle_high.set(high);
            } else if ini.is_value("turn_throttle_y") {
                let mut low = self.turn_throttle_low.get();
                low.y = ini.get_float(0);
                self.turn_throttle_low.set(low);
                let mut high = self.turn_throttle_high.get();
                high.y = ini.get_float(1);
                self.turn_throttle_high.set(high);
            } else if ini.is_value("turn_throttle_z") {
                let mut low = self.turn_throttle_low.get();
                low.z = ini.get_float(0);
                self.turn_throttle_low.set(low);
                let mut high = self.turn_throttle_high.get();
                high.z = ini.get_float(1);
                self.turn_throttle_high.set(high);
            } else if ini.is_value("throttle") {
                self.throttle_low.set(ini.get_float(0));
                self.throttle_high.set(ini.get_float(1));
            } else if ini.is_value("engine_kill") {
                self.engine_kill.set(ini.get_bool(0));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let owner = self.base.owner.borrow().clone();
            let ship = owner
                .as_ref()
                .and_then(|owner| ReadOnlySpaceObject::get_common_object(owner.as_ref()))
                .and_then(|common| (common as Rc<dyn Any>).downcast::<Ship>().ok());
            if self
                .required_owner()
                .common_simple_object()
                .get_owner_player()
                == ClientId::none()
                && let Some(ship) = ship
            {
                let equipped_object = self.required_owner().common_equipped_object();
                if equipped_object.get_behavior_interface().is_none() {
                    ship.angular_drag_factor.set(self.angular_drag_scale.get());

                    let low = self.turn_throttle_low.get();
                    let high = self.turn_throttle_high.get();
                    let turn = Vector::new(
                        GameRandom::next_single_minimum_limit(low.x, high.x),
                        GameRandom::next_single_minimum_limit(low.y, high.y),
                        GameRandom::next_single_minimum_limit(low.z, high.z),
                    );
                    let owner = self.required_owner();
                    owner.set_axis_throttle(owner.get_transform().rotate(turn));
                    owner.set_throttle(GameRandom::next_single_minimum_limit(
                        self.throttle_low.get(),
                        self.throttle_high.get(),
                    ));

                    if self.engine_kill.get() {
                        for engine in equipment_list(
                            &equipped_object.equipped_object_base().equip_manager,
                            EquipType::Engine,
                            false,
                        ) {
                            owner.toggle_item(engine.get_id(), false, ClientId::none());
                        }
                    }
                }
            }
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for TumbleAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
