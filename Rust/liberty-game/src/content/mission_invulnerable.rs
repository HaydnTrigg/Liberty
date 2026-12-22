use crate::content::NameLimits;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionInvulnerable {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub max_hit_point_loss: f32,
    pub allow_player_damage: bool,
}

impl MissionInvulnerable {
    pub fn new(name: String, value: f32, allow_player_damage: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(
                NameLimits::cut(Some(&name), NameLimits::NICKNAME).unwrap_or_default(),
            ),
            max_hit_point_loss: value,
            allow_player_damage,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> String {
        self.name.borrow().clone()
    }
    pub fn set_name(&self, value: String) {
        *self.name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}
