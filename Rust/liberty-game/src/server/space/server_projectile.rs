use crate::server::space::ServerObject;
use crate::server::space::ServerObjectBase;
use std::rc::Rc;

pub struct ServerProjectileBase {
    pub base: ServerObjectBase,
}

impl ServerProjectileBase {
    pub fn new() -> Self {
        Self {
            base: ServerObjectBase::new(),
        }
    }
}

impl Default for ServerProjectileBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait ServerProjectile: ServerObject {
    fn server_projectile_base(&self) -> &ServerProjectileBase;
    fn server_projectile_rc(&self) -> Rc<dyn ServerProjectile>;
}
