use liberty_engine::mathematics::mat3_from_quat;
use std::cell::{Cell, RefCell};
use std::f32::consts::PI;
use std::rc::Rc;

use liberty_engine::mathematics::Pose;
use liberty_engine::scene::animation::{
    AnimationComponent, ChannelObjectRef, IVirtualChannel, Target, TargetType,
};
use liberty_engine::scene::{EngineInstanceRef, JointInfo};

use super::{AimAxis, AimDescription, IKMatrix, IKVector};
use glam::{EulerRot, Mat3, Quat, Vec3};
use liberty_engine::mathematics::{quat_from_wxyz, quat_to_wxyz};

const JOINT_SLOTS: usize = IKScriptLink::MAXIMUM_JOINTS as usize + 1;

thread_local! {
    static POSITIONS: Cell<[Vec3; JOINT_SLOTS]> = const { Cell::new([Vec3::ZERO; JOINT_SLOTS]) };
    static TRIAL_POSITIONS: Cell<[Vec3; JOINT_SLOTS]> = const { Cell::new([Vec3::ZERO; JOINT_SLOTS]) };
    static ORIENTATIONS: Cell<[Mat3; JOINT_SLOTS]> = const { Cell::new([Mat3::ZERO; JOINT_SLOTS]) };
    static TRIAL_ORIENTATIONS: Cell<[Mat3; JOINT_SLOTS]> = const { Cell::new([Mat3::ZERO; JOINT_SLOTS]) };
}

struct SolveState {
    positions: [Vec3; JOINT_SLOTS],
    trial_positions: [Vec3; JOINT_SLOTS],
    orientations: [Mat3; JOINT_SLOTS],
    trial_orientations: [Mat3; JOINT_SLOTS],
}

fn same_channel(first: Option<&ChannelObjectRef>, second: &ChannelObjectRef) -> bool {
    first.is_some_and(|first| Rc::ptr_eq(first, second))
}

pub(crate) struct IKScriptLink {
    animation: Rc<AnimationComponent>,
    target: Rc<dyn Fn() -> Vec3>,
    orientation: Rc<dyn Fn() -> Mat3>,
    aims_at_point: bool,
    axis: Option<AimAxis>,
    places_end_effector: bool,
    orients_end_effector: bool,
    ignores_limits: bool,
    damping_factor: f32,
    child_offset: bool,
    calculated_bone_count: Cell<i32>,
    root: Option<EngineInstanceRef>,
    end_effector: Option<EngineInstanceRef>,
    joints: Vec<EngineInstanceRef>,
    channels: RefCell<Vec<Option<ChannelObjectRef>>>,
    rotations: RefCell<Vec<Quat>>,
    preferred_orientations: RefCell<Vec<Mat3>>,
    done: Cell<bool>,
}

impl IKScriptLink {
    pub const MAXIMUM_JOINTS: i32 = 4;

    pub fn new(
        animation: &Rc<AnimationComponent>,
        description: &AimDescription,
        chain: Vec<EngineInstanceRef>,
        child_offset: bool,
    ) -> IKScriptLink {
        let joint_count = chain.len();
        IKScriptLink {
            animation: animation.clone(),
            root: description.root.clone(),
            end_effector: description.end_effector.clone(),
            joints: chain,
            rotations: RefCell::new(vec![Quat::default(); joint_count]),
            preferred_orientations: RefCell::new(vec![Mat3::default(); joint_count]),
            target: description.target.clone(),
            orientation: description.orientation.clone(),
            aims_at_point: description.aims_at_point,
            axis: description.axis,
            places_end_effector: description.places_end_effector,
            orients_end_effector: description.orients_end_effector,
            ignores_limits: description.ignores_limits,
            damping_factor: description.damping_factor,
            child_offset,
            calculated_bone_count: Cell::new(0),
            channels: RefCell::new(Vec::new()),
            done: Cell::new(false),
        }
    }

    pub fn root(&self) -> Option<&EngineInstanceRef> {
        self.root.as_ref()
    }

