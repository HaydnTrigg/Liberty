use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;

use super::{
    AnimationOptions, AnimationTime, ChannelArchetype, ChannelDataType, FloatStream, FullStream,
    IVirtualChannel, QuaternionStream, StartParameters, Target, TargetType, VectorStream,
};
use crate::mathematics::{MathConstants, Matrix3, Transform, Vector};
use crate::scene::EngineInstanceRef;

pub type ChannelObjectRef = Rc<ChannelObject>;

pub(crate) struct ChannelBase {
    pub(crate) target: Target,
    pub(crate) root: Option<EngineInstanceRef>,
    pub(crate) playback_head: f32,
    pub(crate) is_registered: bool,
    pub(crate) options: AnimationOptions,
    pub(crate) time_scale: f32,
    pub(crate) weight: f32,
    pub(crate) translation_scale: f32,
    pub(crate) is_suspended: bool,
    pub(crate) is_finished: bool,
}

impl ChannelBase {
    pub(crate) fn is_backwards(&self) -> bool {
        (self.time_scale as f64) < 0.0
    }
}

pub(crate) enum Stream {
    Event,
    Float(FloatStream),
    Vector(VectorStream),
    Quaternion(QuaternionStream),
    Full(FullStream),
}

impl Stream {
    fn data_type(&self) -> ChannelDataType {
        match self {
            Stream::Event => ChannelDataType::Event,
            Stream::Float(_) => ChannelDataType::Float,
            Stream::Vector(_) => ChannelDataType::Vector,
            Stream::Quaternion(_) => ChannelDataType::Quaternion,
            Stream::Full(_) => ChannelDataType::VectorAndQuaternion,
        }
    }

    fn result(&self) -> &[f32] {
        match self {
            Stream::Event => &[],
            Stream::Float(stream) => &stream.last_result,
            Stream::Vector(stream) => &stream.last_result,
            Stream::Quaternion(stream) => &stream.last_result,
            Stream::Full(stream) => &stream.last_result,
        }
    }

    fn result_mut(&mut self) -> &mut [f32] {
        match self {
            Stream::Event => &mut [],
            Stream::Float(stream) => &mut stream.last_result,
            Stream::Vector(stream) => &mut stream.last_result,
            Stream::Quaternion(stream) => &mut stream.last_result,
            Stream::Full(stream) => &mut stream.last_result,
        }
    }

    fn interpolate_and_store(
        &mut self,
        base: &ChannelBase,
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        match self {
            Stream::Event => {}
            Stream::Float(stream) => {
                stream.interpolate_and_store(base, base_value, next_value, ratio)
            }
            Stream::Vector(stream) => {
                stream.interpolate_and_store(base, base_value, next_value, ratio)
            }
            Stream::Quaternion(stream) => {
                stream.interpolate_and_store(base, base_value, next_value, ratio)
            }
            Stream::Full(stream) => {
                stream.interpolate_and_store(base, base_value, next_value, ratio)
            }
        }
    }

    fn blend(
        &self,
        base: &ChannelBase,
        destination: &mut [f32],
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        match self {
            Stream::Event => {}
            Stream::Float(stream) => stream.blend(base, destination, base_value, next_value, ratio),
            Stream::Vector(stream) => {
                stream.blend(base, destination, base_value, next_value, ratio)
            }
            Stream::Quaternion(stream) => {
                stream.blend(base, destination, base_value, next_value, ratio)
            }
            Stream::Full(stream) => stream.blend(base, destination, base_value, next_value, ratio),
        }
    }
}

pub(crate) struct ChannelState {
    pub(crate) base: ChannelBase,
    pub(crate) stream: Stream,
}

pub(crate) fn required_archetype(
    archetype: Option<&Rc<ChannelArchetype>>,
) -> &Rc<ChannelArchetype> {
    archetype.unwrap_or_else(|| panic!("A virtual channel has no frames."))
}

pub struct ChannelObject {
    control: Option<Rc<dyn IVirtualChannel>>,
    archetype: Option<Rc<ChannelArchetype>>,
    state: RefCell<ChannelState>,
}

impl ChannelObject {
    pub const ANIMATION_COMPLETE: i32 = 1;

    fn new(
        stream: Stream,
        archetype: Option<Rc<ChannelArchetype>>,
        control: Option<Rc<dyn IVirtualChannel>>,
    ) -> ChannelObjectRef {
        Rc::new(ChannelObject {
            control,
            archetype,
            state: RefCell::new(ChannelState {
                base: ChannelBase {
                    target: Target::default(),
                    root: None,
                    playback_head: 0.0,
                    is_registered: false,
                    options: AnimationOptions::default(),
                    time_scale: 1.0,
                    weight: 1.0,
                    translation_scale: 1.0,
                    is_suspended: false,
                    is_finished: false,
                },
                stream,
            }),
        })
    }

