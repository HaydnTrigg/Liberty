use crate::common::NicknameId;
use crate::content::MissionInvulnerable;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static INVULNERABLE_ACTION_PLAYER_ID: Cell<u32> = Cell::new(NicknameId::create(Some(PlayerShip::SCRIPT_NICKNAME)));
}

#[derive(Default)]
pub struct InvulnerableAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub object: RefCell<String>,
    pub invulnerable: Cell<bool>,
    pub allow_player_damage: Cell<bool>,
    pub max_hit_point_loss: Cell<f32>,
}

impl InvulnerableAction {
    fn player_id() -> u32 {
        INVULNERABLE_ACTION_PLAYER_ID.with(Cell::get)
    }
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            invulnerable: Cell::new(false),
            allow_player_damage: Cell::new(false),
            max_hit_point_loss: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for InvulnerableAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        self.invulnerable.set(ini.get_bool(1));
        if !ini.is_empty(2) {
            self.allow_player_damage.set(ini.get_bool(2));
        }
        if !ini.is_empty(3) {
            self.max_hit_point_loss.set(ini.get_float(3));
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = NicknameId::create(Some(&self.object()));
        if id == Self::player_id() {
            if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
                SpaceObjects::set_invincible(
                    mission.required_owner_player().get_ship_id(),
                    self.invulnerable.get(),
                    self.allow_player_damage.get(),
                    self.max_hit_point_loss.get(),
                );
            }
            return;
        }
        let mut node = mission.mission_base().label_objects.first(id);
        if node.is_some() {
            while let Some(current) = node {
                SpaceObjects::set_invincible(
                    current.value(),
                    self.invulnerable.get(),
                    self.allow_player_damage.get(),
                    self.max_hit_point_loss.get(),
                );
                let name = NameLimits::cut(
                    Some(&mission.get_object_name(current.value())),
                    NameLimits::NICKNAME,
                )
                .unwrap_or_default();
                let entry = mission
                    .mission_base()
                    .invulnerables
                    .borrow()
                    .iter()
                    .position(|invulnerable_object| *invulnerable_object.name.borrow() == name);
                if self.invulnerable.get() {
                    if entry.is_none() {
                        let invulnerable = MissionInvulnerable::new(
                            name,
                            self.max_hit_point_loss.get(),
                            self.allow_player_damage.get(),
                        );
                        mission
                            .mission_base()
                            .invulnerables
                            .borrow_mut()
                            .push(invulnerable);
                    }
                } else if let Some(entry) = entry {
                    mission
                        .mission_base()
                        .invulnerables
                        .borrow_mut()
                        .remove(entry);
                }
                node = current.next();
            }
        } else if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && let Some(system) = mission.required_owner_player().get_system()
        {
            let object_id = system.find_object_id(&self.object(), mission.mission_base().id);
            if object_id.is_valid() {
                SpaceObjects::set_invincible(
                    object_id,
                    self.invulnerable.get(),
                    self.allow_player_damage.get(),
                    self.max_hit_point_loss.get(),
                );
            }
        }
    }
}
