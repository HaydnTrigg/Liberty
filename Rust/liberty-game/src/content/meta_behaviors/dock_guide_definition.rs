use crate::common::IniReaderExtensionsTrait;
use crate::common::ObjectId;
use crate::content::meta_behaviors::GotoGuideDefinition;
use crate::content::meta_behaviors::GotoGuideDefinitionBase;
use crate::content::meta_behaviors::MetaBehaviorDefinition;
use crate::content::meta_behaviors::MetaBehaviorDefinitionBase;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorInfoBase;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockGuideDefinition {
    pub this: Weak<Self>,
    pub base: GotoGuideDefinitionBase,
    pub dock_target: Cell<ObjectId>,
}

impl DockGuideDefinition {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GotoGuideDefinitionBase::new(),
            dock_target: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl MetaBehaviorInfo for DockGuideDefinition {
    fn meta_behavior_info_base(&self) -> &MetaBehaviorInfoBase {
        &self.base.base.base
    }
    fn meta_behavior_info_rc(&self) -> Rc<dyn MetaBehaviorInfo> {
        self.rc()
    }
}

impl MetaBehaviorDefinition for DockGuideDefinition {
    fn meta_behavior_definition_base(&self) -> &MetaBehaviorDefinitionBase {
        &self.base.base
    }
    fn meta_behavior_definition_rc(&self) -> Rc<dyn MetaBehaviorDefinition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let base = &self.base;
        self.set_target(ini.get_string(0));
        let offset_z = ini.get_number(3) as f32;
        let offset_y = ini.get_number(2) as f32;
        let offset_x = ini.get_number(1) as f32;
        base.offset.set(Vector::new(offset_x, offset_y, offset_z));
        self.dock_target
            .set(ObjectId::from_nickname(Some(&ini.get_string(4))));
        base.radius.set(ini.get_float(5));
    }
}

impl GotoGuideDefinition for DockGuideDefinition {
    fn goto_guide_definition_base(&self) -> &GotoGuideDefinitionBase {
        &self.base
    }
    fn goto_guide_definition_rc(&self) -> Rc<dyn GotoGuideDefinition> {
        self.rc()
    }
}
