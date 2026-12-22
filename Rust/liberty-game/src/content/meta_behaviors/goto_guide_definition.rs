use crate::content::GuideWaypoint;
use crate::content::NameLimits;
use crate::content::meta_behaviors::DockGuideDefinition;
use crate::content::meta_behaviors::MetaBehaviorDefinition;
use crate::content::meta_behaviors::MetaBehaviorDefinitionBase;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorInfoBase;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::server::ShipAiDirectivePriority;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GotoGuideDefinitionBase {
    pub this: Weak<Self>,
    pub base: MetaBehaviorDefinitionBase,
    pub priority: Cell<ShipAiDirectivePriority>,
    pub waypoints: RefCell<Vec<Rc<GuideWaypoint>>>,
    pub offset: Cell<Vector>,
    pub destination: Cell<Vector>,
    pub radius: Cell<f32>,
    pub target: RefCell<String>,
    pub lead: Cell<bool>,
}

impl GotoGuideDefinitionBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: MetaBehaviorDefinitionBase::new(MetaBehaviorType::GotoGuide, None),
            priority: Cell::new(ShipAiDirectivePriority::HoldFire),
            waypoints: RefCell::new(Vec::new()),
            offset: Cell::new(Vector::default()),
            destination: Cell::new(Vector::default()),
            radius: Cell::new(0.0),
            target: RefCell::new(String::new()),
            lead: Cell::new(true),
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

pub trait GotoGuideDefinition: MetaBehaviorDefinition {
    fn goto_guide_definition_base(&self) -> &GotoGuideDefinitionBase;
    fn goto_guide_definition_rc(&self) -> Rc<dyn GotoGuideDefinition>;
    fn target(&self) -> String {
        self.goto_guide_definition_base().target.borrow().clone()
    }
    fn set_target(&self, value: String) {
        *self.goto_guide_definition_base().target.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

pub fn goto_guide_definition_ead<This: GotoGuideDefinition + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) {
    let base = this.goto_guide_definition_base();
    this.set_target(ini.get_string(0));
    let offset_z = ini.get_float(3);
    let offset_y = ini.get_float(2);
    let offset_x = ini.get_float(1);
    base.offset.set(Vector::new(offset_x, offset_y, offset_z));
    let destination_z = ini.get_float(6);
    let destination_y = ini.get_float(5);
    let destination_x = ini.get_float(4);
    base.destination
        .set(Vector::new(destination_x, destination_y, destination_z));
    base.radius.set(ini.get_int(7) as f32);
    if !ini.is_empty(8) {
        base.lead.set(ini.get_bool(8));
    }
    if !ini.is_empty(9) {
        if eq_ignore_case(&ini.get_string(9), "NORMAL") {
            base.priority.set(ShipAiDirectivePriority::MayFight);
        } else if eq_ignore_case(&ini.get_string(9), "ALWAYS_EXECUTE") {
            base.priority.set(ShipAiDirectivePriority::HoldFire);
        }
    }
}

impl MetaBehaviorInfo for GotoGuideDefinitionBase {
    fn meta_behavior_info_base(&self) -> &MetaBehaviorInfoBase {
        &self.base.base
    }
    fn meta_behavior_info_rc(&self) -> Rc<dyn MetaBehaviorInfo> {
        self.rc()
    }
}

impl MetaBehaviorDefinition for GotoGuideDefinitionBase {
    fn meta_behavior_definition_base(&self) -> &MetaBehaviorDefinitionBase {
        &self.base
    }
    fn meta_behavior_definition_rc(&self) -> Rc<dyn MetaBehaviorDefinition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        goto_guide_definition_ead(self, ini)
    }
}

impl GotoGuideDefinition for GotoGuideDefinitionBase {
    fn goto_guide_definition_base(&self) -> &GotoGuideDefinitionBase {
        self
    }
    fn goto_guide_definition_rc(&self) -> Rc<dyn GotoGuideDefinition> {
        self.rc()
    }
}

pub fn goto_guide_definition_of(
    info: &Rc<dyn MetaBehaviorInfo>,
) -> Option<Rc<dyn GotoGuideDefinition>> {
    let any = info.clone() as Rc<dyn Any>;
    let any = match any.downcast::<GotoGuideDefinitionBase>() {
        Ok(definition) => return Some(definition),
        Err(any) => any,
    };
    match any.downcast::<DockGuideDefinition>() {
        Ok(definition) => Some(definition),
        Err(_) => None,
    }
}
