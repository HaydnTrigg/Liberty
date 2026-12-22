use std::rc::Rc;

use crate::simulation::*;
use crate::utility::*;

pub type Ball = RealObject;

thread_local! {
    static BALL_SURFACE_MANAGER: Rc<BallSurfaceManager> = BallSurfaceManager::new();
}

impl RealObject {
    pub fn ball_surface_manager() -> Rc<BallSurfaceManager> {
        BALL_SURFACE_MANAGER.with(Rc::clone)
    }

    pub fn new_ball(
        parent_cluster: &Rc<Cluster>,
        radius: f32,
        real_object_template: &RealObjectTemplate,
        rotation: &FloatQuaternion,
        position: &FloatPoint,
    ) -> Rc<RealObject> {
        let surface_manager: Rc<dyn SurfaceManager> = RealObject::ball_surface_manager();
        let ball = RealObject::new(
            parent_cluster,
            surface_manager,
            real_object_template,
            rotation,
            position,
        );
        ball.object_type.set(ObjectType::Ball);
        ball.extra_radius
            .set(radius + real_object_template.extra_radius);
        ball.initialize_object_core(&parent_cluster.environment.get(), real_object_template);
        ball
    }
}
