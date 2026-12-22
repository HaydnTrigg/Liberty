use crate::flight::ClientFuseAction;
use crate::flight::ClientFuseActionBase;
use crate::flight::ClientGameObject;
use crate::flight::ExplosionAction;
use crate::flight::ExplosionResources;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::HardpointInfo;
use liberty_files::ini::IniReader;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeExplosion;
use liberty_game::common::CacheString;
use liberty_game::common::ExplosionProcess;
use liberty_game::common::FuseAction;
use liberty_game::common::FuseActionBase;
use liberty_game::common::Hierarchy;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::fuse_action_copy_archetype_properties;
use liberty_game::common::fuse_action_trigger;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct StartExplosionAction {
    pub this: Weak<Self>,
    pub base: ClientFuseActionBase,
    pub explosion: Cell<IdString>,
    pub hardpoint: RefCell<CacheString>,
    pub position_offset: Cell<Vector>,
    pub loaded_explosion: RefCell<Option<Rc<ArchetypeExplosion>>>,
}

impl StartExplosionAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientFuseActionBase::new(),
            explosion: Cell::new(IdString::new()),
            hardpoint: RefCell::new(CacheString::new()),
            position_offset: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            loaded_explosion: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_start_explosion_action(
        &self,
        source: &Rc<StartExplosionAction>,
    ) {
        fuse_action_copy_archetype_properties(self, &source.fuse_action_rc());
        self.explosion.set(source.explosion.get());
        let hardpoint = source.hardpoint.borrow().clone();
        *self.hardpoint.borrow_mut() = hardpoint;
        self.position_offset.set(source.position_offset.get());
    }
}

impl FuseAction for StartExplosionAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = Self::new();
        action.copy_archetype_properties_start_explosion_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }
            if ini.is_value("explosion") {
                self.explosion.set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("hardpoint") {
                *self.hardpoint.borrow_mut() = CacheString::new_text(Some(&ini.value()));
            } else if ini.is_value("pos_offset") {
                self.position_offset
                    .set(ClientFuseActionBase::read_vector(ini));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered()
            && let Some(explosion) = Archetype::get_explosion(self.explosion.get())
            && explosion.process.get() == ExplosionProcess::None
        {
            let owner = self.owner();
            let mut parent = None;
            let mut placement = HardpointInfo::default();
            let hardpoint = self.hardpoint.borrow().value();
            if Hierarchy::find_hardpoint_in_object_space(
                owner.get_instance().as_ref(),
                Some(&hardpoint),
                &mut parent,
                &mut placement,
            ) {
                Hierarchy::hardpoint_to_world(parent.as_ref(), &mut placement);
                let object: Rc<dyn ClientGameObject> = owner.clone();
                let action = ExplosionAction::create(
                    &explosion,
                    &object,
                    placement.orientation * self.position_offset.get() + placement.point,
                );
                owner.client_game_object_base().actions.add(Some(&action));
            }
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
    fn untrigger(&self, sub_object: u16) {
        liberty_game::common::fuse_action_untrigger(self, sub_object);
        if self
            .fuse_action_base()
            .triggered_sub_objects
            .borrow()
            .is_empty()
        {
            self.fuse_action_base().triggered.set(false);
        }
    }
    fn load(&self) -> i32 {
        let explosion = Archetype::get_explosion(self.explosion.get());
        if let Some(explosion) = &explosion {
            ExplosionResources::add_reference(Some(explosion));
        }
        *self.loaded_explosion.borrow_mut() = explosion;
        liberty_game::common::fuse_action_load(self)
    }
    fn unload(&self) -> i32 {
        let explosion = self.loaded_explosion.borrow().clone();
        if let Some(explosion) = explosion {
            ExplosionResources::release(Some(&explosion));
        }
        liberty_game::common::fuse_action_unload(self)
    }
}

impl ClientFuseAction for StartExplosionAction {
    fn client_fuse_action_base(&self) -> &ClientFuseActionBase {
        &self.base
    }
    fn client_fuse_action_rc(&self) -> Rc<dyn ClientFuseAction> {
        self.rc()
    }
}
