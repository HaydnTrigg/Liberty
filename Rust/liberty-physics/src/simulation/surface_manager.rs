use std::any::Any;
use std::rc::Rc;

use crate::collisions::*;
use crate::simulation::*;
use glam::Vec3;

pub trait SurfaceManager: Any {
    fn get_single_convex(&self) -> Option<Rc<CompactLedge>>;
    fn get_mass_center(&self, mass_center_out: &mut Vec3);
    fn get_radius_and_radius_deviation_to_given_center(
        &self,
        center: &Vec3,
        radius: &mut f32,
        radius_deviation: &mut f32,
    );
    fn get_rotation_inertia(&self, rotation_inertia_out: &mut Vec3);
    fn get_all_ledges_within_radius(
        &self,
        observer_position_object_space: &Vec3,
        radius: f32,
        root_ledge: Option<&Rc<CompactLedge>>,
        other_reference_ledge: Option<&Rc<CompactLedge>>,
        resulting_ledges: &mut Vec<Rc<CompactLedge>>,
    );
    fn insert_all_ledges_hitting_ray(
        &self,
        ray_solver: &Rc<RaySolver>,
        real_object: &Rc<RealObject>,
    );
    fn add_reference_to_ledge(&self) {}
    fn remove_reference_to_ledge(&self) {}
}
