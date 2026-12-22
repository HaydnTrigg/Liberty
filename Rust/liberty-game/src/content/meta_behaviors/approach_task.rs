use crate::content::BehaviorTask;
use crate::content::BehaviorTaskBase;
use crate::content::BehaviorTaskStatus;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::npc_goto_directive_of;
use crate::content::meta_behaviors::ApproachState;
use crate::content::space::NpcGroups;
use crate::content::space::RoutePlanning;
use crate::server::ShipAiDirectivePriority;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ApproachTask {
    pub this: Weak<Self>,
    pub base: BehaviorTaskBase,
    pub state: Cell<ApproachState>,
    pub position: Cell<Vector>,
    pub radius: Cell<f32>,
}

impl ApproachTask {
    pub fn new_owner_position_radius(
        owner: Option<&Rc<NpcShip>>,
        position: Vector,
        radius: f32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorTaskBase::new(owner.cloned()),
            state: Cell::new(ApproachState::Start),
            position: Cell::new(position),
            radius: Cell::new(radius),
        })
    }
    pub fn new(other: &Rc<ApproachTask>) -> Rc<Self> {
        let task: Rc<dyn BehaviorTask> = other.clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorTaskBase::new_other(&task),
            state: Cell::new(other.state.get()),
            position: Cell::new(other.position.get()),
            radius: Cell::new(other.radius.get()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_status(&self) -> BehaviorTaskStatus {
        if self.state.get() == ApproachState::Done {
            BehaviorTaskStatus::Done
        } else {
            BehaviorTaskStatus::Running
        }
    }
    pub fn duplicate(&self) -> Rc<ApproachTask> {
        ApproachTask::new(&self.rc())
    }
    pub fn wait_for_followers(&self, directives: &Rc<DirectiveList>) -> bool {
        let group =
            NpcGroups::collect_followers(self.required_owner().npc_directives_base().leader.get());

        for ship in group {
            if ship.get_id() != self.required_owner().get_id() && ship.in_trade_lane() {
                let delay = NpcDirectiveBase::create_with_priority(
                    NpcDirectiveType::Delay,
                    ShipAiDirectivePriority::MayFight,
                );
                delay.set_delay(1.0);
                directives.base.borrow_mut().push(delay);
                return true;
            }
        }
        false
    }
}

impl BehaviorTask for ApproachTask {
    fn behavior_task_base(&self) -> &BehaviorTaskBase {
        &self.base
    }
    fn behavior_task_rc(&self) -> Rc<dyn BehaviorTask> {
        self.rc()
    }
    fn clone_task(&self) -> Rc<dyn BehaviorTask> {
        ApproachTask::duplicate(self)
    }
    fn update(&self, directives: &Rc<DirectiveList>) -> BehaviorTaskStatus {
        loop {
            match self.state.get() {
                ApproachState::Start => {
                    let owner = self.required_owner();
                    RoutePlanning::plan_route(
                        &owner.required_system(),
                        owner.get_position(),
                        self.position.get(),
                        directives,
                        self.radius.get(),
                    );
                    let first = directives.base.borrow().first().cloned();
                    match first {
                        None => self.state.set(ApproachState::Done),
                        Some(first) => self.state.set(
                            if first.get_directive_type() == NpcDirectiveType::Dock {
                                ApproachState::Docking
                            } else {
                                ApproachState::Flying
                            },
                        ),
                    }
                }
                ApproachState::Flying => {
                    let owner = self.required_owner();

                    let current = owner.required_current();
                    let from = if current.get_directive_type() == NpcDirectiveType::GotoPosition {
                        npc_goto_directive_of(&current)
                            .expect("Specified cast is not valid.")
                            .npc_goto_directive_base()
                            .operation
                            .position
                            .get()
                    } else {
                        owner.get_position()
                    };

                    RoutePlanning::plan_route(
                        &owner.required_system(),
                        from,
                        self.position.get(),
                        directives,
                        self.radius.get(),
                    );
                    let first = directives.base.borrow().first().cloned();
                    match first {
                        None => self.state.set(ApproachState::Done),
                        Some(first) => match first.get_directive_type() {
                            NpcDirectiveType::GotoPosition => self.state.set(ApproachState::Flying),
                            NpcDirectiveType::Dock => self.state.set(ApproachState::Docking),
                            _ => {}
                        },
                    }
                }
                ApproachState::Docking => {
                    self.state.set(ApproachState::Regrouping);
                    continue;
                }
                ApproachState::Regrouping => {
                    if !self.wait_for_followers(directives) {
                        self.state.set(ApproachState::Flying);
                        continue;
                    }
                }
                ApproachState::Done => {}
            }

            return self.get_status();
        }
    }
}
