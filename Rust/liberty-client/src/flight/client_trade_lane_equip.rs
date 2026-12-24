use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::ArchetypeClientTradeLane;
use crate::common::EffectArchetype;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::TradeLane;
use crate::flight::connect_client_equipment;
use glam::Affine3;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_game::common::AnimationDatabase;
use liberty_game::common::AnimationDatabaseManualChannel;
use liberty_game::common::AnimationDatabaseManualChannelBase;
use liberty_game::common::Equip;
use liberty_game::common::Hierarchy;
use liberty_game::common::INotify;
use liberty_game::common::notifications::Notification;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientTradeLaneEquip {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub left: Rc<ClientTradeLaneEquipRingAnimation>,
    pub right: Rc<ClientTradeLaneEquipRingAnimation>,
    pub angle: Cell<f32>,
    pub speed: Cell<f32>,
    pub disable_count: Cell<i32>,
}

impl ClientTradeLaneEquip {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let client = connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            left: ClientTradeLaneEquipRingAnimation::new(),
            right: ClientTradeLaneEquipRingAnimation::new(),
            angle: Cell::new(0.0),
            speed: Cell::new(0.0),
            disable_count: Cell::new(0),
        }));
        client.speed.set(client.lane_archetype().spin_max.get());
        client.find_rings();
        client.create_effects();
        client.lane_archetype().load_effects();
        client
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn lane_archetype(&self) -> Rc<ArchetypeClientTradeLane> {
        TradeLane::get_lane_archetype_equipment(Some(&self.required_equipment()))
    }
    pub fn find_rings(&self) {
        let root = self
            .required_equipment()
            .get_owner()
            .engine_object_base()
            .instance
            .borrow()
            .clone();
        let Some(root) = root else {
            return;
        };
        for child in root.descendants() {
            let (ring, other) = match child.part_name().name.as_deref().unwrap_or("") {
                "TLR_Right" => (&self.right, &self.left),
                "TLR_Left" => (&self.left, &self.right),
                _ => continue,
            };

            *ring.instance.borrow_mut() = Some(child);
            *ring.ring.borrow_mut() = self.this.clone();
            if other.instance.borrow().is_some() {
                break;
            }
        }
    }
    pub fn create_effects(&self) {
        let object = self.base.owner.space_object_rc();
        let instance = self.base.owner.get_instance();
        let archetype = self.lane_archetype();

        let mut part = None;
        let mut hardpoint = HardpointInfo::default();
        let mut create = |effect: &Rc<EffectArchetype>, name: Option<&str>| {
            if Hierarchy::find_hardpoint_in_parent_space(
                instance.as_ref(),
                name,
                &mut part,
                &mut hardpoint,
            ) {
                let transform =
                    Affine3::from_mat3_translation(hardpoint.orientation, hardpoint.point);
                CreateEffectFactory::basic().create_archetype_owner_engine_instance(
                    Some(effect),
                    Some(&object),
                    instance.as_ref(),
                    transform,
                    None,
                );
            }
        };
        if let Some(effect) = EffectArchetype::find(archetype.ring_tube.get().id) {
            create(&effect, Some(TradeLane::RIGHT_LANE_HARDPOINT));
            create(&effect, Some(TradeLane::LEFT_LANE_HARDPOINT));
        }

        if let Some(effect) = EffectArchetype::find(archetype.ring_shield.get().id) {
            create(&effect, Some("HpShield01"));
        }
    }
}

impl ClientEquip for ClientTradeLaneEquip {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        self.lane_archetype().unload_effects();
        crate::flight::client_equip_delete(self);
    }
    fn update(&self, delta_time: f32) -> bool {
        if !ClientConfig::is_option_on(ConfigOption::TradeLanes) {
            return true;
        }

        let archetype = self.lane_archetype();
        let mut speed = self.speed.get();
        if self.disable_count.get() == 0 {
            speed += delta_time * archetype.spin_acceleration.get();
            if speed > archetype.spin_max.get() {
                speed = archetype.spin_max.get();
            }
        } else {
            speed -= delta_time * archetype.spin_acceleration.get();
            if speed < 0.0 {
                speed = 0.0;
            }
        }
        self.speed.set(speed);

        let mut angle = self.angle.get() + delta_time * speed;
        while angle > 360.0 {
            angle -= 360.0;
        }
        self.angle.set(angle);

        if self.left.instance.borrow().is_some() {
            AnimationDatabase::add(self.left.clone());
        }
        if self.right.instance.borrow().is_some() {
            AnimationDatabase::add(self.right.clone());
        }
        true
    }
}

impl INotify for ClientTradeLaneEquip {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        crate::flight::client_equip_notify(self, notification)
    }
}

#[derive(Default)]
pub struct ClientTradeLaneEquipRingAnimation {
    pub this: Weak<Self>,
    pub base: AnimationDatabaseManualChannelBase,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub ring: RefCell<Weak<ClientTradeLaneEquip>>,
}

impl ClientTradeLaneEquipRingAnimation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: AnimationDatabaseManualChannelBase::new(),
            instance: RefCell::new(Default::default()),
            ring: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl AnimationDatabaseManualChannel for ClientTradeLaneEquipRingAnimation {
    fn animation_database_manual_channel_base(&self) -> &AnimationDatabaseManualChannelBase {
        &self.base
    }
    fn animation_database_manual_channel_rc(&self) -> Rc<dyn AnimationDatabaseManualChannel> {
        self.rc()
    }
    fn update(&self, _delta: f32) {
        let ring = self.ring.borrow().upgrade();
        let instance = self.instance.borrow().clone();
        if let Some(ring) = ring
            && let Some(instance) = instance
        {
            instance.set_joint_state(&[ring.angle.get() * MathConstants::DEGREES_TO_RADIANS]);
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
}
