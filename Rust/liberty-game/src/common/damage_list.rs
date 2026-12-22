use crate::common::ClientId;
use crate::common::DamageCause;
use crate::common::DamageEntry;
use crate::common::DamageEntrySubObjectFate;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DamageList {
    pub this: Weak<Self>,
    pub damage_entries: RefCell<Vec<DamageEntry>>,
    pub destroyed: Cell<bool>,
    pub cause: Cell<DamageCause>,
    pub inflictor_id: Cell<ObjectId>,
    pub inflictor_owner_player: Cell<ClientId>,
}

impl DamageList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            damage_entries: RefCell::new(Default::default()),
            destroyed: Cell::new(Default::default()),
            cause: Cell::new(Default::default()),
            inflictor_id: Cell::new(Default::default()),
            inflictor_owner_player: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_destroyed(&self) -> bool {
        self.destroyed.get()
    }
    pub fn is_inflictor_a_player(&self) -> bool {
        self.inflictor_owner_player.get() != ClientId::none()
    }
    pub fn duplicate(&self) -> Rc<DamageList> {
        let copy = DamageList::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<DamageList>) {
        if !std::ptr::eq(other.as_ref(), self) {
            let entries = other.damage_entries.borrow().clone();
            let mut own = self.damage_entries.borrow_mut();
            own.clear();
            own.extend(entries);
        }
        self.destroyed.set(other.destroyed.get());
        self.cause.set(other.cause.get());
        self.inflictor_id.set(other.inflictor_id.get());
        self.inflictor_owner_player
            .set(other.inflictor_owner_player.get());
    }
    pub fn damage_cause_to_string() -> Option<String> {
        Some("???".to_string())
    }
    pub fn get_hit_points_left(&self, sub_object_id: u16) -> f32 {
        for entry in self.damage_entries.borrow().iter() {
            if entry.sub_object_id == sub_object_id {
                return entry.health;
            }
        }
        -1.0
    }
    pub fn add_damage_entry(
        &self,
        sub_object_id: u16,
        health: f32,
        fate: DamageEntrySubObjectFate,
    ) {
        let mut found = false;
        {
            let mut entries = self.damage_entries.borrow_mut();
            for entry in entries.iter_mut() {
                if entry.sub_object_id == sub_object_id {
                    entry.health = if health < entry.health {
                        health
                    } else {
                        entry.health
                    };
                    entry.fate = if entry.fate < fate { fate } else { entry.fate };
                    found = true;
                    break;
                }
            }
            if !found {
                entries.push(DamageEntry::new_sub_object_id_health_fate(
                    sub_object_id,
                    health,
                    fate,
                ));
            }
        }
        if sub_object_id == SubObjectIds::ROOT && health <= 0.0 {
            self.destroyed.set(true);
        }
    }
}
