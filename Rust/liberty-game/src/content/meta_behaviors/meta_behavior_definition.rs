use crate::content::NameLimits;
use crate::content::NpcShip;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorInfoBase;
use crate::content::meta_behaviors::MetaBehaviorType;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct MetaBehaviorDefinitionBase {
    pub base: MetaBehaviorInfoBase,
    pub line: RefCell<String>,
}

impl MetaBehaviorDefinitionBase {
    pub fn new(r#type: MetaBehaviorType, owner: Option<&Rc<NpcShip>>) -> Self {
        Self {
            base: MetaBehaviorInfoBase::new(r#type, owner.cloned()),
            line: RefCell::new(String::new()),
        }
    }
}

pub trait MetaBehaviorDefinition: MetaBehaviorInfo {
    fn meta_behavior_definition_base(&self) -> &MetaBehaviorDefinitionBase;
    fn meta_behavior_definition_rc(&self) -> Rc<dyn MetaBehaviorDefinition>;
    fn read(&self, ini: &mut IniReader) {
        meta_behavior_definition_ead(self, ini)
    }
    fn read_section(&self, ini: &mut IniReader) {
        self.set_line(ini.line());
        self.read(ini);
    }
    fn line(&self) -> String {
        self.meta_behavior_definition_base().line.borrow().clone()
    }
    fn set_line(&self, value: String) {
        *self.meta_behavior_definition_base().line.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LINE).unwrap_or_default();
    }
}

pub fn meta_behavior_definition_ead<This: MetaBehaviorDefinition + ?Sized>(
    _this: &This,
    _ini: &mut IniReader,
) {
}
