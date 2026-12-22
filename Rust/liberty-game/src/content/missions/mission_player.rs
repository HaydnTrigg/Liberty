use crate::common::ClientId;
use crate::common::FormattedStringIds;
use crate::content::OwnedObjectiveList;
use crate::content::TextObjective;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::ObjectiveList;
use crate::content::players::ContentPlayer;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use crate::server::players::Player;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionPlayer {
    pub this: Weak<Self>,
    pub id: ClientId,
    pub objectives: Rc<OwnedObjectiveList>,
    pub mission: Option<Weak<dyn Mission>>,
    pub record: RefCell<Option<Rc<ContentPlayer>>>,
    pub in_trade_lane: Cell<bool>,
    pub resending: Cell<bool>,
    pub sent_objectives: Rc<OwnedObjectiveList>,
}

impl MissionPlayer {
    pub fn new(id: ClientId, mission: Option<Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id,
            objectives: OwnedObjectiveList::new(),
            mission: mission.as_ref().map(Rc::downgrade),
            record: RefCell::new(ContentPlayer::find(id)),
            in_trade_lane: Cell::new(false),
            resending: Cell::new(false),
            sent_objectives: OwnedObjectiveList::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn mission(&self) -> Option<Rc<dyn Mission>> {
        self.mission.as_ref().and_then(Weak::upgrade)
    }
    pub fn required_record(&self) -> Rc<ContentPlayer> {
        self.record
            .borrow()
            .clone()
            .expect("The mission's player has no record.")
    }
    pub fn destruct(&self) {
        self.sent_objectives.delete_all();
        self.sent_objectives.delete();
        self.objectives.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear_objectives(&self) {
        self.objectives.delete_all();
    }
    pub fn send_temporary_objective(&self) {
        let saved = OwnedObjectiveList::duplicate(&self.objectives);
        let temporary = OwnedObjectiveList::new();
        let mission = self.mission();
        let text = TextObjective::new(mission.as_ref());
        temporary.base.base.borrow_mut().push(text.clone());
        text.set_state(ObjectiveState {
            kind: ObjectiveKind::Hidden,
            queue_reset: true,
            ..Default::default()
        });
        self.objectives.copy_from_owned_objective_list(&temporary);
        self.send_objectives();
        self.objectives.copy_from_owned_objective_list(&saved);
        temporary.delete();
        saved.delete();
    }
    pub fn send_objectives(&self) {
        let Some(mission) = self.mission() else {
            return;
        };
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return;
        }
        let record_mission = self.required_record().mission.get();
        if record_mission != mission.mission_base().id && record_mission != 0 {
            return;
        }
        let mission_base = mission.mission_base();
        mission_base.resend_timer.set(0.0);
        let list = self.objectives.base.base.borrow().clone();
        let mut count = 0u32;
        for objective in &list {
            if !objective.mission_objective_base().hidden.get() && objective.update_text() {
                count += 1;
            }
        }
        if count == 0 {
            Player::set_mission_objectives(
                self.id,
                mission_base.id,
                &[],
                0,
                &mission_base.mission_title,
                mission_base.mission_type.get(),
                &mission_base.mission_offer,
            );
            return;
        }
        let objectives = MissionObjectiveBase::new_mission_objectives(count as i32);
        let mut index = 0;
        for objective in &list {
            let base = objective.mission_objective_base();
            if base.hidden.get() {
                base.index.set(-1);
                continue;
            }
            let shown = base.objective.clone();
            if !self.resending.get() && shown.state.get().queued {
                let mut known = false;
                let sent_objectives = self.sent_objectives.base.base.borrow().clone();
                for sent in &sent_objectives {
                    if sent.is_same_objective(objective) {
                        known = true;
                        break;
                    }
                }
                if !known {
                    shown.state.set(ObjectiveState {
                        queue_again: false,
                        ..shown.state.get()
                    });
                    let clone = objective.clone_objective();
                    self.sent_objectives.base.base.borrow_mut().push(clone);
                } else if shown.state.get().repeat_changes {
                    shown.state.set(ObjectiveState {
                        repeat_changes: false,
                        ..shown.state.get()
                    });
                } else {
                    let state = shown.state.get();
                    shown.state.set(ObjectiveState {
                        logged: false,
                        queued: state.queue_again,
                        queue_again: false,
                        ..state
                    });
                }
            }
            if base.text_id.get() == FormattedStringIds::IDS_SPACE {
                shown.state.set(ObjectiveState {
                    kind: ObjectiveKind::Hidden,
                    queue_reset: shown.state.get().queue_reset,
                    ..Default::default()
                });
            }
            base.index.set(index);
            objectives[index as usize].copy_from(&base.objective);
            index += 1;
        }
        Player::set_mission_objectives(
            self.id,
            mission_base.id,
            &objectives,
            count,
            &mission_base.mission_title,
            mission_base.mission_type.get(),
            &mission_base.mission_offer,
        );
    }
    pub fn set_resending(&self, resending: bool) {
        self.resending.set(resending);
        if !resending {
            self.sent_objectives.delete_all();
        }
    }
    pub fn is_resending(&self) -> bool {
        self.resending.get()
    }
}
