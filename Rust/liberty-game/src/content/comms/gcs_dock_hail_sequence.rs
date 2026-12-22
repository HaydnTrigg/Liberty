use crate::common::ObjectId;
use crate::content::NpcDirectives;
use crate::content::ReputationScale;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsDockHail;
use crate::content::comms::GcsDockHailAngry;
use crate::content::comms::GcsDockHailAnswer;
use crate::content::comms::GcsDockHailReceived;
use crate::content::comms::GcsGoingTo;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsPatrolHome;
use crate::content::comms::GcsPatrolWaypoints;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::comms::GcsTradeCargo;
use crate::content::comms::GcsTradeHome;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::systems::SystemInfo;
use crate::server::Reputations;
use crate::server::space::SpaceObjects;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsDockHailSequence {
    pub this: Weak<Self>,
    pub base: GcsSequenceBase,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub sender: ObjectId,
    pub receiver: ObjectId,
}

impl GcsDockHailSequence {
    pub fn new(event: &Rc<dyn GcsCommEvent>) -> Rc<Self> {
        let system = event.required_system();
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsSequenceBase::new(),
            system: RefCell::new(Some(system.clone())),
            sender: event.gcs_comm_event_base().sender.get(),
            receiver: event.gcs_comm_event_base().receiver.get(),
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
    fn build(&self, system: &Rc<SystemInfo>) {
        self.base.lines.borrow_mut().reserve(4);

        let mut receiver_reputation = 0;
        SpaceObjects::get_reputation(self.receiver, &mut receiver_reputation);

        let Some(station) = system.find_object(self.sender) else {
            self.system.replace(None);
            return;
        };

        let station_reputation = station.controlled_object_base().reputation.borrow().clone();
        let Some(station_reputation) = station_reputation else {
            return;
        };

        let mut attitude = 0.0f32;
        Reputations::get_attitude(
            station_reputation.get_reputation(),
            receiver_reputation,
            &mut attitude,
        );

        if !self.add(GcsDockHail::new(
            system,
            self.sender,
            self.receiver,
            attitude,
        )) {
            return;
        }

        let npc = system.find_npc_ship(self.receiver);
        let npc = match npc {
            Some(npc) if npc.is_space_pop() => npc,
            _ => return,
        };

        if attitude
            .partial_cmp(&ReputationScale::HOSTILE)
            .is_none_or(Ordering::is_le)
        {
            self.add(GcsDockHailAngry::new(system, self.receiver, self.sender));
            return;
        }

        if !self.add(GcsDockHailAnswer::new(system, self.receiver, self.sender))
            || !self.add(GcsDockHailReceived::new(system, self.sender, self.receiver))
        {
            return;
        }

        match npc.get_behavior_type() {
            MetaBehaviorType::Trade => {
                if self.add(GcsTradeHome::new(system, self.receiver, self.sender)) {
                    let cargo: Rc<dyn GcsLine> =
                        GcsTradeCargo::new(system, self.receiver, self.sender);
                    if cargo.can_send() {
                        self.base.lines.borrow_mut().push(cargo);
                    } else {
                        cargo.delete();
                        self.add(GcsGoingTo::new(system, self.receiver, self.sender));
                    }
                }
            }

            MetaBehaviorType::PatrolPath => {
                if self.add(GcsPatrolHome::new(system, self.receiver, self.sender))
                    && self.add(GcsGoingTo::new(system, self.receiver, self.sender))
                {
                    self.add(GcsPatrolWaypoints::new(system, self.receiver, self.sender));
                }
            }

            MetaBehaviorType::Wander
                if self.add(GcsPatrolHome::new(system, self.receiver, self.sender)) =>
            {
                self.add(GcsGoingTo::new(system, self.receiver, self.sender));
            }

            _ => {}
        }
    }
}

impl GcsSequence for GcsDockHailSequence {
    fn gcs_sequence_base(&self) -> &GcsSequenceBase {
        &self.base
    }
    fn gcs_sequence_rc(&self) -> Rc<dyn GcsSequence> {
        self.rc()
    }
    fn is_valid(&self) -> bool {
        let system = self.system.borrow().clone();
        match system {
            Some(system) => {
                system.find_ship(self.receiver).is_some()
                    && system.find_object(self.sender).is_some()
            }
            None => false,
        }
    }
}