    pub fn end_effector(&self) -> Option<&EngineInstanceRef> {
        self.end_effector.as_ref()
    }

    pub fn channels(&self) -> Vec<Option<ChannelObjectRef>> {
        self.channels.borrow().clone()
    }

    pub fn add_channel(&self, channel: Option<ChannelObjectRef>) {
        self.channels.borrow_mut().push(channel);
    }

    pub fn set_preferred_orientation(&self, index: usize, orientation: Mat3) {
        self.preferred_orientations.borrow_mut()[index] = orientation;
    }

    pub fn done(&self) -> bool {
        self.done.get()
    }

    pub fn set_done(&self, value: bool) {
        self.done.set(value);
    }

    fn joint_count(&self) -> i32 {
        self.joints.len() as i32
    }

    pub fn release(&self) {
        let channels = self.channels();
        for channel in &channels {
            self.animation.destroy_channel_instance(channel.as_ref());
        }
    }

    fn square(value: f32) -> f32 {
        value * value
    }

    fn joint_above(&self, element: i32) -> JointInfo {
        self.joints[element as usize]
            .joint_info()
            .unwrap_or_else(|| panic!("The joint of the chain is not connected."))
    }

    fn enforce_limits(joint: &JointInfo, orientation: Mat3) -> Mat3 {
        let minimum = Vec3::new(joint.min0, joint.min1, joint.min2());
        let maximum = Vec3::new(joint.max0, joint.max1, joint.max2());
        let violations = |angles: Vec3| {
            (angles.cmplt(minimum) | angles.cmpgt(maximum))
                .bitmask()
                .count_ones()
        };

        let mut angles = Vec3::from(orientation.to_euler(EulerRot::XYZEx));
        let alternate = Vec3::splat(PI).copysign(angles) - angles;
        if violations(angles) != 0 && violations(alternate) <= violations(angles) {
            angles = alternate;
        }
        if violations(angles) == 0 {
            return orientation;
        }

        let limited = angles.max(minimum).min(maximum);
        Mat3::from_euler(EulerRot::XYZEx, limited.x, limited.y, limited.z)
    }

    fn compute_goal_orientation(look: Vec3, orientation: Mat3, axis: Option<AimAxis>) -> Mat3 {
        let axis_i;
        let axis_j;
        let axis_k;

        if axis == Some(AimAxis::I) {
            axis_i = look;
            axis_j = orientation.z_axis.cross(axis_i).normalize();
            axis_k = axis_i.cross(axis_j);
        } else if axis == Some(AimAxis::J) {
            axis_j = look;
            axis_k = orientation.x_axis.cross(axis_j).normalize();
            axis_i = axis_j.cross(axis_k);
        } else if axis == Some(AimAxis::K) {
            axis_k = look;
            axis_i = orientation.y_axis.cross(axis_k).normalize();
            axis_j = axis_k.cross(axis_i);
        } else {
            return orientation;
        }

        Mat3::from_cols(axis_i, axis_j, axis_k)
    }

    fn logarithm(rotation: Quat) -> Vec3 {
        if (1.0 - rotation.w).abs() < 1e-5 {
            return Vec3::ZERO;
        }
        rotation.w.acos() / (1.0 - Self::square(rotation.w)).sqrt() * rotation.xyz()
    }

    fn exponential(rotation_vector: Vec3) -> Quat {
        let magnitude = rotation_vector.length();
        if magnitude > 1e-5 {
            let scaled = magnitude.sin() / magnitude * rotation_vector;
            return Quat::from_vec4(scaled.extend(magnitude.cos()));
        }
        Quat::IDENTITY
    }

    fn relative_rotation(source: Quat, target: Quat) -> Vec3 {
        let closest_target = if source.dot(target) >= 0.0 {
            target
        } else {
            -target
        };

        2.0 * Self::logarithm(closest_target * source.conjugate())
    }

