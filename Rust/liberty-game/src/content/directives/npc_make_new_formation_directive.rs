use crate::common::NicknameId;
use crate::content::ControlledObject;
use crate::content::Formation;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::space::NpcGroups;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcMakeNewFormationDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub formation: RefCell<Option<Rc<Formation>>>,
    pub members: RefCell<Vec<String>>,
    pub add_followers: Cell<bool>,
}

impl NpcMakeNewFormationDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            formation: RefCell::new(Default::default()),
            members: RefCell::new(Default::default()),
            add_followers: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_formation(&self) -> Rc<Formation> {
        self.formation
            .borrow()
            .clone()
            .expect("The directive names no formation.")
    }
}

impl NpcDirective for NpcMakeNewFormationDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        if let Some(system) = npc.get_system() {
            let mut ships: Vec<Rc<dyn NpcDirectives>> = vec![npc.clone()];

            let members = self.members.borrow().clone();
            for member in &members {
                if let Some(ship) = system.find_npc_ship_nickname(member)
                    && ship.get_id() != npc.get_id()
                {
                    ship.cancel_directives();
                    ships.push(ship);
                }
            }

            NpcGroups::form_ships(
                &mut ships,
                &self.required_formation(),
                self.add_followers.get(),
            );
        }

        npc.next_directive();
        true
    }
    fn read(&self, ini: &mut IniReader) {
        self.add_followers.set(false);
        let formation = Formation::find(NicknameId::create(Some(&ini.get_string(0))));
        *self.formation.borrow_mut() = formation.clone();
        if formation.is_none() {
            return;
        }

        let mut value_index = 1u32;
        while !ini.is_empty(value_index) {
            let member = ini.get_string(value_index);
            if eq_ignore_case(&member, "ADD_FOLLOWERS") {
                self.add_followers.set(true);
            } else {
                self.members
                    .borrow_mut()
                    .push(NameLimits::cut(Some(&member), NameLimits::NICKNAME).unwrap_or_default());
            }
            value_index += 1;
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::MakeNewFormation
    }
}
