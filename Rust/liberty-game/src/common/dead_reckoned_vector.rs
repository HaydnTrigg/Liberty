use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DeadReckonedVector {
    pub this: Weak<Self>,
    pub samples: RefCell<Vec<Vector>>,
    pub sample_times: RefCell<Vec<f64>>,
    pub base_position: Cell<Vector>,
    pub blend_base: Cell<Vector>,
    pub projected_position: Cell<Vector>,
    pub tracked_position: Cell<Vector>,
    pub velocity: Cell<Vector>,
    pub blend_velocity: Cell<Vector>,
    pub projected_velocity: Cell<Vector>,
    pub acceleration: Cell<Vector>,
    pub blend_acceleration: Cell<Vector>,
    pub sample_count: Cell<i32>,
    pub converge_time: Cell<f64>,
    pub elapsed_time: Cell<f64>,
    pub max_corrective_converge_time: Cell<f64>,
}

impl DeadReckonedVector {
    pub fn new() -> Rc<Self> {
        let vector = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            samples: RefCell::new(vec![Vector::default(); 3]),
            sample_times: RefCell::new(vec![0.0; 3]),
            ..Default::default()
        });
        vector.reset();
        vector
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn position_error(&self, position: Vector) -> f64 {
        (position - self.tracked_position.get()).magnitude() as f64
    }
    pub fn angle_error(&self, direction: Vector) -> f64 {
        let tracked_position = self.tracked_position.get();
        let lengths = tracked_position.magnitude() * direction.magnitude();
        if lengths <= 0.0 {
            return 0.0;
        }
        let mut cosine = Vector::dot(tracked_position, direction) / lengths;
        cosine = cosine.clamp(-1.0, 1.0);
        cosine.acos() as f64
    }
    pub fn get_sample(&self, index: i32) -> Vector {
        self.samples.borrow()[index as usize]
    }
    pub fn normalize_projected_position(&self) {
        let length = self.projected_position.get().magnitude();
        if length > 0.00001 {
            self.projected_position
                .set(self.projected_position.get() * (1.0 / length as f64) as f32);
        }
    }
    pub fn normalize_tracked_position(&self) {
        let length = self.tracked_position.get().magnitude();
        if length > 0.00001 {
            self.tracked_position
                .set(self.tracked_position.get() * (1.0 / length as f64) as f32);
        }
    }
    pub fn reset(&self) {
        let zero = Vector::new(0.0, 0.0, 0.0);

        {
            let mut samples = self.samples.borrow_mut();
            samples[2] = zero;
            samples[1] = zero;
            samples[0] = zero;
        }
        self.base_position.set(zero);
        self.velocity.set(zero);
        self.acceleration.set(zero);
        self.blend_base.set(zero);
        self.blend_velocity.set(zero);
        self.blend_acceleration.set(zero);
        self.projected_velocity.set(zero);
        self.projected_position.set(zero);
        self.tracked_position.set(zero);
        self.sample_count.set(0);
        self.converge_time.set(0.0);
        self.elapsed_time.set(0.0);
        self.max_corrective_converge_time.set(0.25);
    }
    pub fn add_sample(&self, sample: Vector, time: f64) {
        let (newest_sample, middle_sample, oldest_sample, latest_interval, previous_interval) = {
            let mut samples = self.samples.borrow_mut();
            let mut sample_times = self.sample_times.borrow_mut();
            if self.sample_count.get() == 0 {
                samples[2] = sample;
                samples[1] = sample;
                samples[0] = sample;
                sample_times[2] = time;
                sample_times[1] = time;
                sample_times[0] = time;
            } else {
                if self.sample_count.get() != 1 {
                    samples[2] = samples[1];
                    sample_times[2] = sample_times[1];
                }
                samples[1] = samples[0];
                samples[0] = sample;
                sample_times[1] = sample_times[0];
                sample_times[0] = time;
            }
            (
                samples[0],
                samples[1],
                samples[2],
                time - sample_times[1],
                sample_times[1] - sample_times[2],
            )
        };
        self.sample_count
            .set(self.sample_count.get().wrapping_add(1));

        let both_intervals = previous_interval + latest_interval;
        self.base_position.set(newest_sample);

        let mut behind = self.elapsed_time.get() - latest_interval;
        if behind < 0.0 {
            behind = 0.0;
        }
        let span = behind + latest_interval;
        self.converge_time.set(latest_interval);

        let mut newest_to_middle = middle_sample - newest_sample;
        let mut oldest_to_middle = middle_sample - oldest_sample;
        let newest_to_middle_length = newest_to_middle.magnitude() as f64;
        let oldest_to_middle_length = oldest_to_middle.magnitude() as f64;

        let mut linear = false;
        let mut parabola = false;
        if latest_interval == 0.0
            || previous_interval == 0.0
            || newest_to_middle_length == 0.0
            || oldest_to_middle_length == 0.0
        {
            linear = true;
        } else {
            newest_to_middle /= newest_to_middle_length as f32;
            oldest_to_middle /= oldest_to_middle_length as f32;

            let cosine = Vector::dot(newest_to_middle, oldest_to_middle) as f64;
            if cosine.partial_cmp(&0.0).is_none_or(Ordering::is_le) {
                if cosine < -0.996194 {
                    linear = true;
                }

                let inverse_interval_product = 1.0 / (both_intervals * previous_interval);
                let oldest_velocity_weight = inverse_interval_product * latest_interval;
                let middle_velocity_weight = 1.0 / previous_interval + 1.0 / latest_interval;
                let newest_velocity_weight = 1.0 / both_intervals + 1.0 / latest_interval;
                self.velocity.set(
                    oldest_sample * oldest_velocity_weight as f32
                        - middle_sample * middle_velocity_weight as f32
                        + newest_sample * newest_velocity_weight as f32,
                );

                let oldest_acceleration_weight =
                    inverse_interval_product + inverse_interval_product;
                let middle_acceleration_weight = 2.0 / (previous_interval * latest_interval);
                let newest_acceleration_weight = 2.0 / (both_intervals * latest_interval);
                self.acceleration.set(
                    oldest_sample * oldest_acceleration_weight as f32
                        - middle_sample * middle_acceleration_weight as f32
                        + newest_sample * newest_acceleration_weight as f32,
                );
                parabola = true;
            }
        }

        if !parabola {
            self.velocity.set(if latest_interval == 0.0 {
                Vector::new(0.0, 0.0, 0.0)
            } else {
                (newest_sample - middle_sample) / latest_interval as f32
            });
            self.acceleration.set(Vector::new(0.0, 0.0, 0.0));
            if self.converge_time.get() > self.max_corrective_converge_time.get() {
                self.converge_time
                    .set(self.max_corrective_converge_time.get());
            }
        }

        let converge_time = self.converge_time.get();
        if converge_time > 0.0 {
            let projection = self.projected_position.get();
            self.blend_base.set(self.projected_position.get());

            let converge = converge_time as f32;
            let target = self.base_position.get()
                + self.velocity.get() * converge
                + self.acceleration.get() * 0.5 * converge * converge;

            if linear {
                self.blend_velocity.set((target - projection) / converge);
                self.blend_acceleration.set(Vector::new(0.0, 0.0, 0.0));
            } else {
                let projection_velocity_weight = (1.0 / span) - (1.0 / converge_time);
                let full_span = span + converge_time;
                let target_velocity_weight = span / (full_span * converge_time);
                let sample_velocity_weight = converge_time / (span * full_span);
                self.blend_velocity.set(
                    projection * projection_velocity_weight as f32
                        - middle_sample * sample_velocity_weight as f32
                        + target * target_velocity_weight as f32,
                );

                let sample_acceleration_weight = 2.0 / (span * (span + converge_time));
                let projection_acceleration_weight = 2.0 / (span * converge_time);
                let target_acceleration_weight = 2.0 / ((span + converge_time) * converge_time);
                self.blend_acceleration.set(
                    middle_sample * sample_acceleration_weight as f32
                        - projection * projection_acceleration_weight as f32
                        + target * target_acceleration_weight as f32,
                );
            }
        }
        self.elapsed_time.set(0.0);
    }
    pub fn project_velocity(&self, time: f64) -> Vector {
        self.velocity.get() + self.acceleration.get() * time as f32
    }
    pub fn get_projected_position(&self) -> Vector {
        self.projected_position.get()
    }
    pub fn advance(&self, time: f64) {
        self.elapsed_time.set(self.elapsed_time.get() + time);
        let elapsed = self.elapsed_time.get();

        if self.sample_count.get() == 0 {
            self.projected_position
                .set(self.samples.borrow()[0] + self.projected_velocity.get() * elapsed as f32);
            return;
        }

        let elapsed_squared = elapsed * elapsed;
        self.tracked_position.set(
            self.base_position.get()
                + self.velocity.get() * elapsed as f32
                + self.acceleration.get() * 0.5 * elapsed_squared as f32,
        );
        if elapsed
            .partial_cmp(&self.converge_time.get())
            .is_none_or(Ordering::is_ge)
        {
            self.projected_position.set(self.tracked_position.get());
            self.projected_velocity
                .set(self.velocity.get() + self.acceleration.get() * elapsed as f32);
            return;
        }
        self.projected_position.set(
            self.blend_base.get()
                + self.blend_velocity.get() * elapsed as f32
                + self.blend_acceleration.get() * 0.5 * elapsed_squared as f32,
        );
        self.projected_velocity
            .set(self.blend_velocity.get() + self.blend_acceleration.get() * elapsed as f32);
    }
}
