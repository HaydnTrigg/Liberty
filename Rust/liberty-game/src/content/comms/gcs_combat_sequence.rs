use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::content::ControlledObject;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcShip;
use crate::content::comms::GcsAcknowledge;
use crate::content::comms::GcsCombatAllClear;
use crate::content::comms::GcsCombatAskEngage;
use crate::content::comms::GcsCombatAskForHelp;
use crate::content::comms::GcsCombatBrag;
use crate::content::comms::GcsCombatComingIn;
use crate::content::comms::GcsCombatDeathSympathy;
use crate::content::comms::GcsCombatDisengage;
use crate::content::comms::GcsCombatDrift;
use crate::content::comms::GcsCombatEnemySighted;
use crate::content::comms::GcsCombatEngage;
use crate::content::comms::GcsCombatEngaging;
use crate::content::comms::GcsCombatEvent;
use crate::content::comms::GcsCombatFlee;
use crate::content::comms::GcsCombatFriendlyFire;
use crate::content::comms::GcsCombatHasInsights;
use crate::content::comms::GcsCombatInflictingDamage;
use crate::content::comms::GcsCombatInsights;
use crate::content::comms::GcsCombatNoEngage;
use crate::content::comms::GcsCombatNoEngaging;
use crate::content::comms::GcsCombatOfferHelp;
use crate::content::comms::GcsCombatResumePatrol;
use crate::content::comms::GcsCombatResumeTrade;
use crate::content::comms::GcsCombatRetreat;
use crate::content::comms::GcsCombatScream;
use crate::content::comms::GcsCombatTakingDamage;
use crate::content::comms::GcsCombatTakingLead;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineParts;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::comms::GcsSpeakers;
use crate::content::comms::GcsStationAllClear;
use crate::content::comms::GcsStationEngage;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::game_random::GameRandom;
use crate::server::space::SpaceObjects;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCombatSequence {
    pub this: Weak<Self>,
    pub base: GcsSequenceBase,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
}