    fn aim_joint(&self, effector: Option<&EngineInstanceRef>) {
        let joint = effector.and_then(|effector| effector.joint_info());

        let mut relative;
        let parent_orientation = effector
            .and_then(|effector| effector.parent())
            .map(|parent| parent.orientation())
            .unwrap_or(Mat3::IDENTITY);

        if self.orients_end_effector {
            relative = parent_orientation.transpose() * (self.orientation)();
        } else {
            let effector_position = effector
                .map(|effector| effector.position())
                .unwrap_or_default();
            let mut aim = if self.aims_at_point {
                (self.target)() - effector_position
            } else {
                (self.target)()
            };
            aim = aim.normalize();

            relative = parent_orientation.transpose()
                * Self::compute_goal_orientation(aim, parent_orientation, self.axis);
        }

        if !self.ignores_limits
            && let Some(info) = joint
        {
            relative = Self::enforce_limits(&info, relative);
        }

        self.rotations.borrow_mut()[0] = Quat::from_mat3(&relative);
    }

    fn solve_singularity_robust(&self) {
        let mut state = SolveState {
            positions: POSITIONS.get(),
            trial_positions: TRIAL_POSITIONS.get(),
            orientations: ORIENTATIONS.get(),
            trial_orientations: TRIAL_ORIENTATIONS.get(),
        };
        self.solve(&mut state);
        POSITIONS.set(state.positions);
        TRIAL_POSITIONS.set(state.trial_positions);
        ORIENTATIONS.set(state.orientations);
        TRIAL_ORIENTATIONS.set(state.trial_orientations);
    }

