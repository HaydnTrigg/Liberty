use crate::common::IdString;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::MissionCreateParametersBase;
use crate::content::NpcCharacter;
use crate::content::NpcCharacterBase;
use crate::content::Story;
use crate::content::content_object_destruct;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersPriority;
use crate::server::messages::ClientMessage;
use crate::server::messages::LoginMessage;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StoryLauncher {
    pub this: Weak<Self>,
    pub base: ContentObjectBase,
    pub id: u32,
}

impl StoryLauncher {
    pub const NAME: &str = "StoryLauncher";
    pub fn new(id: u32) -> Rc<Self> {
        let launcher = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ContentObjectBase::new(),
            id,
        });
        Controllers::set_heartbeat_interval(launcher.id, -1.0);

        let mut ini = IniReader::new();
        ContentData::open_ini(Some("missions\\specific_npc.ini"), &mut ini);
        while ini.read_header() {
            if ini.is_header("NPC") {
                let npc: Rc<dyn NpcCharacter> = NpcCharacterBase::new_rc();
                let mut nickname = IdString::new();
                NpcCharacterBase::read(&mut nickname, &npc, &mut ini);
                ContentModule::current()
                    .npc_characters
                    .borrow_mut()
                    .entry(nickname.id)
                    .or_insert(npc);
            }
        }
        launcher
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ContentObject for StoryLauncher {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        if let Some(login) = (message.clone() as Rc<dyn Any>).downcast_ref::<LoginMessage>() {
            let parameters = MissionCreateParametersBase::new_rc();
            parameters
                .client
                .set(login.client_message_base().client.get());
            *parameters.owner.borrow_mut() = None;

            Controllers::create(
                "Content.dll",
                Some(Story::NAME),
                Some(&(parameters as Rc<dyn ControllersCreateParameters>)),
                ControllersPriority::PriorityNormal,
            );
        }
    }
    fn destruct(&self) {
        ContentModule::current().npc_characters.borrow_mut().clear();
        content_object_destruct(self);
    }
}
