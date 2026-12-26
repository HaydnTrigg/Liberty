use crate::mathematics::mat3_from_quat;
use std::rc::Rc;

use super::channel_object::{ChannelBase, required_archetype};
use super::{ChannelArchetype, StartParameters, TargetType};
use crate::mathematics::Pose;
use crate::mathematics::{quat_from_wxyz, quat_to_wxyz};
use glam::{Mat3, Quat, Vec3};

const ORIENTATION_OFFSET: usize = Pose::ORIENTATION_OFFSET as usize;
const FLOAT_COUNT: usize = Pose::FLOAT_COUNT as usize;

#[derive(Clone, Debug)]
pub(crate) struct FullStream {
    pub(crate) last_result: [f32; FLOAT_COUNT],
    start_orientation: Mat3,
    start_position: Vec3,
}

impl FullStream {
    pub(crate) fn new() -> FullStream {
        FullStream {
            last_result: [0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0],
            start_orientation: Mat3::IDENTITY,
            start_position: Vec3::default(),
        }
    }

    pub(crate) fn position(&self) -> Vec3 {
        Vec3::from_slice(&self.last_result)
    }

    fn set_position(&mut self, value: Vec3) {
        value.write_to_slice(&mut self.last_result);
    }

    pub(crate) fn orientation(&self) -> Quat {
        quat_from_wxyz(&self.last_result[ORIENTATION_OFFSET..])
    }

    fn set_orientation(&mut self, value: Quat) {
        quat_to_wxyz(value, &mut self.last_result[ORIENTATION_OFFSET..]);
    }

    fn interpolate_relative(
        &self,
        base: &ChannelBase,
        destination: &mut [f32],
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        self.blend(base, destination, base_value, next_value, ratio);

        if base.weight != 1.0 {
            let weighted = Quat::IDENTITY.slerp(
                quat_from_wxyz(&destination[ORIENTATION_OFFSET..]),
                base.weight,
            );
            quat_to_wxyz(weighted, &mut destination[ORIENTATION_OFFSET..]);
        }
    }