    fn solve(&self, scratch: &mut SolveState) {
        let positions = &mut scratch.positions;
        let trial_positions = &mut scratch.trial_positions;
        let orientations = &mut scratch.orientations;
        let trial_orientations = &mut scratch.trial_orientations;

        let compute_position = self.places_end_effector;
        let compute_orientation = self.orients_end_effector;

        let joint_count = self.joint_count();
        let last_joint = if compute_orientation || self.child_offset {
            joint_count
        } else {
            joint_count - 1
        };

        let degrees_of_freedom = last_joint * 3;
        let coordinate_count =
            (if compute_orientation { 3 } else { 0 }) + (if compute_position { 3 } else { 0 });

        let root_position = self
            .root
            .as_ref()
            .map(|root| root.position())
            .unwrap_or_default();
        trial_positions[0] = root_position;
        positions[0] = root_position;
        let root_orientation = self
            .root
            .as_ref()
            .map(|root| root.orientation())
            .unwrap_or(Mat3::IDENTITY);
        trial_orientations[0] = root_orientation;
        orientations[0] = root_orientation;

        let mut element: i32;
        let mut state = [0.0f32; Pose::FLOAT_COUNT as usize];
        element = 0;
        while element < joint_count {
            let index = element as usize;
            let rotation = self.rotations.borrow()[index];
            quat_to_wxyz(rotation, &mut state);
            self.joints[index].get_joint_state(&mut state);
            self.rotations.borrow_mut()[index] = quat_from_wxyz(&state);

            positions[index + 1] = self.joints[index].position();
            orientations[index + 1] = self.joints[index].orientation();
            element += 1;
        }

        let effector = joint_count as usize;

        let mut goal = Vec3::ZERO;
        let mut goal_orientation = Mat3::IDENTITY;

        if compute_position {
            goal = (self.target)();
        }
        if compute_orientation {
            goal_orientation = (self.orientation)();
        }

        let mut out_of_whack = false;
        if compute_position {
            out_of_whack = goal.distance(positions[effector]) > 1e-3;
        }

        let goal_rotation = Quat::from_mat3(&goal_orientation);

        if !out_of_whack && compute_orientation {
            let turn =
                Self::relative_rotation(Quat::from_mat3(&orientations[effector]), goal_rotation);
            out_of_whack = turn.length() > 1e-2;
        }

        if !out_of_whack {
            return;
        }

        if degrees_of_freedom <= 0 {
            return;
        }

        let orientation_row = if compute_position { 3 } else { 0 };

        let mut step_count = 1i32;
        let mut step_size = 1.0 / step_count as f32;
        let mut percent_goal = 0.0f32;

        let mut jacobian = IKMatrix::new(coordinate_count, degrees_of_freedom);
        let mut jacobian_transposed = IKMatrix::new(degrees_of_freedom, coordinate_count);
        let mut damped = IKMatrix::new(coordinate_count + degrees_of_freedom, degrees_of_freedom);

        let mut d_theta = IKVector::new(degrees_of_freedom);
        let mut delta_x = IKVector::new(coordinate_count);

        let mut finished = false;
        while !finished {
            let mut step_fraction = 2.0f32;
            let mut error: f32;
            let mut last_error = f32::MAX;
            let mut delta_error: f32;

            let mut column_offset = 0usize;
            element = 1;
            while element < last_joint + 1 {
                if compute_position {
                    let lever_arm = if element == joint_count {
                        Vec3::ZERO
                    } else {
                        orientations[element as usize] * self.joint_above(element).parent_point
                    };

                    jacobian.elements[0][column_offset] = 0.0;
                    jacobian.elements[1][column_offset + 1] = 0.0;
                    jacobian.elements[2][column_offset + 2] = 0.0;
                    jacobian.elements[0][column_offset + 1] = lever_arm.z;
                    jacobian.elements[0][column_offset + 2] = -lever_arm.y;
                    jacobian.elements[1][column_offset] = -lever_arm.z;
                    jacobian.elements[1][column_offset + 2] = lever_arm.x;
                    jacobian.elements[2][column_offset] = lever_arm.y;
                    jacobian.elements[2][column_offset + 1] = -lever_arm.x;
                }

                if compute_orientation {
                    for row in 0..3usize {
                        for column in 0..3usize {
                            jacobian.elements[orientation_row + row][column_offset + column] =
                                if row == column { 1.0 } else { 0.0 };
                        }
                    }
                }

                column_offset += 3;
                element += 1;
            }

            jacobian.get_transpose(&mut jacobian_transposed);

            IKMatrix::multiply(&jacobian_transposed, &jacobian, &mut damped);

            let damping_squared = Self::square(self.damping_factor);
            element = 0;
            while element < damped.rows {
                for column_index in 0..damped.columns {
                    if element == column_index {
                        damped.elements[element as usize][column_index as usize] += damping_squared;
                    }
                }
                element += 1;
            }

            let mut damped_inverse = IKMatrix::new(damped.columns, damped.rows);
            damped.get_pseudo_inverse(&mut damped_inverse);

            let mut secondary_task = IKVector::new(degrees_of_freedom);
            let secondary = !self.ignores_limits;
            if secondary {
                let mut index = 0usize;
                element = 0;
                while element < last_joint {
                    let element_index = element as usize;
                    let secondary_orientation = orientations[element_index]
                        * self.preferred_orientations.borrow()[element_index];
                    let omega = Self::relative_rotation(
                        Quat::from_mat3(&orientations[element_index + 1]),
                        Quat::from_mat3(&secondary_orientation),
                    );

                    secondary_task.elements[index] = omega.x;
                    secondary_task.elements[index + 1] = omega.y;
                    secondary_task.elements[index + 2] = omega.z;
                    index += 3;
                    element += 1;
                }
            }

            loop {
                step_fraction *= 0.5;

                let mut d_position = goal - positions[effector];
                d_position /= step_count.max(1) as f32;
                step_count -= 1;

                let mut goal_offset = IKVector::new(coordinate_count);

                if compute_position {
                    goal_offset.elements[0] = d_position.x;
                    goal_offset.elements[1] = d_position.y;
                    goal_offset.elements[2] = d_position.z;
                }

                if compute_orientation {
                    let omega = Self::relative_rotation(
                        Quat::from_mat3(&orientations[effector]),
                        goal_rotation,
                    );
                    goal_offset.elements[orientation_row] = omega.x;
                    goal_offset.elements[orientation_row + 1] = omega.y;
                    goal_offset.elements[orientation_row + 2] = omega.z;
                }

                let mut joint_space_offset = IKVector::new(goal_offset.length);
                jacobian_transposed.multiply_vector(&goal_offset, &mut joint_space_offset);

                if secondary {
                    const NULL_SPACE_PROJECTION_SHARE: f32 = 0.25;
                    let damp_alpha = self.damping_factor * NULL_SPACE_PROJECTION_SHARE;
                    element = 0;
                    while element < joint_space_offset.length {
                        joint_space_offset.elements[element as usize] +=
                            damp_alpha * secondary_task.elements[element as usize];
                        element += 1;
                    }
                }

                damped_inverse.multiply_vector(&joint_space_offset, &mut d_theta);

                let start_position = positions[effector];

                let mut theta_index = 0i32;
                element = 0;
                while element < last_joint {
                    let element_index = element as usize;
                    let joint = self.joint_above(element);

                    let turn = Vec3::new(
                        d_theta.get(theta_index),
                        d_theta.get(theta_index + 1),
                        d_theta.get(theta_index + 2),
                    );
                    theta_index += 3;

                    trial_orientations[element_index + 1] =
                        mat3_from_quat(Self::exponential(0.5 * turn))
                            * orientations[element_index + 1];
                    trial_positions[element_index + 1] = trial_positions[element_index]
                        + trial_orientations[element_index] * joint.parent_point;
                    element += 1;
                }

                if compute_position {
                    let position_change = trial_positions[effector] - start_position;
                    delta_x.elements[0] = position_change.x;
                    delta_x.elements[1] = position_change.y;
                    delta_x.elements[2] = position_change.z;
                }

                if compute_orientation {
                    let rotation_change = Self::relative_rotation(
                        Quat::from_mat3(&trial_orientations[effector]),
                        goal_rotation,
                    );
                    delta_x.elements[orientation_row] = rotation_change.x;
                    delta_x.elements[orientation_row + 1] = rotation_change.y;
                    delta_x.elements[orientation_row + 2] = rotation_change.z;
                }

                error = 0.0;
                element = 0;
                while element < coordinate_count {
                    error += Self::square(goal_offset.get(element) - delta_x.get(element));
                    element += 1;
                }

                delta_error = error - last_error;
                last_error = error;

                if !(error > 1e-2 && delta_error < -1e-5) {
                    break;
                }
            }

            percent_goal += step_fraction * step_size;

            step_size = step_size.min(1.0 - percent_goal);
            finished = (percent_goal - 1.0).abs() <= 1e-2 || delta_error >= 0.0;
        }

        element = 0;
        while element < last_joint {
            let element_index = element as usize;
            self.rotations.borrow_mut()[element_index] = Quat::from_mat3(
                &(trial_orientations[element_index].transpose()
                    * trial_orientations[element_index + 1]),
            );
            element += 1;
        }
    }
}