    pub(crate) fn create(
        r#type: ChannelDataType,
        archetype: Option<Rc<ChannelArchetype>>,
        control: Option<Rc<dyn IVirtualChannel>>,
    ) -> Option<ChannelObjectRef> {
        let stream = match r#type {
            ChannelDataType::Float => Stream::Float(FloatStream::new()),
            ChannelDataType::Vector => Stream::Vector(VectorStream::new()),
            ChannelDataType::Quaternion => Stream::Quaternion(QuaternionStream::new()),
            ChannelDataType::VectorAndQuaternion => Stream::Full(FullStream::new()),
            ChannelDataType::Event => Stream::Event,
            _ => return None,
        };
        Some(ChannelObject::new(stream, archetype, control))
    }

    pub(crate) fn is_registered(&self) -> bool {
        self.state.borrow().base.is_registered
    }

    pub(crate) fn set_is_registered(&self, value: bool) {
        self.state.borrow_mut().base.is_registered = value;
    }

    pub(crate) fn options(&self) -> AnimationOptions {
        self.state.borrow().base.options
    }

    pub fn archetype(&self) -> Option<&Rc<ChannelArchetype>> {
        self.archetype.as_ref()
    }

    fn required_archetype(&self) -> &Rc<ChannelArchetype> {
        required_archetype(self.archetype.as_ref())
    }

    pub fn target(&self) -> Target {
        self.state.borrow().base.target.clone()
    }

    pub(crate) fn root(&self) -> Option<EngineInstanceRef> {
        self.state.borrow().base.root.clone()
    }

    pub(crate) fn current_time(&self) -> f32 {
        self.state.borrow().base.playback_head
    }

    pub(crate) fn data_type(&self) -> ChannelDataType {
        self.state.borrow().stream.data_type()
    }

    pub(crate) fn duration(&self) -> f32 {
        self.required_archetype().duration()
    }

    pub(crate) fn get_last_result(&self, destination: &mut [f32]) {
        let state = self.state.borrow();
        let result = state.stream.result();
        destination[..result.len()].copy_from_slice(result);
    }

    pub(crate) fn finish(&self) {
        self.state.borrow_mut().base.is_finished = true;
    }

    pub(crate) fn set_target(
        &self,
        new_target: &Target,
        new_root: Option<&EngineInstanceRef>,
    ) -> bool {
        let result = self.set_target_base(new_target, new_root);
        let mut state = self.state.borrow_mut();
        if let Stream::Float(stream) = &mut state.stream
            && result
            && let Some(info) = new_target
                .instance
                .as_ref()
                .and_then(|instance| instance.joint_info())
        {
            stream.target_joint_type = info.r#type;
        }
        result
    }

    fn set_target_base(&self, new_target: &Target, new_root: Option<&EngineInstanceRef>) -> bool {
        {
            let mut state = self.state.borrow_mut();
            state.base.target = new_target.clone();
            state.base.root = new_root.cloned();
        }

        if self.control.is_some() {
            return true;
        }

        let data_type = self.required_archetype().data_type();

        if new_target.r#type == TargetType::Joint {
            let mut data_size = 0;
            if let Some(info) = new_target
                .instance
                .as_ref()
                .and_then(|instance| instance.joint_info())
            {
                data_size = info.state_vector_size();
            }
            return data_size * 4 == ChannelArchetype::get_frame_size(data_type);
        }
        if new_target.r#type == TargetType::Event {
            return data_type == ChannelDataType::Event;
        }
        ChannelArchetype::get_frame_size(data_type) == 16 + 12
    }

    pub(crate) fn start(&self, parameters: &StartParameters) -> bool {
        let result = self.legal_start_parameters(parameters);
        if result {
            self.start_without_error_check(parameters);
        }
        result
    }

    fn legal_start_parameters(&self, parameters: &StartParameters) -> bool {
        if parameters.start_time != AnimationTime::END
            && parameters.start_time != AnimationTime::BEGIN
            && parameters.start_time != AnimationTime::CURRENT
        {
            let Some(archetype) = &self.archetype else {
                return parameters.start_time >= 0.0;
            };
            return parameters.start_time <= archetype.duration() && parameters.start_time >= 0.0;
        }
        true
    }

    pub(crate) fn start_without_error_check(&self, parameters: &StartParameters) {
        let mut state = self.state.borrow_mut();
        let state = &mut *state;
        state.base.options = parameters.options;
        state.base.time_scale = parameters.time_scale;
        state.base.weight = parameters.weight;
        state.base.translation_scale = parameters.translation_scale;

        self.set_current_time_in(&mut state.base, parameters.start_time);

        state.base.is_suspended = false;
        state.base.is_finished = false;

        if let Stream::Full(stream) = &mut state.stream {
            stream.start_without_error_check(&state.base, self.archetype.as_ref(), parameters);
        }
    }

    fn set_current_time_in(&self, base: &mut ChannelBase, time: f32) {
        if time == AnimationTime::END {
            if self.archetype.is_some() {
                base.playback_head = self.duration();
            }
        } else if time == AnimationTime::BEGIN {
            base.playback_head = 0.0;
        } else if time.partial_cmp(&0.0) != Some(Ordering::Less) {
            base.playback_head = time;
        }
    }

    pub(crate) fn suspend(&self) {
        let mut state = self.state.borrow_mut();
        let state = &mut *state;
        state.base.is_suspended = true;

        if let Some(archetype) = self
            .archetype
            .as_ref()
            .filter(|archetype| archetype.data_type() != ChannelDataType::Event)
        {
            let mut time = state.base.playback_head;

            if state.base.is_finished {
                time = if state.base.is_backwards() {
                    0.0
                } else {
                    archetype.duration()
                };
            }

            if let Some((base_value, next_value, ratio)) = archetype.get_data_pair(time) {
                state
                    .stream
                    .interpolate_and_store(&state.base, &base_value, &next_value, ratio);
            }
        }
    }

    fn deal_with_events(&self, base: &mut ChannelBase, end_time: f32) -> i32 {
        let duration = self.required_archetype().duration();
        if !(if base.is_backwards() {
            (end_time as f64) <= 0.0
        } else {
            end_time >= duration
        }) {
            base.playback_head = end_time;
            return 0;
        }
        if base.options.r#loop {
            self.deal_with_events(
                base,
                if base.is_backwards() {
                    duration + end_time
                } else {
                    end_time - duration
                },
            );
            return 0;
        }
        if base.options.oscillate {
            let start_time = if base.is_backwards() { 0.0 } else { duration };
            base.time_scale = -base.time_scale;
            self.deal_with_events(base, start_time - end_time);
            return 0;
        }
        base.playback_head = if base.is_backwards() { 0.0 } else { duration };
        base.is_finished = true;
        Self::ANIMATION_COMPLETE
    }

    pub(crate) fn update(self: &Rc<Self>, seconds: f32) -> i32 {
        let mut result = 0;

        let mut state = self.state.borrow_mut();
        if state.base.is_suspended || state.base.is_finished {
            return result;
        }

        state.base.playback_head += seconds * state.base.time_scale;

        if let Some(control) = &self.control {
            let mut destination = [0.0f32; 7];
            let length = state.stream.result().len();
            destination[..length].copy_from_slice(state.stream.result());
            let target = state.base.target.clone();
            let playback_head = state.base.playback_head;
            drop(state);
            let updated = control.update(&mut destination[..length], self, &target, playback_head);
            self.state
                .borrow_mut()
                .stream
                .result_mut()
                .copy_from_slice(&destination[..length]);
            return updated;
        }

        let archetype = self.required_archetype();
        if archetype.data_type() == ChannelDataType::Event {
            let playback_head = state.base.playback_head;
            return self.deal_with_events(&mut state.base, playback_head);
        }

        let duration = archetype.duration();

        let from_end = if state.base.is_backwards() {
            state.base.playback_head - 0.0
        } else {
            duration - state.base.playback_head
        };

        if (from_end as f64) <= 0.0 {
            let mut whole_durations_passed: u32 = 0;
            if duration != 0.0 {
                whole_durations_passed = ((from_end / duration) as i32).wrapping_abs() as u32;
            }

            let remainder = from_end.abs() - whole_durations_passed as f32 * duration;

            if state.base.options.r#loop {
                let mut loop_transform = Transform::default();

                if state.base.target.r#type == TargetType::Object {
                    let value = archetype
                        .get_data_at_extreme(!state.base.is_backwards())
                        .unwrap_or_default();

                    {
                        let state = &mut *state;
                        state
                            .stream
                            .interpolate_and_store(&state.base, &value, &value, seconds);
                    }

                    let Stream::Full(full) = &state.stream else {
                        panic!("Unable to cast object to type 'FullStream'.");
                    };
                    loop_transform.translation = full.position();
                    loop_transform.orientation = Matrix3::from_quaternion(full.orientation());

                    let handler = state.base.target.event_handler.clone();
                    drop(state);
                    if let Some(handler) = handler {
                        handler.on_loop(self, &mut loop_transform);
                    }
                    state = self.state.borrow_mut();
                }

                let mut parameters = StartParameters {
                    start_time: if state.base.is_backwards() {
                        duration
                    } else {
                        0.0
                    },
                    time_scale: state.base.time_scale,
                    weight: state.base.weight,
                    options: state.base.options,
                    translation_scale: state.base.translation_scale,
                    ..StartParameters::default()
                };
                if state.base.target.r#type == TargetType::Object {
                    parameters.transform = Some(loop_transform);
                }

                drop(state);
                self.start_without_error_check(&parameters);
                state = self.state.borrow_mut();

                if duration != 0.0 {
                    state.base.playback_head = if state.base.is_backwards() {
                        duration - remainder
                    } else {
                        remainder
                    };
                }
            } else if state.base.options.oscillate {
                let mut parameters = StartParameters {
                    time_scale: if (whole_durations_passed & 1) != 0 {
                        state.base.time_scale
                    } else {
                        -state.base.time_scale
                    },
                    weight: state.base.weight,
                    options: state.base.options,
                    translation_scale: state.base.translation_scale,
                    ..StartParameters::default()
                };
                parameters.start_time = if parameters.time_scale < 0.0 {
                    duration - remainder
                } else {
                    remainder
                };

                drop(state);
                self.start_without_error_check(&parameters);
                state = self.state.borrow_mut();
            } else {
                state.base.playback_head = if state.base.is_backwards() {
                    0.0
                } else {
                    duration
                };

                state.base.is_finished = true;

                if !state.base.is_suspended {
                    result = Self::ANIMATION_COMPLETE;
                }
            }
        }

        if let Some((base_value, next_value, ratio)) =
            archetype.get_data_pair(state.base.playback_head)
        {
            let state = &mut *state;
            state
                .stream
                .interpolate_and_store(&state.base, &base_value, &next_value, ratio);
        }

        result
    }

    pub(crate) fn blend(
        &self,
        destination: &mut [f32],
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        let state = self.state.borrow();
        state
            .stream
            .blend(&state.base, destination, base_value, next_value, ratio);
    }

    pub(crate) fn change_position(&self, position: Vector) {
        let mut state = self.state.borrow_mut();
        let state = &mut *state;
        if let Stream::Full(stream) = &mut state.stream {
            stream.change_position(&state.base, self.archetype.as_ref(), position);
        }
    }

    pub(crate) fn change_orientation(&self, orientation: Matrix3) {
        let mut state = self.state.borrow_mut();
        let state = &mut *state;
        if let Stream::Full(stream) = &mut state.stream {
            stream.change_orientation(&state.base, self.archetype.as_ref(), orientation);
        }
    }

    pub(crate) fn adjust_start_position(&self, delta: Vector) {
        let suspended = {
            let mut state = self.state.borrow_mut();
            let Stream::Full(stream) = &mut state.stream else {
                return;
            };
            stream.adjust_start_position(delta);
            state.base.is_suspended
        };
        if suspended {
            self.suspend();
        }
    }

    pub(crate) fn get_current_offset(&self) -> (Vector, Vector) {
        let state = self.state.borrow();
        match &state.stream {
            Stream::Full(stream) => stream.get_current_offset(&state.base, self.archetype.as_ref()),
            _ => (Vector::default(), Vector::default()),
        }
    }

    pub(crate) fn get_translation(&self, interval: f32) -> Vector {
        let state = self.state.borrow();
        match &state.stream {
            Stream::Full(stream) => {
                stream.get_translation(&state.base, self.archetype.as_ref(), interval)
            }
            _ => Vector::new(0.0, 0.0, 0.0),
        }
    }

    pub(crate) fn interpolate(base_value: f32, next_value: f32, ratio: f32) -> f32 {
        base_value + (next_value - base_value) * ratio
    }

    pub(crate) fn interpolate_arc(base_value: f32, next_value: f32, ratio: f32) -> f32 {
        let mut next_value = next_value;
        if next_value - base_value < -MathConstants::PI {
            next_value += 2.0 * MathConstants::PI;
        } else if next_value - base_value > MathConstants::PI {
            next_value -= 2.0 * MathConstants::PI;
        }
        base_value + (next_value - base_value) * ratio
    }
}
