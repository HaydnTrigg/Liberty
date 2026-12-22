use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::ClientLauncher;
use crate::flight::ClientLauncherBase;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use crate::screens::Messaging;
use crate::screens::Player;
use liberty_game::common::Equip;
use liberty_game::common::INotify;
use liberty_game::common::NicknameId;
use liberty_game::common::notifications::CountermeasureAutoFireNotification;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_COUNTER_MEASURE_DROPPER_COUNTERMEASURE_DROPPER_DESTROYED: u32 = NicknameId::create(Some("countermeasure_dropper_destroyed"));
}

pub struct ClientCounterMeasureDropper {
    pub this: Weak<Self>,
    pub base: ClientLauncherBase,
}

impl ClientCounterMeasureDropper {
    pub fn countermeasure_dropper_destroyed() -> u32 {
        CLIENT_COUNTER_MEASURE_DROPPER_COUNTERMEASURE_DROPPER_DESTROYED.with(|id| *id)
    }
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let base = ClientLauncherBase::new(equipment, owner);
        connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ClientEquip for ClientCounterMeasureDropper {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        crate::flight::client_launcher_delete(self)
    }
    fn update(&self, delta_time: f32) -> bool {
        crate::flight::client_launcher_update(self, delta_time)
    }
}

impl ClientLauncher for ClientCounterMeasureDropper {
    fn client_launcher_base(&self) -> &ClientLauncherBase {
        &self.base
    }
    fn client_launcher_rc(&self) -> Rc<dyn ClientLauncher> {
        self.rc()
    }
}

impl INotify for ClientCounterMeasureDropper {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if notification_as::<CountermeasureAutoFireNotification>(notification).is_some() {
            let owner = &self.client_equip_base().owner;
            if owner.owner_player() == Player::client_id() {
                let id = self.required_equipment().get_id();
                owner.fire_weapons(&[id], 1, None, Player::client_id());
            }
        } else if notification_as::<EquipDisconnectingNotification>(notification).is_some()
            && self.owner_is_living_player()
        {
            Messaging::say(Self::countermeasure_dropper_destroyed());
        }

        crate::flight::client_launcher_notify(self, notification);
    }
}
