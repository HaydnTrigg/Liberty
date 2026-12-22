use crate::common::Archetype;
use crate::content::encounters::EncounterObjectiveKind;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextBase;
use crate::content::random_missions::VignetteNode;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteObjectiveTexts {
    pub this: Weak<Self>,
    pub base: RefCell<BTreeMap<EncounterObjectiveKind, Rc<dyn EncounterText>>>,
}

impl VignetteObjectiveTexts {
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
    pub fn for_type(&self, r#type: EncounterObjectiveKind) -> Rc<dyn EncounterText> {
        if let Some(text) = self.base.borrow().get(&r#type) {
            return text.clone();
        }
        let text: Rc<dyn EncounterText> = EncounterTextBase::new_rc();
        self.base.borrow_mut().insert(r#type, text.clone());
        text
    }
    pub fn read(&self, ini: &mut IniReader, first: u32) {
        let mut first = first;
        let mut r#type = EncounterObjectiveKind::None;
        let name = ini.get_string(first);
        first += 1;
        VignetteNode::with_objective_names(|names| {
            Archetype::find_name(&names.borrow(), Some(&name), &mut r#type)
        });
        let text = self.for_type(r#type);
        text.encounter_text_base().parameters.borrow_mut().clear();
        text.read(ini, first);
    }
}
