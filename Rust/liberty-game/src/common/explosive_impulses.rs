use crate::common::Hierarchy;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::JointType;
use std::rc::Rc;

pub struct ExplosiveImpulses;

impl ExplosiveImpulses {
    pub fn compute(
        instance: Option<&Rc<EngineInstance>>,
        away: &mut Vector,
        axis: &mut Vector,
        point: &mut Vector,
    ) {
        let joint = Hierarchy::require_joint(instance);
        let Some(parent) = instance.and_then(|instance| instance.parent()) else {
            panic!("The engine instance has no joint.");
        };
        let instance = instance.unwrap();
        if joint.r#type > JointType::Fixed && joint.r#type <= JointType::Spherical {
            *point = instance.orientation() * joint.child_point;
            *point = instance.position() + *point;
            *axis = parent.orientation() * joint.parent_point;
            let mut length = axis.magnitude();
            if length != 0.0 {
                *axis *= 1.0 / length;
            }
            *away = *point - instance.position();
            length = away.magnitude();
            if length != 0.0 {
                *away *= 1.0 / length;
            }
        } else {
            *point = instance.position();
            *axis = parent.orientation() * joint.child_point;
            let length = axis.magnitude();
            if length != 0.0 {
                *axis *= 1.0 / length;
            }
            *away = -*axis;
        }
    }
}
