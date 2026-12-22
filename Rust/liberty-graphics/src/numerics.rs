use bytemuck::{Pod, Zeroable};

#[repr(C)]
#[derive(Clone, Copy, PartialEq, Debug, Default, Pod, Zeroable)]
pub struct Vector3 {
    pub x: f32,
    pub y: f32,
    pub z: f32,
}

impl Vector3 {
    pub const UNIT_Z: Vector3 = Vector3 {
        x: 0.0,
        y: 0.0,
        z: 1.0,
    };

    pub const fn new(x: f32, y: f32, z: f32) -> Self {
        Self { x, y, z }
    }

    pub fn length_squared(self) -> f32 {
        self.x * self.x + self.y * self.y + self.z * self.z
    }

    pub fn length(self) -> f32 {
        self.length_squared().sqrt()
    }

    pub fn normalize(value: Vector3) -> Vector3 {
        let length = value.length();
        Vector3::new(value.x / length, value.y / length, value.z / length)
    }

    pub fn transform(position: Vector3, matrix: Matrix4x4) -> Vector3 {
        Vector3::new(
            position.x * matrix.m11
                + position.y * matrix.m21
                + position.z * matrix.m31
                + matrix.m41,
            position.x * matrix.m12
                + position.y * matrix.m22
                + position.z * matrix.m32
                + matrix.m42,
            position.x * matrix.m13
                + position.y * matrix.m23
                + position.z * matrix.m33
                + matrix.m43,
        )
    }

    pub fn transform_normal(normal: Vector3, matrix: Matrix4x4) -> Vector3 {
        Vector3::new(
            normal.x * matrix.m11 + normal.y * matrix.m21 + normal.z * matrix.m31,
            normal.x * matrix.m12 + normal.y * matrix.m22 + normal.z * matrix.m32,
            normal.x * matrix.m13 + normal.y * matrix.m23 + normal.z * matrix.m33,
        )
    }
}

#[repr(C)]
#[derive(Clone, Copy, PartialEq, Debug, Default, Pod, Zeroable)]
pub struct Vector4 {
    pub x: f32,
    pub y: f32,
    pub z: f32,
    pub w: f32,
}

impl Vector4 {
    pub const fn new(x: f32, y: f32, z: f32, w: f32) -> Self {
        Self { x, y, z, w }
    }

    pub const fn from_vector3(value: Vector3, w: f32) -> Self {
        Self {
            x: value.x,
            y: value.y,
            z: value.z,
            w,
        }
    }
}

#[repr(C)]
#[derive(Clone, Copy, PartialEq, Debug, Default, Pod, Zeroable)]
pub struct Matrix4x4 {
    pub m11: f32,
    pub m12: f32,
    pub m13: f32,
    pub m14: f32,
    pub m21: f32,
    pub m22: f32,
    pub m23: f32,
    pub m24: f32,
    pub m31: f32,
    pub m32: f32,
    pub m33: f32,
    pub m34: f32,
    pub m41: f32,
    pub m42: f32,
    pub m43: f32,
    pub m44: f32,
}

impl Matrix4x4 {
    pub const IDENTITY: Matrix4x4 = Matrix4x4 {
        m11: 1.0,
        m12: 0.0,
        m13: 0.0,
        m14: 0.0,
        m21: 0.0,
        m22: 1.0,
        m23: 0.0,
        m24: 0.0,
        m31: 0.0,
        m32: 0.0,
        m33: 1.0,
        m34: 0.0,
        m41: 0.0,
        m42: 0.0,
        m43: 0.0,
        m44: 1.0,
    };

    pub const ZERO: Matrix4x4 = Matrix4x4 {
        m11: 0.0,
        m12: 0.0,
        m13: 0.0,
        m14: 0.0,
        m21: 0.0,
        m22: 0.0,
        m23: 0.0,
        m24: 0.0,
        m31: 0.0,
        m32: 0.0,
        m33: 0.0,
        m34: 0.0,
        m41: 0.0,
        m42: 0.0,
        m43: 0.0,
        m44: 0.0,
    };

    pub fn rows(&self) -> [[f32; 4]; 4] {
        [
            [self.m11, self.m12, self.m13, self.m14],
            [self.m21, self.m22, self.m23, self.m24],
            [self.m31, self.m32, self.m33, self.m34],
            [self.m41, self.m42, self.m43, self.m44],
        ]
    }

    pub fn from_rows(rows: [[f32; 4]; 4]) -> Matrix4x4 {
        Matrix4x4 {
            m11: rows[0][0],
            m12: rows[0][1],
            m13: rows[0][2],
            m14: rows[0][3],
            m21: rows[1][0],
            m22: rows[1][1],
            m23: rows[1][2],
            m24: rows[1][3],
            m31: rows[2][0],
            m32: rows[2][1],
            m33: rows[2][2],
            m34: rows[2][3],
            m41: rows[3][0],
            m42: rows[3][1],
            m43: rows[3][2],
            m44: rows[3][3],
        }
    }

