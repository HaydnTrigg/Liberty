use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeScanner;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::GameObject;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::ScanList;
use crate::common::ScanListIFilter;
use crate::common::Solar;
use crate::common::SpaceObject;
use crate::common::UpdateLevel;
use crate::common::equip_activate;
use crate::common::equip_destroy;
use crate::common::equip_update;
use crate::common::equipment_archetype_as;
use crate::common::internal_equip_destruct;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SCANNER_EQUIP_TYPES_TO_SCAN: Cell<ObjectTypeSet> = Cell::new(ObjectTypeSet::ships().union(ObjectTypeSet::solars()).union(ObjectTypeSet::create(&[ObjectType::Guided, ObjectType::Mine, ObjectType::Loot, ObjectType::Asteroid])));
    static SCANNER_EQUIP_STATIC_SOLAR_SCANNED_TYPES: Cell<ObjectTypeSet> = Cell::new(ObjectTypeSet::ships().union(ObjectTypeSet::create(&[ObjectType::Waypoint, ObjectType::Guided, ObjectType::Bullet, ObjectType::Mine, ObjectType::Countermeasure, ObjectType::Loot, ObjectType::DynamicAsteroid, ObjectType::Debris])));
}

pub struct ScannerEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
    pub scan_list: Rc<ScanList>,
    pub scanned_cargo: RefCell<Vec<Rc<EquipmentItem>>>,
    pub scanned_types: Cell<ObjectTypeSet>,
}

impl ScannerEquip {
    pub fn types_to_scan() -> ObjectTypeSet {
        SCANNER_EQUIP_TYPES_TO_SCAN.with(Cell::get)
    }
    pub fn set_types_to_scan(value: ObjectTypeSet) {
        SCANNER_EQUIP_TYPES_TO_SCAN.with(|cell| cell.set(value));
    }
    pub fn static_solar_scanned_types() -> ObjectTypeSet {
        SCANNER_EQUIP_STATIC_SOLAR_SCANNED_TYPES.with(Cell::get)
    }
    pub fn set_static_solar_scanned_types(value: ObjectTypeSet) {
        SCANNER_EQUIP_STATIC_SOLAR_SCANNED_TYPES.with(|cell| cell.set(value));
    }
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeScanner>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: InternalEquipBase::new(EquipType::Scanner, owner, id, &equipment, temporary),
            scan_list: ScanList::new(),
            scanned_cargo: RefCell::new(Vec::new()),
            scanned_types: Cell::new(ObjectTypeSet::default()),
        });
        equip_activate(&*value, true);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn scanner_archetype(&self) -> Rc<ArchetypeScanner> {
        equipment_archetype_as::<ArchetypeScanner>(&self.equip_base().archetype)
    }
    pub fn cast(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<ScannerEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::Scanner) {
            return Some(
                equip
                    .downcast::<ScannerEquip>()
                    .expect("The equipment is not a scanner."),
            );
        }
        None
    }
    pub fn scan_for_types(&self, types: ObjectTypeSet) {
        let mut types = types;
        let owner = self.get_owner();
        if self.is_functioning()
            && owner
                .simple_object_base()
                .object_database
                .borrow()
                .is_some()
        {
            let object: Rc<dyn GameObject> = owner.clone();
            if let Some(solar) = object.downcast::<Solar>()
                && !solar.dynamic.get()
            {
                types = types.intersect(Self::static_solar_scanned_types());
            }
            types = types.except(self.scanned_types.get());
            let filter: Rc<dyn ScanListIFilter> = self.rc();
            self.scan_list.add_in_range(
                owner.get_position(),
                self.get_radar_range(),
                &owner.required_object_database(),
                types,
                &filter,
            );
            self.scanned_types
                .set(self.scanned_types.get().union(types));
        }
    }
    pub fn clear_cache(&self) {
        self.scan_list.reset();
        self.scanned_types.set(ObjectTypeSet::default());
    }
    pub fn get_radar_range(&self) -> f32 {
        (1.0 - self.get_owner().get_scanner_interference()) * self.scanner_archetype().range.get()
    }
    pub fn get_cargo_scan_range(&self) -> f32 {
        (1.0 - self.get_owner().get_scanner_interference())
            * self.scanner_archetype().cargo_scan_range.get()
    }
    pub fn scan_cargo(&self, target: Option<&Rc<dyn EquippedObject>>) -> ScannerEquipScanResult {
        self.scanned_cargo.borrow_mut().clear();
        let Some(target) = target else {
            return ScannerEquipScanResult::NoTarget;
        };
        let owner = self.get_owner();
        let target_interference = target.get_scanner_interference();
        let own_interference = owner.get_scanner_interference();
        let interference = if target_interference > own_interference {
            target_interference
        } else {
            own_interference
        };
        let range = (1.0 - interference) * self.scanner_archetype().cargo_scan_range.get();
        if (target.get_position() - owner.get_position()).magnitude_squared() > range * range {
            return ScannerEquipScanResult::OutOfRange;
        }
        let usage = self.scanner_archetype().power_usage.get();
        let power = owner.equipped_object_base().power.get();
        if usage > power {
            return ScannerEquipScanResult::NoPower;
        }
        owner.equipped_object_base().power.set(power - usage);
        let equipment = target.equipped_object_base().equip_manager.clone();
        for equip in equipment.equipment(EquipType::All, false) {
            let item = EquipmentItem::new();
            if equip.get_equipment_item(&item) {
                self.scanned_cargo.borrow_mut().push(item);
            }
        }
        ScannerEquipScanResult::Ok
    }
}

impl Equip for ScannerEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn destruct(&self) {
        equip_destroy(self);
        self.scan_list.delete();
        internal_equip_destruct(self);
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        self.clear_cache();
        if self.is_functioning() && level == UpdateLevel::Full {
            self.scan_for_types(Self::types_to_scan());
        }
        equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::internal_equip_get_equipment_item(self, item)
    }
}

impl InternalEquip for ScannerEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}

impl ScanListIFilter for ScannerEquip {
    fn accepts(&self, candidate: &Rc<dyn SpaceObject>) -> bool {
        let owner = self.get_owner();
        if candidate.get_id() == owner.simple_object_base().id.get() {
            return false;
        }
        if !candidate.is_targetable() {
            return false;
        }
        let interference = candidate.get_scanner_interference();
        if owner.get_scanner_interference() < interference {
            let range = (1.0 - interference) * self.scanner_archetype().range.get();
            if (candidate.get_position() - owner.get_position()).magnitude_squared() > range * range
            {
                return false;
            }
        }
        true
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ScannerEquipScanResult {
    #[default]
    OutOfRange = 0,
    NoPower = 1,
    Ok = 2,
    NoTarget = 3,
}
