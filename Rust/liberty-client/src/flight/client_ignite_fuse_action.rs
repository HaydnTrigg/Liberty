use crate::flight::ClientFuseAction;
use crate::flight::ClientFuseActionBase;
use crate::flight::ClientFuseDatabase;
use liberty_files::ini::IniReader;
use liberty_game::common::Fuse;
use liberty_game::common::FuseAction;
use liberty_game::common::FuseActionBase;
use liberty_game::common::IdString;
use liberty_game::common::fuse_action_copy_archetype_properties;
use liberty_game::common::fuse_action_load;
use liberty_game::common::fuse_action_unload;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientIgniteFuseAction {
    pub this: Weak<Self>,
    pub base: ClientFuseActionBase,
    pub fuse: Cell<IdString>,
    pub loaded: Cell<bool>,
}

impl ClientIgniteFuseAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientFuseActionBase::new(),
            fuse: Cell::new(IdString::new()),
            loaded: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_client_ignite_fuse_action(
        &self,
        source: &Rc<ClientIgniteFuseAction>,
    ) {
        fuse_action_copy_archetype_properties(self, &source.fuse_action_rc());
        self.fuse.set(source.fuse.get());
    }
}

impl FuseAction for ClientIgniteFuseAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = Self::new();
        action.copy_archetype_properties_client_ignite_fuse_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if !self.read_fuse_action_value(ini) && ini.is_value("fuse") {
                self.fuse.set(IdString::new_name(Some(&ini.value())));
            }
        }
        true
    }
    fn load(&self) -> i32 {
        if !self.loaded.get() {
            self.loaded.set(true);
            if let Some(found) = ClientFuseDatabase::find(self.fuse.get()) {
                found.load();
            }
        }
        fuse_action_load(self)
    }
    fn unload(&self) -> i32 {
        if self.loaded.get() {
            self.loaded.set(false);
            if let Some(found) = ClientFuseDatabase::find(self.fuse.get()) {
                found.un_load();
            }
        }
        fuse_action_unload(self)
    }
}

impl ClientFuseAction for ClientIgniteFuseAction {
    fn client_fuse_action_base(&self) -> &ClientFuseActionBase {
        &self.base
    }
    fn client_fuse_action_rc(&self) -> Rc<dyn ClientFuseAction> {
        self.rc()
    }
}
