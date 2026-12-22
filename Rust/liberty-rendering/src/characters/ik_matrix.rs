use liberty_platform::Log;

use super::IKVector;

const MAX_ITERATIONS: i32 = 30;

macro_rules! at {
    ($elements:expr, $row:expr, $column:expr) => {
        $elements[($row) as usize][($column) as usize]
    };
}

#[derive(Clone, Copy, Debug)]
pub(crate) struct IKMatrix {
    pub elements:
        [[f32; IKMatrix::MAXIMUM_DIMENSION as usize]; IKMatrix::MAXIMUM_DIMENSION as usize],

    pub rows: i32,

    pub columns: i32,
}

impl IKMatrix {
    pub const MAXIMUM_DIMENSION: i32 = 12;

    pub fn new(rows: i32, columns: i32) -> IKMatrix {
        IKMatrix {
            elements: [[0.0; Self::MAXIMUM_DIMENSION as usize]; Self::MAXIMUM_DIMENSION as usize],
            rows,
            columns,
        }
    }

    pub fn copy(&self) -> IKMatrix {
        let mut copy = IKMatrix::new(self.rows, self.columns);
        copy.elements = self.elements;
        copy
    }

    pub fn get_transpose(&self, result: &mut IKMatrix) {
        result.rows = self.columns;
        result.columns = self.rows;
        for row in 0..self.rows {
            for column in 0..self.columns {
                at!(result.elements, column, row) = at!(self.elements, row, column);
            }
        }
    }

    fn square(value: f32) -> f64 {
        if value == 0.0 {
            0.0
        } else {
            (value * value) as f64
        }
    }

    fn sign(magnitude: f32, sign_source: f32) -> f32 {
        if sign_source >= 0.0 {
            (magnitude as f64).abs() as f32
        } else {
            -(magnitude as f64).abs() as f32
        }
    }

    fn max(first: f32, second: f32) -> f32 {
        if first > second { first } else { second }
    }

    fn vanishes(term: f32, reference: f32) -> bool {
        let sum = term + reference;
        sum == reference
    }

    fn abs(value: f32) -> f64 {
        (value as f64).abs()
    }

    fn hypotenuse(first: f32, second: f32) -> f32 {
        let absolute_first = Self::abs(first) as f32;
        let absolute_second = Self::abs(second) as f32;
        if absolute_first > absolute_second {
            return (absolute_first as f64
                * (1.0 + Self::square(absolute_second / absolute_first)).sqrt())
                as f32;
        }
        (if absolute_second as f64 == 0.0 {
            0.0
        } else {
            absolute_second as f64 * (1.0 + Self::square(absolute_first / absolute_second)).sqrt()
        }) as f32
    }