impl GcsCombatSequence {
    pub fn new(event: &Rc<GcsCombatEvent>) -> Rc<Self> {
        let system = event.required_system();
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsSequenceBase::new(),
            system: RefCell::new(Some(system.clone())),
        });
        this.build(&system, event);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_free_wingman(npc: &Rc<NpcShip>) -> Option<Rc<dyn NpcDirectives>> {
        let group = NpcGroups::collect_followers(npc.get_leader_id());

        for member in group.iter().skip(1) {
            if ContentPlayer::find_by_ship(member.get_id()).is_none() {
                return Some(member.clone());
            }
        }
        None
    }
    pub fn add_acknowledgements(
        sequence: &Rc<dyn GcsSequence>,
        line_system: &Rc<SystemInfo>,
        system: &mut Option<Rc<SystemInfo>>,
        npc: &Rc<NpcShip>,
    ) {
        let group = NpcGroups::collect_followers(npc.get_leader_id());

        for member in group.iter().skip(1) {
            if ContentPlayer::find_by_ship(member.get_id()).is_none() {
                let line: Rc<dyn GcsLine> =
                    GcsAcknowledge::new(line_system, member.get_id(), npc.get_id());
                if !GcsSequenceBase::add_sequence_line(sequence, system, &line) {
                    return;
                }
            }
        }
    }
    pub fn add_enemy_sighted(
        sequence: &Rc<dyn GcsSequence>,
        line_system: &Rc<SystemInfo>,
        system: &mut Option<Rc<SystemInfo>>,
        npc: &Rc<NpcShip>,
    ) -> bool {
        if GameRandom::index(2) != 0 {
            let wingman = Self::find_free_wingman(npc);
            if let Some(wingman) = wingman {
                let line: Rc<dyn GcsLine> =
                    GcsCombatAskEngage::new(line_system, wingman.get_id(), ObjectId::none());
                return GcsSequenceBase::add_sequence_line(sequence, system, &line);
            }
        }
        let line: Rc<dyn GcsLine> =
            GcsCombatEnemySighted::new(line_system, npc.get_id(), ObjectId::none());
        GcsSequenceBase::add_sequence_line(sequence, system, &line)
    }
    fn add(&self, line: Rc<dyn GcsLine>) -> bool {
        let sequence = self.gcs_sequence_rc();
        let mut system = self.system.borrow_mut();
        GcsSequenceBase::add_sequence_line(&sequence, &mut system, &line)
    }
    fn acknowledgements(&self, line_system: &Rc<SystemInfo>, npc: &Rc<NpcShip>) {
        let sequence = self.gcs_sequence_rc();
        let mut system = self.system.borrow_mut();
        Self::add_acknowledgements(&sequence, line_system, &mut system, npc);
    }
    fn enemy_sighted(&self, line_system: &Rc<SystemInfo>, npc: &Rc<NpcShip>) -> bool {
        let sequence = self.gcs_sequence_rc();
        let mut system = self.system.borrow_mut();
        Self::add_enemy_sighted(&sequence, line_system, &mut system, npc)
    }
    fn build(&self, system: &Rc<SystemInfo>, event: &Rc<GcsCombatEvent>) {
        let sender = event.base.sender.get();
        let receiver = event.base.receiver.get();

        match event.get_event_type() {
            GcsEventKind::Damage => {
                let mut target_type = ObjectType::None;
                let mut ship_type = ObjectType::None;
                if !SpaceObjects::get_type(receiver, &mut target_type) {
                    target_type = ObjectType::None;
                }
                if !SpaceObjects::get_type(sender, &mut ship_type) {
                    ship_type = ObjectType::None;
                }

                if !target_type.is_ship() {
                    return;
                }

                if ship_type.is_ship() {
                    if GameRandom::index(2) != 0 {
                        self.add(GcsCombatInflictingDamage::new(
                            system,
                            sender,
                            ObjectId::none(),
                            event.health.get(),
                        ));
                    } else {
                        self.add(GcsCombatTakingDamage::new(
                            system,
                            receiver,
                            ObjectId::none(),
                            event.health.get(),
                        ));
                    }
                } else if ship_type.is_solar() {
                    self.add(GcsCombatTakingDamage::new(
                        system,
                        receiver,
                        ObjectId::none(),
                        event.health.get(),
                    ));
                }
            }

            GcsEventKind::Kill => {
                let killer = system.find_ship(sender);
                let victim = system.find_ship(receiver);

                let mut choice = -1;
                if victim.is_some() {
                    choice = if killer.is_some() {
                        GameRandom::index(2)
                    } else {
                        0
                    };
                } else if killer.is_some() {
                    choice = 1;
                }

                if choice == 1 {
                    self.add(GcsCombatBrag::new(system, sender, ObjectId::none()));
                } else if let Some(victim) = victim {
                    let line: Rc<dyn GcsLine> = if GameRandom::index(2) != 0 {
                        GcsCombatScream::new(system, receiver, ObjectId::none())
                    } else {
                        let leader = victim.get_leader();
                        if leader.get_id() != receiver {
                            GcsCombatDeathSympathy::new(system, leader.get_id())
                        } else {
                            GcsCombatScream::new(system, receiver, ObjectId::none())
                        }
                    };
                    self.add(line);
                } else {
                    self.system.replace(None);
                }
            }

            GcsEventKind::Insights => {
                let ship = system.find_npc_ship(sender);
                let other = system.find_npc_ship(receiver);

                let line: Rc<dyn GcsLine> = if ship.is_none() {
                    GcsCombatInsights::new(system, receiver, ObjectId::none())
                } else if other.is_none() || GameRandom::index(2) != 0 {
                    GcsCombatHasInsights::new(system, sender, ObjectId::none())
                } else {
                    GcsCombatInsights::new(system, receiver, ObjectId::none())
                };
                self.add(line);
            }

            GcsEventKind::Engage => {
                let Some(npc) = system.find_npc_ship(sender) else {
                    if !GcsLineParts::get_destination_line(sender).is_empty() {
                        self.add(GcsStationEngage::new(system, sender, ObjectId::none()));
                    } else {
                        self.system.replace(None);
                    }
                    return;
                };

                if !GcsSpeakers::in_group(&npc.npc_directives_rc()) {
                    return;
                }

                if NpcDirectivesBase::is_follower(&npc.npc_directives_rc()) {
                    if !GcsSpeakers::is_talker(&npc.get_leader()) {
                        self.add(GcsCombatEngaging::new(system, npc.get_id(), receiver));
                    }
                    return;
                }

                if !GcsSpeakers::is_talker(&npc.npc_directives_rc()) {
                    self.add(GcsCombatEngaging::new(system, npc.get_id(), receiver));
                    return;
                }

                if self.enemy_sighted(system, &npc)
                    && self.add(GcsCombatEngage::new(system, npc.get_id(), ObjectId::none()))
                    && GameRandom::index(2) != 0
                {
                    self.acknowledgements(system, &npc);
                }
            }

            GcsEventKind::NoEngagement => {
                let npc = system.find_npc_ship(sender);
                let npc = match npc {
                    Some(npc) if GcsSpeakers::in_group(&npc.npc_directives_rc()) => npc,
                    _ => return,
                };

                if NpcDirectivesBase::is_follower(&npc.npc_directives_rc())
                    && GcsSpeakers::is_talker(&npc.get_leader())
                {
                    return;
                }

                if !NpcDirectivesBase::is_follower(&npc.npc_directives_rc())
                    && GcsSpeakers::is_talker(&npc.npc_directives_rc())
                {
                    if self.enemy_sighted(system, &npc)
                        && self.add(GcsCombatNoEngage::new(
                            system,
                            npc.get_id(),
                            ObjectId::none(),
                            event.combat_state.get(),
                        ))
                        && GameRandom::index(2) != 0
                    {
                        self.acknowledgements(system, &npc);
                    }
                    return;
                }

                if self.add(GcsCombatEnemySighted::new(
                    system,
                    npc.get_id(),
                    ObjectId::none(),
                )) {
                    self.add(GcsCombatNoEngaging::new(
                        system,
                        npc.get_id(),
                        ObjectId::none(),
                        event.combat_state.get(),
                    ));
                }
            }

            GcsEventKind::AllClear => {
                let Some(npc) = system.find_npc_ship(sender) else {
                    if !GcsLineParts::get_destination_line(sender).is_empty() {
                        self.add(GcsStationAllClear::new(system, sender, ObjectId::none()));
                    } else {
                        self.system.replace(None);
                    }
                    return;
                };

                if !GcsSpeakers::in_group(&npc.npc_directives_rc()) {
                    self.add(GcsCombatAllClear::new(
                        system,
                        npc.get_id(),
                        ObjectId::none(),
                    ));
                    return;
                }

                if NpcDirectivesBase::is_follower(&npc.npc_directives_rc()) {
                    if !GcsSpeakers::is_talker(&npc.get_leader()) {
                        self.add(GcsCombatAllClear::new(
                            system,
                            npc.get_id(),
                            ObjectId::none(),
                        ));
                    }
                    return;
                }

                if !npc.is_space_pop() || !GcsSpeakers::is_talker(&npc.npc_directives_rc()) {
                    self.add(GcsCombatAllClear::new(
                        system,
                        npc.get_id(),
                        ObjectId::none(),
                    ));
                    return;
                }

                if !self.add(GcsCombatDisengage::new(
                    system,
                    npc.get_id(),
                    ObjectId::none(),
                )) {
                    return;
                }

                match npc.get_behavior_type() {
                    MetaBehaviorType::Trade => {
                        if !self.add(GcsCombatResumeTrade::new(
                            system,
                            npc.get_id(),
                            ObjectId::none(),
                        )) {
                            return;
                        }
                    }
                    MetaBehaviorType::PatrolPath | MetaBehaviorType::Wander
                        if !self.add(GcsCombatResumePatrol::new(
                            system,
                            npc.get_id(),
                            ObjectId::none(),
                        )) =>
                    {
                        return;
                    }
                    _ => {}
                }

                if GameRandom::index(2) != 0 {
                    self.acknowledgements(system, &npc);
                }
            }

            GcsEventKind::Help => {
                let npc = system.find_npc_ship(sender);
                match npc {
                    Some(npc)
                        if npc.is_npc_ship()
                            && !NpcDirectivesBase::is_follower(&npc.npc_directives_rc()) => {}
                    _ => return,
                }

                let other = system.find_npc_ship(receiver);
                match other {
                    Some(other) if other.is_npc_ship() => {}
                    _ => return,
                }

                if GameRandom::index(2) != 0 {
                    self.add(GcsCombatOfferHelp::new(system, sender, receiver));
                } else if self.add(GcsCombatAskForHelp::new(system, receiver, sender)) {
                    self.add(GcsCombatComingIn::new(system, sender, receiver));
                }
            }

            GcsEventKind::CombatDrift => {
                self.add(GcsCombatDrift::new(system, sender, ObjectId::none()));
            }

            GcsEventKind::NewLeader => {
                self.add(GcsCombatTakingLead::new(system, sender));
            }

            GcsEventKind::Flight => {
                let Some(npc) = system.find_npc_ship(sender) else {
                    self.system.replace(None);
                    return;
                };

                if GcsSpeakers::in_group(&npc.npc_directives_rc()) {
                    if NpcDirectivesBase::is_follower(&npc.npc_directives_rc()) {
                        if GcsSpeakers::is_talker(&npc.get_leader()) {
                            return;
                        }
                    } else if npc.is_space_pop() && GcsSpeakers::is_talker(&npc.npc_directives_rc())
                    {
                        if self.add(GcsCombatRetreat::new(
                            system,
                            npc.get_id(),
                            ObjectId::none(),
                            event.flee_reason.get(),
                        )) && GameRandom::index(2) != 0
                        {
                            self.acknowledgements(system, &npc);
                        }
                        return;
                    }
                }
                self.add(GcsCombatFlee::new(
                    system,
                    npc.get_id(),
                    ObjectId::none(),
                    event.flee_reason.get(),
                ));
            }

            GcsEventKind::FriendlyFire if system.find_npc_ship(receiver).is_some() => {
                self.add(GcsCombatFriendlyFire::new(system, receiver, sender));
            }

            _ => {}
        }
    }
}

impl GcsSequence for GcsCombatSequence {
    fn gcs_sequence_base(&self) -> &GcsSequenceBase {
        &self.base
    }
    fn gcs_sequence_rc(&self) -> Rc<dyn GcsSequence> {
        self.rc()
    }
    fn is_valid(&self) -> bool {
        self.system.borrow().is_some()
    }
}
