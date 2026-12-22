use crate::common::Archetype;
use crate::common::FormattedText;
use crate::common::StringId;
use crate::content::encounters::EncounterTextParameter;
use crate::content::encounters::EncounterTextParameterNames;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::random_missions::GrammaticalNumber;
use crate::content::random_missions::VignetteOfferLine;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteOfferText {
    pub this: Weak<Self>,
    pub append_mode: Cell<bool>,
    pub lines: RefCell<Vec<Rc<VignetteOfferLine>>>,
}

impl VignetteOfferText {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            append_mode: Cell::new(Default::default()),
            lines: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read(&self, ini: &mut IniReader) {
        let mode = ini.get_string(0);
        if eq_ignore_case(&mode, "append") {
            self.append_mode.set(true);
        } else if eq_ignore_case(&mode, "replace") {
            self.append_mode.set(false);
        }
        let mut new_line = true;
        let mut value_index: u32 = 1;
        while !ini.is_empty(value_index) {
            if new_line {
                new_line = false;
                self.lines.borrow_mut().push(VignetteOfferLine::new());
            }
            let line = self
                .lines
                .borrow()
                .last()
                .cloned()
                .expect("Index was out of range.");
            let value = ini.get_string(value_index);
            if Numbers::parse_int(&value) != 0 {
                line.string_id
                    .set(StringId(ini.get_int(value_index) as u32));
                value_index += 1;
                let mut parameter = EncounterTextParameter::None;
                while !ini.is_empty(value_index)
                    && EncounterTextParameterNames::with_all(|all| {
                        Archetype::find_name(
                            &all.borrow(),
                            Some(&ini.get_string(value_index)),
                            &mut parameter,
                        )
                    })
                {
                    line.parameters.borrow_mut().push(parameter);
                    value_index += 1;
                }
                new_line = true;
            } else {
                if eq_ignore_case(&value, "singular") {
                    line.grammatical_number.set(GrammaticalNumber::Singular);
                } else if eq_ignore_case(&value, "plural") {
                    line.grammatical_number.set(GrammaticalNumber::Plural);
                }
                value_index += 1;
            }
        }
    }
    pub fn append(
        &self,
        offer_singular: bool,
        hostile_singular: bool,
        text: &Rc<FormattedText>,
        text_parameters: &Rc<dyn IEncounterTextParameters>,
    ) {
        let lines = self.lines.borrow().clone();
        for line in lines {
            let fits = match line.grammatical_number.get() {
                GrammaticalNumber::Singular => {
                    (line.has_parameter(EncounterTextParameter::OfferGroup) && offer_singular)
                        || (line.has_parameter(EncounterTextParameter::HostileGroup)
                            && hostile_singular)
                }
                GrammaticalNumber::Plural => {
                    (line.has_parameter(EncounterTextParameter::OfferGroup) && !offer_singular)
                        || (line.has_parameter(EncounterTextParameter::HostileGroup)
                            && !hostile_singular)
                }
                GrammaticalNumber::Any => true,
            };
            if !fits {
                continue;
            }
            let part = FormattedText::new();
            part.begin_mad_lib(line.string_id.get());
            let parameters = line.parameters.borrow().clone();
            for parameter in parameters {
                text_parameters.append_parameter(parameter, &part);
            }
            text.append_formatted_text(&part);
        }
    }
}
