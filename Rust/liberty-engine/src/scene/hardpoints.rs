use std::cell::RefCell;
use std::rc::Rc;

use crate::mathematics::mat3_from_rows;
use liberty_files::utf::UtfEntry;
use liberty_platform::Log;

use super::{
    ComponentSlot, EngineArchetype, EngineArchetypeRef, EngineInstanceRef, HardpointConnectResult,
    HardpointInfo, IEngineComponent, JointInfo, JointType, PartName,
};

static HARDPOINTS: ComponentSlot<Rc<RefCell<Vec<Hardpoint>>>> = ComponentSlot::new();

#[derive(Default)]
pub struct Hardpoints;

impl Hardpoints {
    pub fn new() -> Hardpoints {
        Hardpoints
    }

    pub(crate) fn try_get(archetype: &EngineArchetype, name: &PartName) -> Option<HardpointInfo> {
        if let Some(hardpoints) = archetype.try_get(&HARDPOINTS) {
            for hardpoint in hardpoints.borrow().iter() {
                if hardpoint.crc == name.crc {
                    return Some(hardpoint.info);
                }
            }
        }
        None
    }

    pub(crate) fn names_of(archetype: &EngineArchetype) -> Vec<String> {
        let mut names = Vec::new();
        if let Some(hardpoints) = archetype.try_get(&HARDPOINTS) {
            for hardpoint in hardpoints.borrow().iter() {
                names.push(hardpoint.label.clone());
            }
        }
        names
    }

    pub fn connect(
        &self,
        parent: Option<&EngineInstanceRef>,
        parent_hardpoint: &PartName,
        child: Option<&EngineInstanceRef>,
        child_hardpoint: &PartName,
    ) -> HardpointConnectResult {
        let Some(parent_info) = parent
            .filter(|parent| !parent.is_destroyed())
            .and_then(|parent| parent.archetype().try_get_hardpoint(parent_hardpoint))
        else {
            return HardpointConnectResult::ParentHardpointNotFound;
        };
        let Some(child_info) = child
            .filter(|child| !child.is_destroyed())
            .and_then(|child| child.archetype().try_get_hardpoint(child_hardpoint))
        else {
            return HardpointConnectResult::ChildHardpointNotFound;
        };

        let mut result = HardpointConnectResult::JointFailed;

        let mut joint = JointInfo {
            r#type: child_info.r#type,
            ..JointInfo::default()
        };
        match joint.r#type {
            JointType::Fixed => {
                let relative = parent_info.orientation * child_info.orientation.transpose();

                joint.child_point = parent_info.point - relative * child_info.point;
                joint.relative_orientation = relative;
            }
            JointType::Revolute | JointType::Prismatic => {
                joint.parent_point = parent_info.point;
                joint.child_point = child_info.point;
                joint.relative_orientation = parent_info.orientation * child_info.orientation;
                joint.axis = joint.relative_orientation * child_info.axis;
                joint.min0 = child_info.min;
                joint.max0 = child_info.max;
            }
            _ => {}
        }

        if parent.is_some_and(|parent| parent.attach(child, &joint)) {
            result = HardpointConnectResult::Ok;
        }

        result
    }

    fn get_joint_type(name: &str) -> JointType {
        match name {
            "Fixed" => JointType::Fixed,
            "Revolute" => JointType::Revolute,
            "Prismatic" => JointType::Prismatic,
            _ => {
                Log::warning("HardPoint: unknown joint type, returning JT_FIXED");
                JointType::Fixed
            }
        }
    }
}

impl IEngineComponent for Hardpoints {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, root: &UtfEntry) {
        let Some(types) = root.directory("Hardpoints") else {
            return;
        };

        let mut hardpoints: Option<Rc<RefCell<Vec<Hardpoint>>>> = None;
        for r#type in types.children() {
            if !r#type.is_directory() {
                Log::warning(&format!(
                    "Hardpoints.CreateArchetype: '{}' has old hardpoint layout.",
                    r#type.name()
                ));
                continue;
            }

            for point in r#type.children() {
                if !point.is_directory() {
                    continue;
                }

                if hardpoints.is_none() {
                    hardpoints = archetype.try_get(&HARDPOINTS);
                    if hardpoints.is_none() {
                        let created = Rc::new(RefCell::new(Vec::new()));
                        archetype.set(&HARDPOINTS, created.clone());
                        hardpoints = Some(created);
                    }
                }

                let mut hardpoint = Hardpoint::new(&PartName::from_name(&point.name()));

                let info = &mut hardpoint.info;
                info.r#type = Self::get_joint_type(&r#type.name());

                match info.r#type {
                    JointType::Revolute | JointType::Prismatic => {
                        point.read_value("Axis", &mut info.axis);
                        point.read_value("Min", &mut info.min);
                        point.read_value("Max", &mut info.max);
                        point.read_value("Position", &mut info.point);
                        let mut rows = [0.0f32; 9];
                        if point.read_value("Orientation", &mut rows) {
                            info.orientation = mat3_from_rows(&rows);
                        }
                    }
                    JointType::Fixed => {
                        point.read_value("Position", &mut info.point);
                        let mut rows = [0.0f32; 9];
                        if point.read_value("Orientation", &mut rows) {
                            info.orientation = mat3_from_rows(&rows);
                        }
                    }
                    _ => {
                        Log::warning("Hardpoint: unknown hardpoint type, probably random garbage");
                    }
                }

                if let Some(hardpoints) = &hardpoints {
                    hardpoints.borrow_mut().push(hardpoint);
                }
            }
        }
    }

    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        archetype.clear(&HARDPOINTS);
    }
}

struct Hardpoint {
    info: HardpointInfo,
    crc: u32,
    label: String,
}

impl Hardpoint {
    fn new(name: &PartName) -> Hardpoint {
        Hardpoint {
            info: HardpointInfo::default(),
            crc: name.crc,
            label: to_lower(name.safe_name()),
        }
    }
}

fn to_lower(name: &str) -> String {
    name.chars()
        .map(|character| {
            if character.is_ascii_uppercase() {
                (character as u8 + (b'a' - b'A')) as char
            } else {
                character
            }
        })
        .collect()
}
