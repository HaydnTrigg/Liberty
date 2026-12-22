use std::rc::{Rc, Weak};

use liberty_engine::mathematics::Vector;

use liberty_platform::Log;

use crate::collisions::{MinDistance, RealSynapse, SynapsePolygonStatus};
use crate::simulation::{
    ObjectAttacher, ObjectType, PhantomController, RealObject, RealObjectTemplate, SurfaceManager,
};
use crate::surface_managers::PolygonSurfaceManager;
use crate::utility::{FloatPoint, FloatQuaternion, SerialSetEnumerator, ShortestDistanceUtility};
use crate::world::{
    CollisionGroup, IPhysicsPhantomUser, PhysicsBody, PhysicsIntruder, PhysicsPhantomParameters,
    PhysicsSurface, PhysicsWorld,
};

pub struct PhysicsPhantom {
    this: Weak<PhysicsPhantom>,
    real_object: Rc<RealObject>,
    controller: Rc<PhantomController>,
}

impl PhysicsPhantom {
    fn new(
        user: Option<&Rc<dyn IPhysicsPhantomUser>>,
        real_object: Rc<RealObject>,
        parameters: &PhysicsPhantomParameters,
    ) -> Rc<PhysicsPhantom> {
        let controller = real_object.convert_to_phantom(true, parameters.full_collision);
        controller.user.set(user.cloned());
        Rc::new_cyclic(|this| PhysicsPhantom {
            this: this.clone(),
            real_object,
            controller,
        })
    }

    pub fn rc(&self) -> Rc<PhysicsPhantom> {
        self.this.upgrade().unwrap()
    }

    pub fn create_ball(
        world: &Rc<PhysicsWorld>,
        parameters: &PhysicsPhantomParameters,
        radius: f32,
        user: Option<&Rc<dyn IPhysicsPhantomUser>>,
    ) -> Rc<PhysicsPhantom> {
        let real_object = world.create_ball(
            radius,
            &RealObjectTemplate::new_group(parameters.group, parameters.unmovable),
            &parameters.position,
            &parameters.orientation,
        );
        PhysicsPhantom::new(user, real_object, parameters)
    }

    pub fn create_shape(
        world: &Rc<PhysicsWorld>,
        parameters: &PhysicsPhantomParameters,
        surface: &Rc<PhysicsSurface>,
        user: Option<&Rc<dyn IPhysicsPhantomUser>>,
    ) -> Rc<PhysicsPhantom> {
        let surface_manager: Rc<dyn SurfaceManager> =
            PolygonSurfaceManager::new(&surface.compact_surface);
        let real_object = world.create_polygon(
            &surface_manager,
            &RealObjectTemplate::new_group(parameters.group, parameters.unmovable),
            &parameters.position,
            &parameters.orientation,
        );
        PhysicsPhantom::new(user, real_object, parameters)
    }

    pub fn dispose(&self) {
        self.controller.user.set(None);
        self.real_object.delete_silently();
    }

    pub fn attach(&self, body: &PhysicsBody, distance: f32) {
        ObjectAttacher::attach_object(&body.real_object, &self.real_object, distance);
    }

    pub fn detach(&self, group: CollisionGroup) {
        ObjectAttacher::detach_object(
            &self.real_object,
            &RealObjectTemplate::new_group(group, true),
        );
    }

    pub fn position(&self) -> Vector {
        let mut orientation = FloatQuaternion::default();
        let mut point = FloatPoint::default();
        self.real_object
            .get_world_from_object_rotation_at(&mut orientation, &mut point);
        point.into()
    }

    pub fn set_position(&self, value: Vector) {
        let point = FloatPoint::from(value);
        let mut orientation = FloatQuaternion::default();
        let mut old_position = FloatPoint::default();
        self.real_object
            .get_world_from_object_rotation_at(&mut orientation, &mut old_position);
        self.real_object
            .beam_object_to_new_position(&orientation, &point, false);
    }

    pub fn collision_enabled(&self) -> bool {
        self.real_object.flags.get().collision_detection_enabled
    }

    pub fn set_collision_enabled(&self, value: bool) {
        self.real_object.enable_collision_detection(value);
    }

