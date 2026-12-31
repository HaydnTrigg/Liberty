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
    turn: Vec3,
    spin: Vec3,
    corrected_at: f64,
}

impl RemoteTrack {
    const SETTLE_TIME: f32 = 0.035;

    pub fn new(time: f64, motion: RemoteMotion) -> Self {
        Self {
            samples: VecDeque::from([RemoteSample { time, motion }]),
            offset: Vec3::ZERO,
            drift: Vec3::ZERO,
            turn: Vec3::ZERO,
            spin: Vec3::ZERO,
            corrected_at: time,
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
        let turn = shown.orientation * model.orientation.inverse();
        self.offset = shown.position - model.position;
        self.drift = shown.velocity - model.velocity;
        self.turn = if turn.w < 0.0 { -turn } else { turn }.to_scaled_axis();
        self.spin = shown.angular_velocity - model.angular_velocity;
        self.corrected_at = view_time;
    }

    pub fn view(&mut self, view_time: f64) -> RemoteMotion {
        while self.samples.len() > 1 && self.samples[1].time <= view_time {
            self.samples.pop_front();
        }
        let mut motion = self.model(view_time);
        let since = (view_time - self.corrected_at).max(0.0) as f32;
        let (offset, drift) = Self::settle(self.offset, self.drift, since);
        let (turn, spin) = Self::settle(self.turn, self.spin, since);
        motion.position += offset;
        motion.velocity += drift;
        motion.orientation = (Quat::from_scaled_axis(turn) * motion.orientation).normalize();
        motion.angular_velocity += spin;
        motion
    }

    fn settle(value: Vec3, rate: Vec3, since: f32) -> (Vec3, Vec3) {
        let pull = rate + value / Self::SETTLE_TIME;
        let decay = (-since / Self::SETTLE_TIME).exp();
        (
            (value + pull * since) * decay,
            (rate - pull * since / Self::SETTLE_TIME) * decay,
        )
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
