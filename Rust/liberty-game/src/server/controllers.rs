use crate::GameRandom;
use crate::LinkedListNode;
use crate::common::IdMaker;
use crate::common::LoadingProgress;
use crate::common::NicknameId;
use crate::content::StoryLauncher;
use crate::server::ControllerEntry;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::PriorityName;
use crate::server::ServerModule;
use crate::server::SessionSettings;
use crate::server::messages::HeartbeatMessage;
use crate::server::players::file_name;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static CONTROLLERS_PRIORITY_NAMES: RefCell<Vec<Rc<PriorityName>>> = RefCell::new(initial_priority_names());
}

fn initial_priority_names() -> Vec<Rc<PriorityName>> {
    [
        ("HIGHEST", ControllersPriority::PriorityHighest),
        ("ABOVE_NORMAL", ControllersPriority::PriorityAboveNormal),
        ("NORMAL", ControllersPriority::PriorityNormal),
        ("BELOW_NORMAL", ControllersPriority::PriorityBelowNormal),
        ("LOWEST", ControllersPriority::PriorityLowest),
    ]
    .into_iter()
    .map(|(name, priority)| {
        Rc::new_cyclic(|this| PriorityName {
            this: this.clone(),
            name: Some(name.to_string()),
            priority,
        })
    })
    .collect()
}

pub struct Controllers;

