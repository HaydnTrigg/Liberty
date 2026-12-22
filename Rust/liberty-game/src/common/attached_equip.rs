use crate::common::ArchetypeAttachedEquipment;
use crate::common::ArchetypeEquipment;
use crate::common::DamageEntrySubObjectFate;
use crate::common::Equip;
use crate::common::EquipType;
use crate::common::EquipmentAttachment;
use crate::common::EquippedObject;
use crate::common::ExplosiveImpulses;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::GameObject;
use crate::common::Hierarchy;
use crate::common::NonPhysicalAttachment;
use crate::common::PhysicalAttachment;
use crate::common::UpdateLevel;
use crate::common::attached_equipment_archetype_of;
use crate::common::equip_set_hit_points;
use crate::common::external_equip_connect;
use crate::common::external_equip_destruct;
use crate::common::external_equip_disconnect;
use crate::common::external_equip_is_connected;
use crate::common::external_equip_update;
use crate::common::notifications::EquipDebrisNotification;
use crate::common::notifications::EquipDetachedNotification;
use crate::common::notifications::Notification;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::JointInfo;
use liberty_engine::scene::JointType;
use liberty_engine::scene::PartName;
use liberty_platform::DacomCrc;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct AttachedEquipBase {
    pub base: ExternalEquipBase,
    pub attachment: RefCell<Option<Rc<dyn EquipmentAttachment>>>,
    pub debris_object: RefCell<Option<Rc<dyn GameObject>>>,
    pub hit_points: Cell<f32>,
    pub fate: Cell<DamageEntrySubObjectFate>,
    pub sphere_cached: Cell<bool>,
    pub sphere_radius: Cell<f32>,
    pub sphere_center: Cell<Vector>,
}

