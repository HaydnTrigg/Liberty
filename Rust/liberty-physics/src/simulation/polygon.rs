use std::rc::Rc;

use crate::simulation::*;
use crate::utility::*;

pub type Polygon = RealObject;

impl RealObject {
    pub fn new_polygon(
        cluster: &Rc<Cluster>,
        surface_manager: Rc<dyn SurfaceManager>,
        real_object_template: &RealObjectTemplate,
        world_from_object_rotation: &FloatQuaternion,
        position: &FloatPoint,
    ) -> Rc<RealObject> {
        let polygon = RealObject::new(
            cluster,
            surface_manager,
            real_object_template,
            world_from_object_rotation,
            position,
        );
        polygon.object_type.set(ObjectType::Polygon);
        polygon.extra_radius.set(real_object_template.extra_radius);
        polygon.initialize_object_core(&cluster.environment.get(), real_object_template);
        polygon
    }
}
