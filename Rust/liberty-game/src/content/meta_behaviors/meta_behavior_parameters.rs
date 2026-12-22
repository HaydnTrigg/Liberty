use crate::GameRandom;
use crate::common::BaseId;
use crate::common::GoodId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SystemId;
use crate::content::NpcShip;
use crate::content::bases::BaseInfo;
use crate::content::docking::DockPoints;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorInfoBase;
use crate::content::meta_behaviors::MetaBehaviorRoute;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::server::GameApi;
use crate::server::space::SpaceObjects;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MetaBehaviorParameters {
    pub this: Weak<Self>,
    pub base: MetaBehaviorInfoBase,
    pub route: Rc<MetaBehaviorRoute>,
    pub zone: RefCell<Option<Vec<u32>>>,
    pub good: Cell<GoodId>,
    pub wanted_good: Cell<GoodId>,
    pub home: Cell<ObjectId>,
    pub destination: Cell<ObjectId>,
    pub home_base: RefCell<Option<Rc<BaseInfo>>>,
    pub destination_base: RefCell<Option<Rc<BaseInfo>>>,
}

impl MetaBehaviorParameters {
    pub fn new() -> Rc<Self> {
        Self::new_type_owner(MetaBehaviorType::None, None)
    }
    pub fn new_type_owner(r#type: MetaBehaviorType, owner: Option<&Rc<NpcShip>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MetaBehaviorInfoBase::new(r#type, owner.cloned()),
            route: MetaBehaviorRoute::new(),
            zone: RefCell::new(None),
            good: Cell::new(GoodId::default()),
            wanted_good: Cell::new(GoodId::default()),
            home: Cell::new(ObjectId::default()),
            destination: Cell::new(ObjectId::default()),
            home_base: RefCell::new(None),
            destination_base: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_route(&self, home: ObjectId, destination: ObjectId, reputation: i32) {
        self.home.set(home);
        self.destination.set(destination);
        let home_base = self.find_base(home, reputation);
        *self.home_base.borrow_mut() = home_base;
        let destination_base = self.find_base(destination, reputation);
        *self.destination_base.borrow_mut() = destination_base;
    }
    pub fn get_route(
        &self,
        home: &mut ObjectId,
        destination: &mut ObjectId,
        home_base: &mut Option<Rc<BaseInfo>>,
        destination_base: &mut Option<Rc<BaseInfo>>,
    ) {
        *home = self.home.get();
        *destination = self.destination.get();
        *home_base = self.home_base.borrow().clone();
        *destination_base = self.destination_base.borrow().clone();
    }
    pub fn find_base(&self, object_id: ObjectId, reputation: i32) -> Option<Rc<BaseInfo>> {
        let mut base = BaseId::none();
        let mut object_type = ObjectType::None;

        SpaceObjects::get_type(object_id, &mut object_type);
        if object_type == ObjectType::JumpGate {
            let mut system = SystemId::none();
            let mut gate = ObjectId::none();
            SpaceObjects::get_jump_target(object_id, &mut system, &mut gate);

            const MAX_BASES: u32 = 20;
            let mut ids = [BaseId::default(); MAX_BASES as usize];
            let mut count = 0u32;
            GameApi::get_bases(system, &mut ids, MAX_BASES, &mut count);

            let mut candidates: Vec<BaseId> = ids[..count as usize].to_vec();
            while !candidates.is_empty() && base == BaseId::none() {
                let pick = GameRandom::next(candidates.len() as i32) as usize;
                if DockPoints::base_has_faction(reputation, candidates[pick]) {
                    base = candidates[pick];
                } else {
                    candidates.remove(pick);
                }
            }
        } else {
            SpaceObjects::get_docking_target(object_id, &mut base);
        }

        BaseInfo::find(base)
    }
}

impl MetaBehaviorInfo for MetaBehaviorParameters {
    fn meta_behavior_info_base(&self) -> &MetaBehaviorInfoBase {
        &self.base
    }
    fn meta_behavior_info_rc(&self) -> Rc<dyn MetaBehaviorInfo> {
        self.rc()
    }
}
