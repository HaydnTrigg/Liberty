use crate::common::ArchetypeExplosion;
use crate::common::CacheString;
use crate::common::DamageCause;
use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::Hierarchy;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::server::StarSystem;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use crate::server::space::ServerObject;
use crate::server::space::ServerSpace;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ImpulseAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub hardpoint: RefCell<CacheString>,
    pub force: Cell<f32>,
    pub radius: Cell<f32>,
    pub damage: Cell<f32>,
    pub position_offset: Cell<Vector>,
}

impl ImpulseAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            hardpoint: RefCell::new(CacheString::new()),
            force: Cell::new(0.0),
            radius: Cell::new(0.0),
            damage: Cell::new(0.0),
            position_offset: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_impulse_action(&self, other: &Rc<ImpulseAction>) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        *self.hardpoint.borrow_mut() = other.hardpoint.borrow().clone();
        self.force.set(other.force.get());
        self.radius.set(other.radius.get());
        self.damage.set(other.damage.get());
        self.position_offset.set(other.position_offset.get());
    }
}

impl FuseAction for ImpulseAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = ImpulseAction::new();
        action.copy_archetype_properties_impulse_action(&self.rc());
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
            } else if ini.is_value("damage") {
                self.damage.set(ini.get_float(0));
            } else if ini.is_value("pos_offset") {
                let z = ini.get_float(2);
                let y = ini.get_float(1);
                let x = ini.get_float(0);
                self.position_offset.set(Vector::new(x, y, z));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let mut found: Option<Rc<dyn ServerObject>> = None;
            let mut system: Option<Rc<StarSystem>> = None;
            let mut parent: Option<Rc<EngineInstance>> = None;
            let mut hardpoint = HardpointInfo::default();
            let owner = self.required_owner();
            let hardpoint_name = self.hardpoint.borrow().value();
            if ServerSpace::find_object(owner.get_id(), &mut found, &mut system)
                && let Some(system) = system
                && Hierarchy::find_hardpoint_in_parent_space(
                    owner.get_instance().as_ref(),
                    Some(&hardpoint_name),
                    &mut parent,
                    &mut hardpoint,
                )
            {
                Hierarchy::hardpoint_to_world(owner.get_instance().as_ref(), &mut hardpoint);
                let position =
                    Matrix3::transpose_multiply(hardpoint.orientation, self.position_offset.get())
                        + hardpoint.point;

                let explosion = ArchetypeExplosion::new(IdString::new_name(Some("FuseImpulse")));
                explosion.radius.set(self.radius.get());
                explosion.impulse.set(self.force.get());
                explosion.hull_damage.set(self.damage.get());

                let event = ExplosionDamageEvent::new_explosion(explosion);
                event.attacker_id.set(owner.get_id());
                event.source_id.set(owner.get_id());
                event.cause.set(DamageCause::Fuse);
                event.position.set(position);
                system.explosion(&event);
            }
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for ImpulseAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
