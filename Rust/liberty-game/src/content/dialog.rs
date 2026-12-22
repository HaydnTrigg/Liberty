use crate::common::ClientId;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::ControlledObjectComm;
use crate::content::DialogLine;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::content::systems::SystemInfo;
use crate::server::GameApi;
use crate::server::space::CommSpeaker;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Dialog {
    pub this: Weak<Self>,
    pub mission_id: u32,
    pub lines: RefCell<BTreeMap<String, Vec<Rc<DialogLine>>>>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
}

impl Dialog {
    pub fn new(mission: u32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mission_id: mission,
            lines: RefCell::new(BTreeMap::new()),
            system: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read(&self, ini: &mut IniReader) {
        let mut previous_voice = 0u32;

        while ini.read_value() {
            if ini.is_value("line") {
                let line = DialogLine::new();
                line.set_speaker(ini.get_string(0));
                line.set_listener(ini.get_string(1));
                line.comm.id.set(previous_voice);
                line.comm
                    .voice
                    .set(GameApi::get_nickname_id(Some(&ini.get_string(2))));
                line.first.set(NicknameId::is_null(previous_voice));

                self.lines
                    .borrow_mut()
                    .entry(line.speaker())
                    .or_default()
                    .push(line.clone());

                previous_voice = line.comm.voice.get();
            } else if ini.is_value("system") {
                let mut id = SystemId::none();
                GameApi::get_system_id(&mut id, Some(&ini.get_string(0)));
                *self.system.borrow_mut() = SystemInfo::get(id);
            }
        }
    }
    pub fn start(&self, player: ClientId) {
        let mut allowed = true;

        if let Some(mission_player) = ContentPlayer::find(player) {
            let player_system = mission_player.get_system();
            let system = self.system.borrow().clone();
            if let (Some(player_system), Some(system)) = (player_system, system)
                && player_system.get_id() != system.get_id()
            {
                allowed = false;
            }
        }

        let system = self.system.borrow().clone();
        let Some(system) = system.filter(|_| allowed) else {
            return;
        };

        let mut speaker: Option<Rc<dyn ControlledObject>> = None;
        let mut receiver = ObjectId::none();
        let mut voice = 0u32;

        let lines: Vec<(String, Vec<Rc<DialogLine>>)> = self
            .lines
            .borrow()
            .iter()
            .map(|(name, lines)| (name.clone(), lines.clone()))
            .collect();
        for (name, speaker_lines) in &lines {
            let mut comms = Vec::new();

            for line in speaker_lines {
                let mut listener: Option<Rc<dyn ControlledObject>> = None;
                let mut listener_id = ObjectId::none();
                Self::find_object(
                    &system,
                    &line.listener(),
                    self.mission_id,
                    player,
                    &mut listener,
                    &mut listener_id,
                );

                if listener.is_none() {
                    allowed = false;
                } else {
                    line.comm.receiver.set(listener_id);
                    if line.first.get() {
                        let mut speaker_id = ObjectId::none();
                        if !Self::find_object(
                            &system,
                            &line.speaker(),
                            self.mission_id,
                            player,
                            &mut speaker,
                            &mut speaker_id,
                        ) || speaker.is_none()
                        {
                            allowed = false;
                        }
                        receiver = line.comm.receiver.get();
                        voice = line.comm.voice.get();
                    }
                }

                comms.push(ControlledObjectComm::duplicate(&line.comm));
            }

            let mut owner: Option<Rc<dyn ControlledObject>> = None;
            let mut owner_id = ObjectId::none();
            Self::find_object(
                &system,
                name,
                self.mission_id,
                player,
                &mut owner,
                &mut owner_id,
            );
            if let Some(owner) = owner {
                owner.set_comms(&comms);
            } else {
                allowed = false;
            }
        }
        let _ = allowed;

        if let Some(speaker) = speaker {
            let mut delay = 0.5f32;
            let players: Vec<Rc<ContentPlayer>> = ContentModule::current()
                .players
                .borrow()
                .values()
                .cloned()
                .collect();
            for entry in &players {
                if receiver == entry.get_ship_id() {
                    delay = 1.0;
                    break;
                }
            }

            system.send_comm(
                speaker.get_id(),
                receiver,
                voice,
                CommSpeaker::default(),
                delay,
            );
        }
    }
    pub fn start_by_id(dialog_id: u32, player: ClientId) {
        let found = ContentModule::current()
            .dialogs
            .borrow()
            .get(&dialog_id)
            .cloned();
        if let Some(found) = found {
            found.start(player);
        }
    }
    fn find_object(
        system: &Rc<SystemInfo>,
        name: &str,
        mission: u32,
        player: ClientId,
        object: &mut Option<Rc<dyn ControlledObject>>,
        id: &mut ObjectId,
    ) -> bool {
        *id = system.find_object_id(name, mission);
        if name != PlayerShip::SCRIPT_NICKNAME {
            *object = system.find_object(*id);
            return true;
        }

        let mut found = ContentPlayer::find_by_ship(*id);
        if found.is_none() {
            found = ContentPlayer::find(player);
        }
        let Some(found) = found else {
            return false;
        };

        *object = found
            .ship
            .borrow()
            .clone()
            .map(|ship| ship as Rc<dyn ControlledObject>);
        if let Some(object) = object.as_ref() {
            *id = object.get_id();
        }
        true
    }
}
