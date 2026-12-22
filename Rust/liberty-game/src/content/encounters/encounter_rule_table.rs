use crate::content::encounters::EncounterObjective;
use crate::content::encounters::EncounterObjectiveKind;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterRuleTable {
    pub this: Weak<Self>,
    pub base: RefCell<BTreeMap<EncounterObjectiveKind, Option<Rc<dyn EncounterObjective>>>>,
}

impl EncounterRuleTable {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get(&self, r#type: EncounterObjectiveKind) -> Option<Rc<dyn EncounterObjective>> {
        let mut base = self.base.borrow_mut();
        match base.get(&r#type) {
            Some(objective) => objective.clone(),
            None => {
                base.insert(r#type, None);
                None
            }
        }
    }
    pub fn set(&self, r#type: EncounterObjectiveKind, value: Option<Rc<dyn EncounterObjective>>) {
        self.base.borrow_mut().insert(r#type, value);
    }
    pub fn require(&self, r#type: EncounterObjectiveKind) -> Rc<dyn EncounterObjective> {
        self.get(r#type)
            .unwrap_or_else(|| panic!("The table has no objective of kind {:?}.", r#type))
    }
    pub fn contains_key(&self, r#type: EncounterObjectiveKind) -> bool {
        self.base.borrow().contains_key(&r#type)
    }
    pub fn destruct(&self) {
        let types: Vec<EncounterObjectiveKind> = self.base.borrow().keys().copied().collect();
        for r#type in types {
            if let Some(objective) = self.get(r#type) {
                objective.delete();
            }
            self.set(r#type, None);
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
