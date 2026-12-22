use crate::flight::ClientFuseAction;
use crate::flight::ClientFuseActionBase;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::HardpointInfo;
use liberty_files::ini::IniReader;
use liberty_game::common::CacheString;
use liberty_game::common::FuseAction;
use liberty_game::common::FuseActionBase;
use liberty_game::common::Hierarchy;
use liberty_game::common::ObjectId;
use liberty_game::common::fuse_action_copy_archetype_properties;
use liberty_game::common::fuse_action_trigger;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientImpulseAction {
    pub this: Weak<Self>,
    pub base: ClientFuseActionBase,
    pub hardpoint: RefCell<CacheString>,
    pub force: Cell<f32>,
    pub radius: Cell<f32>,
    pub position_offset: Cell<Vector>,
}

impl ClientImpulseAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientFuseActionBase::new(),
            hardpoint: RefCell::new(CacheString::new()),
            force: Cell::new(0.0),
            radius: Cell::new(0.0),
            position_offset: Cell::new(Vector::new(0.0, 0.0, 0.0)),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_client_impulse_action(
        &self,
        source: &Rc<ClientImpulseAction>,
    ) {
        fuse_action_copy_archetype_properties(self, &source.fuse_action_rc());
        let hardpoint = source.hardpoint.borrow().clone();
        *self.hardpoint.borrow_mut() = hardpoint;
        self.force.set(source.force.get());
        self.radius.set(source.radius.get());
        self.position_offset.set(source.position_offset.get());
    }
}

impl FuseAction for ClientImpulseAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = Self::new();
        action.copy_archetype_properties_client_impulse_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }
            if ini.is_value("hardpoint") {
                *self.hardpoint.borrow_mut() = CacheString::new_text(Some(&ini.value()));
            } else if ini.is_value("force") {
                self.force.set(ini.get_float(0));
            } else if ini.is_value("radius") {
                self.radius.set(ini.get_float(0));
            } else if ini.is_value("pos_offset") {
                self.position_offset
                    .set(ClientFuseActionBase::read_vector(ini));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let owner = self.owner();
            let hardpoint = self.hardpoint.borrow().value();
            let mut parent = None;
            let mut placement = HardpointInfo::default();
            if Hierarchy::find_hardpoint_in_parent_space(
                owner.get_instance().as_ref(),
                Some(&hardpoint),
                &mut parent,
                &mut placement,
            ) {
                Hierarchy::hardpoint_to_world(owner.get_instance().as_ref(), &mut placement);
                let point =
                    Matrix3::transpose_multiply(placement.orientation, self.position_offset.get())
                        + placement.point;

                let force = self.force.get();
                let radius = self.radius.get();
                if f64::from(radius) > 0.0001 && f64::from(force) > 0.0001 {
                    let mut next = ObjectDatabase::first(ObjectKind::Object);
                    while let Some(game_object) = next {
                        let common_object = game_object.required_common_object();
                        let mut impulse = common_object.get_position() - point;
                        let distance = impulse.magnitude();
                        if force > 0.0 && distance < radius {
                            if f64::from(distance) < 0.0001 {
                                impulse = Vector::new(0.0, force, 0.0);
                            } else {
                                impulse *= ((1.0 - f64::from(distance / radius)) * f64::from(force)
                                    / f64::from(distance))
                                    as f32;
                            }
                            common_object.add_impulse(impulse);
                        }
                        next = game_object.client_game_object_base().next.borrow().clone();
                    }
                }
            }
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ClientFuseAction for ClientImpulseAction {
    fn client_fuse_action_base(&self) -> &ClientFuseActionBase {
        &self.base
    }
    fn client_fuse_action_rc(&self) -> Rc<dyn ClientFuseAction> {
        self.rc()
    }
}