    pub(crate) fn interpolate_and_store(
        &mut self,
        base: &ChannelBase,
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        let mut frame = [0.0f32; FLOAT_COUNT];
        self.interpolate_relative(base, &mut frame, base_value, next_value, ratio);

        let frame_position = Vec3::from_slice(&frame);
        let frame_orientation = quat_from_wxyz(&frame[ORIENTATION_OFFSET..]);

        if base.target.r#type == TargetType::Object {
            let offset = frame_position * (base.translation_scale * base.weight);
            self.set_position(self.start_orientation * offset + self.start_position);
            self.set_orientation(Quat::from_mat3(&self.start_orientation) * frame_orientation);
        } else if base.target.r#type == TargetType::Joint {
            self.set_position(frame_position);
            self.set_orientation(frame_orientation);
        }
    }

    pub(crate) fn blend(
        &self,
        _base: &ChannelBase,
        destination: &mut [f32],
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        Vec3::from_slice(base_value)
            .lerp(Vec3::from_slice(next_value), ratio)
            .write_to_slice(destination);
        let orientation = quat_from_wxyz(&base_value[ORIENTATION_OFFSET..])
            .slerp(quat_from_wxyz(&next_value[ORIENTATION_OFFSET..]), ratio);
        quat_to_wxyz(orientation, &mut destination[ORIENTATION_OFFSET..]);
    }

    fn between(base_value: &[f32], next_value: &[f32], ratio: f32) -> Vec3 {
        Vec3::from_slice(base_value).lerp(Vec3::from_slice(next_value), ratio)
    }

    pub(crate) fn get_translation(
        &self,
        base: &ChannelBase,
        archetype: Option<&Rc<ChannelArchetype>>,
        interval: f32,
    ) -> Vec3 {
        let archetype = required_archetype(archetype);

        let interval = interval * base.time_scale;

        let duration = archetype.duration();

        let mut total = Vec3::new(0.0, 0.0, 0.0);

        let start_time = base.playback_head;
        let mut end_time = if base.is_backwards() {
            start_time - interval
        } else {
            start_time + interval
        };

        let overrun = if base.is_backwards() {
            end_time < 0.0
        } else {
            end_time > duration
        };

        let Some((base_value, next_value, ratio)) = archetype.get_data_pair(start_time) else {
            return total;
        };

        let mut start_offset = Self::between(&base_value, &next_value, ratio);
        start_offset *= base.weight * base.translation_scale;

        if overrun && base.options.r#loop {
            let last_value = archetype
                .get_data_at_extreme(!base.is_backwards())
                .unwrap_or_default();

            let last_offset = Vec3::from_slice(&last_value) * base.weight * base.translation_scale;
            total = last_offset - start_offset;

            let first_value = archetype
                .get_data_at_extreme(base.is_backwards())
                .unwrap_or_default();

            let first_offset =
                Vec3::from_slice(&first_value) * base.weight * base.translation_scale;

            if base.is_backwards() {
                end_time = duration - end_time;
            } else {
                end_time -= duration;
            }

            if let Some((base_value, next_value, ratio)) = archetype.get_data_pair(end_time) {
                let mut end_offset = Self::between(&base_value, &next_value, ratio);
                end_offset *= base.weight * base.translation_scale;

                total += end_offset - first_offset;
            }
        } else if let Some((base_value, next_value, ratio)) = archetype.get_data_pair(end_time) {
            let mut end_offset = Self::between(&base_value, &next_value, ratio);
            end_offset *= base.weight * base.translation_scale;

            total = end_offset - start_offset;
        } else {
            total = Vec3::new(0.0, 0.0, 0.0);
        }

        self.start_orientation * total
    }

    pub(crate) fn get_current_offset(
        &self,
        base: &ChannelBase,
        archetype: Option<&Rc<ChannelArchetype>>,
    ) -> (Vec3, Vec3) {
        let archetype = required_archetype(archetype);

        let (base_value, next_value, ratio) = if base.is_finished {
            let Some(base_value) = archetype.get_data_at_extreme(!base.is_backwards()) else {
                return (Vec3::default(), Vec3::default());
            };
            (base_value, base_value, 0.0)
        } else {
            let Some(pair) = archetype.get_data_pair(base.playback_head) else {
                return (Vec3::default(), Vec3::default());
            };
            pair
        };

        let mut frame = [0.0f32; FLOAT_COUNT];
        self.interpolate_relative(base, &mut frame, &base_value, &next_value, ratio);

        let offset = Vec3::from_slice(&frame);
        let absolute = self.start_position + self.start_orientation * offset;
        (absolute, offset)
    }

    pub(crate) fn adjust_start_position(&mut self, delta: Vec3) {
        self.start_position += delta;
    }

    pub(crate) fn start_without_error_check(
        &mut self,
        base: &ChannelBase,
        archetype: Option<&Rc<ChannelArchetype>>,
        parameters: &StartParameters,
    ) {
        if base.target.r#type != TargetType::Object {
            self.start_orientation = Mat3::IDENTITY;
            self.start_position = Vec3::default();
            return;
        }

        let pair = if parameters.start_time == 0.0 || parameters.options.no_translation_offset {
            None
        } else {
            required_archetype(archetype).get_data_pair(base.playback_head)
        };

        match pair {
            None => {
                if let Some(start) = parameters.transform {
                    self.start_orientation = start.matrix3;
                    self.start_position = start.translation;
                } else {
                    let live = base.target.live_instance();
                    self.start_orientation = live
                        .as_ref()
                        .map_or(Mat3::IDENTITY, |instance| instance.orientation());
                    let live = base.target.live_instance();
                    self.start_position = live
                        .as_ref()
                        .map_or(Vec3::default(), |instance| instance.position());
                }
            }
            Some((base_value, next_value, ratio)) => {
                let mut data = [0.0f32; FLOAT_COUNT];
                self.interpolate_relative(base, &mut data, &base_value, &next_value, ratio);
                let position_offset =
                    Vec3::from_slice(&data) * (base.translation_scale * base.weight);
                let orientation_offset = quat_from_wxyz(&data[ORIENTATION_OFFSET..]);

                if let Some(start) = parameters.transform {
                    self.start_orientation = start.matrix3;
                    self.start_position =
                        start.translation - self.start_orientation * position_offset;
                } else {
                    let live = base.target.live_instance();
                    self.start_orientation = live
                        .as_ref()
                        .map_or(Mat3::IDENTITY, |instance| instance.orientation())
                        * mat3_from_quat(orientation_offset).transpose();
                    let live = base.target.live_instance();
                    self.start_position = live
                        .as_ref()
                        .map_or(Vec3::default(), |instance| instance.position())
                        - self.start_orientation * position_offset;
                }
            }
        }
    }

    pub(crate) fn change_position(
        &mut self,
        base: &ChannelBase,
        archetype: Option<&Rc<ChannelArchetype>>,
        position: Vec3,
    ) {
        if base.target.r#type != TargetType::Object {
            return;
        }

        let Some((base_value, next_value, ratio)) =
            required_archetype(archetype).get_data_pair(base.playback_head)
        else {
            return;
        };

        let offset =
            Self::between(&base_value, &next_value, ratio) * base.weight * base.translation_scale;

        self.start_position = position - self.start_orientation * offset;

        self.set_position(position);
    }

    pub(crate) fn change_orientation(
        &mut self,
        base: &ChannelBase,
        archetype: Option<&Rc<ChannelArchetype>>,
        orientation: Mat3,
    ) {
        if base.target.r#type != TargetType::Object {
            return;
        }

        let Some((base_value, next_value, ratio)) =
            required_archetype(archetype).get_data_pair(base.playback_head)
        else {
            return;
        };

        let mut frame = [0.0f32; FLOAT_COUNT];
        self.interpolate_relative(base, &mut frame, &base_value, &next_value, ratio);

        let position_offset = Vec3::from_slice(&frame);
        let orientation_offset = quat_from_wxyz(&frame[ORIENTATION_OFFSET..]);

        let live = base.target.live_instance();
        let relative = orientation
            * live
                .as_ref()
                .map_or(Mat3::IDENTITY, |instance| instance.orientation())
                .transpose();

        let new_start_orientation = relative * self.start_orientation;

        let position = self.start_position + self.start_orientation * position_offset;
        let new_start_position = position - new_start_orientation * position_offset;

        self.start_position = new_start_position;
        self.start_orientation = new_start_orientation;

        self.set_position(self.start_position + self.start_orientation * position_offset);
        self.set_orientation(Quat::from_mat3(
            &(new_start_orientation * mat3_from_quat(orientation_offset)),
        ));
    }
}