impl AttachedEquipBase {
    pub fn new(
        r#type: EquipType,
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Self {
        let base = ExternalEquipBase::new(r#type, owner, id, archetype, temporary);
        base.base.archetype.load();
        let hit_points = base.base.archetype.archetype_root_base().hit_points.get();
        Self {
            base,
            attachment: RefCell::new(None),
            debris_object: RefCell::new(None),
            hit_points: Cell::new(hit_points),
            fate: Cell::new(DamageEntrySubObjectFate::Destroyed),
            sphere_cached: Cell::new(false),
            sphere_radius: Cell::new(0.0),
            sphere_center: Cell::new(Vector::default()),
        }
    }
    pub fn cast_equip(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<dyn AttachedEquip>> {
        if let Some(equip) =
            equip.filter(|equip| (equip.get_type() & EquipType::Attached).bits() != 0)
        {
            return Some(
                equip
                    .as_attached_equip()
                    .expect("The equipment is not attached equipment."),
            );
        }
        None
    }
    pub fn connect_hardpoints(
        parent: Option<&Rc<EngineInstance>>,
        parent_hardpoint: Option<&str>,
        child: Option<&Rc<EngineInstance>>,
        child_hardpoint: Option<&str>,
    ) -> Option<JointInfo> {
        let mut joint: Option<JointInfo> = None;
        let parent_info = parent.and_then(|parent| {
            parent
                .archetype()
                .try_get_hardpoint(&PartName::from_optional_name(parent_hardpoint))
        });
        if let Some(mut parent_info) = parent_info {
            let child_info = child.and_then(|child| {
                child
                    .archetype()
                    .try_get_hardpoint(&PartName::from_optional_name(child_hardpoint))
            });
            if let Some(mut child_info) = child_info {
                if child_info.r#type == JointType::Revolute
                    && parent_info.r#type == JointType::Revolute
                {
                    let mut revolute_joint = JointInfo {
                        r#type: JointType::Revolute,
                        ..Default::default()
                    };
                    revolute_joint.parent_point = parent_info.point;
                    revolute_joint.child_point = child_info.point;
                    revolute_joint.relative_orientation =
                        parent_info.orientation * child_info.orientation;
                    revolute_joint.axis = revolute_joint.relative_orientation * child_info.axis;
                    let mut parent_range = parent_info.max - parent_info.min;
                    if parent_range >= 2.0 * MathConstants::PI {
                        parent_info.min = -MathConstants::PI;
                        parent_info.max = MathConstants::PI;
                    } else {
                        while parent_range < 0.0 {
                            parent_range =
                                (parent_range as f64 + 2.0 * MathConstants::PI as f64) as f32;
                        }
                    }
                    let mut child_range = child_info.max - child_info.min;
                    if child_range >= 2.0 * MathConstants::PI {
                        child_info.min = -MathConstants::PI;
                        child_info.max = MathConstants::PI;
                    } else {
                        while child_range < 0.0 {
                            child_range =
                                (child_range as f64 + 2.0 * MathConstants::PI as f64) as f32;
                        }
                    }
                    if parent_range < child_range {
                        revolute_joint.min0 = parent_info.min;
                        revolute_joint.max0 = parent_info.max;
                    } else {
                        revolute_joint.min0 = child_info.min;
                        revolute_joint.max0 = child_info.max;
                    }
                    if let Some(parent) = parent {
                        parent.attach(child, &revolute_joint);
                    }
                } else {
                    EngineHost::engine().hardpoints().connect(
                        parent,
                        &PartName::from_optional_name(parent_hardpoint),
                        child,
                        &PartName::from_optional_name(child_hardpoint),
                    );
                }
                joint = child.and_then(|child| child.joint_info());
            }
        }
        joint
    }
    pub fn report_connect_failure(equipment: &Rc<dyn AttachedEquip>) {
        Log::error(&format!(
            "AttachedEquip: Failed to connect {} on {} to {} (Ignorable)",
            equipment
                .attached_equipment_archetype()
                .archetype_attached_equipment_base()
                .child_hardpoint
                .borrow()
                .value,
            equipment
                .get_archetype()
                .archetype_root_base()
                .archetype_file
                .borrow()
                .get_string(),
            equipment.get_parent_hardpoint_name().value
        ));
    }
    pub fn report_physics_failure(equipment: &Rc<dyn AttachedEquip>) {
        Log::error(&format!(
            "AttachedEquip: Failed to create physics for [{}]: {} (Ignorable)",
            equipment
                .get_archetype()
                .archetype_root_base()
                .nickname
                .get()
                .get_string(),
            equipment
                .get_archetype()
                .archetype_root_base()
                .archetype_file
                .borrow()
                .get_string()
        ));
    }
}

pub trait AttachedEquip: ExternalEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase;
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip>;
    fn required_attachment(&self) -> Rc<dyn EquipmentAttachment> {
        self.attached_equip_base()
            .attachment
            .borrow()
            .clone()
            .expect("The equipment is not connected.")
    }
    fn attached_equipment_archetype(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        attached_equipment_archetype_of(&self.equip_base().archetype)
            .expect("The equipment archetype is not attached equipment.")
    }
    fn set_fate(&self, fate: DamageEntrySubObjectFate) {
        attached_equip_set_fate(self, fate)
    }
    fn get_radius(&self, radius: &mut f32) {
        attached_equip_get_radius(self, radius)
    }
    fn is_instance_on_equipment(&self, instance: Option<&Rc<EngineInstance>>) -> bool {
        attached_equip_is_instance_on_equipment(self, instance)
    }
    fn get_root_instance(&self) -> Option<Rc<EngineInstance>> {
        attached_equip_get_root_instance(self)
    }
    fn get_physics_owner(&self) -> Option<Rc<dyn GameObject>> {
        if self.is_connected() {
            return self.required_attachment().get_physics_owner();
        }
        None
    }
    fn retrieve_debris_object(&self) -> Option<Rc<dyn GameObject>> {
        self.attached_equip_base().debris_object.borrow_mut().take()
    }
    fn compute_bounding_sphere(&self, radius: &mut f32, center: &mut Vector) {
        attached_equip_compute_bounding_sphere(self, radius, center)
    }
}

pub fn attached_equip_destruct<This: AttachedEquip + ?Sized>(this: &This) {
    let base = this.attached_equip_base();
    let debris = base.debris_object.borrow().clone();
    if let Some(debris) = debris {
        Log::warning("Deleting equipment with un-retrieved debris object!");
        debris.release();
        *base.debris_object.borrow_mut() = None;
    }
    let attachment = base.attachment.borrow().clone();
    if let Some(attachment) = attachment {
        attachment.delete();
    }
    this.equip_base().archetype.release();
    external_equip_destruct(this);
}

pub fn attached_equip_update<This: AttachedEquip + ?Sized>(
    this: &This,
    delta: f32,
    level: UpdateLevel,
) -> bool {
    if this.is_destroyed() && this.attached_equip_base().debris_object.borrow().is_some() {
        return true;
    }
    external_equip_update(this, delta, level)
}

pub fn attached_equip_get_hit_points<This: AttachedEquip + ?Sized>(this: &This) -> f32 {
    this.attached_equip_base().hit_points.get()
}

pub fn attached_equip_set_hit_points<This: AttachedEquip + ?Sized>(this: &This, hit_points: f32) {
    this.attached_equip_base().hit_points.set(hit_points);
    equip_set_hit_points(this, hit_points);
}

pub fn attached_equip_set_fate<This: AttachedEquip + ?Sized>(
    this: &This,
    fate: DamageEntrySubObjectFate,
) {
    this.attached_equip_base().fate.set(fate);
}

pub fn attached_equip_is_connected<This: AttachedEquip + ?Sized>(this: &This) -> bool {
    let attachment = this.attached_equip_base().attachment.borrow().clone();
    if external_equip_is_connected(this)
        && let Some(attachment) = attachment
    {
        return attachment.get_root_instance().is_some();
    }
    false
}

pub fn attached_equip_connect<This: AttachedEquip + ?Sized>(this: &This, hardpoint: &str) -> bool {
    let mut result = external_equip_connect(this, hardpoint);
    if result {
        let crc = DacomCrc::compute_str(hardpoint);
        let connector = this.external_equip_base().parent_connector.borrow().clone();
        let parent = Hierarchy::require_object(connector.as_ref());
        let part = parent.game_object_base().surface_extents.borrow().clone();
        let attachment: Rc<dyn EquipmentAttachment> =
            if part.is_some_and(|part| part.hardpoints.borrow().contains(&crc)) {
                NonPhysicalAttachment::new()
            } else {
                PhysicalAttachment::new()
            };
        *this.attached_equip_base().attachment.borrow_mut() = Some(attachment.clone());
        result = attachment.connect(&this.attached_equip_rc());
    }
    result
}

pub fn attached_equip_disconnect<This: AttachedEquip + ?Sized>(this: &This) {
    if this.is_connected() {
        let fate = this.attached_equip_base().fate.get();
        if fate == DamageEntrySubObjectFate::Debris {
            let mut parent_impulse = Vector::default();
            let mut child_impulse = Vector::default();
            let mut point = Vector::default();
            ExplosiveImpulses::compute(
                this.get_root_instance().as_ref(),
                &mut parent_impulse,
                &mut child_impulse,
                &mut point,
            );
            parent_impulse *= this
                .attached_equipment_archetype()
                .archetype_attached_equipment_base()
                .parent_impulse
                .get();
            child_impulse *= this
                .attached_equipment_archetype()
                .archetype_attached_equipment_base()
                .child_impulse
                .get();
            let debris = this
                .required_attachment()
                .disconnect(&this.attached_equip_rc(), true);
            *this.attached_equip_base().debris_object.borrow_mut() = debris.clone();
            if let Some(debris) = debris {
                debris.add_impulse_point(child_impulse, point);
                let notification: Rc<dyn Notification> =
                    EquipDebrisNotification::new(&this.attached_equip_rc());
                this.get_owner().notify(&notification);
            }
            this.get_owner().add_impulse_point(parent_impulse, point);
        } else if fate != DamageEntrySubObjectFate::Destroyed {
            let notification: Rc<dyn Notification> =
                EquipDetachedNotification::new(&this.attached_equip_rc());
            this.get_owner().notify(&notification);
            this.required_attachment()
                .disconnect(&this.attached_equip_rc(), false);
            if fate != DamageEntrySubObjectFate::Disappear && fate != DamageEntrySubObjectFate::Loot
            {
                Log::warning("Disconnecting equipment with an unknown fate, using Disappear");
            }
        }
        this.required_attachment().delete();
        *this.attached_equip_base().attachment.borrow_mut() = None;
    }
    external_equip_disconnect(this);
}

pub fn attached_equip_get_velocity<This: AttachedEquip + ?Sized>(
    this: &This,
    velocity: &mut Vector,
) -> bool {
    *velocity = Vector::new(0.0, 0.0, 0.0);
    if this.is_connected()
        && let Some(object) = this.required_attachment().get_physics_owner()
    {
        *velocity = object.get_velocity();
        return true;
    }
    false
}

pub fn attached_equip_get_center_of_mass<This: AttachedEquip + ?Sized>(
    this: &This,
    center: &mut Vector,
) -> bool {
    *center = Vector::new(0.0, 0.0, 0.0);
    if !this.is_connected() {
        return false;
    }
    cache_sphere(this);
    *center = this
        .required_attachment()
        .get_root_instance()
        .map_or(Transform::identity(), |root| root.transform())
        * this.attached_equip_base().sphere_center.get();
    true
}

pub fn attached_equip_get_radius<This: AttachedEquip + ?Sized>(this: &This, radius: &mut f32) {
    if !this.is_connected() {
        return;
    }
    cache_sphere(this);
    *radius = this.attached_equip_base().sphere_radius.get();
}

pub fn attached_equip_is_instance_on_equipment<This: AttachedEquip + ?Sized>(
    this: &This,
    instance: Option<&Rc<EngineInstance>>,
) -> bool {
    let Some(instance) = instance else {
        return false;
    };
    let root = this.get_root_instance();
    root.as_ref().is_some_and(|root| Rc::ptr_eq(instance, root))
        || Hierarchy::is_descendant(root.as_ref(), Some(instance))
}

pub fn attached_equip_get_root_instance<This: AttachedEquip + ?Sized>(
    this: &This,
) -> Option<Rc<EngineInstance>> {
    if this.is_connected() {
        return this.required_attachment().get_root_instance();
    }
    None
}

pub fn attached_equip_compute_bounding_sphere<This: AttachedEquip + ?Sized>(
    this: &This,
    radius: &mut f32,
    center: &mut Vector,
) {
    let Some(root) = this.get_root_instance() else {
        *radius = -1.0;
        *center = Vector::default();
        return;
    };
    let (root_radius, root_center) = root.get_bounding_sphere(true);
    *radius = root_radius;
    *center = root_center;
}

fn cache_sphere<This: AttachedEquip + ?Sized>(this: &This) {
    let base = this.attached_equip_base();
    if !base.sphere_cached.get() {
        base.sphere_cached.set(true);
        let mut radius = base.sphere_radius.get();
        let mut center = base.sphere_center.get();
        this.compute_bounding_sphere(&mut radius, &mut center);
        base.sphere_radius.set(radius);
        base.sphere_center.set(center);
    }
}
