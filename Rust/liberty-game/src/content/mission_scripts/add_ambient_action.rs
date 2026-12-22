use crate::common::AmbientScriptDescription;
use crate::content::MissionAmbientScene;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::GameApi;
use crate::server::bases::Gameflow;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct AddAmbientAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub scene: Rc<MissionAmbientScene>,
}

impl AddAmbientAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            scene: MissionAmbientScene::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for AddAmbientAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.scene.set_script(
            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::FILE_NAME).unwrap_or_default(),
        );
        let mut base = self.scene.base_2.get();
        GameApi::get_base_id(&mut base, Some(&ini.get_string(2)));
        self.scene.base_2.set(base);
        self.scene.room.set(Gameflow::find_location(
            self.scene.base_2.get(),
            Some(&ini.get_string(1)),
        ));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let description = AmbientScriptDescription::new();
        description.room.set(self.scene.room.get());
        *description.name.borrow_mut() = Some(self.scene.script());
        description
            .client
            .set(mission.mission_base().owner_client.get());
        self.scene
            .ambient_script
            .set(Gameflow::ambient_script_create(&description));
        let scene = MissionAmbientScene::duplicate(&self.scene);
        mission
            .mission_base_base()
            .ambient_scenes
            .borrow_mut()
            .push(scene);
    }
}
