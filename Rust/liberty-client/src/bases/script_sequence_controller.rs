use crate::bases::RoomObject;
use crate::bases::ScriptSequence;
use crate::bases::ThornComponent;
use crate::common::Sound;
use crate::interface::EventIHandler;
use crate::interface::UserCommand;
use crate::screens::NeuroNetArrivalText;
use liberty_engine::cameras::IRenderCamera;
use liberty_game::LinkedList;
use liberty_thorn::ThornEntityType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SCRIPT_SEQUENCE_CONTROLLER_INSTANCE: Rc<ScriptSequenceController> = ScriptSequenceController::new();
}

#[derive(Default)]
pub struct ScriptSequenceController {
    pub this: Weak<Self>,
    pub sequences: LinkedList<Rc<ScriptSequence>>,
    pub volume: Cell<f32>,
    pub last_volume: Cell<f32>,
    pub target_volume: Cell<f32>,
    pub fade_rate: Cell<f32>,
    pub volume_changed: Cell<bool>,
}

impl ScriptSequenceController {
    pub fn instance() -> Rc<ScriptSequenceController> {
        SCRIPT_SEQUENCE_CONTROLLER_INSTANCE.with(Clone::clone)
    }
    pub const MAX_SEQUENCE_SCRIPTS: i32 = 32;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sequences: Default::default(),
            volume: Cell::new(Default::default()),
            last_volume: Cell::new(Default::default()),
            target_volume: Cell::new(Default::default()),
            fade_rate: Cell::new(Default::default()),
            volume_changed: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_fade(&self, target: f32, rate: f32) {
        self.target_volume.set(target);
        self.fade_rate.set(rate);
    }
    pub fn init(&self) {
        self.add(UserCommand::Cancel);
    }
    pub fn shutdown(&self) {
        self.clear();
        self.remove(UserCommand::Cancel);
    }
    pub fn create(&self, room: &Rc<RoomObject>, referable: bool) -> Rc<ScriptSequence> {
        let sequence = ScriptSequence::new(room.clone(), referable);
        self.sequences.add_last(sequence.clone());
        sequence
    }
    pub fn update(&self, milliseconds: i32) {
        let mut node = self.sequences.first();
        while let Some(current) = node {
            let sequence = current.value();
            if sequence.update(milliseconds) {
                sequence.delete();
                node = current.next();
                self.sequences.remove_node(&current);
            } else {
                node = current.next();
            }
        }

        if !self.update_volume((milliseconds as f64 * 0.001) as f32) {
            return;
        }

        for sequence in self.sequences.values() {
            if !sequence.sequence_volume.get() || sequence.current.get() == -1 {
                continue;
            }

            let Some(script) = sequence.current_script() else {
                continue;
            };
            for entity_index in 0..script.component_count.get() as usize {
                let component = script.components.borrow()[entity_index].clone();
                if let Some(component) = component {
                    component.update_sound();
                }
            }
        }
    }
    pub fn draw(&self, room: &Rc<RoomObject>, camera: &Rc<dyn IRenderCamera>) {
        for sequence in self.sequences.values() {
            if Rc::ptr_eq(&sequence.room, room) && sequence.started.get() {
                sequence
                    .script_at(sequence.current.get())
                    .required_script()
                    .draw(camera);
            }
        }
    }
    pub fn find(
        &self,
        r#type: ThornEntityType,
        label: Option<&str>,
    ) -> Option<Rc<dyn ThornComponent>> {
        for sequence in self.sequences.values() {
            if !sequence.referable || sequence.current.get() == -1 {
                continue;
            }

            let Some(script) = sequence.current_script() else {
                continue;
            };
            if let Some(component) = script.find(r#type, label) {
                return Some(component);
            }
        }
        None
    }
    pub fn all_skippable(&self) -> bool {
        self.sequences
            .values()
            .iter()
            .all(|sequence| !sequence.uses_letterbox.get() || sequence.skippable.get())
    }
    pub fn destroy(&self, sequence: Option<&Rc<ScriptSequence>>) {
        let mut node = self.sequences.first();
        while let Some(current) = node {
            let value = current.value();
            if sequence.is_some_and(|sequence| Rc::ptr_eq(sequence, &value)) {
                value.delete();
                self.sequences.remove_node(&current);
                return;
            }
            node = current.next();
        }
    }
    pub fn clear(&self) {
        while let Some(node) = self.sequences.first() {
            node.value().delete();
            self.sequences.remove_first();
        }
    }
    pub fn default_fade_time() -> f32 {
        Sound::get_ducking_defaults().2
    }
    pub fn set_volume(&self, volume: f32) {
        self.volume.set(volume);
        self.target_volume.set(volume);
        self.fade_rate.set(0.0);
        self.volume_changed.set(true);
    }
    pub fn fade_volume(&self, target: f32, seconds: f32) {
        let seconds = if seconds < 0.0 {
            Sound::get_ducking_defaults().1
        } else {
            seconds
        };
        self.target_volume.set(target);
        if seconds > 0.0 {
            self.fade_rate
                .set((((target - self.volume.get()) as f64).abs() / seconds as f64) as f32);
        } else {
            self.fade_rate.set(1000000.0);
        }
    }
    pub fn update_volume(&self, seconds: f32) -> bool {
        let target = self.target_volume.get();
        if self.volume.get() != target && self.fade_rate.get() != 0.0 {
            if self.volume.get() < target {
                self.volume
                    .set(self.volume.get() + seconds * self.fade_rate.get());
                if self.volume.get() > target {
                    self.volume.set(target);
                }
            } else if self.volume.get() > target {
                self.volume
                    .set(self.volume.get() - seconds * self.fade_rate.get());
                if self.volume.get() < target {
                    self.volume.set(target);
                }
            }
        }

        let changed = self.volume.get() != self.last_volume.get() || self.volume_changed.get();
        self.last_volume.set(self.volume.get());
        self.volume_changed.set(false);
        changed
    }
}

impl EventIHandler for ScriptSequenceController {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if event != UserCommand::Cancel {
            return false;
        }

        let mut skipped = false;
        for sequence in self.sequences.values() {
            if sequence.uses_letterbox.get() {
                if sequence.started.get() && sequence.skippable.get() {
                    sequence.skipping.set(true);
                }
                skipped = true;
            }
        }
        if !skipped {
            return false;
        }

        NeuroNetArrivalText::finish();
        true
    }
}
