use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::players::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StaticCameraAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub transform: Cell<Transform>,
}

impl StaticCameraAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            transform: Cell::new(Transform::identity()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for StaticCameraAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut transform = self.transform.get();
        transform.translation.x = ini.get_float(0);
        transform.translation.y = ini.get_float(1);
        transform.translation.z = ini.get_float(2);
        let z = ini.get_float(6);
        let y = ini.get_float(5);
        let x = ini.get_float(4);
        let w = ini.get_float(3);
        let mut orientation = Quaternion::new(w, x, y, z);
        orientation.normalize();
        transform.orientation = Matrix3::from_quaternion(orientation);
        self.transform.set(transform);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if Player::set_camera(
            mission.mission_base().owner_client.get(),
            self.transform.get(),
        ) {
            mission.hold_player();
        }
    }
}
