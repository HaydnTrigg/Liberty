use crate::common::ObjectId;
use crate::common::ai::FleeDestinationType;
use crate::content::BehaviorTask;
use crate::content::BehaviorTaskBase;
use crate::content::BehaviorTaskStatus;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::NpcDirectives;
use crate::content::PathDirection;
use crate::content::SystemPatrolPath;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::npc_goto_directive_of;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::PathTaskState;
use crate::content::meta_behaviors::RouteBehaviorBase;
use crate::server::ShipAiDirectivePriority;
use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PathTask {
    pub this: Weak<Self>,
    pub base: BehaviorTaskBase,
    pub path: Option<Rc<SystemPatrolPath>>,
    pub direction: Cell<PathDirection>,
    pub target_point_index: Cell<i32>,
    pub end_point_index: Cell<i32>,
    pub state: Cell<PathTaskState>,
}

impl PathTask {
    pub const PATH_POINT_RADIUS: f32 = 500.0;
    pub fn new(parameters: &Rc<MetaBehaviorParameters>) -> Rc<Self> {
        let patrol = &parameters.route.patrol;
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorTaskBase::new(parameters.base.owner.borrow().clone()),
            path: patrol.path.borrow().clone(),
            direction: Cell::new(patrol.path_direction.get()),
            target_point_index: Cell::new(patrol.path_start.get()),
            end_point_index: Cell::new(patrol.path_end.get()),
            state: Cell::new(PathTaskState::Start),
        })
    }
    pub fn new_path_task(other: &Rc<PathTask>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorTaskBase::new(other.base.owner()),
            path: other.path.clone(),
            direction: Cell::new(other.direction.get()),
            target_point_index: Cell::new(other.target_point_index.get()),
            end_point_index: Cell::new(other.end_point_index.get()),
            state: Cell::new(other.state.get()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn turn(&self, end_point_index: i32) {
        self.end_point_index.set(end_point_index);
        self.state.set(PathTaskState::Start);
        if !self.required_path().r#loop {
            self.direction
                .set(PathDirection(self.direction.get().0.wrapping_neg()));
        }
    }
    pub fn required_path(&self) -> Rc<SystemPatrolPath> {
        self.path.clone().expect("The way has no patrol path.")
    }
    pub fn duplicate(&self) -> Rc<PathTask> {
        PathTask::new_path_task(&self.rc())
    }
    pub fn get_status(&self) -> BehaviorTaskStatus {
        match self.state.get() {
            PathTaskState::Start | PathTaskState::Flying => BehaviorTaskStatus::Running,
            PathTaskState::Done => BehaviorTaskStatus::Done,
            _ => BehaviorTaskStatus::Unavailable,
        }
    }
    pub fn get_destination(
        &self,
        kind: &mut FleeDestinationType,
        position: &mut Vec3,
        _object_id: &mut ObjectId,
        radius: &mut f32,
    ) -> bool {
        *radius = Self::PATH_POINT_RADIUS;
        let state = self.state.get();
        if state != PathTaskState::Start
            && state != PathTaskState::Flying
            && state != PathTaskState::Diverted
        {
            return false;
        }

        self.state.set(PathTaskState::Diverted);
        *kind = FleeDestinationType::Position;

        let path = self.required_path();
        let mut delta = path.points[self.target_point_index.get() as usize]
            - self.required_owner().get_position();
        if delta.length_squared() > RouteBehaviorBase::MAX_TRADE_DISTANCE_SQUARED {
            delta = delta.normalize();
            *position = delta * RouteBehaviorBase::MAX_TRADE_DISTANCE
                + self.required_owner().get_position();
        } else {
            *position = path.points[self.target_point_index.get() as usize];
        }
        true
    }
    pub fn get_points_left(&self) -> i32 {
        if self.state.get() != PathTaskState::Flying && self.state.get() != PathTaskState::Start {
            return 0;
        }

        let count = self.required_path().points.len() as i32;
        let target = self.target_point_index.get();
        let end = self.end_point_index.get();
        if self.direction.get() == PathDirection::Forward {
            return if target <= end {
                end - target
            } else {
                end - target + count + 1
            };
        }
        if target >= end {
            target - end
        } else {
            target - end + count + 1
        }
    }
    pub fn next_point(&self) {
        if self.target_point_index.get() == self.end_point_index.get() {
            return;
        }

        let path = self.required_path();
        let last = path.points.len() as i32 - 1;
        if self.direction.get() == PathDirection::Backward && self.target_point_index.get() == 0 {
            if path.r#loop {
                self.target_point_index.set(last - 1);
            } else {
                self.direction.set(PathDirection::Forward);
                self.target_point_index.set(1);
            }
        } else if self.direction.get() == PathDirection::Forward
            && self.target_point_index.get() == last
        {
            if path.r#loop {
                self.target_point_index.set(1);
            } else {
                self.target_point_index
                    .set(self.target_point_index.get() - 1);
                self.direction.set(PathDirection::Backward);
            }
        } else {
            self.target_point_index.set(
                self.target_point_index
                    .get()
                    .wrapping_add(self.direction.get().0),
            );
        }
    }
    fn add_goto(&self, directives: &Rc<DirectiveList>) {
        let goto_directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoPosition, ShipAiDirectivePriority::MayFight);
        goto_directive.set_target_vector_f32_f32_object_id_bool_bool(
            self.required_path().points[self.target_point_index.get() as usize],
            Self::PATH_POINT_RADIUS,
            -1.0,
            ObjectId::none(),
            false,
            false,
        );
        goto_directive
            .npc_goto_directive_base()
            .operation
            .keep_moving
            .set(true);
        directives
            .base
            .borrow_mut()
            .push(goto_directive.npc_directive_rc());
    }
}

impl BehaviorTask for PathTask {
    fn behavior_task_base(&self) -> &BehaviorTaskBase {
        &self.base
    }
    fn behavior_task_rc(&self) -> Rc<dyn BehaviorTask> {
        self.rc()
    }
    fn clone_task(&self) -> Rc<dyn BehaviorTask> {
        PathTask::duplicate(self)
    }
    fn update(&self, directives: &Rc<DirectiveList>) -> BehaviorTaskStatus {
        match self.state.get() {
            PathTaskState::Start => {
                self.add_goto(directives);
                self.state.set(PathTaskState::Flying);
            }
            PathTaskState::Flying => {
                let current = self.required_owner().required_current();
                if current.get_directive_type() == NpcDirectiveType::GotoPosition {
                    let target = npc_goto_directive_of(&current)
                        .expect("Specified cast is not valid.")
                        .npc_goto_directive_base()
                        .operation
                        .position
                        .get();
                    let path = self.required_path();
                    if self.target_point_index.get() != self.end_point_index.get() {
                        if target
                            .abs_diff_eq(path.points[self.target_point_index.get() as usize], 1.0)
                        {
                            self.next_point();
                        }
                    } else if target
                        .abs_diff_eq(path.points[self.target_point_index.get() as usize], 1.0)
                    {
                        self.state.set(PathTaskState::Done);
                    }
                }

                if self.state.get() != PathTaskState::Done {
                    self.add_goto(directives);
                }
            }
            PathTaskState::Diverted => {
                self.state.set(PathTaskState::Flying);
                self.update(directives);
            }
            _ => {}
        }

        self.get_status()
    }
}
