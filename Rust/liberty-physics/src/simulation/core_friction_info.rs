use std::rc::Rc;

use crate::simulation::*;

#[derive(Default)]
pub enum CoreFrictionInfo {
    #[default]
    None,
    FrictionHash(FrictionHash),
    FrictionInfoForCore(Rc<FrictionInfoForCore>),
}

impl CoreFrictionInfo {
    pub fn friction_info_hash(&self) -> Option<&FrictionHash> {
        match self {
            CoreFrictionInfo::FrictionHash(friction_hash) => Some(friction_hash),
            _ => None,
        }
    }

    pub fn friction_info_hash_mut(&mut self) -> Option<&mut FrictionHash> {
        match self {
            CoreFrictionInfo::FrictionHash(friction_hash) => Some(friction_hash),
            _ => None,
        }
    }

    pub fn set_friction_info_hash(&mut self, value: Option<FrictionHash>) {
        *self = match value {
            Some(friction_hash) => CoreFrictionInfo::FrictionHash(friction_hash),
            None => CoreFrictionInfo::None,
        };
    }

    pub fn movable_core_friction_info(&self) -> Option<Rc<FrictionInfoForCore>> {
        match self {
            CoreFrictionInfo::FrictionInfoForCore(friction_info) => Some(friction_info.clone()),
            _ => None,
        }
    }

    pub fn set_movable_core_friction_info(&mut self, value: Option<Rc<FrictionInfoForCore>>) {
        *self = match value {
            Some(friction_info) => CoreFrictionInfo::FrictionInfoForCore(friction_info),
            None => CoreFrictionInfo::None,
        };
    }
}
