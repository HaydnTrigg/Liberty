use crate::common::FormattedStringIds;
use crate::common::StringId;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiFollowDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcFollowObjectDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub report: Cell<StringId>,
    pub target_name: RefCell<String>,
    pub operation: Rc<ShipAiFollowDirective>,
}

impl NpcFollowObjectDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            report: Cell::new(StringId::None),
            target_name: RefCell::new(String::new()),
            operation: ShipAiFollowDirective::new(),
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
}

impl NpcDirective for NpcFollowObjectDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let mut target = self.operation.target.get();
        let missing =
            NpcDirectiveBase::is_named_object_missing(npc, &self.target_name(), &mut target);
        self.operation.target.set(target);
        if missing {
            npc.next_directive();
            return true;
        }

        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        NpcDirectiveBase::delay_ship_events(npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        self.report.set(FormattedStringIds::IDS_SPACE);
        self.set_target_name(ini.get_string(0));
        self.operation.distance.set(ini.get_int(1) as f32);
        if self.operation.distance.get() == -1.0 {
            self.operation
                .distance
                .set(NpcDirectiveBase::DEFAULT_FOLLOW_DISTANCE);
        }

        if !ini.is_empty(2) {
            let mut offset = self.operation.offset.get();
            offset.x = ini.get_int(2) as f32;
            offset.y = ini.get_int(3) as f32;
            offset.z = ini.get_int(4) as f32;
            self.operation.offset.set(offset);
        }
        if !ini.is_empty(5) {
            self.operation.max_range.set(ini.get_int(5) as f32);
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Follow
    }
}
