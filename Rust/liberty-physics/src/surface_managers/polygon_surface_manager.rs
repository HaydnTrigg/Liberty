use std::cell::RefCell;
use std::rc::{Rc, Weak};

use crate::collisions::{CompactLedge, ObjectSpaceRaySolver, RaySolverMinHash};
use crate::simulation::{RealObject, SurfaceManager};
use crate::surface_managers::{CompactSurface, PolygonSurfaceManagerSolver};
use crate::utility::FloatPoint;

pub trait PartPresence {
    fn part_present(&self, part: u32) -> bool;
}

pub struct PolygonSurfaceManager {
    this: Weak<PolygonSurfaceManager>,
    pub surface: Rc<CompactSurface>,
    ray_solver: RefCell<Option<ObjectSpaceRaySolver>>,
    mask: Option<Rc<dyn PartPresence>>,
}

impl PolygonSurfaceManager {
    pub fn new(surface: &Rc<CompactSurface>) -> Rc<PolygonSurfaceManager> {
        Rc::new_cyclic(|this| PolygonSurfaceManager {
            this: this.clone(),
            surface: surface.clone(),
            ray_solver: RefCell::new(None),
            mask: None,
        })
    }

    pub fn new_masked(
        surface: &Rc<CompactSurface>,
        mask: Rc<dyn PartPresence>,
    ) -> Rc<PolygonSurfaceManager> {
        Rc::new_cyclic(|this| PolygonSurfaceManager {
            this: this.clone(),
            surface: surface.clone(),
            ray_solver: RefCell::new(None),
            mask: Some(mask),
        })
    }

    pub fn rc(&self) -> Rc<PolygonSurfaceManager> {
        self.this.upgrade().unwrap()
    }

    fn create_ray_solver(
        &self,
        ray_solver: &Rc<RaySolverMinHash>,
        real_object: &Rc<RealObject>,
    ) -> ObjectSpaceRaySolver {
        match &self.mask {
            Some(mask) => ObjectSpaceRaySolver::new_masked(ray_solver, real_object, mask.clone()),
            None => ObjectSpaceRaySolver::new(ray_solver, real_object),
        }
    }

    fn remove_missing_parts(&self, ledges: &mut Vec<Rc<CompactLedge>>) {
        let mask = self
            .mask
            .as_ref()
            .expect("The surface manager has no part mask.");
        for ledge_index in (0..ledges.len()).rev() {
            if !mask.part_present(ledges[ledge_index].client_data() as u32) {
                ledges.remove(ledge_index);
            }
        }
    }
}

impl SurfaceManager for PolygonSurfaceManager {
    fn get_single_convex(&self) -> Option<Rc<CompactLedge>> {
        let root = &self.surface.ledge_tree_root;
        if root.is_terminal() {
            return Some(root.compact_ledge());
        }
        root.compact_hull()
    }

    fn get_mass_center(&self, mass_center_out: &mut FloatPoint) {
        mass_center_out.set_slice(&self.surface.mass_center.coordinates);
    }

    fn get_radius_and_radius_deviation_to_given_center(
        &self,
        center: &FloatPoint,
        radius: &mut f32,
        radius_deviation: &mut f32,
    ) {
        let mut mass_center = FloatPoint::default();
        mass_center.set_slice(&self.surface.mass_center.coordinates);

        let mut center_shift = mass_center.squared_distance_to(center);
        center_shift = center_shift.sqrt();
        *radius = self.surface.upper_limit_radius + center_shift;
        *radius_deviation = self.surface.max_factor_surface_deviation as f32
            * CompactSurface::DEVIATION_STEP_SIZE
            * self.surface.upper_limit_radius
            + center_shift;
    }

    fn get_rotation_inertia(&self, rotation_inertia_out: &mut FloatPoint) {
        rotation_inertia_out.set_slice(&self.surface.rotation_inertia.coordinates);
    }

    fn get_all_ledges_within_radius(
        &self,
        observer_position_object_space: &FloatPoint,
        radius: f32,
        root_ledge: Option<&Rc<CompactLedge>>,
        _other_reference_ledge: Option<&Rc<CompactLedge>>,
        resulting_ledges: &mut Vec<Rc<CompactLedge>>,
    ) {
        let mut solver = PolygonSurfaceManagerSolver;
        match root_ledge {
            None => {
                let root_node = self.surface.ledge_tree_root.clone();
                solver.traverse_cluster(
                    &root_node,
                    observer_position_object_space,
                    radius,
                    resulting_ledges,
                );
            }
            Some(root_ledge) => {
                let root_node = root_ledge.ledge_tree_node();
                solver.traverse_cluster(
                    &root_node.left_son(),
                    observer_position_object_space,
                    radius,
                    resulting_ledges,
                );
                solver.traverse_cluster(
                    &root_node.right_son(),
                    observer_position_object_space,
                    radius,
                    resulting_ledges,
                );
            }
        }
        if self.mask.is_some() {
            self.remove_missing_parts(resulting_ledges);
        }
    }

    fn insert_all_ledges_hitting_ray(
        &self,
        ray_solver: &Rc<RaySolverMinHash>,
        real_object: &Rc<RealObject>,
    ) {
        let existing = self.ray_solver.borrow_mut().take();
        let object_space_ray_solver = match existing {
            None => self.create_ray_solver(ray_solver, real_object),
            Some(mut object_space_ray_solver) => {
                object_space_ray_solver.reset(ray_solver, real_object);
                object_space_ray_solver
            }
        };
        object_space_ray_solver.check_ray_against_compact_surface_object_space(&self.surface);
        *self.ray_solver.borrow_mut() = Some(object_space_ray_solver);
    }

    fn add_reference_to_ledge(&self) {}

    fn remove_reference_to_ledge(&self) {}
}