    pub fn get_intruders(&self, intruders: &mut [PhysicsIntruder]) -> i32 {
        let phantom_object = &self.real_object;
        if phantom_object.object_type.get() != ObjectType::Ball {
            return 0;
        }

        let mut center = FloatPoint::default();
        phantom_object.get_geometric_center_world_space(&mut center);
        let intruding_min_distances = &self.controller.intruding_min_distances;
        let mut count = 0;
        let mut enumerator = SerialSetEnumerator::new(&intruding_min_distances.borrow());
        loop {
            let min_distance = enumerator.get_next_element(&intruding_min_distances.borrow());
            let Some(min_distance) = min_distance else {
                break;
            };
            let synapse_index = if Rc::ptr_eq(
                &PhysicsPhantom::get_synapse(&min_distance, 0).linked_object(),
                phantom_object,
            ) {
                1
            } else {
                0
            };
            let synapse = PhysicsPhantom::get_synapse(&min_distance, synapse_index);
            let other_object = synapse.linked_object();
            if other_object.controller_phantom.is_some() {
                continue;
            }

            if count < intruders.len() {
                let mut point = FloatPoint::default();
                PhysicsPhantom::calculate_closest_point_on_synapse(&center, &synapse, &mut point);
                let center_to_point = point - center;

                let intruder = &mut intruders[count];
                *intruder = PhysicsIntruder::default();
                intruder.user = other_object.client_data.get();
                intruder.closest_point = point.into();
                intruder.squared_distance = center_to_point.squared_length();
            }
            count += 1;
        }
        count as i32
    }

    fn get_synapse(min_distance: &Rc<MinDistance>, synapse_index: i32) -> Rc<RealSynapse> {
        min_distance.get_min_distance_synapse(synapse_index)
    }

    fn calculate_closest_point_on_synapse(
        point: &FloatPoint,
        synapse: &Rc<RealSynapse>,
        closest: &mut FloatPoint,
    ) {
        let cache = synapse.linked_object().get_cache_object();

        match synapse.status.get() {
            SynapsePolygonStatus::Point => {
                cache.transform_position_to_world_coords(
                    &synapse.edge().get_start_point(&synapse.ledge()),
                    closest,
                );
            }
            SynapsePolygonStatus::Edge => {
                let edge = synapse.edge();
                let mut edge_start = FloatPoint::default();
                let mut edge_end = FloatPoint::default();
                cache.transform_position_to_world_coords(
                    &edge.get_start_point(&synapse.ledge()),
                    &mut edge_start,
                );
                cache.transform_position_to_world_coords(
                    &edge.opposite().get_start_point(&synapse.ledge()),
                    &mut edge_end,
                );
                ShortestDistanceUtility::find_closest_point_on_edge(
                    point,
                    &edge_start,
                    &edge_end,
                    closest,
                );
            }
            SynapsePolygonStatus::Triangle => {
                let ledge = synapse.ledge();
                let triangle = synapse.edge().triangle();
                let mut first_corner = FloatPoint::default();
                let mut second_corner = FloatPoint::default();
                let mut third_corner = FloatPoint::default();
                cache.transform_position_to_world_coords(
                    &triangle.get_edge(0).get_start_point(&ledge),
                    &mut first_corner,
                );
                cache.transform_position_to_world_coords(
                    &triangle.get_edge(1).get_start_point(&ledge),
                    &mut second_corner,
                );
                cache.transform_position_to_world_coords(
                    &triangle.get_edge(2).get_start_point(&ledge),
                    &mut third_corner,
                );
                ShortestDistanceUtility::find_closest_point_on_triangle(
                    point,
                    &first_corner,
                    &second_corner,
                    &third_corner,
                    closest,
                );
            }
            SynapsePolygonStatus::Ball => {
                let ball = synapse.linked_object();
                closest.set(
                    &ball
                        .physical_core
                        .get()
                        .world_from_core_last_psi
                        .get()
                        .translation,
                );
                let mut direction = *closest - *point;
                direction.normalize();
                let current = *closest;
                closest.add_multiple(&current, &direction, -ball.get_geometric_radius());
            }
            status => {
                Log::error(&format!(
                    "CalculateClosestPointOnSynapse: unknown synapse status ({}).",
                    status as i32
                ));
                closest.set_to_zero();
            }
        }
        cache.remove_reference();
    }
}
