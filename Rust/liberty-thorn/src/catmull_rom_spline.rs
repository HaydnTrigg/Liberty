use liberty_engine::mathematics::{Quaternion, Vector};

const SAMPLES: u32 = 16;

const SAMPLE_STEP: f32 = 1.0 / 16.0;

pub(crate) struct CatmullRomSpline {
    points: Vec<Vector>,
    orientations: Vec<Quaternion>,
    lengths: Vec<f32>,
    tables: Vec<Vec<f32>>,
    point_count: u32,
    first: u32,
    length: f32,
    last: u32,
    has_orientations: bool,
    closed: bool,
}

impl CatmullRomSpline {
    pub(crate) fn new(control_points: &[Vector]) -> CatmullRomSpline {
        let mut spline = CatmullRomSpline {
            points: Vec::new(),
            orientations: Vec::new(),
            lengths: Vec::new(),
            tables: Vec::new(),
            point_count: 0,
            first: 0,
            length: 0.0,
            last: 0,
            has_orientations: false,
            closed: false,
        };
        let mut count = control_points.len() as u32;
        if count == 0 {
            return spline;
        }

        spline.last = count;
        spline.first = 1;
        count += 3;
        spline.points = vec![Vector::default(); count as usize];
        spline.lengths = vec![0.0; count as usize];
        spline.tables = vec![Vec::new(); count as usize];
        spline.orientations = vec![Quaternion::default(); count as usize];

        for point_index in spline.first..=spline.last {
            spline.points[point_index as usize] = control_points[point_index as usize - 1];
        }

        let points = &mut spline.points;
        let last = spline.last as usize;
        points[0] = position(points[1], points[1], points[2], points[2], 0.1);
        points[0] = points[1] - (points[0] - points[1]);

        points[last + 1] = position(
            points[last - 1],
            points[last - 1],
            points[last],
            points[last],
            0.9,
        );
        points[last + 1] = points[last] + (points[last] - points[last + 1]);

        spline.point_count = count;

        spline.calculate_length();
        spline.normalize();
        spline
    }

    pub(crate) fn last_point_index(&self) -> u32 {
        self.last
    }

    pub(crate) fn set_closed(&mut self, closed: bool) {
        self.closed = closed;
        if self.points.is_empty() {
            return;
        }

        let first = self.first as usize;
        if closed {
            self.last = self.point_count - 2;
            let last = self.last as usize;
            self.points[last] = self.points[first];
            self.points[last + 1] = self.points[first + 1];
            self.points[0] = self.points[last - 1];
        } else {
            self.last = self.point_count - 3;
            let last = self.last as usize;
            self.points[0] = self.points[first];
            self.points[last + 1] = self.points[last];
        }

        self.calculate_length();
        self.normalize();
    }

    pub(crate) fn set_point_orientation(&mut self, index: u32, orientation: Quaternion) {
        if !self.has_orientations {
            return;
        }

        let mut point_index = index + 1;
        if point_index >= self.point_count {
            return;
        }

        let first = self.first as usize;
        let last = self.last as usize;
        if self.closed {
            if point_index == self.last {
                point_index = self.first;
            }
            self.orientations[point_index as usize] = orientation;
            self.orientations[last] = self.orientations[first];
            self.orientations[last + 1] = self.orientations[first + 1];
            self.orientations[0] = self.orientations[last - 1];
        } else {
            self.orientations[point_index as usize] = orientation;
            self.orientations[0] = self.orientations[1];
            self.orientations[last + 1] = self.orientations[last];
        }
    }

    pub(crate) fn enable_orientations(&mut self) {
        let count = self.last_point_index();
        if count != 0 {
            self.has_orientations = true;
            for point_index in 0..count {
                self.set_point_orientation(point_index, Quaternion::identity());
            }
        }
    }

    pub(crate) fn get_tangent(&self, progress: f32, tangent: &mut Vector) {
        self.tangent_at(
            self.find_point(progress).wrapping_sub(self.first).max(1),
            progress,
            tangent,
        );
    }

    pub(crate) fn get_position(&self, progress: f32, position: &mut Vector) {
        if self.points.is_empty() {
            return;
        }
        if 0.0 >= progress {
            *position = self.points[self.first as usize];
            return;
        }
        if 1.0 <= progress {
            *position = self.points[self.last as usize];
            return;
        }
        self.position_at(
            self.find_point(progress).wrapping_sub(self.first),
            progress,
            position,
        );
    }

    pub(crate) fn get_orientation(&self, progress: f32, orientation: &mut Quaternion) {
        if !self.has_orientations {
            return;
        }
        if 0.0 >= progress {
            *orientation = self.orientations[self.first as usize];
        } else if 1.0 <= progress {
            *orientation = self.orientations[self.last as usize];
        } else {
            self.orientation_at(
                self.find_point(progress).wrapping_sub(self.first),
                progress,
                orientation,
            );
        }
    }

    fn calculate_segment(
        &mut self,
        segment: u32,
        point0: Vector,
        point1: Vector,
        point2: Vector,
        point3: Vector,
        start: f32,
    ) -> f32 {
        let mut table = vec![0.0f32; (SAMPLES + 1) as usize];

        let mut segment_length = 0.0f32;
        let mut previous = position(point0, point1, point2, point3, 0.0);
        table[0] = start;

        for sample in 0..SAMPLES {
            let position = position(
                point0,
                point1,
                point2,
                point3,
                (sample + 1) as f32 * SAMPLE_STEP,
            );
            let step = position - previous;
            previous = position;

            segment_length += step.magnitude();
            table[(sample + 1) as usize] = segment_length + start;
        }
        self.tables[segment as usize] = table;
        segment_length
    }

