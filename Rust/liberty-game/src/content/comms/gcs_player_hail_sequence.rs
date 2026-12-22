use crate::content::ControlledObject;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::ReputationInstance;
use crate::content::ReputationScale;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsGoingTo;
use crate::content::comms::GcsHailBlowoff;
use crate::content::comms::GcsHailCombatBlowoff;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsPatrolHome;
use crate::content::comms::GcsPatrolWaypoints;
use crate::content::comms::GcsPlayerHailEvent;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::comms::GcsThisIs;
use crate::content::comms::GcsTradeCargo;
use crate::content::comms::GcsTradeHome;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::server::Reputations;
use std::any::Any;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct GcsPlayerHailSequence {
    pub this: Weak<Self>,
    pub base: GcsSequenceBase,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub player: Rc<ContentPlayer>,
    pub npc: Rc<NpcShip>,
}

impl GcsPlayerHailSequence {
    pub fn new(event: &Rc<GcsPlayerHailEvent>) -> Rc<Self> {
        let system = event.required_system();
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsSequenceBase::new(),
            system: RefCell::new(Some(system.clone())),
            player: event.player.clone(),
            npc: event.npc.clone(),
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
        self.base.lines.borrow_mut().reserve(2);

        let mut speaker = self.npc.clone();
        let leader_id = self.npc.npc_directives_base().leader.get();
        if leader_id != -1 {
            let leader = NpcGroups::find_group_leader(leader_id);
            if let Some(leader) = leader
                && ContentPlayer::find_by_ship(leader.get_id()).is_none()
            {
                speaker = (leader as Rc<dyn Any>)
                    .downcast::<NpcShip>()
                    .unwrap_or_else(|_| panic!("Unable to cast object to type 'NpcShip'."));
            }
        }

        let mut attitude = 0.0f32;
        Reputations::get_attitude(
            speaker.required_reputation().get_reputation(),
            self.player.get_reputation(),
            &mut attitude,
        );
        if attitude
            .partial_cmp(&ReputationScale::HOSTILE)
            .is_none_or(Ordering::is_lt)
            || !speaker.is_space_pop()
        {
            return;
        }

        let ship = self.player.required_ship().get_id();
        if speaker.is_in_combat() {
            self.add(GcsHailCombatBlowoff::new(system, speaker.get_id(), ship));
            return;
        }

        let hailed_by = speaker.hailed_by.borrow().clone();
        if hailed_by.is_some_and(|hailed_by| Rc::ptr_eq(&hailed_by, &self.player))
            && GameSupport::get_time_difference(
                speaker.hail_time.get(),
                GameSupport::get_game_time(),
            ) < GcsSequenceBase::HAIL_REPEAT_TIME
        {
            speaker.set_hailed_by(self.player.clone());
            self.add(GcsHailBlowoff::new(system, speaker.get_id(), ship));
            return;
        }

        speaker.set_hailed_by(self.player.clone());
        if !self.add(GcsThisIs::new(
            system,
            speaker.get_id(),
            self.player.get_ship_id(),
        )) {
            return;
        }

        match speaker.get_behavior_type() {
            MetaBehaviorType::Trade => {
                if self.add(GcsTradeHome::new(system, speaker.get_id(), ship)) {
                    let cargo: Rc<dyn GcsLine> = GcsTradeCargo::new(system, speaker.get_id(), ship);
                    if cargo.can_send() {
                        self.base.lines.borrow_mut().push(cargo);
                    } else {
                        cargo.delete();
                        self.add(GcsGoingTo::new(system, speaker.get_id(), ship));
                    }
                }
            }

            MetaBehaviorType::PatrolPath => {
                if self.add(GcsPatrolHome::new(system, speaker.get_id(), ship))
                    && self.add(GcsGoingTo::new(system, speaker.get_id(), ship))
                {
                    self.add(GcsPatrolWaypoints::new(system, speaker.get_id(), ship));
                }
            }

            MetaBehaviorType::Wander => {
                self.add(GcsPatrolHome::new(system, speaker.get_id(), ship));
            }

            _ => {}
        }
    }
}

impl GcsSequence for GcsPlayerHailSequence {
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
