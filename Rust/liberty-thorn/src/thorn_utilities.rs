use std::sync::LazyLock;

use liberty_engine::mathematics::{MathConstants, Matrix3, Vector};
use liberty_platform::LightType;

use crate::thorn_scene::ThornScene;
use crate::{Axis, D3DColorValue, D3DLight, LightRgb, ThornLightProperties};

pub(crate) struct ThornUtilities;

static RANGE_MAX: LazyLock<f32> = LazyLock::new(|| (f32::MAX as f64).sqrt() as f32);

const AXES: [Vector; 6] = [
    Vector::new(1.0, 0.0, 0.0),
    Vector::new(0.0, 1.0, 0.0),
    Vector::new(0.0, 0.0, 1.0),
    Vector::new(-1.0, 0.0, 0.0),
    Vector::new(0.0, -1.0, 0.0),
    Vector::new(0.0, 0.0, -1.0),
];

impl ThornUtilities {
    pub(crate) fn compute_orientation(
        orientation: &mut Matrix3,
        direction: Vector,
        front_axis: Axis,
        up_axis: Axis,
        scene: Option<&ThornScene>,
    ) {
        let mut front_index = Axis::Z.0 as u32;
        let mut up_index = Axis::Y.0 as u32;

        if let Some(scene) = scene
            && (scene.up_axis.get().0 as u32) < (Axis::Undefined.0 as u32)
        {
            up_index = scene.up_axis.get().0 as u32;
            if (scene.front_axis.get().0 as u32) < (Axis::Undefined.0 as u32) {
                front_index = scene.front_axis.get().0 as u32;
            }
        }

        let scene_side = Vector::cross(AXES[up_index as usize], AXES[front_index as usize]);

        let mut front_direction = direction;
        front_direction.normalize();

        let mut up_direction = AXES[up_index as usize];
        let mut side_direction;

        if (front_axis.0 as u32) > (Axis::Z.0 as u32) {
            front_direction = -front_direction;
        }
        if (up_axis.0 as u32) > (Axis::Z.0 as u32) {
            up_direction = -up_direction;
        }

        let direction_is_nearly_up =
            (Vector::dot(front_direction, up_direction) as f64).abs() > 0.99;
        if direction_is_nearly_up {
            side_direction = scene_side;
            up_direction = Vector::cross(front_direction, side_direction);
            up_direction.normalize();
            side_direction = Vector::cross(up_direction, front_direction);
            side_direction.normalize();
        } else {
            side_direction = Vector::cross(up_direction, front_direction);
            side_direction.normalize();
            up_direction = Vector::cross(front_direction, side_direction);
            up_direction.normalize();
        }
        let mut have_i = false;
        let mut have_j = false;
        let mut have_k = false;

        match front_axis {
            Axis::X | Axis::NegativeX => {
                orientation.set_i(front_direction);
                have_i = true;
            }
            Axis::Y | Axis::NegativeY => {
                orientation.set_j(front_direction);
                have_j = true;
            }
            Axis::Z | Axis::NegativeZ => {
                orientation.set_k(front_direction);
                have_k = true;
            }
            _ => {}
        }

        match up_axis {
            Axis::X | Axis::NegativeX => {
                orientation.set_i(up_direction);
                have_i = true;
            }
            Axis::Y | Axis::NegativeY => {
                orientation.set_j(up_direction);
                have_j = true;
            }
            Axis::Z | Axis::NegativeZ => {
                orientation.set_k(up_direction);
                have_k = true;
            }
            _ => {}
        }

        if !have_i {
            side_direction = Vector::cross(orientation.get_j(), orientation.get_k());
            side_direction.normalize();
            orientation.set_i(side_direction);
        } else if !have_j {
            side_direction = Vector::cross(orientation.get_k(), orientation.get_i());
            side_direction.normalize();
            orientation.set_j(side_direction);
        } else if !have_k {
            side_direction = Vector::cross(orientation.get_i(), orientation.get_j());
            side_direction.normalize();
            orientation.set_k(side_direction);
        }
    }

    pub(crate) fn compute_d3d_light(properties: &ThornLightProperties, light: &mut D3DLight) {
        if properties.infinite {
            light.r#type = LightType::Directional;
        } else if properties.cutoff < 0.0 {
            light.r#type = LightType::Point;
            light.theta = MathConstants::PI;
            light.phi = MathConstants::PI;
        } else {
            light.r#type = LightType::Spot;
            light.theta = min_pi(properties.cutoff * MathConstants::DEGREES_TO_RADIANS);
            light.phi = min_pi(light.theta * 1.1);
        }

        light.diffuse.r = properties.color.r as f32 * (1.0 / 255.0);
        light.diffuse.g = properties.color.g as f32 * (1.0 / 255.0);
        light.diffuse.b = properties.color.b as f32 * (1.0 / 255.0);
        light.diffuse.a = 1.0;

        light.specular = D3DColorValue::default();
        light.ambient = D3DColorValue::default();

        light.falloff = 1.0;

        if (properties.range as f64) < 0.0001 {
            light.linear_attenuation = 0.0001;
            light.constant_attenuation = 0.0;
            light.quadratic_attenuation = 0.0;
            light.range = *RANGE_MAX;
        } else {
            light.constant_attenuation = 1.0;
            light.linear_attenuation = 0.0;
            light.quadratic_attenuation = 1.0 / (properties.range * properties.range * 0.25);
            light.range = properties.range * 2.0;
        }
    }

    pub(crate) fn initial_light() -> ThornLightProperties {
        const RANGE: f32 = 1000.0;
        ThornLightProperties {
            cutoff: 180.0,
            is_on: true,
            range: RANGE,
            direction: Vector::new(0.0, 0.0, 1.0),
            color: LightRgb {
                r: 255,
                g: 255,
                b: 255,
            },
            d3d_light: D3DLight {
                r#type: LightType::Spot,
                diffuse: D3DColorValue {
                    r: 1.0,
                    g: 1.0,
                    b: 1.0,
                    a: 1.0,
                },
                range: RANGE,
                falloff: 1.0,
                phi: MathConstants::PI,
                theta: MathConstants::PI * 0.8,
                quadratic_attenuation: (100.0 / (RANGE * RANGE) as f64) as f32,
                ..D3DLight::default()
            },
            ..ThornLightProperties::default()
        }
    }
}

fn min_pi(angle: f32) -> f32 {
    if MathConstants::PI < angle {
        MathConstants::PI
    } else {
        angle
    }
}
