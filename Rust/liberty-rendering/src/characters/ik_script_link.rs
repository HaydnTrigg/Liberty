use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::mathematics::{EulerAngles, Matrix3, Pose, Quaternion, Vector};
use liberty_engine::scene::animation::{
    AnimationComponent, ChannelObjectRef, IVirtualChannel, Target, TargetType,
};
use liberty_engine::scene::{EngineInstanceRef, JointInfo};

use super::{AimAxis, AimDescription, IKMatrix, IKVector};

const JOINT_SLOTS: usize = IKScriptLink::MAXIMUM_JOINTS as usize + 1;

thread_local! {
    static POSITIONS: Cell<[Vector; JOINT_SLOTS]> = const { Cell::new([Vector::new(0.0, 0.0, 0.0); JOINT_SLOTS]) };
    static TRIAL_POSITIONS: Cell<[Vector; JOINT_SLOTS]> = const { Cell::new([Vector::new(0.0, 0.0, 0.0); JOINT_SLOTS]) };
    static ORIENTATIONS: Cell<[Matrix3; JOINT_SLOTS]> = const { Cell::new([Matrix3::new([0.0, 0.0, 0.0], [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]); JOINT_SLOTS]) };
    static TRIAL_ORIENTATIONS: Cell<[Matrix3; JOINT_SLOTS]> = const { Cell::new([Matrix3::new([0.0, 0.0, 0.0], [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]); JOINT_SLOTS]) };
}

struct SolveState {
    positions: [Vector; JOINT_SLOTS],
    trial_positions: [Vector; JOINT_SLOTS],
    orientations: [Matrix3; JOINT_SLOTS],
    trial_orientations: [Matrix3; JOINT_SLOTS],
}

fn same_channel(first: Option<&ChannelObjectRef>, second: &ChannelObjectRef) -> bool {
    first.is_some_and(|first| Rc::ptr_eq(first, second))
}

pub(crate) struct IKScriptLink {
    animation: Rc<AnimationComponent>,
    target: Rc<dyn Fn() -> Vector>,
    orientation: Rc<dyn Fn() -> Matrix3>,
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
    rotations: RefCell<Vec<Quaternion>>,
    preferred_orientations: RefCell<Vec<Matrix3>>,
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
            rotations: RefCell::new(vec![Quaternion::default(); joint_count]),
            preferred_orientations: RefCell::new(vec![Matrix3::default(); joint_count]),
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

