use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionNag;
use crate::content::mission_scripts::MissionNagBase;
use crate::content::mission_scripts::message_as;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::messages::LaunchCompleteMessage;
use std::any::TypeId;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionGreetNag {
    pub this: Weak<Self>,
    pub base: MissionNagBase,
}

impl MissionGreetNag {
    pub fn new() -> Rc<Self> {
        let nag = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionNagBase::new(),
        });
        nag.base
            .events
            .borrow_mut()
            .push(TypeId::of::<LaunchCompleteMessage>());
        nag
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl MissionNag for MissionGreetNag {
    fn mission_nag_base(&self) -> &MissionNagBase {
        &self.base
    }
    fn mission_nag_rc(&self) -> Rc<dyn MissionNag> {
        self.rc()
    }
    fn handle_event(&self, message: &Rc<dyn ControllerMessage>) {
        let Some(launch) = message_as::<LaunchCompleteMessage>(message) else {
            return;
        };
        let info = SystemInfo::get(self.base.system.get());
        let player = ContentPlayer::find(self.base.client.get());
        if let (true, Some(info), Some(player)) = (self.base.speaker.get().is_valid(), info, player)
            && player.get_ship_id() == launch.base.ship.get()
            && player.get_ship_id().is_valid()
        {
            let npc = info.find_npc_ship(self.base.speaker.get());
            if let Some(npc) = npc {
                if npc.is_in_combat() {
                    self.say("nag_greet_combat");
                } else {
                    self.say("nag_greet_normal");
                }
            }
        }
    }
}
