use crate::content::NpcDirectives;
use crate::content::space::NpcGroups;
use std::rc::Rc;

pub struct GcsSpeakers;

impl GcsSpeakers {
    pub fn in_group(npc: &Rc<dyn NpcDirectives>) -> bool {
        NpcGroups::collect_followers(npc.get_leader_id()).len() > 1
    }
    pub fn is_formation_leader(npc: &Rc<dyn NpcDirectives>) -> bool {
        let base = npc.npc_directives_base();
        base.formation_position.get() == 0 || base.leader.get() == -1
    }
    pub fn is_talker(npc: &Rc<dyn NpcDirectives>) -> bool {
        npc.get_id().value.is_multiple_of(5)
    }
}