    pub fn multiply(left: Matrix4x4, right: Matrix4x4) -> Matrix4x4 {
        let a = left.rows();
        let b = right.rows();
        let mut result = [[0.0f32; 4]; 4];
        for row in 0..4 {
            for column in 0..4 {
                result[row][column] = a[row][0] * b[0][column]
                    + a[row][1] * b[1][column]
                    + a[row][2] * b[2][column]
                    + a[row][3] * b[3][column];
            }
        }
        Matrix4x4::from_rows(result)
    }

    pub fn transpose(matrix: Matrix4x4) -> Matrix4x4 {
        let rows = matrix.rows();
        let mut result = [[0.0f32; 4]; 4];
        for row in 0..4 {
            for column in 0..4 {
                result[row][column] = rows[column][row];
            }
        }
        Matrix4x4::from_rows(result)
    }

    pub fn invert(matrix: Matrix4x4, result: &mut Matrix4x4) -> bool {
        let (a, b, c, d) = (matrix.m11, matrix.m12, matrix.m13, matrix.m14);
        let (e, f, g, h) = (matrix.m21, matrix.m22, matrix.m23, matrix.m24);
        let (i, j, k, l) = (matrix.m31, matrix.m32, matrix.m33, matrix.m34);
        let (m, n, o, p) = (matrix.m41, matrix.m42, matrix.m43, matrix.m44);

        let kp_lo = k * p - l * o;
        let jp_ln = j * p - l * n;
        let jo_kn = j * o - k * n;
        let ip_lm = i * p - l * m;
        let io_km = i * o - k * m;
        let in_jm = i * n - j * m;

        let a11 = f * kp_lo - g * jp_ln + h * jo_kn;
        let a12 = -(e * kp_lo - g * ip_lm + h * io_km);
        let a13 = e * jp_ln - f * ip_lm + h * in_jm;
        let a14 = -(e * jo_kn - f * io_km + g * in_jm);

        let det = a * a11 + b * a12 + c * a13 + d * a14;
        if det.abs() < f32::from_bits(1) {
            *result = Matrix4x4 {
                m11: f32::NAN,
                m12: f32::NAN,
                m13: f32::NAN,
                m14: f32::NAN,
                m21: f32::NAN,
                m22: f32::NAN,
                m23: f32::NAN,
                m24: f32::NAN,
                m31: f32::NAN,
                m32: f32::NAN,
                m33: f32::NAN,
                m34: f32::NAN,
                m41: f32::NAN,
                m42: f32::NAN,
                m43: f32::NAN,
                m44: f32::NAN,
            };
            return false;
        }

        let inv_det = 1.0 / det;

        result.m11 = a11 * inv_det;
        result.m21 = a12 * inv_det;
        result.m31 = a13 * inv_det;
        result.m41 = a14 * inv_det;

        result.m12 = -(b * kp_lo - c * jp_ln + d * jo_kn) * inv_det;
        result.m22 = (a * kp_lo - c * ip_lm + d * io_km) * inv_det;
        result.m32 = -(a * jp_ln - b * ip_lm + d * in_jm) * inv_det;
        result.m42 = (a * jo_kn - b * io_km + c * in_jm) * inv_det;

        let gp_ho = g * p - h * o;
        let fp_hn = f * p - h * n;
        let fo_gn = f * o - g * n;
        let ep_hm = e * p - h * m;
        let eo_gm = e * o - g * m;
        let en_fm = e * n - f * m;

        result.m13 = (b * gp_ho - c * fp_hn + d * fo_gn) * inv_det;
        result.m23 = -(a * gp_ho - c * ep_hm + d * eo_gm) * inv_det;
        result.m33 = (a * fp_hn - b * ep_hm + d * en_fm) * inv_det;
        result.m43 = -(a * fo_gn - b * eo_gm + c * en_fm) * inv_det;

        let gl_hk = g * l - h * k;
        let fl_hj = f * l - h * j;
        let fk_gj = f * k - g * j;
        let el_hi = e * l - h * i;
        let ek_gi = e * k - g * i;
        let ej_fi = e * j - f * i;

        result.m14 = -(b * gl_hk - c * fl_hj + d * fk_gj) * inv_det;
        result.m24 = (a * gl_hk - c * el_hi + d * ek_gi) * inv_det;
        result.m34 = -(a * fl_hj - b * el_hi + d * ej_fi) * inv_det;
        result.m44 = (a * fk_gj - b * ek_gi + c * ej_fi) * inv_det;

        true
    }
}

impl std::ops::Mul for Matrix4x4 {
    type Output = Matrix4x4;

    fn mul(self, right: Matrix4x4) -> Matrix4x4 {
        Matrix4x4::multiply(self, right)
    }
}
