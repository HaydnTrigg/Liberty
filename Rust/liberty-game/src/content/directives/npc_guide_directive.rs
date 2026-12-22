use crate::common::FormattedStringIds;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::GotoType;
use crate::server::ShipAiGuideDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcGuideDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiGuideDirective>,
    pub report: Cell<StringId>,
    pub object_name: RefCell<String>,
}

impl NpcGuideDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiGuideDirective::new(),
            report: Cell::new(StringId::None),
            object_name: RefCell::new(String::new()),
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
    pub fn setup(
        &self,
        guided_object: ObjectId,
        offset: Vector,
        position: Vector,
        range: f32,
        lead: bool,
        keep_moving: bool,
    ) {
        let operation = &self.operation;
        operation.goto.goto_type.set(GotoType::Position);
        operation.goto.position.set(position);
        operation.goto.range.set(range);
        operation.goto.keep_moving.set(keep_moving);
        operation.goto.pace_object.set(guided_object);
        operation.goto.pace_near_distance.set(200.0);
        operation.goto.pace_far_distance.set(500.0);
        operation.follow.target.set(guided_object);
        operation.follow.offset.set(offset);
        operation.lead.set(lead);
    }
}

impl NpcDirective for NpcGuideDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let mut pace_object = self.operation.goto.pace_object.get();
        let missing =
            NpcDirectiveBase::is_named_object_missing(npc, &self.object_name(), &mut pace_object);
        self.operation.goto.pace_object.set(pace_object);
        if missing {
            npc.next_directive();
            return true;
        }

        self.operation
            .follow
            .target
            .set(self.operation.goto.pace_object.get());
        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        NpcDirectiveBase::delay_ship_events(npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        let operation = &self.operation;
        self.report.set(FormattedStringIds::IDS_SPACE);
        self.set_object_name(ini.get_string(0));
        let mut offset = operation.follow.offset.get();
        offset.x = ini.get_int(1) as f32;
        offset.y = ini.get_int(2) as f32;
        offset.z = ini.get_int(3) as f32;
        operation.follow.offset.set(offset);
        operation.goto.goto_type.set(GotoType::Position);
        NpcDirectiveBase::read_goto_kind(&ini.get_string(4), &operation.goto);

        let mut position = operation.goto.position.get();
        position.x = ini.get_int(5) as f32;
        position.y = ini.get_int(6) as f32;
        position.z = ini.get_int(7) as f32;
        operation.goto.position.set(position);
        operation.goto.range.set(ini.get_int(8) as f32);
        operation.goto.keep_moving.set(ini.get_bool(9));
        operation.goto.thrust.set(ini.get_int(10) as f32);
        operation
            .goto
            .pace_near_distance
            .set(ini.get_int(11) as f32);
        operation.goto.pace_far_distance.set(ini.get_int(12) as f32);
        let mut report = self.report.get();
        NpcDirectiveBase::read_guide_options(ini, 13, operation, &mut report);
        self.report.set(report);
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Guide
    }
}
