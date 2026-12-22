use crate::common::FormattedStringIds;
use crate::common::StringId;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::GotoType;
use crate::server::ShipAiGuideDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcGuideShipDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiGuideDirective>,
    pub report: Cell<StringId>,
    pub object_name: RefCell<String>,
    pub guided_name: RefCell<String>,
}

impl NpcGuideShipDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiGuideDirective::new(),
            report: Cell::new(StringId::None),
            object_name: RefCell::new(String::new()),
            guided_name: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object_name(&self) -> String {
        self.object_name.borrow().clone()
    }
    pub fn set_object_name(&self, value: String) {
        *self.object_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn guided_name(&self) -> String {
        self.guided_name.borrow().clone()
    }
    pub fn set_guided_name(&self, value: String) {
        *self.guided_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl NpcDirective for NpcGuideShipDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let operation = &self.operation;
        operation
            .goto
            .pace_object
            .set(NpcDirectiveBase::find_directive_object(
                npc,
                &self.guided_name(),
            ));
        let mut missing = !operation.goto.pace_object.get().is_valid();
        if !missing {
            operation
                .goto
                .target
                .set(NpcDirectiveBase::find_directive_object(
                    npc,
                    &self.object_name(),
                ));
            missing = !operation.goto.target.get().is_valid();
        }
        if missing {
            npc.next_directive();
            return true;
        }

        operation
            .follow
            .target
            .set(operation.goto.pace_object.get());
        let operation: Rc<dyn ShipAiOperation> = operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        NpcDirectiveBase::delay_ship_events(npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        let operation = &self.operation;
        self.report.set(FormattedStringIds::IDS_SPACE);
        self.set_guided_name(ini.get_string(0));
        let mut offset = operation.follow.offset.get();
        offset.x = ini.get_int(1) as f32;
        offset.y = ini.get_int(2) as f32;
        offset.z = ini.get_int(3) as f32;
        operation.follow.offset.set(offset);
        operation.goto.goto_type.set(GotoType::Object);
        NpcDirectiveBase::read_goto_kind(&ini.get_string(4), &operation.goto);

        self.set_object_name(ini.get_string(5));
        operation.goto.range.set(ini.get_int(6) as f32);
        operation.goto.keep_moving.set(ini.get_bool(7));
        operation.goto.thrust.set(ini.get_int(8) as f32);
        operation.goto.pace_near_distance.set(ini.get_int(9) as f32);
        operation.goto.pace_far_distance.set(ini.get_int(10) as f32);
        let mut report = self.report.get();
        NpcDirectiveBase::read_guide_options(ini, 11, operation, &mut report);
        self.report.set(report);
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::GuideShip
    }
}