impl Controllers {
    const SECTION: &str = "Initial DLLs";
    const OLD_SECTIONS: [&str; 2] = ["Initial MP DLLs", "Initial SP DLLs"];
    pub fn with_priority_names<R>(f: impl FnOnce(&RefCell<Vec<Rc<PriorityName>>>) -> R) -> R {
        CONTROLLERS_PRIORITY_NAMES.with(f)
    }
    pub fn create(
        dll: &str,
        name: Option<&str>,
        parameters: Option<&Rc<dyn ControllersCreateParameters>>,
        priority: ControllersPriority,
    ) -> u32 {
        let id = IdMaker::get_instance().allocate_object_id().value;
        if NicknameId::is_null(id) {
            return id;
        }

        let entry = ControllerEntry::new();
        *entry.instance.borrow_mut() = None;
        *entry.module.borrow_mut() = None;
        entry.id.set(id);
        entry.time_since_heartbeat.set(0.0);
        entry.heartbeat_interval.set(-1.0);
        entry.load(dll, priority);

        let module = ServerModule::current();
        if module.sending_depth.get() != 0 {
            let controller = ControllerEntry::duplicate(&entry);
            module
                .pending_controllers
                .borrow_mut()
                .push(controller.clone());
            module
                .controller_index
                .borrow_mut()
                .insert(id, controller.clone());
            if !controller.create_instance(id, name, parameters) {
                controller.unload();
                let mut pending = module.pending_controllers.borrow_mut();
                let last = pending.len() - 1;
                pending.remove(last);
                drop(pending);
                module.controller_index.borrow_mut().shift_remove(&id);
                return 0;
            }
        } else {
            let node = Self::add_controller(&entry);
            let value = node.value();
            if !value.create_instance(id, name, parameters) {
                value.unload();
                module.controllers.remove_node(&node);
                module.controller_index.borrow_mut().shift_remove(&id);
                return 0;
            }
        }

        id
    }
    pub fn destroy(controller: u32) {
        let module = ServerModule::current();
        let destroyed = module.destroyed_controllers.borrow().clone();
        for node in &destroyed {
            if node.value().id.get() == controller {
                return;
            }
        }

        let mut node = module.controllers.first();
        while let Some(current) = node {
            if current.value().id.get() == controller {
                module
                    .destroyed_controllers
                    .borrow_mut()
                    .push(current.clone());
            }
            node = current.next();
        }
    }
    pub fn set_heartbeat_interval(controller: u32, interval: f32) {
        let Some(entry) = Self::find_controller(controller) else {
            return;
        };

        entry.heartbeat_interval.set(interval);
        entry
            .time_since_heartbeat
            .set(interval * GameRandom::next_single());
    }
    pub fn send_message(controller: u32, message: &Rc<dyn ControllerMessage>) -> bool {
        LoadingProgress::refresh();

        if NicknameId::is_null(controller) {
            let module = ServerModule::current();
            module.sending_depth.set(module.sending_depth.get() + 1);
            for listener in module.controllers.values() {
                listener.required_instance().handle_message(message);
            }
            Self::end_sending();
            return true;
        }

        let Some(entry) = Self::find_controller(controller) else {
            return false;
        };
        entry.required_instance().handle_message(message);
        true
    }
    pub fn send_to_all(message: &Rc<dyn ControllerMessage>) {
        const ALL: u32 = 0;
        Controllers::send_message(ALL, message);
    }
    pub fn update(delta: f32) {
        let module = ServerModule::current();
        let destroyed = module.destroyed_controllers.borrow().clone();
        for node in &destroyed {
            let value = node.value();
            value.unload();
            module.controllers.remove_node(node);
            module
                .controller_index
                .borrow_mut()
                .shift_remove(&value.id.get());
        }
        module.destroyed_controllers.borrow_mut().clear();

        module.sending_depth.set(module.sending_depth.get() + 1);

        for controller in module.controllers.values() {
            if controller.heartbeat_interval.get() >= 0.0 {
                controller
                    .time_since_heartbeat
                    .set(controller.time_since_heartbeat.get() + delta);
                if controller.time_since_heartbeat.get() >= controller.heartbeat_interval.get() {
                    let beats = ((controller.time_since_heartbeat.get()
                        / controller.heartbeat_interval.get())
                        as f64)
                        .floor();
                    let time = (beats * controller.heartbeat_interval.get() as f64) as f32;
                    let message: Rc<dyn ControllerMessage> =
                        Rc::new_cyclic(|this| HeartbeatMessage {
                            this: this.clone(),
                            base: ControllerMessageBase::new(),
                            seconds: time,
                        });
                    controller.required_instance().handle_message(&message);
                    controller
                        .time_since_heartbeat
                        .set(controller.time_since_heartbeat.get() - time);
                }
            }
        }

        Self::end_sending();
    }
    pub fn is_controller(id: u32) -> bool {
        Self::find_controller(id).is_some()
    }
    pub fn load(ini_file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(ini_file) {
            Log::warning(&format!(
                "{ini_file} could not be read, so no controllers are loaded: there will be no NPCs, docking or missions."
            ));
            return;
        }

        let story = SessionSettings::current().story;
        let mut listed = false;
        let mut loaded = 0;
        while ini.read_header() {
            LoadingProgress::refresh();

            if let Some(old) = Self::OLD_SECTIONS
                .into_iter()
                .find(|old| ini.is_header(old))
            {
                Log::warning(&format!(
                    "{ini_file} has the old [{old}] section, which is no longer read: list its controllers in [{}].",
                    Self::SECTION
                ));
                continue;
            }
            if !ini.is_header(Self::SECTION) {
                continue;
            }
            listed = true;

            while ini.read_value() {
                if ini.is_value("path") {
                    *ServerModule::current().dll_path.borrow_mut() = ini.value();
                } else if ini.is_value("DLL") {
                    let dll = ini.get_string(0);
                    let name = ini.get_string(1);
                    if !story && eq_ignore_case(&name, StoryLauncher::NAME) {
                        continue;
                    }
                    let order = ini.get_string(2);

                    let mut priority = ControllersPriority::PriorityNormal;
                    let names = Self::with_priority_names(|cell| cell.borrow().clone());
                    for entry in &names {
                        if entry
                            .name
                            .as_deref()
                            .is_some_and(|name| eq_ignore_case(name, &order))
                        {
                            priority = entry.priority;
                            break;
                        }
                    }

                    if Controllers::create(&dll, Some(&name), None, priority) != 0 {
                        loaded += 1;
                    }
                }
            }
        }
        if !listed {
            Log::warning(&format!("{ini_file} has no [{}] section.", Self::SECTION));
        }
        if loaded == 0 {
            Log::warning(&format!(
                "No controllers were loaded from {ini_file}: there will be no NPCs, docking or missions."
            ));
        }
    }
    pub fn shutdown() {
        let module = ServerModule::current();
        let mut nodes = module.controllers.nodes();
        nodes.sort_by_key(|node| node.value().id.get());
        for node in &nodes {
            module.controllers.remove_node(node);
            module.controllers.add_last_node(node);
        }
        let mut node = module.controllers.last();
        while let Some(current) = node {
            Controllers::destroy(current.value().id.get());
            node = current.previous();
        }

        Self::update(0.0);
    }
    pub fn is_module(dll: Option<&str>, module: &str) -> bool {
        let file = file_name(dll.unwrap_or(""));
        eq_ignore_case(&file, module) || eq_ignore_case(&file, &(module.to_string() + ".dll"))
    }
    pub fn find_controller(id: u32) -> Option<Rc<ControllerEntry>> {
        ServerModule::current()
            .controller_index
            .borrow()
            .get(&id)
            .cloned()
    }
    pub fn add_controller(entry: &Rc<ControllerEntry>) -> Rc<LinkedListNode<Rc<ControllerEntry>>> {
        let module = ServerModule::current();
        let mut position = module.controllers.first();
        while let Some(current) = position.clone() {
            if (current.value().priority.get() as i32) < (entry.priority.get() as i32) {
                position = current.next();
            } else {
                break;
            }
        }
        let node = match position {
            Some(position) => module
                .controllers
                .add_before(&position, ControllerEntry::duplicate(entry)),
            None => module
                .controllers
                .add_last(ControllerEntry::duplicate(entry)),
        };
        let value = node.value();
        module
            .controller_index
            .borrow_mut()
            .insert(value.id.get(), value);
        node
    }
    pub fn end_sending() {
        let module = ServerModule::current();
        module.sending_depth.set(module.sending_depth.get() - 1);
        if module.sending_depth.get() == 0 {
            let pending = module.pending_controllers.borrow().clone();
            for entry in &pending {
                Self::add_controller(entry);
            }
            module.pending_controllers.borrow_mut().clear();
        }
    }
}

#[derive(Default)]
pub struct ControllersCreateParametersBase;

impl ControllersCreateParametersBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ControllersCreateParameters: Any {
    fn controllers_create_parameters_base(&self) -> &ControllersCreateParametersBase;
    fn controllers_create_parameters_rc(&self) -> Rc<dyn ControllersCreateParameters>;
    fn destruct(&self) {
        controllers_create_parameters_destruct(self)
    }
}

pub fn controllers_create_parameters_destruct<This: ControllersCreateParameters + ?Sized>(
    _this: &This,
) {
}

pub fn controllers_create_parameters_delete<This: ControllersCreateParameters + ?Sized>(
    this: &This,
) {
    this.destruct();
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ControllersPriority {
    #[default]
    PriorityHighest = 0,
    PriorityAboveNormal = 1,
    PriorityNormal = 2,
    PriorityBelowNormal = 3,
    PriorityLowest = 4,
}
