use liberty_game::common::StringId;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WeaponEntry {
    pub this: Weak<Self>,
    pub sub_object: u16,
    pub ammo: i32,
    pub ids_name: StringId,
    pub active: bool,
    pub hardpoint: String,
    pub group: i32,
}

impl WeaponEntry {
    pub fn new(
        sub_object: u16,
        ammo: i32,
        ids_name: StringId,
        active: bool,
        hardpoint: Option<&str>,
        group: i32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sub_object,
            ammo,
            ids_name,
            active,
            hardpoint: hardpoint.unwrap_or_default().to_string(),
            group,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