    fn normalize(&mut self) {
        for point_index in 0..self.point_count {
            self.lengths[point_index as usize] /= self.length;
        }
    }

    fn calculate_length(&mut self) {
        self.length = 0.0;
        let mut segment: u32 = 1;

        for point_index in self.first..self.last {
            let index = point_index as usize;
            let segment_length = self.calculate_segment(
                segment,
                self.points[index - 1],
                self.points[index],
                self.points[index + 1],
                self.points[index + 2],
                self.length,
            );
            segment += 1;

            self.length += segment_length;
            self.lengths[index + 1] = self.length;
        }

        for segment_index in 1..segment {
            let length = self.length;
            for value in self.tables[segment_index as usize].iter_mut() {
                *value *= 1.0 / length;
            }
        }

        self.lengths[1] = 0.0;
        self.lengths[0] = 0.0;
        self.lengths[self.last as usize + 1] = 0.0;
    }

    fn find_point(&self, progress: f32) -> u32 {
        let mut point_index = self.first;
        while point_index < self.last {
            if self.lengths[point_index as usize] > progress {
                break;
            }
            point_index += 1;
        }
        point_index
    }

    fn has_segment(&self, segment: u32) -> bool {
        segment >= 1
            && segment.wrapping_add(2) < self.points.len() as u32
            && !self.tables[segment as usize].is_empty()
    }

    fn find_sample(&self, segment: u32, progress: f32) -> (u32, f32) {
        let table = &self.tables[segment as usize];

        let mut sample: i32 = 0;
        let mut position = table.len() as i32 / 2;
        let mut step = position / 2;

        while position != sample {
            sample = position;
            if table[position as usize] > progress {
                position -= step;
            } else {
                position += step;
            }
            step = (sample - position).abs() / 2;
        }

        let sample_length = table[sample as usize];
        let fraction = if sample_length < progress {
            (progress - sample_length) / (table[(sample + 1) as usize] - sample_length)
        } else {
            sample -= 1;
            let previous_length = table[usize::try_from(sample).unwrap_or(usize::MAX)];
            (progress - previous_length) / (sample_length - previous_length)
        };
        (sample as u32, fraction)
    }

    fn position_at(&self, segment: u32, progress: f32, position_out: &mut Vector) {
        if !self.has_segment(segment) {
            return;
        }

        let (sample, fraction) = self.find_sample(segment, progress);
        let index = segment as usize;
        let points = &self.points;

        let sample_position = position(
            points[index - 1],
            points[index],
            points[index + 1],
            points[index + 2],
            sample as f32 * SAMPLE_STEP,
        );
        let next_sample_position = position(
            points[index - 1],
            points[index],
            points[index + 1],
            points[index + 2],
            (sample + 1) as f32 * SAMPLE_STEP,
        );

        *position_out = sample_position + (next_sample_position - sample_position) * fraction;
    }

    fn tangent_at(&self, segment: u32, progress: f32, tangent_out: &mut Vector) {
        if !self.has_segment(segment) {
            return;
        }

        let (sample, fraction) = self.find_sample(segment, progress);
        let index = segment as usize;
        let points = &self.points;

        let sample_tangent = tangent(
            points[index - 1],
            points[index],
            points[index + 1],
            points[index + 2],
            sample as f32 * SAMPLE_STEP,
        );
        let next_sample_tangent = tangent(
            points[index - 1],
            points[index],
            points[index + 1],
            points[index + 2],
            (sample + 1) as f32 * SAMPLE_STEP,
        );

        *tangent_out = sample_tangent + (next_sample_tangent - sample_tangent) * fraction;
    }

    fn orientation_at(&self, segment: u32, progress: f32, orientation: &mut Quaternion) {
        if !self.has_orientations || !self.has_segment(segment) {
            return;
        }

        let (sample, fraction) = self.find_sample(segment, progress);
        let index = segment as usize;
        let orientations = &self.orientations;

        let sample_orientation = Quaternion::spline_squad(
            orientations[index - 1],
            orientations[index],
            orientations[index + 1],
            orientations[index + 2],
            sample as f32 * SAMPLE_STEP,
        );
        let next_sample_orientation = Quaternion::spline_squad(
            orientations[index - 1],
            orientations[index],
            orientations[index + 1],
            orientations[index + 2],
            (sample + 1) as f32 * SAMPLE_STEP,
        );

        *orientation = Quaternion::slerp(sample_orientation, next_sample_orientation, fraction);
    }
}

fn position(
    point0: Vector,
    point1: Vector,
    point2: Vector,
    point3: Vector,
    fraction: f32,
) -> Vector {
    let fraction_squared = fraction * fraction;
    let fraction_cubed = fraction_squared * fraction;

    ((fraction_cubed * (-point0 + (point1 * 3.0) - (point2 * 3.0) + point3))
        + (fraction_squared * ((point0 * 2.0) - (point1 * 5.0) + (point2 * 4.0) - point3))
        + (fraction * (-point0 + point2))
        + (point1 * 2.0))
        * 0.5
}

fn tangent(
    point0: Vector,
    point1: Vector,
    point2: Vector,
    point3: Vector,
    fraction: f32,
) -> Vector {
    let fraction_squared = fraction * fraction;

    let mut tangent = 0.5
        * (((3.0 * fraction_squared) * (-point0 + (point1 * 3.0) - (point2 * 3.0) + point3))
            + ((2.0 * fraction) * ((point0 * 2.0) - (point1 * 5.0) + (point2 * 4.0) - point3))
            + (-point0 + point2));
    tangent.normalize();
    tangent
}
