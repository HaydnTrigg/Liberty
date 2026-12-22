use crate::common::ClientId;
use crate::common::Costume;
use crate::common::ObjectId;
use crate::content::ContentModule;
use crate::content::comms::GcsCopyableLine;
use crate::content::comms::GcsCopyableLineBase;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::players::ContentPlayer;
use crate::content::space::VoiceLines;
use crate::content::systems::SystemInfo;
use crate::server::GameApi;
use crate::server::bases::Gameflow;
use crate::server::messages::CommCompleteMessage;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsPlayerLineBase {
    pub this: Weak<Self>,
    pub base: GcsCopyableLineBase,
    pub clients: RefCell<Vec<ClientId>>,
}

impl GcsPlayerLineBase {
    pub fn new(system: Option<&Rc<SystemInfo>>) -> Self {
        Self {
            this: Weak::new(),
            base: GcsCopyableLineBase::new(system, ObjectId::none(), ObjectId::none()),
            clients: RefCell::new(Vec::new()),
        }
    }
    pub fn new_rc(system: Option<&Rc<SystemInfo>>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(system);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait GcsPlayerLine: GcsCopyableLine {
    fn gcs_player_line_base(&self) -> &GcsPlayerLineBase;
    fn gcs_player_line_rc(&self) -> Rc<dyn GcsPlayerLine>;
    fn clone(&self) -> Rc<dyn GcsPlayerLine> {
        let system = self.gcs_line_base().system.borrow().clone();
        let copy = GcsPlayerLineBase::new_rc(system.as_ref());
        copy.copy_from(&self.gcs_player_line_rc());
        copy
    }
    fn copy_from(&self, other: &Rc<dyn GcsPlayerLine>) {
        let base = self.gcs_line_base();
        let source = other.gcs_line_base();
        base.sender.set(source.sender.get());
        base.receiver.set(source.receiver.get());
        base.voice.set(source.voice.get());
        base.costume_id.set(source.costume_id.get());
        base.lines.borrow_mut().clear();
        let lines = source.lines.borrow().clone();
        base.lines.borrow_mut().extend(lines);
        let system = source.system.borrow().clone();
        base.system.replace(system);
        base.text_id.set(source.text_id.get());
        base.sender_name_id.set(source.sender_name_id.get());
        let clients = &self.gcs_player_line_base().clients;
        clients.borrow_mut().clear();
        let other_clients = other.gcs_player_line_base().clients.borrow().clone();
        clients.borrow_mut().extend(other_clients);
    }
}

pub fn gcs_player_line_can_send<This: GcsPlayerLine + ?Sized>(this: &This) -> bool {
    let base = this.gcs_line_base();
    let clients = this.gcs_player_line_base().clients.borrow().clone();
    for client in clients {
        let player = ContentPlayer::find(client);
        if let Some(player) = player
            && player.has_ship()
        {
            if base.sender.get() != ObjectId::none()
                && !SpaceObjects::exists_and_alive(base.sender.get())
            {
                return false;
            }
            return !base.lines.borrow().is_empty();
        }
    }
    false
}

pub fn gcs_player_line_send<This: GcsPlayerLine + ?Sized>(this: &This) {
    let base = this.gcs_line_base();
    let ids = base.lines.borrow().clone();

    let mut appearance = None;
    if base.costume_id.get() != 0 {
        let mut buffer = Costume::new();
        Gameflow::get_costume_by_id(base.costume_id.get(), &mut buffer);
        appearance = Some(buffer);
    }

    let mut player = None;
    let clients = this.gcs_player_line_base().clients.borrow().clone();
    for client in clients {
        player = ContentPlayer::find(client);
        let Some(found) = player.clone() else {
            continue;
        };

        if found.has_ship() {
            base.system.replace(found.get_system());
            VoiceLines::send_npc_comm(
                base.sender.get(),
                found.get_ship_id(),
                &ids,
                CommSpeaker {
                    voice: base.voice.get(),
                    costume: appearance.clone(),
                    name: base.sender_name_id.get(),
                },
                base.text_id.get(),
                0.0,
                false,
            );
        } else {
            player = None;
        }
    }

    if !GameApi::single_player()
        && let Some(player) = player
    {
        let time = this.get_length() + GcsLineParts::RECORD_EXTRA_TIME;
        let line = *base.lines.borrow().last().expect("Index was out of range. Must be non-negative and less than the size of the collection.");
        let ship = player.get_ship_id();
        let id = this.required_system().get_id();
        ContentModule::current()
            .gcs_manager
            .add_record(id, base.sender.get(), ship, line, time);
    }
}

pub fn gcs_player_line_is_done<This: GcsPlayerLine + ?Sized>(
    this: &This,
    done: &Rc<CommCompleteMessage>,
) -> bool {
    let base = this.gcs_line_base();
    let clients = this.gcs_player_line_base().clients.borrow().clone();
    for client in clients {
        let player = ContentPlayer::find_by_ship(done.receiver.get());
        if let Some(player) = player
            && player.client == client && base.sender.get() == done.sender.get() && *base.lines.borrow().last().expect("Index was out of range. Must be non-negative and less than the size of the collection.") == done.line.get() {
                return true;
            }
    }
    false
}

pub fn gcs_player_line_clone_line<This: GcsPlayerLine + ?Sized>(
    this: &This,
) -> Rc<dyn GcsCopyableLine> {
    GcsPlayerLine::clone(this).gcs_copyable_line_rc()
}

impl GcsLine for GcsPlayerLineBase {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
    fn can_send(&self) -> bool {
        gcs_player_line_can_send(self)
    }
    fn send(&self) {
        gcs_player_line_send(self)
    }
    fn is_done(&self, done: &Rc<CommCompleteMessage>) -> bool {
        gcs_player_line_is_done(self, done)
    }
}

impl GcsCopyableLine for GcsPlayerLineBase {
    fn gcs_copyable_line_base(&self) -> &GcsCopyableLineBase {
        &self.base
    }
    fn gcs_copyable_line_rc(&self) -> Rc<dyn GcsCopyableLine> {
        self.rc()
    }
    fn clone_line(&self) -> Rc<dyn GcsCopyableLine> {
        gcs_player_line_clone_line(self)
    }
}

impl GcsPlayerLine for GcsPlayerLineBase {
    fn gcs_player_line_base(&self) -> &GcsPlayerLineBase {
        self
    }
    fn gcs_player_line_rc(&self) -> Rc<dyn GcsPlayerLine> {
        self.rc()
    }
}
