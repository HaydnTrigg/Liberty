use crate::content::ControlledObject;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcSetLifeTimeDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub life_time: Cell<i32>,
}

impl NpcSetLifeTimeDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            life_time: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl NpcDirective for NpcSetLifeTimeDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let time = self.life_time.get() as f32;

        if npc.is_npc_ship() {
            let ship = (npc.clone() as Rc<dyn Any>)
                .downcast::<NpcShip>()
                .expect("Specified cast is not valid.");
            ship.despawn_time.set(time);
            ship.despawn_timer.set(time);
        }

        if let Some(system) = npc.get_system() {
            let ships = system.ships.borrow().clone();
            for ship in ships {
                if ship.get_id() != npc.get_id()
                    && npc.npc_directives_base().leader.get() != -1
                    && ship.base.leader.get() == npc.npc_directives_base().leader.get()
                {
                    ship.despawn_time.set(time);
                    ship.despawn_timer.set(time);
                }
            }
        }

        npc.next_directive();
        true
    }
    fn read(&self, ini: &mut IniReader) {
        self.life_time.set(ini.get_int(0));
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::SetLifeTime
    }
}
