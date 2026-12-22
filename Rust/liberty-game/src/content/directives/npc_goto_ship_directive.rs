use crate::common::FormattedStringIds;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcGotoDirective;
use crate::content::directives::NpcGotoDirectiveBase;
use crate::server::GotoType;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcGotoShipDirective {
    pub this: Weak<Self>,
    pub base: NpcGotoDirectiveBase,
    pub target_name: RefCell<String>,
    pub pace_name: RefCell<String>,
}

impl NpcGotoShipDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcGotoDirectiveBase::new(),
            target_name: RefCell::new(String::new()),
            pace_name: RefCell::new(String::new()),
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
    pub fn pace_name(&self) -> String {
        self.pace_name.borrow().clone()
    }
    pub fn set_pace_name(&self, value: String) {
        *self.pace_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl NpcDirective for NpcGotoShipDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let operation = &self.base.operation;
        let mut target = operation.target.get();
        let mut missing =
            NpcDirectiveBase::is_named_object_missing(npc, &self.target_name(), &mut target);
        operation.target.set(target);
        if !missing {
            let mut pace_object = operation.pace_object.get();
            missing =
                NpcDirectiveBase::is_named_object_missing(npc, &self.pace_name(), &mut pace_object);
            operation.pace_object.set(pace_object);
        }
        if missing {
            npc.next_directive();
            return true;
        }

        let operation: Rc<dyn ShipAiOperation> = operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        NpcDirectiveBase::delay_ship_events(npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        let operation = &self.base.operation;
        self.base.report.set(FormattedStringIds::IDS_SPACE);
        NpcDirectiveBase::read_goto_kind(&ini.get_string(0), operation);

        operation.goto_type.set(GotoType::Object);
        self.set_target_name(ini.get_string(1));
        operation.range.set(ini.get_float(2));
        operation
            .keep_moving
            .set(eq_ignore_case(&ini.get_string(3), "true"));
        if !ini.is_empty(4) {
            operation.thrust.set(ini.get_int(4) as f32);
        }
        let mut pace = self.pace_name();
        let mut report = self.base.report.get();
        NpcDirectiveBase::read_goto_pace(ini, 5, &mut pace, operation, &mut report);
        self.base.report.set(report);
        self.set_pace_name(pace);
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::GotoShip
    }
}

impl NpcGotoDirective for NpcGotoShipDirective {
    fn npc_goto_directive_base(&self) -> &NpcGotoDirectiveBase {
        &self.base
    }
    fn npc_goto_directive_rc(&self) -> Rc<dyn NpcGotoDirective> {
        self.rc()
    }
}
