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
    lag: Vec3,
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
            lag: Vec3::ZERO,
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
        let (shown, moving) = self.show(view_time);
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
        self.drift = moving - model.velocity;
        self.lag = shown.velocity - model.velocity;
        self.turn = if turn.w < 0.0 { -turn } else { turn }.to_scaled_axis();
        self.spin = shown.angular_velocity - model.angular_velocity;
        self.corrected_at = view_time;
    }

    pub fn view(&mut self, view_time: f64) -> RemoteMotion {
        self.show(view_time).0
    }

    fn show(&mut self, view_time: f64) -> (RemoteMotion, Vec3) {
        while self.samples.len() > 1 && self.samples[0].time <= view_time {
            self.samples.pop_front();
        }
        let mut motion = self.model(view_time);
        let since = (view_time - self.corrected_at).max(0.0) as f32;
        let (offset, drift) = Self::settle(self.offset, self.drift, since);
        let (turn, spin) = Self::settle(self.turn, self.spin, since);
        let moving = motion.velocity + drift;
        motion.position += offset;
        motion.velocity += self.lag * Self::decay(since);
        motion.orientation = (Quat::from_scaled_axis(turn) * motion.orientation).normalize();
        motion.angular_velocity += spin;
        (motion, moving)
    }

    fn decay(since: f32) -> f32 {
        (-since / Self::SETTLE_TIME).exp()
    }

    fn settle(value: Vec3, rate: Vec3, since: f32) -> (Vec3, Vec3) {
        let pull = rate + value / Self::SETTLE_TIME;
        let decay = Self::decay(since);
        (
            (value + pull * since) * decay,
            (rate - pull * since / Self::SETTLE_TIME) * decay,
        )
    }

    fn model(&self, time: f64) -> RemoteMotion {
        self.samples
            .iter()
            .find(|sample| sample.time > time)
            .or(self.samples.back())
            .map_or_else(RemoteMotion::default, |sample| {
                sample.motion.extrapolate(time - sample.time)
            })
    }
}
