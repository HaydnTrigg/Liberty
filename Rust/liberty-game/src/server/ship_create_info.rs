use crate::common::ClientId;
use crate::server::EquippedObjectCreateInfo;
use crate::server::EquippedObjectCreateInfoBase;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipCreateInfo {
    pub this: Weak<Self>,
    pub base: EquippedObjectCreateInfoBase,
    pub owner_player: Cell<ClientId>,
    pub rank: Cell<u32>,
    pub velocity: Cell<Vector>,
    pub angular_velocity: Cell<Vector>,
    pub player_vibe: Cell<i32>,
    pub group_id: Cell<u32>,
    pub using_tradelane: Cell<bool>,
}

impl ShipCreateInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquippedObjectCreateInfoBase::new(),
            owner_player: Cell::new(ClientId::default()),
            rank: Cell::new(0),
            velocity: Cell::new(Vector::default()),
            angular_velocity: Cell::new(Vector::default()),
            player_vibe: Cell::new(-1),
            group_id: Cell::new(0),
            using_tradelane: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ShipCreateInfo> {
        let copy = ShipCreateInfo::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ShipCreateInfo>) {
        let base = &self.base;
        let other_base = &other.base;
        base.id.set(other_base.id.get());
        base.archetype_id.set(other_base.archetype_id.get());
        base.base_2.set(other_base.base_2.get());
        base.vibe.set(other_base.vibe.get());
        let costume = other_base.costume.borrow().clone();
        *base.costume.borrow_mut() = costume;
        base.voice_id.set(other_base.voice_id.get());
        base.position.set(other_base.position.get());
        base.orientation.set(other_base.orientation.get());
        base.hit_points.set(other_base.hit_points.get());
        base.shield.set(other_base.shield.get());
        base.loadout.set(other_base.loadout.get());
        base.equipment.copy_from(&other_base.equipment);
        base.collision_groups.borrow_mut().clear();
        let groups = other_base.collision_groups.borrow().clone();
        base.collision_groups.borrow_mut().extend(groups);
        base.flagged.set(other_base.flagged.get());
        self.owner_player.set(other.owner_player.get());
        self.rank.set(other.rank.get());
        self.velocity.set(other.velocity.get());
        self.angular_velocity.set(other.angular_velocity.get());
        self.player_vibe.set(other.player_vibe.get());
        self.group_id.set(other.group_id.get());
        self.using_tradelane.set(other.using_tradelane.get());
    }
}

impl EquippedObjectCreateInfo for ShipCreateInfo {
    fn equipped_object_create_info_base(&self) -> &EquippedObjectCreateInfoBase {
        &self.base
    }
    fn equipped_object_create_info_rc(&self) -> Rc<dyn EquippedObjectCreateInfo> {
        self.rc()
    }
    fn clear(&self) {
        crate::server::equipped_object_create_info_clear(self);
        self.owner_player.set(ClientId::none());
        self.rank.set(0);
        self.player_vibe.set(-1);
        self.group_id.set(0);
        self.using_tradelane.set(false);
    }
}
