use crate::common::Archetype;
use crate::common::FormattedText;
use crate::common::StringId;
use crate::content::encounters::EncounterTextParameter;
use crate::content::encounters::EncounterTextParameterNames;
use crate::content::encounters::IEncounterTextParameters;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterTextBase {
    pub this: Weak<Self>,
    pub text: Rc<FormattedText>,
    pub string_id: Cell<StringId>,
    pub parameters: RefCell<Vec<EncounterTextParameter>>,
}

impl EncounterTextBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            text: FormattedText::new(),
            string_id: Cell::new(StringId::None),
            parameters: RefCell::new(Vec::new()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Default for EncounterTextBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait EncounterText: Any {
    fn encounter_text_base(&self) -> &EncounterTextBase;
    fn encounter_text_rc(&self) -> Rc<dyn EncounterText>;
    fn destruct(&self) {
        encounter_text_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn copy_from(&self, other: &Rc<dyn EncounterText>) {
        let base = self.encounter_text_base();
        let other = other.encounter_text_base();
        base.text.copy_from(&other.text);
        base.string_id.set(other.string_id.get());
        let parameters = other.parameters.borrow().clone();
        let mut own = base.parameters.borrow_mut();
        own.clear();
        own.extend(parameters);
    }
    fn read(&self, ini: &mut IniReader, first_value: u32) {
        encounter_text_ead(self, ini, first_value)
    }
    fn get_text(&self, text_parameters: &Rc<dyn IEncounterTextParameters>) -> Rc<FormattedText> {
        encounter_text_get_text(self, text_parameters)
    }
    fn get_text_own(
        &self,
        text_parameters: &Rc<dyn IEncounterTextParameters>,
    ) -> Rc<FormattedText> {
        let base = self.encounter_text_base();
        if base.text.string_id.get() == StringId::None {
            base.text.begin_mad_lib(base.string_id.get());
            let parameters = base.parameters.borrow().clone();
            for parameter in parameters {
                text_parameters.append_parameter(parameter, &base.text);
            }
        }
        base.text.clone()
    }
    fn is_empty(&self) -> bool {
        encounter_text_is_empty(self)
    }
}

pub fn encounter_text_destruct<This: EncounterText + ?Sized>(this: &This) {
    this.encounter_text_base().text.delete();
}

pub fn encounter_text_ead<This: EncounterText + ?Sized>(
    this: &This,
    ini: &mut IniReader,
    first_value: u32,
) {
    let base = this.encounter_text_base();
    let mut first_value = first_value;
    base.string_id
        .set(StringId(ini.get_int(first_value) as u32));
    first_value = first_value.wrapping_add(1);
    let mut parameter = EncounterTextParameter::None;
    while !ini.is_empty(first_value) {
        let name = ini.get_string(first_value);
        first_value = first_value.wrapping_add(1);
        EncounterTextParameterNames::with_all(|all| {
            Archetype::find_name(&all.borrow(), Some(&name), &mut parameter)
        });
        base.parameters.borrow_mut().push(parameter);
    }
}

pub fn encounter_text_get_text<This: EncounterText + ?Sized>(
    this: &This,
    text_parameters: &Rc<dyn IEncounterTextParameters>,
) -> Rc<FormattedText> {
    this.get_text_own(text_parameters)
}

pub fn encounter_text_is_empty<This: EncounterText + ?Sized>(this: &This) -> bool {
    this.encounter_text_base().string_id.get() == StringId::None
}

impl EncounterText for EncounterTextBase {
    fn encounter_text_base(&self) -> &EncounterTextBase {
        self
    }
    fn encounter_text_rc(&self) -> Rc<dyn EncounterText> {
        self.rc()
    }
}
