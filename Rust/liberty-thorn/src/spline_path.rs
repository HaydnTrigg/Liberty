use std::any::Any;
use std::cell::{RefCell, RefMut};

use liberty_engine::mathematics::{Matrix3, Quaternion, Vector};
use liberty_files::ini::Numbers;

use crate::IMotionPath;
use crate::catmull_rom_spline::CatmullRomSpline;

const NUMBER_CHARACTERS: &[u16] = &[
    b'-' as u16,
    b'0' as u16,
    b'1' as u16,
    b'2' as u16,
    b'3' as u16,
    b'4' as u16,
    b'5' as u16,
    b'6' as u16,
    b'7' as u16,
    b'8' as u16,
    b'9' as u16,
    b'.' as u16,
];

pub trait SplinePath: IMotionPath + Any {
    fn base(&self) -> &SplinePathBase;

    fn set_control_points(&self, points: &[Vector]);

    fn set_from_string(&self, text: Option<&str>);
}

pub struct SplinePathBase {
    spline: RefCell<Option<CatmullRomSpline>>,
}

impl SplinePathBase {
    pub fn new() -> SplinePathBase {
        SplinePathBase {
            spline: RefCell::new(None),
        }
    }

    pub(crate) fn spline(&self) -> RefMut<'_, Option<CatmullRomSpline>> {
        self.spline.borrow_mut()
    }

    pub(crate) fn set_spline_points(&self, points: &[Vector]) {
        *self.spline.borrow_mut() = Some(CatmullRomSpline::new(points));
    }

    pub(crate) fn get_position_base(&self, progress: f32, position: &mut Vector) -> bool {
        let spline = self.spline.borrow();
        let Some(spline) = spline.as_ref() else {
            return false;
        };
        spline.get_position(progress, position);
        true
    }

    pub(crate) fn get_tangent_base(&self, progress: f32, tangent: &mut Vector) -> bool {
        let spline = self.spline.borrow();
        let Some(spline) = spline.as_ref() else {
            return false;
        };
        spline.get_tangent(progress, tangent);
        true
    }

    pub(crate) fn is_closed(text: &[u16]) -> bool {
        text.starts_with(&"CLOSED".encode_utf16().collect::<Vec<u16>>())
    }

    pub(crate) fn parse_vector(text: &[u16], next: &mut i32) -> Option<Vector> {
        let mut values = vec![0.0f32; Vector::FLOAT_COUNT as usize];
        let parsed = parse_numbers(text, next, &mut values);
        if parsed {
            Some(Vector::new(values[0], values[1], values[2]))
        } else {
            None
        }
    }

    pub(crate) fn parse_quaternion(text: &[u16], next: &mut i32) -> Option<Quaternion> {
        let mut values = vec![0.0f32; Quaternion::FLOAT_COUNT as usize];
        let parsed = parse_numbers(text, next, &mut values);
        if parsed {
            Some(Quaternion::new(values[0], values[1], values[2], values[3]))
        } else {
            None
        }
    }
}

impl Default for SplinePathBase {
    fn default() -> SplinePathBase {
        SplinePathBase::new()
    }
}

impl SplinePath for SplinePathBase {
    fn base(&self) -> &SplinePathBase {
        self
    }

    fn set_control_points(&self, points: &[Vector]) {
        self.set_spline_points(points);
    }

    fn set_from_string(&self, text: Option<&str>) {
        let Some(text) = text else {
            return;
        };
        let text: Vec<u16> = text.encode_utf16().collect();

        let closed = SplinePathBase::is_closed(&text);

        let mut points: Vec<Vector> = Vec::new();
        let mut next: i32 = 0;
        loop {
            if let Some(point) = SplinePathBase::parse_vector(&text, &mut next) {
                points.push(point);
            }
            if next < 0 {
                break;
            }
        }

        if points.len() > 1 {
            self.set_control_points(&points);
            if let Some(spline) = self.spline().as_mut() {
                spline.set_closed(closed);
            }
        }
    }
}

impl IMotionPath for SplinePathBase {
    fn get_position(&self, progress: f32, position: &mut Vector) -> bool {
        self.get_position_base(progress, position)
    }

    fn get_orientation(&self, progress: f32, orientation: &mut Quaternion) -> bool {
        let spline = self.spline.borrow();
        let Some(spline) = spline.as_ref() else {
            return false;
        };

        let mut back_axis = Vector::default();
        let mut basis = Matrix3::default();

        spline.get_tangent(progress, &mut back_axis);
        back_axis.normalize();
        back_axis = -back_axis;

        let mut side_axis = Vector::cross(Vector::new(0.0, 1.0, 0.0), back_axis);
        side_axis.normalize();

        let mut up_axis = Vector::cross(back_axis, side_axis);
        up_axis.normalize();

        basis.set_j(up_axis);
        basis.set_i(side_axis);
        basis.set_k(back_axis);
        *orientation = Quaternion::from_matrix(basis);
        true
    }

    fn get_tangent(&self, progress: f32, tangent: &mut Vector) -> bool {
        self.get_tangent_base(progress, tangent)
    }
}

fn index_of_any(text: &[u16], start: usize, any: &[u16]) -> i32 {
    text[start..]
        .iter()
        .position(|unit| any.contains(unit))
        .map_or(-1, |index| index as i32)
}

fn index_of_any_except(text: &[u16], start: usize, any: &[u16]) -> i32 {
    text[start..]
        .iter()
        .position(|unit| !any.contains(unit))
        .map_or(-1, |index| index as i32)
}

fn parse_numbers(text: &[u16], next: &mut i32, values: &mut [f32]) -> bool {
    let length = text.len() as i32;
    for value_index in 0..values.len() {
        let mut number = index_of_any(text, *next as usize, NUMBER_CHARACTERS);
        if number < 0 {
            if value_index == 0 {
                *next = -1;
            }
            return false;
        }
        number += *next;

        values[value_index] =
            Numbers::parse_double(&String::from_utf16_lossy(&text[number as usize..])) as f32;

        *next = number
            + match index_of_any_except(text, number as usize, NUMBER_CHARACTERS) {
                span if span < 0 => length - number,
                span => span,
            };

        let list_ends_early = *next < length
            && text[*next as usize] == b'}' as u16
            && value_index != values.len() - 1;
        if list_ends_early {
            *next = -1;
            return false;
        }

        if *next < length {
            *next += 1;
        }
    }
    true
}