    pub fn decompose_singular_values(
        &self,
        left: &mut IKMatrix,
        singular_values: &mut IKVector,
        right: &mut IKMatrix,
    ) -> bool {
        let row_count = self.rows;
        let column_count = self.columns;
        let left_elements = &mut left.elements;
        let right_elements = &mut right.elements;
        let diagonal = &mut singular_values.elements;
        let mut i: i32;
        let mut iteration: i32;
        let mut j: i32;
        let mut jj: i32;
        let mut k: i32;
        let mut l: i32 = 0;
        let mut nm: i32;
        let mut c: f32;
        let mut f: f32;
        let mut g: f32;
        let mut h: f32;
        let mut s: f32;
        let mut x: f32;
        let mut y: f32;
        let mut z: f32;
        let mut needs_cancellation: bool;

        let mut superdiagonal = [0.0f32; Self::MAXIMUM_DIMENSION as usize];

        let mut scale: f32;
        let mut norm: f32;
        norm = 0.0;
        scale = 0.0;
        g = 0.0;
        i = 0;
        while i < column_count {
            l = i + 1;
            superdiagonal[i as usize] = scale * g;
            scale = 0.0;
            s = 0.0;
            g = 0.0;
            if i < row_count {
                k = i;
                while k < row_count {
                    scale = (scale as f64 + Self::abs(at!(left_elements, k, i))) as f32;
                    k += 1;
                }
                if scale != 0.0 {
                    k = i;
                    while k < row_count {
                        at!(left_elements, k, i) /= scale;
                        s += at!(left_elements, k, i) * at!(left_elements, k, i);
                        k += 1;
                    }
                    f = at!(left_elements, i, i);
                    g = -Self::sign((s as f64).sqrt() as f32, f);
                    h = f * g - s;
                    at!(left_elements, i, i) = f - g;
                    j = l;
                    while j < column_count {
                        s = 0.0;
                        k = i;
                        while k < row_count {
                            s += at!(left_elements, k, i) * at!(left_elements, k, j);
                            k += 1;
                        }
                        f = s / h;
                        k = i;
                        while k < row_count {
                            at!(left_elements, k, j) += f * at!(left_elements, k, i);
                            k += 1;
                        }
                        j += 1;
                    }
                    k = i;
                    while k < row_count {
                        at!(left_elements, k, i) *= scale;
                        k += 1;
                    }
                }
            }
            diagonal[i as usize] = scale * g;
            scale = 0.0;
            s = 0.0;
            g = 0.0;
            if i < row_count && i != column_count {
                k = l;
                while k < column_count {
                    scale = (scale as f64 + Self::abs(at!(left_elements, i, k))) as f32;
                    k += 1;
                }
                if scale != 0.0 {
                    k = l;
                    while k < column_count {
                        at!(left_elements, i, k) /= scale;
                        s += at!(left_elements, i, k) * at!(left_elements, i, k);
                        k += 1;
                    }
                    f = at!(left_elements, i, l);
                    g = -Self::sign((s as f64).sqrt() as f32, f);
                    h = f * g - s;
                    at!(left_elements, i, l) = f - g;
                    k = l;
                    while k < column_count {
                        superdiagonal[k as usize] = at!(left_elements, i, k) / h;
                        k += 1;
                    }
                    j = l;
                    while j < row_count {
                        s = 0.0;
                        k = l;
                        while k < column_count {
                            s += at!(left_elements, j, k) * at!(left_elements, i, k);
                            k += 1;
                        }
                        k = l;
                        while k < column_count {
                            at!(left_elements, j, k) += s * superdiagonal[k as usize];
                            k += 1;
                        }
                        j += 1;
                    }
                    k = l;
                    while k < column_count {
                        at!(left_elements, i, k) *= scale;
                        k += 1;
                    }
                }
            }
            norm = Self::max(
                norm,
                (Self::abs(diagonal[i as usize]) + Self::abs(superdiagonal[i as usize])) as f32,
            );
            i += 1;
        }

        i = column_count - 1;
        while i >= 0 {
            if g != 0.0 {
                j = l;
                while j < column_count {
                    at!(right_elements, j, i) =
                        (at!(left_elements, i, j) / at!(left_elements, i, l)) / g;
                    j += 1;
                }
                j = l;
                while j < column_count {
                    s = 0.0;
                    k = l;
                    while k < column_count {
                        s += at!(left_elements, i, k) * at!(right_elements, k, j);
                        k += 1;
                    }
                    k = l;
                    while k < column_count {
                        at!(right_elements, k, j) += s * at!(right_elements, k, i);
                        k += 1;
                    }
                    j += 1;
                }
            }
            j = l;
            while j < column_count {
                at!(right_elements, j, i) = 0.0;
                at!(right_elements, i, j) = 0.0;
                j += 1;
            }
            at!(right_elements, i, i) = 1.0;
            g = superdiagonal[i as usize];
            l = i;
            i -= 1;
        }

        i = row_count.min(column_count) - 1;
        while i >= 0 {
            l = i + 1;
            g = diagonal[i as usize];
            j = l;
            while j < column_count {
                at!(left_elements, i, j) = 0.0;
                j += 1;
            }
            if g != 0.0 {
                g = (1.0 / g as f64) as f32;
                j = l;
                while j < column_count {
                    s = 0.0;
                    k = l;
                    while k < row_count {
                        s += at!(left_elements, k, i) * at!(left_elements, k, j);
                        k += 1;
                    }
                    f = (s / at!(left_elements, i, i)) * g;
                    k = i;
                    while k < row_count {
                        at!(left_elements, k, j) += f * at!(left_elements, k, i);
                        k += 1;
                    }
                    j += 1;
                }
                j = i;
                while j < row_count {
                    at!(left_elements, j, i) *= g;
                    j += 1;
                }
            } else {
                j = i;
                while j < row_count {
                    at!(left_elements, j, i) = 0.0;
                    j += 1;
                }
            }
            at!(left_elements, i, i) += 1.0;
            i -= 1;
        }

        k = column_count - 1;
        while k >= 0 {
            iteration = 1;
            while iteration <= MAX_ITERATIONS {
                needs_cancellation = true;
                l = k;
                nm = 0;
                while l >= 0 {
                    nm = l - 1;
                    if Self::vanishes(Self::abs(superdiagonal[l as usize]) as f32, norm) {
                        needs_cancellation = false;
                        break;
                    }
                    if Self::vanishes(Self::abs(diagonal[nm as usize]) as f32, norm) {
                        break;
                    }
                    l -= 1;
                }
                if needs_cancellation {
                    c = 0.0;
                    s = 1.0;
                    i = l;
                    while i <= k {
                        f = s * superdiagonal[i as usize];
                        superdiagonal[i as usize] *= c;
                        if Self::vanishes(Self::abs(f) as f32, norm) {
                            break;
                        }
                        g = diagonal[i as usize];
                        h = Self::hypotenuse(f, g);
                        diagonal[i as usize] = h;
                        h = (1.0 / h as f64) as f32;
                        c = g * h;
                        s = -f * h;
                        j = 0;
                        while j < row_count {
                            y = at!(left_elements, j, nm);
                            z = at!(left_elements, j, i);
                            at!(left_elements, j, nm) = y * c + z * s;
                            at!(left_elements, j, i) = z * c - y * s;
                            j += 1;
                        }
                        i += 1;
                    }
                }
                z = diagonal[k as usize];
                if l == k {
                    if (z as f64) < 0.0 {
                        diagonal[k as usize] = -z;
                        j = 0;
                        while j < column_count {
                            at!(right_elements, j, k) = -at!(right_elements, j, k);
                            j += 1;
                        }
                    }
                    break;
                }
                if iteration == MAX_ITERATIONS {
                    return false;
                }

                x = diagonal[l as usize];
                nm = k - 1;
                y = diagonal[nm as usize];
                g = superdiagonal[nm as usize];
                h = superdiagonal[k as usize];
                f = (((y - z) * (y + z) + (g - h) * (g + h)) as f64 / (2.0 * h as f64 * y as f64))
                    as f32;
                g = Self::hypotenuse(f, 1.0);
                f = ((x - z) * (x + z) + h * ((y / (f + Self::sign(g, f))) - h)) / x;

                s = 1.0;
                c = 1.0;
                j = l;
                while j <= nm {
                    i = j + 1;
                    g = superdiagonal[i as usize];
                    y = diagonal[i as usize];
                    h = s * g;
                    g *= c;
                    z = Self::hypotenuse(f, h);
                    superdiagonal[j as usize] = z;
                    c = f / z;
                    s = h / z;
                    f = x * c + g * s;
                    g = g * c - x * s;
                    h = y * s;
                    y *= c;
                    jj = 0;
                    while jj < column_count {
                        x = at!(right_elements, jj, j);
                        z = at!(right_elements, jj, i);
                        at!(right_elements, jj, j) = x * c + z * s;
                        at!(right_elements, jj, i) = z * c - x * s;
                        jj += 1;
                    }
                    z = Self::hypotenuse(f, h);
                    diagonal[j as usize] = z;
                    if z != 0.0 {
                        z = (1.0 / z as f64) as f32;
                        c = f * z;
                        s = h * z;
                    }
                    f = c * g + s * y;
                    x = c * y - s * g;
                    jj = 0;
                    while jj < row_count {
                        y = at!(left_elements, jj, j);
                        z = at!(left_elements, jj, i);
                        at!(left_elements, jj, j) = y * c + z * s;
                        at!(left_elements, jj, i) = z * c - y * s;
                        jj += 1;
                    }
                    j += 1;
                }
                superdiagonal[l as usize] = 0.0;
                superdiagonal[k as usize] = f;
                diagonal[k as usize] = x;
                iteration += 1;
            }
            k -= 1;
        }

        true
    }

