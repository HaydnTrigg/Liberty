use crate::common::StringId;
use crate::content::encounters::EncounterTextParameter;
use crate::content::random_missions::GrammaticalNumber;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteOfferLine {
    pub this: Weak<Self>,
    pub string_id: Cell<StringId>,
    pub grammatical_number: Cell<GrammaticalNumber>,
    pub parameters: RefCell<Vec<EncounterTextParameter>>,
}

impl VignetteOfferLine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            string_id: Cell::new(StringId::default()),
            grammatical_number: Cell::new(GrammaticalNumber::Any),
            parameters: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn has_parameter(&self, parameter: EncounterTextParameter) -> bool {
        for value in self.parameters.borrow().iter() {
            if *value == parameter {
                return true;
            }
        }
        false
    }
}
