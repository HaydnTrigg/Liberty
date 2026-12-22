use crate::common::NicknameId;
use crate::content::ControlledObject;
use crate::content::Formation;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::space::NpcGroups;
use crate::server::ShipAiFollowDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcFollowPlayerDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub formation: RefCell<Option<Rc<Formation>>>,
    pub members: RefCell<Vec<String>>,
}

impl NpcFollowPlayerDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            formation: RefCell::new(Default::default()),
            members: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl NpcDirective for NpcFollowPlayerDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let system = npc.get_system();
        let mut result = true;
        let formation = self.formation.borrow().clone();
        let (Some(formation), Some(system)) = (formation, system) else {
            npc.next_directive();
            return result;
        };
        if formation.positions.borrow().is_empty() {
            npc.next_directive();
            return result;
        }

        let last_position = (formation.positions.borrow().len() as u32).wrapping_sub(1);
        let leader_position = if formation.is_player_position(last_position) {
            last_position
        } else {
            -1i32 as u32
        };

        let mut position_index = 0u32;
        let members = self.members.borrow().clone();
        for member in &members {
            let Some(ship) = system.find_npc_ship_nickname(member) else {
                continue;
            };
            if ship.get_id() == npc.get_id() {
                continue;
            }

            let ship_directives: Rc<dyn NpcDirectives> = ship.clone();
            if NpcDirectivesBase::is_follower(&ship_directives) {
                NpcGroups::break_formation(&ship_directives);
            }

            let follow = ShipAiFollowDirective::new();
            follow.target.set(npc.get_id());
            follow.distance.set(1000.0);
            follow.offset.set(
                formation.get_position(position_index) - formation.get_position(leader_position),
            );
            position_index = position_index.wrapping_add(1);

            ship.cancel_directives();
            let follow: Rc<dyn ShipAiOperation> = follow;
            NpcDirectiveBase::set_default_priority(&follow, &ship_directives);
            result = ship.submit_directive(&follow);
        }

        npc.next_directive();
        result
    }
    fn read(&self, ini: &mut IniReader) {
        let formation = Formation::find(NicknameId::create(Some(&ini.get_string(0))));
        *self.formation.borrow_mut() = formation.clone();
        let Some(formation) = formation else {
            return;
        };

        let count = formation.positions.borrow().len() as i32;
        if count == 0 {
            return;
        }

        let mut value_index = 1;
        while value_index <= count + 1 {
            if !ini.is_empty(value_index as u32) {
                self.members.borrow_mut().push(
                    NameLimits::cut(
                        Some(&ini.get_string(value_index as u32)),
                        NameLimits::NICKNAME,
                    )
                    .unwrap_or_default(),
                );
            }
            value_index += 1;
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::MakeNewFormation
    }
}
