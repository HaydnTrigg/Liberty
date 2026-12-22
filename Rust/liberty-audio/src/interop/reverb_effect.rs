use super::ReverbParameters;

const COMB_MILLISECONDS: [f32; 4] = [29.7, 37.1, 41.1, 43.7];
const ALLPASS_MILLISECONDS: [f32; 2] = [5.0, 1.7];
const MAX_PRE_DELAY_MILLISECONDS: f32 = 300.0 + 85.0 + 1.0;
const MAX_ROOM_SCALE: f32 = 1.5;
const FLAT_EQ_GAIN: f32 = 8.0;

struct Line {
    buffer: Vec<f32>,
    length: usize,
    index: usize,
}

impl Line {
    fn new(capacity: usize) -> Line {
        Line {
            buffer: vec![0.0; capacity.max(1)],
            length: capacity.max(1),
            index: 0,
        }
    }

    fn set_length(&mut self, length: usize) {
        self.length = length.clamp(1, self.buffer.len());
        if self.index >= self.length {
            self.index = 0;
        }
    }

    fn read(&self) -> f32 {
        self.buffer[self.index]
    }

    fn write(&mut self, value: f32) {
        self.buffer[self.index] = value;
        self.index += 1;
        if self.index >= self.length {
            self.index = 0;
        }
    }
}

struct Comb {
    line: Line,
    input_gain: f32,
    feedback: f32,
    damping: f32,
    store: f32,
}

impl Comb {
    fn process(&mut self, input: f32) -> f32 {
        let output = self.line.read();
        self.store = output * (1.0 - self.damping) + self.store * self.damping;
        self.line
            .write(input * self.input_gain + self.store * self.feedback);
        output
    }
}

struct Allpass {
    line: Line,
    coefficient: f32,
}

impl Allpass {
    fn process(&mut self, input: f32) -> f32 {
        let delayed = self.line.read();
        let output = delayed - input * self.coefficient;
        self.line.write(input + delayed * self.coefficient);
        output
    }
}

pub(crate) struct ReverbEffect {
    sample_rate: f32,
    parameters: ReverbParameters,
    pre_delay: Vec<f32>,
    pre_delay_index: usize,
    early_samples: usize,
    late_samples: usize,
    combs: Vec<Comb>,
    allpasses: Vec<Allpass>,
    room_low_pass: f32,
    room_coefficient: f32,
    main_gain: f32,
    high_frequency_gain: f32,
    early_gain: f32,
    late_gain: f32,
    wet: f32,
}

fn amplitude(decibels: f32) -> f32 {
    10.0f32.powf(decibels / 20.0)
}

impl ReverbEffect {
    pub fn new() -> ReverbEffect {
        ReverbEffect {
            sample_rate: 0.0,
            parameters: ReverbParameters::default(),
            pre_delay: Vec::new(),
            pre_delay_index: 0,
            early_samples: 1,
            late_samples: 1,
            combs: Vec::new(),
            allpasses: Vec::new(),
            room_low_pass: 0.0,
            room_coefficient: 0.0,
            main_gain: 0.0,
            high_frequency_gain: 0.0,
            early_gain: 0.0,
            late_gain: 0.0,
            wet: 0.0,
        }
    }

    pub fn initialize(&mut self, sample_rate: u32) {
        self.sample_rate = sample_rate as f32;
        let samples =
            |milliseconds: f32| (milliseconds * self.sample_rate / 1000.0).ceil() as usize + 1;
        self.pre_delay = vec![0.0; samples(MAX_PRE_DELAY_MILLISECONDS)];
        self.pre_delay_index = 0;
        self.combs = COMB_MILLISECONDS
            .iter()
            .map(|&milliseconds| Comb {
                line: Line::new(samples(milliseconds * MAX_ROOM_SCALE)),
                input_gain: 0.0,
                feedback: 0.0,
                damping: 0.0,
                store: 0.0,
            })
            .collect();
        self.allpasses = ALLPASS_MILLISECONDS
            .iter()
            .map(|&milliseconds| Allpass {
                line: Line::new(samples(milliseconds * MAX_ROOM_SCALE)),
                coefficient: 0.0,
            })
            .collect();
        let parameters = self.parameters;
        self.apply(&parameters);
    }