    pub fn set_preferred_orientation(&self, index: usize, orientation: Matrix3) {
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

    fn check_limits(joint: &JointInfo, angle_x: f32, angle_y: f32, angle_z: f32) -> i32 {
        let mut result = 0;
        if angle_x < joint.min0 || angle_x > joint.max0 {
            result += 1;
        }
        if angle_y < joint.min1 || angle_y > joint.max1 {
            result += 1;
        }
        if angle_z < joint.min2() || angle_z > joint.max2() {
            result += 1;
        }
        result
    }

    fn matrix_from_euler_angles(angle_x: f32, angle_y: f32, angle_z: f32) -> Matrix3 {
        let sinx = (angle_x as f64).sin();
        let cosx = (angle_x as f64).cos();
        let siny = (angle_y as f64).sin();
        let cosy = (angle_y as f64).cos();
        let sinz = (angle_z as f64).sin();
        let cosz = (angle_z as f64).cos();

        let sysx = (siny * sinx) as f32;
        let cxsz = (cosx * sinz) as f32;
        let cxcz = (cosx * cosz) as f32;

        Matrix3::new(
            [
                (cosy * cosz) as f32,
                (sysx as f64 * cosz - cxsz as f64) as f32,
                (siny * cxcz as f64 + sinx * sinz) as f32,
            ],
            [
                (cosy * sinz) as f32,
                (sysx as f64 * sinz + cxcz as f64) as f32,
                (siny * cxsz as f64 - sinx * cosz) as f32,
            ],
            [(-siny) as f32, (cosy * sinx) as f32, (cosy * cosx) as f32],
        )
    }

    fn enforce_limits(joint: &JointInfo, orientation: Matrix3) -> Matrix3 {
        let (mut angle_x, mut angle_y, mut angle_z) = EulerAngles::from_matrix(orientation, false);

        let violations = Self::check_limits(joint, angle_x, angle_y, angle_z);
        if violations != 0 {
            let (alternate_x, alternate_y, alternate_z) =
                EulerAngles::from_matrix(orientation, true);
            if Self::check_limits(joint, alternate_x, alternate_y, alternate_z) <= violations {
                angle_x = alternate_x;
                angle_y = alternate_y;
                angle_z = alternate_z;
            }
        }

        let mut limit = false;
        if angle_x < joint.min0 {
            angle_x = joint.min0;
            limit = true;
        }
        if angle_x > joint.max0 {
            angle_x = joint.max0;
            limit = true;
        }
        if angle_y < joint.min1 {
            angle_y = joint.min1;
            limit = true;
        }
        if angle_y > joint.max1 {
            angle_y = joint.max1;
            limit = true;
        }
        if angle_z < joint.min2() {
            angle_z = joint.min2();
            limit = true;
        }
        if angle_z > joint.max2() {
            angle_z = joint.max2();
            limit = true;
        }

        if limit {
            Self::matrix_from_euler_angles(angle_x, angle_y, angle_z)
        } else {
            orientation
        }
    }

    fn compute_goal_orientation(
        look: Vector,
        orientation: Matrix3,
        axis: Option<AimAxis>,
    ) -> Matrix3 {
        let axis_i;
        let axis_j;
        let axis_k;

        if axis == Some(AimAxis::I) {
            axis_i = look;
            let k = orientation.get_k();
            let mut j = Vector::cross(k, axis_i);
            j.normalize();
            axis_j = j;
            axis_k = Vector::cross(axis_i, axis_j);
        } else if axis == Some(AimAxis::J) {
            axis_j = look;
            let i = orientation.get_i();
            let mut k = Vector::cross(i, axis_j);
            k.normalize();
            axis_k = k;
            axis_i = Vector::cross(axis_j, axis_k);
        } else if axis == Some(AimAxis::K) {
            axis_k = look;
            let j = orientation.get_j();
            let mut i = Vector::cross(j, axis_k);
            i.normalize();
            axis_i = i;
            axis_j = Vector::cross(axis_k, axis_i);
        } else {
            return orientation;
        }

        let mut result = Matrix3::default();
        result.set_i(axis_i);
        result.set_j(axis_j);
        result.set_k(axis_k);
        result
    }

    fn logarithm(rotation: Quaternion) -> Vector {
        if ((1.0f32 - rotation.w) as f64).abs() < 1e-5 {
            return Vector::new(0.0, 0.0, 0.0);
        }
        let scale =
            ((rotation.w as f64).acos() / ((1.0 - Self::square(rotation.w)) as f64).sqrt()) as f32;
        scale * Vector::new(rotation.x, rotation.y, rotation.z)
    }

    fn exponential(rotation_vector: Vector) -> Quaternion {
        let magnitude = rotation_vector.magnitude();
        if magnitude as f64 > 1e-5 {
            let scale = ((magnitude as f64).sin() / magnitude as f64) as f32;
            let scaled = scale * rotation_vector;
            return Quaternion::new(
                (magnitude as f64).cos() as f32,
                scaled.x,
                scaled.y,
                scaled.z,
            );
        }
        Quaternion::identity()
    }

    fn relative_rotation(source: Quaternion, target: Quaternion) -> Vector {
        let closest_target = if source.w * target.w
            + source.x * target.x
            + source.y * target.y
            + source.z * target.z
            >= 0.0
        {
            target
        } else {
            Quaternion::new(-target.w, -target.x, -target.y, -target.z)
        };

        2.0 * Self::logarithm(closest_target * source.conjugate())
    }

    fn aim_joint(&self, effector: Option<&EngineInstanceRef>) {
        let joint = effector.and_then(|effector| effector.joint_info());

        let mut relative;
        let parent_orientation = effector
            .and_then(|effector| effector.parent())
            .map(|parent| parent.orientation())
            .unwrap_or(Matrix3::identity());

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
            aim.normalize();

            relative = parent_orientation.transpose()
                * Self::compute_goal_orientation(aim, parent_orientation, self.axis);
        }

        if !self.ignores_limits
            && let Some(info) = joint
        {
            relative = Self::enforce_limits(&info, relative);
        }

        self.rotations.borrow_mut()[0] = Quaternion::from_matrix(relative);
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
            .unwrap_or(Matrix3::identity());
        trial_orientations[0] = root_orientation;
        orientations[0] = root_orientation;

        let mut element: i32;
        let mut state = [0.0f32; Pose::FLOAT_COUNT as usize];
        element = 0;
        while element < joint_count {
            let index = element as usize;
            let rotation = self.rotations.borrow()[index];
            rotation.copy_to(&mut state);
            self.joints[index].get_joint_state(&mut state);
            self.rotations.borrow_mut()[index] = Quaternion::from(&state);

            positions[index + 1] = self.joints[index].position();
            orientations[index + 1] = self.joints[index].orientation();
            element += 1;
        }

        let effector = joint_count as usize;

        let mut goal = Vector::new(0.0, 0.0, 0.0);
        let mut goal_orientation = Matrix3::default();

        if compute_position {
            goal = (self.target)();
        }
        if compute_orientation {
            goal_orientation = (self.orientation)();
        }

        let mut out_of_whack = false;
        if compute_position {
            let total = goal - positions[effector];
            out_of_whack = total.magnitude() as f64 > 1e-3;
        }

        let goal_rotation = Quaternion::from_matrix(goal_orientation);

        if !out_of_whack && compute_orientation {
            let turn = Self::relative_rotation(
                Quaternion::from_matrix(orientations[effector]),
                goal_rotation,
            );
            out_of_whack = turn.magnitude() as f64 > 1e-2;
        }

        if !out_of_whack {
            return;
        }

        if degrees_of_freedom <= 0 {
            return;
        }

        let orientation_row = if compute_position { 3 } else { 0 };

        let mut step_count = 1i32;
        let mut step_size = (1.0 / step_count as f64) as f32;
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
                        Vector::new(0.0, 0.0, 0.0)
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
                        Quaternion::from_matrix(orientations[element_index + 1]),
                        Quaternion::from_matrix(secondary_orientation),
                    );

