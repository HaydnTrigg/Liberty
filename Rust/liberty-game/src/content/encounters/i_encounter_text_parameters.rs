use crate::common::FormattedText;
use crate::content::encounters::EncounterTextParameter;
use std::any::Any;
use std::rc::Rc;

pub trait IEncounterTextParameters: Any {
    fn append_parameter(&self, parameter: EncounterTextParameter, text: &Rc<FormattedText>)
    -> bool;
}
