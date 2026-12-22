use crate::common::BaseWatcher;
use crate::common::ClientId;
use crate::common::Equip;
use crate::common::EquipType;
use crate::common::EquippedObject;
use crate::common::ObjectResult;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::TractorEquip;
use crate::common::Watcher;
use crate::common::ai::PilotState;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TractorManager {
    pub this: Weak<Self>,
    pub pilot: Weak<PilotState>,
    pub loot: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub tractor_id: Cell<u16>,
}

impl TractorManager {
    pub fn new(pilot: Weak<PilotState>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            pilot,
            loot: Watcher::new(None),
            tractor_id: Cell::new(SubObjectIds::NONE),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pilot(&self) -> Rc<PilotState> {
        self.pilot.upgrade().expect("The pilot is gone.")
    }
    pub fn destruct(&self) {
        self.loot.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn initialize(&self) {
        let mut ids = [self.tractor_id.get()];
        self.pilot()
            .required_ship()
            .find_equipment(&mut ids, 1, EquipType::Tractor);
        self.tractor_id.set(ids[0]);
    }
    pub fn tractor_in(&self, loot: Option<&Rc<dyn SpaceObject>>) -> bool {
        let Some(loot) = loot else {
            return false;
        };
        if self.tractor_id.get() == SubObjectIds::NONE {
            return false;
        }
        if let Some(current) = self.loot.get()
            && loot.get_id() == current.get_id()
        {
            return false;
        }
        self.loot.set_t(Some(loot));
        self.pilot().required_ship().tractor_single(
            self.tractor_id.get(),
            self.loot.get().as_ref(),
            ClientId::local(),
        ) == ObjectResult::Ok
    }
    pub fn is_pulling(&self) -> bool {
        if self.loot.get().is_none() {
            return false;
        }
        let ship_object = self.pilot().required_ship();
        let ship_object: &dyn ReadOnlySpaceObject = &*ship_object;
        let ship = ship_object.require_common_object::<Ship>();
        match ship
            .equipped_object_base()
            .equip_manager
            .find_by_id(self.tractor_id.get())
            .and_then(|equip| equip.downcast::<TractorEquip>())
        {
            Some(tractor) => tractor.is_active(),
            None => false,
        }
    }
    pub fn stop(&self) {
        if self.loot.get().is_none() || self.tractor_id.get() == SubObjectIds::NONE {
            return;
        }
        self.loot.set_t(None);
        self.pilot()
            .required_ship()
            .toggle_item(self.tractor_id.get(), false, ClientId::local());
    }
}
