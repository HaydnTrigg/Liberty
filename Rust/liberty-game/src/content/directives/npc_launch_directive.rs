use crate::common::ObjectId;
use crate::common::TerminalType;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::docking::DockRequests;
use crate::content::docking::WingDocking;
use crate::server::ShipAiLaunchDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcLaunchDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiLaunchDirective>,
}

impl NpcLaunchDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiLaunchDirective::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_target(&self, target: ObjectId, dock_point_index: i32, terminal: TerminalType) {
        self.operation.target.set(target);
        self.operation.index.set(dock_point_index);
        self.operation.terminal.set(terminal);
    }
}

impl NpcDirective for NpcLaunchDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let operation = &self.operation;
        if operation.index.get() == -1 || operation.target.get() == ObjectId::none() {
            let mut dock_point_index = operation.index.get() as u32;
            let mut target = operation.target.get();
            let mut terminal = operation.terminal.get();
            let has_reservation = DockRequests::find_dock_reservation_terminal_type(
                npc.get_id(),
                &mut target,
                &mut dock_point_index,
                &mut terminal,
            );
            operation.target.set(target);
            operation.terminal.set(terminal);
            operation.index.set(dock_point_index as i32);
            if !has_reservation {
                return false;
            }
        }

        let operation: Rc<dyn ShipAiOperation> = operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        WingDocking::set_ship_lights(npc.get_id(), false);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        self.operation
            .target
            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));
        self.operation.index.set(ini.get_int(1));

        let type_name = ini.get_string(2);
        let launch_types = NpcDirectiveBase::with_launch_types(|types| types.borrow().clone());
        for launch_type in &launch_types {
            if eq_ignore_case(&type_name, launch_type.name.as_deref().unwrap_or_default()) {
                self.operation.terminal.set(launch_type.r#type);
                break;
            }
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Launch
    }
}
