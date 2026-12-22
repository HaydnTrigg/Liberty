use crate::common::GameObject;
use crate::common::GameObjectSlotTrait;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineArchetype;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_engine::scene::JointInfo;
use liberty_engine::scene::PartName;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;

pub struct Hierarchy;

impl Hierarchy {
    pub fn get_depth(
        ancestor: Option<&Rc<EngineInstance>>,
        instance: Option<&Rc<EngineInstance>>,
    ) -> i32 {
        let mut depth = 0;
        let mut instance = instance.cloned();
        while let Some(current) = instance {
            if ancestor.is_some_and(|ancestor| Rc::ptr_eq(ancestor, &current)) {
                return depth;
            }
            depth += 1;
            instance = current.parent();
        }
        -1
    }
    pub fn get_root(object: &Rc<dyn GameObject>) -> Option<Rc<dyn GameObject>> {
        let instance = object.engine_object_base().instance.borrow().clone();
        match instance {
            None => Some(object.clone()),
            Some(instance) => instance.root().owner(),
        }
    }
    pub fn require_object(instance: Option<&Rc<EngineInstance>>) -> Rc<dyn GameObject> {
        instance
            .and_then(|instance| instance.owner())
            .unwrap_or_else(|| panic!("The engine instance has no game object."))
    }
    pub fn require_joint(instance: Option<&Rc<EngineInstance>>) -> JointInfo {
        instance
            .and_then(|instance| instance.joint_info())
            .unwrap_or_else(|| panic!("The engine instance has no joint."))
    }
    pub fn is_descendant(
        ancestor: Option<&Rc<EngineInstance>>,
        instance: Option<&Rc<EngineInstance>>,
    ) -> bool {
        Hierarchy::get_depth(ancestor, instance) != -1
    }
    pub fn find_child(
        parent: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
    ) -> Option<Rc<EngineInstance>> {
        let parent = parent?;
        for child in parent.children() {
            let part_name = child.part_name().name.unwrap_or_default();
            if name.is_some_and(|name| eq_ignore_case(&part_name, name)) {
                return Some(child);
            }
            let found = Self::find_child(Some(&child), name);
            if found.is_some() {
                return found;
            }
        }
        None
    }
    pub fn find_hardpoint(
        instance: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
        found: &mut Option<Rc<EngineInstance>>,
    ) -> bool {
        let mut hardpoint = HardpointInfo::default();
        Self::find_hardpoint_below(instance, name, found, &mut hardpoint)
    }
    pub fn find_hardpoint_in_parent_space(
        instance: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
        found: &mut Option<Rc<EngineInstance>>,
        hardpoint: &mut HardpointInfo,
    ) -> bool {
        if !Self::find_hardpoint_below(instance, name, found, hardpoint) {
            return false;
        }
        let same = match (instance, found.as_ref()) {
            (Some(instance), Some(found)) => Rc::ptr_eq(instance, found),
            (None, None) => true,
            _ => false,
        };
        if !same {
            Self::hardpoint_to_world(found.as_ref(), hardpoint);
            Self::hardpoint_to_object(instance, hardpoint);
        }
        true
    }
    pub fn find_hardpoint_in_object_space(
        instance: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
        found: &mut Option<Rc<EngineInstance>>,
        hardpoint: &mut HardpointInfo,
    ) -> bool {
        Self::find_hardpoint_below(instance, name, found, hardpoint)
    }
    pub fn hardpoint_to_world(
        instance: Option<&Rc<EngineInstance>>,
        hardpoint: &mut HardpointInfo,
    ) {
        let world = instance.map_or(Transform::identity(), |instance| instance.transform())
            * Transform::new(hardpoint.orientation, hardpoint.point);
        hardpoint.point = world.translation;
        hardpoint.orientation = world.orientation;
    }
    pub fn hardpoint_to_object(
        instance: Option<&Rc<EngineInstance>>,
        hardpoint: &mut HardpointInfo,
    ) {
        let local = instance
            .map_or(Transform::identity(), |instance| instance.transform())
            .inverse()
            * Transform::new(hardpoint.orientation, hardpoint.point);
        hardpoint.point = local.translation;
        hardpoint.orientation = local.orientation;
    }
    pub fn archetype_hardpoint_position_orientation(
        archetype: Option<&Rc<EngineArchetype>>,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> bool {
        if let Some(archetype) = archetype.filter(|archetype| archetype.is_compound()) {
            let parts = archetype.parts().clone();
            for part in parts.iter() {
                if Self::archetype_hardpoint_position_orientation(
                    Some(part.archetype()),
                    name,
                    position,
                    orientation,
                ) {
                    return true;
                }
            }
            return false;
        }

        let hardpoint = match archetype
            .and_then(|archetype| archetype.try_get_hardpoint(&PartName::from_optional_name(name)))
        {
            Some(hardpoint) => hardpoint,
            None => return false,
        };
        *position = hardpoint.point;
        *orientation = hardpoint.orientation;
        true
    }
    pub fn archetype_hardpoint_position(
        archetype: Option<&Rc<EngineArchetype>>,
        name: Option<&str>,
        position: &mut Vector,
    ) -> bool {
        let mut orientation = Matrix3::default();
        Hierarchy::archetype_hardpoint_position_orientation(
            archetype,
            name,
            position,
            &mut orientation,
        )
    }
    pub fn hardpoint_position_orientation(
        instance: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> bool {
        let mut found: Option<Rc<EngineInstance>> = None;
        let mut hardpoint = HardpointInfo::default();
        if !Self::find_hardpoint_below(instance, name, &mut found, &mut hardpoint) {
            return false;
        }
        let Some(found) = found else {
            return false;
        };

        let found_position = found.position();
        let found_orientation = found.orientation();
        *position = found_orientation * hardpoint.point + found_position;
        *orientation = found_orientation * hardpoint.orientation;
        true
    }
    pub fn hardpoint_position(
        instance: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
        position: &mut Vector,
    ) -> bool {
        let mut orientation = Matrix3::default();
        Hierarchy::hardpoint_position_orientation(instance, name, position, &mut orientation)
    }
    pub fn find_hardpoint_below(
        instance: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
        found: &mut Option<Rc<EngineInstance>>,
        hardpoint: &mut HardpointInfo,
    ) -> bool {
        let Some(instance) = instance else {
            return false;
        };
        if let Some(retrieved) = instance
            .archetype()
            .try_get_hardpoint(&PartName::from_optional_name(name))
        {
            *hardpoint = retrieved;
            *found = Some(instance.clone());
            return true;
        }

        for child in instance.children() {
            if Self::find_hardpoint_below(Some(&child), name, found, hardpoint) {
                return true;
            }
        }
        false
    }
}
