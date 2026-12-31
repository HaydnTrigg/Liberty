use crate::common::RemoteMotion;
use glam::{Quat, Vec3};
use std::collections::VecDeque;

#[derive(Clone, Copy)]
struct RemoteSample {
    time: f64,
    motion: RemoteMotion,
}

pub struct RemoteTrack {
    samples: VecDeque<RemoteSample>,
    offset: Vec3,
    drift: Vec3,
    turn: Quat,
    corrected_at: f64,
}

impl RemoteTrack {
    const BLEND_TIME: f64 = 0.15;

    pub fn new(time: f64, motion: RemoteMotion) -> Self {
        Self {
            samples: VecDeque::from([RemoteSample { time, motion }]),
            offset: Vec3::ZERO,
            drift: Vec3::ZERO,
            turn: Quat::IDENTITY,
            corrected_at: f64::NEG_INFINITY,
        }
    }

    pub fn latest(&self) -> RemoteMotion {
        self.samples
            .back()
            .map_or_else(RemoteMotion::default, |sample| sample.motion)
    }

    pub fn add(&mut self, time: f64, motion: RemoteMotion, view_time: f64) {
        let shown = self.view(view_time);
        while self
            .samples
            .back()
            .is_some_and(|sample| sample.time >= time)
        {
            self.samples.pop_back();
        }
        self.samples.push_back(RemoteSample { time, motion });
        let model = self.model(view_time);
        self.offset = shown.position - model.position;
        self.drift = shown.velocity - model.velocity;
        self.turn = (shown.orientation * model.orientation.inverse()).normalize();
        self.corrected_at = view_time;
    }

    pub fn view(&mut self, view_time: f64) -> RemoteMotion {
        while self.samples.len() > 1 && self.samples[1].time <= view_time {
            self.samples.pop_front();
        }
        let mut motion = self.model(view_time);
        let left =
            (1.0 - (view_time - self.corrected_at) / Self::BLEND_TIME).clamp(0.0, 1.0) as f32;
        if left > 0.0 {
            motion.position += self.offset * left;
            motion.velocity += self.drift * left;
            motion.orientation =
                (Quat::IDENTITY.slerp(self.turn, left) * motion.orientation).normalize();
        }
        motion
    }

    fn model(&self, time: f64) -> RemoteMotion {
        let next = self.samples.iter().position(|sample| sample.time > time);
        let (from, to) = match next {
            Some(index) if index > 0 => (self.samples[index - 1], self.samples[index]),
            Some(_) => return Self::extrapolate(self.samples.front(), time),
            None => return Self::extrapolate(self.samples.back(), time),
        };
        let span = (to.time - from.time) as f32;
        let s = ((time - from.time) / (to.time - from.time)) as f32;
        let (s2, s3) = (s * s, s * s * s);
        let (p0, v0) = (from.motion.position, from.motion.velocity * span);
        let (p1, v1) = (to.motion.position, to.motion.velocity * span);
        RemoteMotion {
            position: p0 * (2.0 * s3 - 3.0 * s2 + 1.0)
                + v0 * (s3 - 2.0 * s2 + s)
                + p1 * (3.0 * s2 - 2.0 * s3)
                + v1 * (s3 - s2),
            orientation: from.motion.orientation.slerp(to.motion.orientation, s),
            velocity: ((p1 - p0) * (6.0 * s - 6.0 * s2)
                + v0 * (3.0 * s2 - 4.0 * s + 1.0)
                + v1 * (3.0 * s2 - 2.0 * s))
                / span,
            angular_velocity: from
                .motion
                .angular_velocity
                .lerp(to.motion.angular_velocity, s),
        }
    }

    fn extrapolate(sample: Option<&RemoteSample>, time: f64) -> RemoteMotion {
        sample.map_or_else(RemoteMotion::default, |sample| {
            sample.motion.extrapolate(time - sample.time)
        })
    }
}