                    secondary_task.elements[index] = omega.x;
                    secondary_task.elements[index + 1] = omega.y;
                    secondary_task.elements[index + 2] = omega.z;
                    index += 3;
                    element += 1;
                }
            }

            loop {
                step_fraction = (step_fraction as f64 * 0.5) as f32;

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
                        Quaternion::from_matrix(orientations[effector]),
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

                    let turn = Vector::new(
                        d_theta.get(theta_index),
                        d_theta.get(theta_index + 1),
                        d_theta.get(theta_index + 2),
                    );
                    theta_index += 3;

                    trial_orientations[element_index + 1] =
                        Matrix3::from_quaternion(Self::exponential(0.5 * turn))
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
                        Quaternion::from_matrix(trial_orientations[effector]),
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

                if !(error as f64 > 1e-2 && (delta_error as f64) < -1e-5) {
                    break;
                }
            }

            percent_goal += step_fraction * step_size;

            let left = 1.0 - percent_goal;
            step_size = if left < step_size { left } else { step_size };
            finished = (percent_goal as f64 - 1.0).abs() <= 1e-2 || delta_error >= 0.0;
        }

        element = 0;
        while element < last_joint {
            let element_index = element as usize;
            self.rotations.borrow_mut()[element_index] = Quaternion::from_matrix(
                trial_orientations[element_index].transpose()
                    * trial_orientations[element_index + 1],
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
                self.rotations.borrow()[channel_index].copy_to(destination);
                break;
            }
        }
        0
    }
}
