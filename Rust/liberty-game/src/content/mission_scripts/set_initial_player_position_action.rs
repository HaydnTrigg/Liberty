use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::players::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetInitialPlayerPositionAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub transform: Cell<Transform>,
}

impl SetInitialPlayerPositionAction {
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

impl TriggerAction for SetInitialPlayerPositionAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut transform = self.transform.get();
        let z = ini.get_float(2);
        let y = ini.get_float(1);
        let x = ini.get_float(0);
        transform.translation = Vector::new(x, y, z);
        let orientation_z = ini.get_float(6);
        let orientation_y = ini.get_float(5);
        let orientation_x = ini.get_float(4);
        let orientation_w = ini.get_float(3);
        transform.orientation = Matrix3::from_quaternion(Quaternion::new(
            orientation_w,
            orientation_x,
            orientation_y,
            orientation_z,
        ));
        self.transform.set(transform);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let transform = self.transform.get();
        if Player::set_initial_position(
            mission.mission_base().owner_client.get(),
            transform.translation,
        ) {
            Player::set_initial_orientation(
                mission.mission_base().owner_client.get(),
                transform.orientation,
            );
        }
    }
}
