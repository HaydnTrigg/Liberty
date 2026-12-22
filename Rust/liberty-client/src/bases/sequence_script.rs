use crate::bases::RoomObject;
use crate::bases::ScriptSequence;
use crate::bases::ThornScript;
use liberty_game::common::Csys;
use liberty_game::common::SequenceScriptType;
use liberty_game::common::ThornScripts;
use liberty_thorn::ThornPlayer;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SequenceScript {
    pub this: Weak<Self>,
    pub script: RefCell<Option<Rc<ThornScript>>>,
    pub engine: RefCell<Option<Rc<ThornPlayer>>>,
    pub name: RefCell<Option<String>>,
    pub scene_frame: Rc<Csys>,
    pub r#type: Cell<SequenceScriptType>,
}

impl SequenceScript {
    pub fn new() -> Rc<Self> {
        let scene_frame = Csys::new();
        scene_frame.set_identity();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            script: RefCell::new(None),
            engine: RefCell::new(None),
            name: RefCell::new(None),
            scene_frame,
            r#type: Cell::new(SequenceScriptType::Next),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn stop(&self) {
        let script = self.script.borrow().clone();
        if let Some(script) = script {
            script.stop();
        }
    }
    pub fn required_script(&self) -> Rc<ThornScript> {
        self.script
            .borrow()
            .clone()
            .expect("The script is not loaded.")
    }
    pub fn required_engine(&self) -> Rc<ThornPlayer> {
        self.engine
            .borrow()
            .clone()
            .expect("The script file was not loaded.")
    }
    pub fn delete(&self) {
        let script = self.script.borrow().clone();
        if let Some(script) = &script {
            script.stop();
        }
        *self.name.borrow_mut() = None;
        *self.engine.borrow_mut() = None;
        if let Some(script) = script {
            script.delete();
        }
    }
    pub fn load(&self, room: &Rc<RoomObject>, sequence: &Rc<ScriptSequence>) {
        let old = self.script.borrow().clone();
        if let Some(old) = old {
            *self.engine.borrow_mut() = None;
            old.delete();
            *self.script.borrow_mut() = None;
            let name = self.name.borrow().clone();
            let engine = ThornScripts::load(name.as_deref());
            *self.engine.borrow_mut() = engine;
        }
        let script = ThornScript::new(room.clone(), sequence.clone());
        script.scene_frame.copy_from(&self.scene_frame);
        *self.script.borrow_mut() = Some(script);
    }
}
