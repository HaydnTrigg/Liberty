use liberty_engine::mathematics::Vector;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CatmullRomSplineSegment {
    pub this: Weak<Self>,
    pub points: RefCell<Vec<Vector>>,
    pub steps: u32,
}

impl CatmullRomSplineSegment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            points: RefCell::new(vec![Vector::default(); 4]),
            steps: 20,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn calculate_spline_vector(&self, fraction: f32) -> Vector {
        let points = self.points.borrow();
        let fraction_squared = fraction * fraction;
        let fraction_cubed = fraction_squared * fraction;
        0.5 * ((-points[0] + 3.0 * points[1] - 3.0 * points[2] + points[3]) * fraction_cubed
            + (2.0 * points[0] - 5.0 * points[1] + 4.0 * points[2] - points[3]) * fraction_squared
            + (-points[0] + points[2]) * fraction
            + 2.0 * points[1])
    }
    pub fn get_spline_length(&self) -> f32 {
        let mut result = 0.0;
        let mut last = self.points.borrow()[1];

        let mut step_index: u32 = 1;
        while step_index <= self.steps {
            let point = self.calculate_spline_vector(step_index as f32 / self.steps as f32);
            result += (point - last).magnitude();
            last = point;
            step_index += 1;
        }
        result
    }
    pub fn find_fraction_near_point(&self, point: Vector, start_fraction: f32, step: f32) -> f32 {
        let mut result = start_fraction;
        let mut best = (self.calculate_spline_vector(start_fraction) - point).magnitude_squared();

        loop {
            let next = result + step;
            let distance = (self.calculate_spline_vector(next) - point).magnitude_squared();
            if distance > best {
                break;
            }
            result = next;
            best = distance;
        }
        result
    }
}
