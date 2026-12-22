use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientInternalEffect;
use crate::common::SoundSource;
use crate::common::SoundSource3DBase;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use liberty_engine::mathematics::Transform;
use liberty_game::common::Equip;
use liberty_game::common::INotify;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientInternalEffect {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub sound: RefCell<Option<Rc<dyn SoundSource>>>,
}

impl ClientInternalEffect {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let client = connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            sound: RefCell::new(None),
        }));
        let use_sound = client.required_client_archetype().use_sound.get();
        if !use_sound.is_empty()
            && let Some(use_sound) = ArchetypeClientIniSound::find(use_sound)
        {
            let sound: Rc<dyn SoundSource> = SoundSource3DBase::new_rc();
            *client.sound.borrow_mut() = Some(sound.clone());
            sound.set_loop(true);
            sound.attach(owner.get_instance().as_ref(), Transform::identity());
            sound.play_from(Some(&use_sound), 0);
        }
        client
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_client_archetype(&self) -> Rc<ArchetypeClientInternalEffect> {
        client_archetype_of_equipment(&self.required_equipment())
    }
}

impl ClientEquip for ClientInternalEffect {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        let sound = self.sound.borrow().clone();
        if let Some(sound) = sound {
            sound.stop();
            sound.release();
            *self.sound.borrow_mut() = None;
        }
        crate::flight::client_equip_delete(self);
    }
}

impl INotify for ClientInternalEffect {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let sound = self.sound.borrow().clone();
        if notification_as::<EquipDisconnectingNotification>(notification).is_some()
            && let Some(sound) = sound
        {
            sound.stop();
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