    pub fn valid(parameters: &ReverbParameters) -> bool {
        (0.0..=100.0).contains(&parameters.wet_dry_mix)
            && parameters.reflections_delay <= 300
            && parameters.reverb_delay <= 85
            && parameters.rear_delay <= 5
            && parameters.side_delay <= 5
            && parameters.position_left <= 30
            && parameters.position_right <= 30
            && parameters.position_matrix_left <= 30
            && parameters.position_matrix_right <= 30
            && parameters.early_diffusion <= 15
            && parameters.late_diffusion <= 15
            && parameters.low_eq_gain <= 12
            && parameters.low_eq_cutoff <= 9
            && parameters.high_eq_gain <= 8
            && parameters.high_eq_cutoff <= 14
            && (20.0..=20000.0).contains(&parameters.room_filter_frequency)
            && (-100.0..=0.0).contains(&parameters.room_filter_main)
            && (-100.0..=0.0).contains(&parameters.room_filter_high_frequency)
            && (-100.0..=20.0).contains(&parameters.reflections_gain)
            && (-100.0..=20.0).contains(&parameters.reverb_gain)
            && parameters.decay_time >= 0.1
            && (0.0..=100.0).contains(&parameters.density)
            && (1.0..=100.0).contains(&parameters.room_size)
            && (parameters.disable_late_field == 0 || parameters.disable_late_field == 1)
    }

    pub fn set_parameters(&mut self, parameters: &ReverbParameters) -> bool {
        if !ReverbEffect::valid(parameters) {
            return false;
        }
        self.parameters = *parameters;
        if self.sample_rate > 0.0 {
            self.apply(parameters);
        }
        true
    }

    fn apply(&mut self, parameters: &ReverbParameters) {
        let rate = self.sample_rate;
        if rate <= 0.0 {
            return;
        }
        let to_samples =
            |milliseconds: f32| (milliseconds * rate / 1000.0).round().max(1.0) as usize;
        self.early_samples =
            to_samples(parameters.reflections_delay as f32).min(self.pre_delay.len() - 1);
        self.late_samples =
            to_samples(parameters.reflections_delay as f32 + parameters.reverb_delay as f32)
                .min(self.pre_delay.len() - 1);
        let room_scale = (0.5 + parameters.room_size / 100.0) * (0.75 + parameters.density / 400.0);
        let damping = (FLAT_EQ_GAIN - parameters.high_eq_gain as f32) / FLAT_EQ_GAIN * 0.7;
        for (comb, &milliseconds) in self.combs.iter_mut().zip(COMB_MILLISECONDS.iter()) {
            let delay = milliseconds * room_scale;
            comb.line.set_length(to_samples(delay));
            comb.feedback = 10.0f32
                .powf(-3.0 * delay / 1000.0 / parameters.decay_time)
                .min(0.98);
            comb.input_gain = 1.0 - comb.feedback;
            comb.damping = damping;
        }
        let coefficient = 0.3 + 0.4 * parameters.late_diffusion as f32 / 15.0;
        for (allpass, &milliseconds) in self.allpasses.iter_mut().zip(ALLPASS_MILLISECONDS.iter()) {
            allpass
                .line
                .set_length(to_samples(milliseconds * room_scale));
            allpass.coefficient = coefficient;
        }
        self.room_coefficient =
            (-2.0 * std::f32::consts::PI * parameters.room_filter_frequency / rate).exp();
        self.main_gain = amplitude(parameters.room_filter_main);
        self.high_frequency_gain =
            amplitude(parameters.room_filter_main + parameters.room_filter_high_frequency);
        self.early_gain = amplitude(parameters.reflections_gain)
            * (0.5 + 0.5 * parameters.early_diffusion as f32 / 15.0);
        self.late_gain = if parameters.disable_late_field != 0 {
            0.0
        } else {
            amplitude(parameters.reverb_gain) / COMB_MILLISECONDS.len() as f32
        };
        self.wet = parameters.wet_dry_mix / 100.0;
    }

    pub fn process(&mut self, samples: &mut [f32]) {
        if self.pre_delay.is_empty() {
            return;
        }
        let length = self.pre_delay.len();
        for sample in samples.iter_mut() {
            let dry = *sample;
            self.room_low_pass = dry + (self.room_low_pass - dry) * self.room_coefficient;
            let filtered = self.room_low_pass * self.main_gain
                + (dry - self.room_low_pass) * self.high_frequency_gain;
            self.pre_delay[self.pre_delay_index] = filtered;
            let early =
                self.pre_delay[(self.pre_delay_index + length - self.early_samples) % length];
            let late_input =
                self.pre_delay[(self.pre_delay_index + length - self.late_samples) % length];
            self.pre_delay_index = (self.pre_delay_index + 1) % length;
            let mut late = 0.0;
            if self.late_gain != 0.0 {
                for comb in &mut self.combs {
                    late += comb.process(late_input);
                }
                for allpass in &mut self.allpasses {
                    late = allpass.process(late);
                }
            }
            let wet = early * self.early_gain + late * self.late_gain;
            *sample = dry * (1.0 - self.wet) + wet * self.wet;
        }
    }
}
