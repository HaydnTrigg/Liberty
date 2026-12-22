use crate::server::space::ServerProjectile;
use crate::server::space::ServerProjectileBase;
use std::rc::Rc;

pub struct ServerMunitionBase {
    pub base: ServerProjectileBase,
}

impl ServerMunitionBase {
    pub fn new() -> Self {
        Self {
            base: ServerProjectileBase::new(),
        }
    }
}

impl Default for ServerMunitionBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait ServerMunition: ServerProjectile {
    fn server_munition_base(&self) -> &ServerMunitionBase;
    fn server_munition_rc(&self) -> Rc<dyn ServerMunition>;
}
