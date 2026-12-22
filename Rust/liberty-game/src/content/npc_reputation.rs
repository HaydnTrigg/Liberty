use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::StringId;
use crate::content::IReferenceCounted;
use crate::content::NpcNames;
use crate::content::NpcReputationInfo;
use crate::content::ReputationInstance;
use crate::content::ReputationInstanceBase;
use crate::content::SpaceNpc;
use crate::content::random_missions::FactionNames;
use crate::server::Reputations;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcReputation {
    pub this: Weak<Self>,
    pub base: ReputationInstanceBase,
}

impl NpcReputation {
    pub fn new(info: &Rc<NpcReputationInfo>) -> Rc<Self> {
        let reputation = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationInstanceBase::new(),
        });
        let mut vibe = reputation.base.reputation.get();
        Reputations::alloc(&mut vibe, &info.name, &info.call_sign);
        reputation.base.reputation.set(vibe);
        Reputations::set_affiliation(reputation.base.reputation.get(), info.affiliation.get());
        reputation
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn try_get_formation_designation(&self, designation: &mut StringId) -> bool {
        let name = FormattedText::new();
        let call_sign = FormattedText::new();
        Reputations::get_name(self.base.reputation.get(), &name, &call_sign);
        NpcNames::get_formation_designation(&name, designation)
    }
    pub fn try_get_formation_number(&self, number: &mut i32) -> bool {
        let name = FormattedText::new();
        let call_sign = FormattedText::new();
        Reputations::get_name(self.base.reputation.get(), &name, &call_sign);
        NpcNames::get_formation_number(&name, number)
    }
    pub fn get_wing_number(&self, value: &mut i32) {
        NpcNames::get_wing_number(value);
    }
    pub fn create(
        info: &Rc<NpcReputationInfo>,
        reputation: &mut Option<Rc<dyn ReputationInstance>>,
    ) {
        *reputation = Some(NpcReputation::new(info));
    }
    pub fn create_npc(npc: &Rc<SpaceNpc>, reputation: &mut Option<Rc<dyn ReputationInstance>>) {
        let info = NpcReputationInfo::new();
        info.call_sign.begin_mad_lib(npc.individual_name.get());
        info.affiliation.set(npc.affiliation.get());

        *reputation = Some(NpcReputation::new(&info));
    }
}

impl ReputationInstance for NpcReputation {
    fn reputation_instance_base(&self) -> &ReputationInstanceBase {
        &self.base
    }
    fn reputation_instance_rc(&self) -> Rc<dyn ReputationInstance> {
        self.rc()
    }
    fn destruct(&self) {
        let mut call_sign_first_name = StringId::None;
        let mut call_sign_last_name = StringId::None;
        let mut ship_name = StringId::None;
        let mut formation_designation = StringId::None;
        let mut formation_number = 0;
        let mut wing_number = 0;
        {
            let name = FormattedText::new();
            let call_sign = FormattedText::new();
            Reputations::get_name(self.base.reputation.get(), &name, &call_sign);
            NpcNames::get_call_sign(
                &call_sign,
                &mut call_sign_first_name,
                &mut call_sign_last_name,
            );
            NpcNames::get_large_ship_name(&call_sign, &mut ship_name);
            NpcNames::get_formation_designation(&name, &mut formation_designation);
            NpcNames::get_formation_number(&name, &mut formation_number);
            NpcNames::get_wing_number(&mut wing_number);
        }

        let names = || FactionNames::require(self.get_affiliation());
        if call_sign_first_name != FormattedStringIds::IDS_SPACE
            || call_sign_last_name != FormattedStringIds::IDS_SPACE
        {
            names().release_name(call_sign_first_name, call_sign_last_name, false);
        }
        if ship_name != FormattedStringIds::IDS_SPACE {
            names().release_large_ship_name(ship_name, false);
        }
        if formation_designation != FormattedStringIds::IDS_SPACE {
            names().release_formation(formation_designation, formation_number, false);
        }

        if self.base.reputation.get() != -1 {
            Reputations::free(self.base.reputation.get());
        }

        crate::content::reputation_instance_destruct(self);
    }
}

impl IReferenceCounted for NpcReputation {
    fn reference_count(&self) -> i32 {
        crate::content::reputation_instance_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::reputation_instance_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::content::reputation_instance_delete(self)
    }
}
