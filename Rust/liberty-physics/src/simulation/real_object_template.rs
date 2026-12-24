use std::rc::Rc;

use crate::simulation::*;
use crate::world::*;
use glam::{Affine3, Vec3};

#[derive(Clone)]
pub struct RealObjectTemplate {
    pub group: CollisionGroup,
    pub physically_unmovable: bool,
    pub default_material: Option<Rc<Material>>,
    pub mass: f32,
    pub rotation_inertia_is_factor: bool,
    pub rotation_inertia: Vec3,
    pub auto_check_rotation_inertia: f32,
    pub speed_damp_factor: f32,
    pub rotation_speed_damp_factor: Vec3,
    pub extra_radius: f32,
    pub mass_center_override: Option<Affine3>,
}

impl RealObjectTemplate {
    pub fn new() -> RealObjectTemplate {
        RealObjectTemplate {
            group: CollisionGroup::default(),
            physically_unmovable: false,
            default_material: None,
            mass: 1.0,
            rotation_inertia_is_factor: true,
            rotation_inertia: Vec3::new(1.0, 1.0, 1.0),
            auto_check_rotation_inertia: 0.03,
            speed_damp_factor: 0.01,
            rotation_speed_damp_factor: Vec3::new(0.01, 0.01, 0.01),
            extra_radius: 0.0,
            mass_center_override: None,
        }
    }

    pub fn new_parameters(parameters: &PhysicsBodyParameters) -> RealObjectTemplate {
        let mut template = RealObjectTemplate::new();
        template.group = parameters.group;
        template.default_material = PhysicsWorld::material();
        template.mass = parameters.mass;
        template.speed_damp_factor = parameters.linear_damping;
        template.rotation_speed_damp_factor = parameters.angular_damping;
        template.physically_unmovable = parameters.unmovable;
        if parameters.has_inertia {
            template.rotation_inertia_is_factor = false;
            template.rotation_inertia = parameters.inertia;
            template.auto_check_rotation_inertia = 0.0;
        }
        template
    }

    pub fn new_group(group: CollisionGroup, unmovable: bool) -> RealObjectTemplate {
        let mut template = RealObjectTemplate::new();
        template.group = group;
        template.physically_unmovable = unmovable;
        template.default_material = PhysicsWorld::material();
        template
    }
}

impl Default for RealObjectTemplate {
    fn default() -> RealObjectTemplate {
        RealObjectTemplate::new()
    }
}
