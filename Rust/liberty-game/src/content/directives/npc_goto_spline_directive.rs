use crate::common::FormattedStringIds;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcGotoDirective;
use crate::content::directives::NpcGotoDirectiveBase;
use crate::server::GotoType;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcGotoSplineDirective {
    pub this: Weak<Self>,
    pub base: NpcGotoDirectiveBase,
    pub pace_name: RefCell<String>,
}

impl NpcGotoSplineDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcGotoDirectiveBase::new(),
            pace_name: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pace_name(&self) -> String {
        self.pace_name.borrow().clone()
    }
    pub fn set_pace_name(&self, value: String) {
        *self.pace_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl NpcDirective for NpcGotoSplineDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        NpcDirectiveBase::execute_goto_position(npc, &self.pace_name(), &self.base.operation)
    }
    fn read(&self, ini: &mut IniReader) {
        let operation = &self.base.operation;
        self.base.report.set(FormattedStringIds::IDS_SPACE);
        NpcDirectiveBase::read_goto_kind(&ini.get_string(0), operation);

        operation.goto_type.set(GotoType::Spline);
        {
            let z = ini.get_float(3);
            let y = ini.get_float(2);
            let x = ini.get_float(1);
            operation.spline.points.borrow_mut()[2] = Vector::new(x, y, z);
        }
        {
            let z = ini.get_float(6);
            let y = ini.get_float(5);
            let x = ini.get_float(4);
            operation.spline.points.borrow_mut()[0] = Vector::new(x, y, z);
        }
        {
            let z = ini.get_float(9);
            let y = ini.get_float(8);
            let x = ini.get_float(7);
            operation.spline.points.borrow_mut()[1] = Vector::new(x, y, z);
        }
        {
            let z = ini.get_float(12);
            let y = ini.get_float(11);
            let x = ini.get_float(10);
            operation.spline.points.borrow_mut()[3] = Vector::new(x, y, z);
        }
        operation.range.set(ini.get_float(13));
        operation.keep_moving.set(ini.get_bool(14));
        if !ini.is_empty(15) {
            operation.thrust.set(ini.get_int(15) as f32);
        }
        let mut pace = self.pace_name();
        let mut report = self.base.report.get();
        NpcDirectiveBase::read_goto_pace(ini, 16, &mut pace, operation, &mut report);
        self.base.report.set(report);
        self.set_pace_name(pace);
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::GotoSpline
    }
}

impl NpcGotoDirective for NpcGotoSplineDirective {
    fn npc_goto_directive_base(&self) -> &NpcGotoDirectiveBase {
        &self.base
    }
    fn npc_goto_directive_rc(&self) -> Rc<dyn NpcGotoDirective> {
        self.rc()
    }
}
