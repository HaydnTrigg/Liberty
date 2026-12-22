use crate::common::ArchetypeEquipment;
use crate::common::CacheString;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::Hierarchy;
use crate::common::StringCache;
use crate::common::UpdateLevel;
use crate::common::equip_destroy;
use crate::common::equip_destruct;
use crate::common::equip_get_equipment_item;
use crate::common::equip_is_destroyed;
use crate::common::equip_update;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_engine::scene::PartName;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ExternalEquipBase {
    pub base: EquipBase,
    pub parent_hardpoint_name: RefCell<CacheString>,
    pub parent_connector: RefCell<Option<Rc<EngineInstance>>>,
}

impl ExternalEquipBase {
    pub fn new(
        r#type: EquipType,
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Self {
        Self {
            base: EquipBase::new(r#type, owner.clone(), id, archetype.clone(), temporary),
            parent_hardpoint_name: RefCell::new(CacheString::new()),
            parent_connector: RefCell::new(None),
        }
    }
    pub fn cast(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<dyn ExternalEquip>> {
        if let Some(equip) =
            equip.filter(|equip| (equip.get_type() & EquipType::External).bits() != 0)
        {
            return Some(
                equip
                    .as_external_equip()
                    .expect("The equipment is not external equipment."),
            );
        }
        None
    }
    pub fn is_under_collision_group(
        equipment: &Rc<dyn ExternalEquip>,
        owner: &Rc<dyn EquippedObject>,
        connector: Option<&Rc<EngineInstance>>,
        group: u16,
    ) -> bool {
        if !equipment.is_connected() {
            return false;
        }
        let instance = owner.sub_object_id_to_instance(group);
        instance.is_some() && Hierarchy::is_descendant(instance.as_ref(), connector)
    }
}

pub trait ExternalEquip: Equip {
    fn external_equip_base(&self) -> &ExternalEquipBase;
    fn external_equip_rc(&self) -> Rc<dyn ExternalEquip>;
    fn get_parent_hardpoint_name(&self) -> CacheString {
        external_equip_get_parent_hardpoint_name(self)
    }
    fn is_connected(&self) -> bool {
        external_equip_is_connected(self)
    }
    fn connect(&self, hardpoint: &str) -> bool {
        external_equip_connect(self, hardpoint)
    }
    fn disconnect(&self) {
        external_equip_disconnect(self)
    }
    fn get_parent_connector(&self, find: bool) -> Option<Rc<EngineInstance>> {
        external_equip_get_parent_connector(self, find)
    }
    fn get_hardpoint_info(&self, hardpoint_info: &mut HardpointInfo) -> bool {
        external_equip_get_hardpoint_info(self, hardpoint_info)
    }
    fn get_velocity(&self, velocity: &mut Vector) -> bool {
        external_equip_get_velocity(self, velocity)
    }
    fn get_center_of_mass(&self, center: &mut Vector) -> bool {
        external_equip_get_center_of_mass(self, center)
    }
}

pub fn external_equip_get_parent_hardpoint_name<This: ExternalEquip + ?Sized>(
    this: &This,
) -> CacheString {
    this.external_equip_base()
        .parent_hardpoint_name
        .borrow()
        .clone()
}

pub fn external_equip_destruct<This: ExternalEquip + ?Sized>(this: &This) {
    equip_destruct(this)
}

pub fn external_equip_update<This: ExternalEquip + ?Sized>(
    this: &This,
    delta: f32,
    level: UpdateLevel,
) -> bool {
    equip_update(this, delta, level)
}

pub fn external_equip_get_equipment_item<This: ExternalEquip + ?Sized>(
    this: &This,
    item: &Rc<EquipmentItem>,
) -> bool {
    let result = equip_get_equipment_item(this, item);
    let name = this
        .external_equip_base()
        .parent_hardpoint_name
        .borrow()
        .clone();
    item.set_hardpoint(&name);
    result
}

pub fn external_equip_is_destroyed<This: ExternalEquip + ?Sized>(this: &This) -> bool {
    if this.is_connected() {
        return equip_is_destroyed(this);
    }
    true
}

pub fn external_equip_is_connected<This: ExternalEquip + ?Sized>(this: &This) -> bool {
    this.get_parent_connector(false).is_some()
}

pub fn external_equip_connect<This: ExternalEquip + ?Sized>(this: &This, hardpoint: &str) -> bool {
    this.external_equip_base()
        .parent_hardpoint_name
        .borrow_mut()
        .set_value(StringCache::allocate(Some(hardpoint), false));
    let connector = this.get_parent_connector(true);
    *this.external_equip_base().parent_connector.borrow_mut() = connector.clone();
    if connector.is_none() {
        this.disconnect();
        return false;
    }
    true
}

pub fn external_equip_disconnect<This: ExternalEquip + ?Sized>(this: &This) {
    *this.external_equip_base().parent_connector.borrow_mut() = None;
}

pub fn external_equip_destroy<This: ExternalEquip + ?Sized>(this: &This) {
    equip_destroy(this);
    this.disconnect();
}

pub fn external_equip_get_connection_position_orientation<This: ExternalEquip + ?Sized>(
    this: &This,
    position: &mut Vector,
    orientation: &mut Matrix3,
) {
    if !this.is_connected() {
        return;
    }
    let mut hardpoint_info = HardpointInfo::default();
    if !this.get_hardpoint_info(&mut hardpoint_info) {
        return;
    }
    let connector = this.external_equip_base().parent_connector.borrow().clone();
    let parent = connector.map_or(Transform::identity(), |connector| connector.transform());
    *position = parent * hardpoint_info.point;
    *orientation = parent.orientation * hardpoint_info.orientation;
}

pub fn external_equip_get_parent_connector<This: ExternalEquip + ?Sized>(
    this: &This,
    find: bool,
) -> Option<Rc<EngineInstance>> {
    if find {
        let mut connector: Option<Rc<EngineInstance>> = None;
        let owner = this.get_owner();
        let instance = owner.engine_object_base().instance.borrow().clone();
        let name = this
            .external_equip_base()
            .parent_hardpoint_name
            .borrow()
            .get_string();
        if !Hierarchy::find_hardpoint(instance.as_ref(), Some(&name), &mut connector) {
            Log::warning(&format!(
                "ExternalEquip: Object ({}) missing hardpoint ({}) for item ({})",
                owner
                    .equipped_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string(),
                name,
                this.equip_base()
                    .archetype
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string()
            ));
        }
        return connector;
    }
    this.external_equip_base().parent_connector.borrow().clone()
}

pub fn external_equip_get_hardpoint_info<This: ExternalEquip + ?Sized>(
    this: &This,
    hardpoint_info: &mut HardpointInfo,
) -> bool {
    let Some(parent) = this.get_parent_connector(false) else {
        return false;
    };
    let name = this
        .external_equip_base()
        .parent_hardpoint_name
        .borrow()
        .value
        .clone();
    let retrieved = parent
        .archetype()
        .try_get_hardpoint(&PartName::from_name(&name));
    let result = retrieved.is_some();
    if let Some(retrieved) = retrieved {
        *hardpoint_info = retrieved;
    }
    result
}

pub fn external_equip_get_velocity<This: ExternalEquip + ?Sized>(
    this: &This,
    velocity: &mut Vector,
) -> bool {
    *velocity = Vector::default();
    if this.is_connected() {
        *velocity = this.get_owner().get_velocity();
    }
    false
}

pub fn external_equip_get_center_of_mass<This: ExternalEquip + ?Sized>(
    this: &This,
    center: &mut Vector,
) -> bool {
    *center = Vector::default();
    if this.is_connected() {
        *center = this
            .get_parent_connector(false)
            .map_or(Vector::default(), |connector| connector.position());
    }
    false
}
