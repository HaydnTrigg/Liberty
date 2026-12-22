use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiSetZoneBehaviorParameters;
use crate::server::UserZoneType;
use crate::server::ZoneMode;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcStayInRangeDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub parameters: Rc<ShipAiSetZoneBehaviorParameters>,
    pub target_name: RefCell<String>,
}

impl NpcStayInRangeDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            parameters: ShipAiSetZoneBehaviorParameters::new(),
            target_name: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn target_name(&self) -> String {
        self.target_name.borrow().clone()
    }
    pub fn set_target_name(&self, value: String) {
        *self.target_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn set_target(&self, position: Vector, range: f32) {
        self.parameters.position.set(position);
        self.parameters.radius.set(range);
        self.parameters.zone_type.set(UserZoneType::Sphere);
        self.parameters.mode.set(ZoneMode::KeepIn);
    }
}

impl NpcDirective for NpcStayInRangeDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        NpcDirectiveBase::execute_zone(npc, &self.parameters, &self.target_name())
    }
    fn read(&self, ini: &mut IniReader) {
        let mut name = self.target_name();
        NpcDirectiveBase::read_zone(ini, ZoneMode::KeepIn, &self.parameters, &mut name);
        self.set_target_name(name);
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::StayInRange
    }
}
