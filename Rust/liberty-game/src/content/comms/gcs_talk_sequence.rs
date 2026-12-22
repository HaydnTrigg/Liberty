use crate::common::GoodId;
use crate::common::ObjectId;
use crate::content::ControlledObject;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::comms::GcsChatterEvent;
use crate::content::comms::GcsChatterTopic;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsFidgetPatrol;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsPatrolRumor;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::comms::GcsTalkCargo;
use crate::content::comms::GcsTradeRumor;
use crate::content::comms::GcsTradeSimple;
use crate::content::comms::GcsWaypointAnswer;
use crate::content::comms::GcsWaypointQuery;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::meta_behaviors::TradeBehavior;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::game_random::GameRandom;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GcsTalkSequence {
    pub this: Weak<Self>,
    pub base: GcsSequenceBase,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub npc: Rc<NpcShip>,
    pub topic: GcsChatterTopic,
}

impl GcsTalkSequence {
    pub fn new(event: &Rc<GcsChatterEvent>) -> Rc<Self> {
        let system = event.required_system();
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsSequenceBase::new(),
            system: RefCell::new(Some(system.clone())),
            npc: event.npc.clone(),
            topic: event.topic.get(),
        });
        this.build(&system);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn add(&self, line: Rc<dyn GcsLine>) -> bool {
        let sequence = self.gcs_sequence_rc();
        let mut system = self.system.borrow_mut();
        GcsSequenceBase::add_sequence_line(&sequence, &mut system, &line)
    }
    fn status_lines(&self, line_system: &Rc<SystemInfo>, wing: &[Rc<dyn NpcDirectives>]) {
        let sequence = self.gcs_sequence_rc();
        let mut system = self.system.borrow_mut();
        GcsSequenceBase::add_status_lines(&sequence, line_system, &mut system, &self.npc, wing);
    }
    fn build(&self, system: &Rc<SystemInfo>) {
        self.base.lines.borrow_mut().reserve(1);

        let npc = &self.npc;
        let r#type = npc.get_behavior_type();
        if r#type == MetaBehaviorType::Trade {
            match self.topic {
                GcsChatterTopic::SmallTalk => {
                    let trade = (npc.behavior.required() as Rc<dyn Any>)
                        .downcast::<TradeBehavior>()
                        .unwrap_or_else(|_| {
                            panic!("Unable to cast object to type 'TradeBehavior'.")
                        });
                    let good = trade.get_good();
                    if good != GoodId::none() && GameRandom::index(2) == 0 {
                        self.add(GcsTalkCargo::new(
                            system,
                            npc.get_id(),
                            ObjectId::none(),
                            good,
                        ));
                    } else {
                        self.add(GcsTradeSimple::new(system, npc.get_id(), ObjectId::none()));
                    }
                }

                GcsChatterTopic::WingStatus => {
                    let wing = NpcGroups::collect_wing(npc.npc_directives_base().leader.get());
                    if wing.len() > 1 {
                        self.status_lines(system, &wing);
                    } else {
                        self.add(GcsTradeSimple::new(system, npc.get_id(), ObjectId::none()));
                    }
                }

                GcsChatterTopic::Rumor => {
                    self.add(GcsTradeRumor::new(system, npc.get_id(), ObjectId::none()));
                }
            }
        } else if r#type == MetaBehaviorType::PatrolPath || r#type == MetaBehaviorType::Wander {
            match self.topic {
                GcsChatterTopic::SmallTalk => {
                    self.add(GcsFidgetPatrol::new(system, npc.get_id(), ObjectId::none()));
                }

                GcsChatterTopic::WingStatus => {
                    let wing = NpcGroups::collect_wing(npc.npc_directives_base().leader.get());
                    if wing.len() <= 1 {
                        self.add(GcsFidgetPatrol::new(system, npc.get_id(), ObjectId::none()));
                    } else if r#type == MetaBehaviorType::Wander || GameRandom::index(2) != 0 {
                        self.status_lines(system, &wing);
                    } else if self.add(GcsWaypointQuery::new(
                        system,
                        wing[1].get_id(),
                        npc.get_id(),
                    )) {
                        self.add(GcsWaypointAnswer::new(
                            system,
                            npc.get_id(),
                            wing[1].get_id(),
                        ));
                    }
                }

                GcsChatterTopic::Rumor => {
                    self.add(GcsPatrolRumor::new(system, npc.get_id(), ObjectId::none()));
                }
            }
        }
    }
}

impl GcsSequence for GcsTalkSequence {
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
