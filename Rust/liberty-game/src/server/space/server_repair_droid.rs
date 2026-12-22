use crate::common::AttachedEquipBase;
use crate::common::CollisionGroupTraverser;
use crate::common::DamageCause;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::Equip;
use crate::common::EquipType;
use crate::common::INotify;
use crate::common::RepairDroidEquip;
use crate::common::SubObjectIds;
use crate::common::notifications::Notification;
use crate::server::space::ServerEquipment;
use crate::server::space::ServerEquipmentBase;
use crate::server::space::ServerEquippedObject;
use crate::server::space::connect_server_equipment;
use crate::server::space::equipment_list;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerRepairDroid {
    pub this: Weak<Self>,
    pub base: ServerEquipmentBase,
    pub time_since_repair: Cell<f32>,
    pub repair_target: Cell<u16>,
}

impl ServerRepairDroid {
    pub const REPAIR_INTERVAL: f32 = 2.0;
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ServerEquippedObject>) -> Rc<Self> {
        let droid = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerEquipmentBase::new(equipment.clone(), owner.clone()),
            time_since_repair: Cell::new(0.0),
            repair_target: Cell::new(SubObjectIds::NONE),
        });
        connect_server_equipment(droid.clone());
        droid
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_target(&self) -> u16 {
        let mut lowest = 1.0;
        let mut part = SubObjectIds::NONE;
        let equipped_object = self.required_equipment().get_owner();

        for equipment in equipment_list(
            &equipped_object.equipped_object_base().equip_manager,
            EquipType::All,
            false,
        ) {
            if AttachedEquipBase::cast_equip(Some(&equipment)).is_some()
                && equipment.get_type() != EquipType::Shield
            {
                let health = equipment.get_relative_health();
                if health < lowest {
                    lowest = health;
                    part = equipment.get_id();
                }
            }
        }

        let groups = CollisionGroupTraverser::new();
        let manager = equipped_object
            .equipped_object_base()
            .collision_group_manager
            .clone();
        let mut group = manager.traverse(&groups);
        while let Some(current) = group {
            let health = current.get_relative_health();
            if health < lowest {
                lowest = health;
                part = current.get_id();
            }
            group = manager.traverse(&groups);
        }

        part
    }
}

impl ServerEquipment for ServerRepairDroid {
    fn server_equipment_base(&self) -> &ServerEquipmentBase {
        &self.base
    }
    fn server_equipment_rc(&self) -> Rc<dyn ServerEquipment> {
        self.rc()
    }
    fn update(&self, delta: f32) {
        let equipment = self.base.equipment.borrow().clone();
        let Some(equipment) = equipment else {
            return;
        };
        let droid = (equipment as Rc<dyn Any>)
            .downcast::<RepairDroidEquip>()
            .expect("Unable to cast the equipment to a repair droid.");

        if !droid.is_active() {
            return;
        }

        if self.repair_target.get() == SubObjectIds::NONE {
            self.repair_target.set(self.find_target());
        }
        if self.repair_target.get() == SubObjectIds::NONE {
            return;
        }

        self.time_since_repair
            .set(self.time_since_repair.get() + delta);
        if self.time_since_repair.get() <= ServerRepairDroid::REPAIR_INTERVAL {
            return;
        }

        let equipped_object = self.required_equipment().get_owner();
        let mut relative_health = 0.0;
        let mut hit_points = 0.0;
        let repair_target = self.repair_target.get();
        if !equipped_object.get_sub_object_relative_health(repair_target, &mut relative_health)
            || relative_health >= 1.0
            || !equipped_object.get_sub_object_hit_points(repair_target, &mut hit_points)
        {
            self.repair_target.set(SubObjectIds::NONE);
            self.time_since_repair.set(0.0);
            return;
        }

        let owner = self.base.owner.clone();
        let damage = DamageList::new();
        damage.cause.set(DamageCause::Repair);
        damage.inflictor_id.set(owner.get_id());
        damage
            .inflictor_owner_player
            .set(owner.common_simple_object().get_owner_player());

        let repair =
            droid.repair_droid_archetype().repair_rate.get() * self.time_since_repair.get();
        let left = droid.get_hit_points() - repair;
        damage.add_damage_entry(
            droid.get_id(),
            if left < 0.0 { 0.0 } else { left },
            DamageEntrySubObjectFate::Alive,
        );

        let mut max_hit_points = 0.0;
        if relative_health > 0.0 {
            max_hit_points = hit_points / relative_health;
        } else {
            equipped_object.get_sub_object_max_hit_points(repair_target, &mut max_hit_points);
        }
        damage.add_damage_entry(
            repair_target,
            if max_hit_points < repair + hit_points {
                max_hit_points
            } else {
                repair + hit_points
            },
            DamageEntrySubObjectFate::Alive,
        );

        owner.apply_damage_list(&damage);
        self.time_since_repair.set(0.0);
    }
}

impl INotify for ServerRepairDroid {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        crate::server::space::server_equipment_notify(self, notification)
    }
}
