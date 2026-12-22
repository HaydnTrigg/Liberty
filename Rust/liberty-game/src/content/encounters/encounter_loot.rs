use crate::common::ClientId;
use crate::common::GoodId;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectBase;
use crate::content::encounters::EncounterPartKind;
use crate::content::encounters::LootGoal;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterLoot {
    pub this: Weak<Self>,
    pub base: EncounterObjectBase,
    pub owner: Cell<ObjectId>,
    pub count: Cell<i32>,
    pub kind: Cell<EncounterPartKind>,
    pub goal: Cell<LootGoal>,
    pub carrier_client: Cell<ClientId>,
    pub cargo_id: Cell<u16>,
    pub good: Cell<GoodId>,
}

impl EncounterLoot {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EncounterObjectBase::new(),
            owner: Cell::new(ObjectId::default()),
            count: Cell::new(0),
            kind: Cell::new(EncounterPartKind::default()),
            goal: Cell::new(LootGoal::default()),
            carrier_client: Cell::new(ClientId::default()),
            cargo_id: Cell::new(SubObjectIds::NONE),
            good: Cell::new(GoodId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<EncounterLoot> {
        let copy = EncounterLoot::new();
        copy.copy_from_encounter_loot(&self.rc());
        copy
    }
    pub fn copy_from_encounter_loot(&self, other: &Rc<EncounterLoot>) {
        let object: Rc<dyn EncounterObject> = other.clone();
        self.copy_from(&object);
        self.owner.set(other.owner.get());
        self.count.set(other.count.get());
        self.kind.set(other.kind.get());
        self.goal.set(other.goal.get());
        self.carrier_client.set(other.carrier_client.get());
        self.cargo_id.set(other.cargo_id.get());
        self.good.set(other.good.get());
    }
}

impl EncounterObject for EncounterLoot {
    fn encounter_object_base(&self) -> &EncounterObjectBase {
        &self.base
    }
    fn encounter_object_rc(&self) -> Rc<dyn EncounterObject> {
        self.rc()
    }
}
