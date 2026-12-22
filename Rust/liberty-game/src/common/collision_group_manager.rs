use crate::common::CacheString;
use crate::common::CollisionGroupInstance;
use crate::common::CollisionGroupTraverser;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::EquippedObject;
use crate::common::SubObjectIds;
use liberty_engine::scene::EngineInstance;
use liberty_platform::Log;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CollisionGroupManager {
    pub this: Weak<Self>,
    pub owner: Option<Weak<dyn EquippedObject>>,
    pub groups: RefCell<BTreeMap<u16, Rc<CollisionGroupInstance>>>,
}

impl CollisionGroupManager {
    pub const MAX_GROUP_DEPTH: i32 = 32767;
    pub fn new(owner: Rc<dyn EquippedObject>) -> Rc<Self> {
        Self::new_weak(Rc::downgrade(&owner))
    }
    pub fn new_weak(owner: Weak<dyn EquippedObject>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: Some(owner),
            groups: RefCell::new(BTreeMap::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn owner_rc(&self) -> Rc<dyn EquippedObject> {
        self.owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The collision group manager's owner is gone.")
    }
    pub fn destruct(&self) {
        if self.clear() != 0 {
            Log::warning("CollisionGroupManager: destroyed with collision groups still present");
        }
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn find_by_name(&self, name: &CacheString) -> Option<Rc<CollisionGroupInstance>> {
        let groups: Vec<Rc<CollisionGroupInstance>> =
            self.groups.borrow().values().cloned().collect();
        groups
            .into_iter()
            .find(|group| group.name().value == name.value && !group.is_dead())
    }
    pub fn find_by_id(&self, id: u16) -> Option<Rc<CollisionGroupInstance>> {
        self.groups.borrow().get(&id).cloned()
    }
    fn upper_bound(&self, id: u16) -> i32 {
        let groups = self.groups.borrow();
        let ids: Vec<u16> = groups.keys().copied().collect();
        let mut low = 0;
        let mut high = ids.len() as i32;
        while low < high {
            let middle = (low + high) / 2;
            if ids[middle as usize] <= id {
                low = middle + 1;
            } else {
                high = middle;
            }
        }
        low
    }
    fn entry_at(&self, index: i32) -> (u16, Rc<CollisionGroupInstance>) {
        let groups = self.groups.borrow();
        let (id, group) = groups
            .iter()
            .nth(index as usize)
            .expect("The collision group index is out of range.");
        (*id, group.clone())
    }
    fn count(&self) -> i32 {
        self.groups.borrow().len() as i32
    }
    pub fn traverse(
        &self,
        traverser: &Rc<CollisionGroupTraverser>,
    ) -> Option<Rc<CollisionGroupInstance>> {
        let index;
        if traverser.restart_pending.get() {
            if self.count() == 0 {
                return None;
            }
            traverser.restart_pending.set(false);
            index = 0;
        } else {
            index = self.upper_bound(traverser.current.get());
            if index == self.count() {
                traverser.restart();
                return None;
            }
        }
        let (id, group) = self.entry_at(index);
        traverser.current.set(id);
        Some(group)
    }
    pub fn instance_to_sub_object_id(&self, instance: Option<&Rc<EngineInstance>>) -> u16 {
        let mut id = SubObjectIds::NONE;
        if instance.is_some() {
            let mut best = Self::MAX_GROUP_DEPTH;
            let groups: Vec<Rc<CollisionGroupInstance>> =
                self.groups.borrow().values().cloned().collect();
            for group in groups {
                if best <= 0 {
                    break;
                }
                let depth = group.instance_depth_in_group(instance);
                if depth != -1 && depth < best {
                    best = depth;
                    id = group.get_id();
                }
            }
        }
        id
    }
    pub fn clear(&self) -> i32 {
        let count = self.count();
        let groups: Vec<Rc<CollisionGroupInstance>> =
            self.groups.borrow().values().cloned().collect();
        for group in groups {
            group.delete();
        }
        self.groups.borrow_mut().clear();
        count
    }
    pub fn count_living(&self) -> i32 {
        let mut count = 0;
        let traverser = CollisionGroupTraverser::new();
        while let Some(group) = self.traverse(&traverser) {
            if !group.is_dead() {
                count += 1;
            }
        }
        count
    }
    pub fn add_group(&self, group: &Rc<CollisionGroupInstance>) {
        let id = group.get_id();
        {
            let mut groups = self.groups.borrow_mut();
            if let std::collections::btree_map::Entry::Vacant(e) = groups.entry(id) {
                e.insert(group.clone());
                return;
            }
        }
        Log::warning(&format!(
            "CollisionGroupManager: insertion failed: group {} already on the list",
            id
        ));
    }
    pub fn destroy_groups(&self, damage: &Rc<DamageList>) {
        let entries = damage.damage_entries.borrow().clone();
        for entry in entries {
            if !SubObjectIds::is_collision_group_id(entry.sub_object_id)
                || entry.fate == DamageEntrySubObjectFate::Alive
            {
                continue;
            }
            if let Some(group) = self.find_by_id(entry.sub_object_id)
                && !group.is_dead()
            {
                group.kill(entry.fate);
            }
        }
        self.destroy_dead_groups();
    }
    pub fn destroy_dead_groups(&self) {
        let mut index = 0;
        while index < self.count() {
            let (id, entry) = self.entry_at(index);
            if !entry.is_destroyed() && entry.is_dead() {
                self.owner_rc().flush_animations();
                self.destroy_dead_group(&entry);
            }
            index = self.upper_bound(id);
        }
    }
    pub fn destroy_lower_groups(&self, group: &Rc<CollisionGroupInstance>) {
        let mut index = 0;
        while index < self.count() {
            let (id, lower) = self.entry_at(index);
            if group.get_id() == lower.get_id()
                || !group.is_instance_in_group(lower.get_root_instance().as_ref())
            {
                index = self.upper_bound(id);
                continue;
            }
            if lower.is_dead() {
                self.destroy_dead_group(&lower);
            } else {
                Log::warning(&format!(
                    "DestroyLowerGroups({}): Deleting UnDead lower group[{}].",
                    group.name().get_string(),
                    lower.name().get_string()
                ));
                Log::warning(&format!(
                    "Dead DUMP: Inst:{}\t ID:{}",
                    lower
                        .get_root_instance()
                        .map_or(-1, |instance| instance.id()),
                    lower.get_id()
                ));
                lower.delete();
                self.groups.borrow_mut().remove(&id);
            }
            index = self.upper_bound(id);
        }
    }
    pub fn destroy_dead_group(&self, group: &Rc<CollisionGroupInstance>) {
        self.destroy_lower_groups(group);
        group.destroy();
    }
}