impl IVirtualChannel for IKScriptLink {
    fn update(
        &self,
        destination: &mut [f32],
        channel: &ChannelObjectRef,
        target: &Target,
        _time: f32,
    ) -> i32 {
        if self.done.get() {
            let mut state = [0.0f32; Pose::FLOAT_COUNT as usize];
            let channels = self.channels();
            for (channel_index, candidate) in channels.iter().enumerate() {
                if same_channel(candidate.as_ref(), channel) {
                    state[..destination.len()].copy_from_slice(destination);
                    self.joints[channel_index].get_joint_state(&mut state);
                    destination.copy_from_slice(&state[..destination.len()]);
                    break;
                }
            }
            return 1;
        }

        let calculated = self.calculated_bone_count.get();
        self.calculated_bone_count.set(calculated + 1);
        if calculated == 0 && target.r#type == TargetType::Joint {
            if self.joint_count() == 1 {
                self.aim_joint(target.instance.as_ref());
            } else {
                self.solve_singularity_robust();
            }
        }

        if self.calculated_bone_count.get() == self.joint_count() {
            self.calculated_bone_count.set(0);
        }

        let channels = self.channels();
        for (channel_index, candidate) in channels.iter().enumerate() {
            if same_channel(candidate.as_ref(), channel) {
                quat_to_wxyz(self.rotations.borrow()[channel_index], destination);
                break;
            }
        }
        0
    }
}
