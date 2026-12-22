use crate::content::NameLimits;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorDefinition;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct GuideBehaviorBase {
    pub base: MetaBehaviorBase,
    pub line: RefCell<String>,
}

impl GuideBehaviorBase {
    pub fn new(definition: &Rc<dyn MetaBehaviorDefinition>) -> Self {
        let info: Rc<dyn MetaBehaviorInfo> = definition.clone();
        let value = Self {
            base: MetaBehaviorBase::new_info(&info),
            line: RefCell::new(String::new()),
        };
        *value.line.borrow_mut() =
            NameLimits::cut(Some(&definition.line()), NameLimits::LINE).unwrap_or_default();
        value
    }
    pub fn new_other(other: &Rc<dyn GuideBehavior>) -> Self {
        let behavior: Rc<dyn MetaBehavior> = other.clone();
        let value = Self {
            base: MetaBehaviorBase::new(&behavior),
            line: RefCell::new(String::new()),
        };
        *value.line.borrow_mut() =
            NameLimits::cut(Some(&other.line()), NameLimits::LINE).unwrap_or_default();
        value
    }
}

pub trait GuideBehavior: MetaBehavior {
    fn guide_behavior_base(&self) -> &GuideBehaviorBase;
    fn guide_behavior_rc(&self) -> Rc<dyn GuideBehavior>;
    fn line(&self) -> String {
        self.guide_behavior_base().line.borrow().clone()
    }
    fn set_line(&self, value: String) {
        *self.guide_behavior_base().line.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LINE).unwrap_or_default();
    }
}