    pub fn get_pseudo_inverse(&self, result: &mut IKMatrix) {
        result.rows = self.columns;
        result.columns = self.rows;

        let mut singular_values = IKVector::new(self.columns);
        let mut right = IKMatrix::new(self.columns, self.columns);
        let mut left = self.copy();

        if !self.decompose_singular_values(&mut left, &mut singular_values, &mut right) {
            Log::warning("svdcmp: didnt approach a finite soln.");
        }

        for value_index in 0..singular_values.length as usize {
            singular_values.elements[value_index] =
                if (singular_values.elements[value_index] as f64) < 1e-6 {
                    0.0
                } else {
                    (1.0 / singular_values.elements[value_index] as f64) as f32
                };
        }

        let mut right_scaled = IKMatrix::new(right.rows, right.columns);
        Self::multiply_by_diagonal(&right, &singular_values, &mut right_scaled);
        Self::multiply_by_transpose(&right_scaled, &left, result);
    }

    pub fn multiply_by_diagonal(matrix: &IKMatrix, diagonal: &IKVector, result: &mut IKMatrix) {
        result.rows = matrix.rows;
        result.columns = matrix.columns;
        for row in 0..matrix.rows {
            for column in 0..matrix.columns {
                at!(result.elements, row, column) =
                    at!(matrix.elements, row, column) * diagonal.elements[column as usize];
            }
        }
    }

    pub fn multiply_by_transpose(left: &IKMatrix, right: &IKMatrix, result: &mut IKMatrix) {
        result.rows = left.rows;
        result.columns = right.rows;
        for row in 0..left.rows {
            for column in 0..right.columns {
                at!(result.elements, row, column) = 0.0;
                for inner in 0..left.columns {
                    at!(result.elements, row, column) +=
                        at!(left.elements, row, inner) * at!(right.elements, column, inner);
                }
            }
        }
    }

    pub fn multiply(left: &IKMatrix, right: &IKMatrix, result: &mut IKMatrix) {
        result.rows = left.rows;
        result.columns = right.columns;
        for row in 0..left.rows {
            for column in 0..right.columns {
                at!(result.elements, row, column) = 0.0;
                for inner in 0..left.columns {
                    at!(result.elements, row, column) +=
                        at!(left.elements, row, inner) * at!(right.elements, inner, column);
                }
            }
        }
    }

    pub fn multiply_vector(&self, vector: &IKVector, result: &mut IKVector) {
        result.length = self.rows;
        for row in 0..self.rows {
            result.elements[row as usize] = 0.0;
            for column in 0..self.columns {
                result.elements[row as usize] +=
                    at!(self.elements, row, column) * vector.get(column);
            }
        }
    }
}
