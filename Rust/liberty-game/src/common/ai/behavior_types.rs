use crate::common::SpaceObject;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorType;
use crate::common::ai::BuzzBehavior;
use crate::common::ai::CruiseBehavior;
use crate::common::ai::DelayBehavior;
use crate::common::ai::DockBehavior;
use crate::common::ai::DrasticEvadeBehavior;
use crate::common::ai::EvadeBehavior;
use crate::common::ai::FaceBehavior;
use crate::common::ai::FleeBehavior;
use crate::common::ai::FollowBehavior;
use crate::common::ai::FormationBehavior;
use crate::common::ai::FreeFlightBehavior;
use crate::common::ai::GotoBehaviorBase;
use crate::common::ai::GuideBehavior;
use crate::common::ai::IdleBehavior;
use crate::common::ai::InstantTradeLaneBehavior;
use crate::common::ai::LargeShipBehavior;
use crate::common::ai::LaunchBehavior;
use crate::common::ai::LootBehavior;
use crate::common::ai::NullBehavior;
use crate::common::ai::PilotState;
use crate::common::ai::StrafeBehavior;
use crate::common::ai::TrailBehavior;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static BEHAVIOR_TYPES_FACTORIES: RefCell<Vec<(String, BehaviorFactory)>> = RefCell::new(initial_factories());
}

pub struct BehaviorTypes;

impl BehaviorTypes {
    pub const COUNT: i32 = 21;
    pub fn with_factories<R>(
        f: impl FnOnce(
            &RefCell<
                Vec<(
                    String,
                    Rc<
                        dyn Fn(
                            &Rc<dyn SpaceObject>,
                            &Rc<BehaviorManager>,
                            &Rc<PilotState>,
                        ) -> Rc<dyn Behavior>,
                    >,
                )>,
            >,
        ) -> R,
    ) -> R {
        BEHAVIOR_TYPES_FACTORIES.with(f)
    }
    pub fn get_behavior_id(name: Option<&str>) -> BehaviorType {
        Self::with_factories(|factories| {
            for (behavior_id, (factory_name, _)) in factories.borrow().iter().enumerate() {
                if let Some(name) = name
                    && factory_name.eq_ignore_ascii_case(name)
                {
                    return BehaviorType(behavior_id as i32);
                }
            }
            BehaviorType::None
        })
    }
    pub fn create_behavior(
        behavior_id: BehaviorType,
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<dyn Behavior> {
        let make =
            Self::with_factories(|factories| factories.borrow()[behavior_id.0 as usize].1.clone());
        make(owner, manager, pilot)
    }
}

type BehaviorFactory =
    Rc<dyn Fn(&Rc<dyn SpaceObject>, &Rc<BehaviorManager>, &Rc<PilotState>) -> Rc<dyn Behavior>>;

fn initial_factories() -> Vec<(String, BehaviorFactory)> {
    vec![
        (
            "NULL".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { NullBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Buzz".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { BuzzBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Goto".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> {
                    GotoBehaviorBase::new_rc(owner, manager, pilot)
                },
            ),
        ),
        (
            "Trail".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { TrailBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Flee".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { FleeBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Evade".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { EvadeBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Idle".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { IdleBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Dock".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { DockBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Launch".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { LaunchBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "InstantTradeLane".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> {
                    InstantTradeLaneBehavior::new(owner, manager, pilot)
                },
            ),
        ),
        (
            "Formation".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> {
                    FormationBehavior::new(owner, manager, pilot)
                },
            ),
        ),
        (
            "Large Ship (move)".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> {
                    LargeShipBehavior::new(owner, manager, pilot)
                },
            ),
        ),
        (
            "Cruise".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { CruiseBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Strafe".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { StrafeBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Guide".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { GuideBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Face".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { FaceBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Loot".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { LootBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "Follow".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { FollowBehavior::new(owner, manager, pilot) },
            ),
        ),
        (
            "DrasticEvade".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> {
                    DrasticEvadeBehavior::new(owner, manager, pilot)
                },
            ),
        ),
        (
            "FreeFlight".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> {
                    FreeFlightBehavior::new(owner, manager, pilot)
                },
            ),
        ),
        (
            "Delay".to_string(),
            Rc::new(
                |owner: &Rc<dyn SpaceObject>,
                 manager: &Rc<BehaviorManager>,
                 pilot: &Rc<PilotState>|
                 -> Rc<dyn Behavior> { DelayBehavior::new(owner, manager, pilot) },
            ),
        ),
    ]
}
