use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::ai::FleeDestinationType;
use crate::content::CountedReference;
use crate::content::IReferenceCounted;
use crate::content::NpcShip;
use crate::content::bases::BaseInfo;
use crate::content::meta_behaviors::DockGuideBehavior;
use crate::content::meta_behaviors::DockGuideDefinition;
use crate::content::meta_behaviors::GotoGuideBehaviorBase;
use crate::content::meta_behaviors::GotoGuideDefinitionBase;
use crate::content::meta_behaviors::MetaBehaviorDefinition;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::meta_behaviors::NothingBehavior;
use crate::content::meta_behaviors::PatrolBehavior;
use crate::content::meta_behaviors::TradeBehavior;
use crate::content::meta_behaviors::WanderBehavior;
use crate::content::meta_behaviors::goto_guide_definition_of;
use crate::server::ControllerMessage;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MetaBehaviorBase {
    pub owner: RefCell<Option<Weak<NpcShip>>>,
    pub r#type: MetaBehaviorType,
    pub done: Cell<bool>,
    pub reference_count: Cell<i32>,
}

impl MetaBehaviorBase {
    pub fn new(other: &Rc<dyn MetaBehavior>) -> Self {
        let other = other.meta_behavior_base();
        Self {
            owner: RefCell::new(other.owner.borrow().clone()),
            r#type: other.r#type,
            done: Cell::new(other.done.get()),
            reference_count: Cell::new(other.reference_count.get()),
        }
    }
    pub fn new_info(info: &Rc<dyn MetaBehaviorInfo>) -> Self {
        let info = info.meta_behavior_info_base();
        Self {
            owner: RefCell::new(info.owner.borrow().as_ref().map(Rc::downgrade)),
            r#type: info.r#type.get(),
            done: Cell::new(false),
            reference_count: Cell::new(1),
        }
    }
    pub fn owner(&self) -> Option<Rc<NpcShip>> {
        self.owner.borrow().as_ref().and_then(Weak::upgrade)
    }
    pub fn get_type_by_name(name: &str) -> MetaBehaviorType {
        match name {
            "trade" => MetaBehaviorType::Trade,
            "patrol_path" => MetaBehaviorType::PatrolPath,
            "nothing" => MetaBehaviorType::Nothing,
            "wander" => MetaBehaviorType::Wander,
            "goto_guide" => MetaBehaviorType::GotoGuide,
            "dock_guide" => MetaBehaviorType::DockGuide,
            "patrol_guide" => MetaBehaviorType::PatrolGuide,
            "" => MetaBehaviorType::None,
            _ => MetaBehaviorType::Nothing,
        }
    }
    pub fn create(
        info: &Rc<dyn MetaBehaviorInfo>,
        behavior: &Rc<CountedReference<dyn MetaBehavior>>,
    ) {
        let mut created: Option<Rc<dyn MetaBehavior>> = None;

        match info.meta_behavior_info_base().r#type.get() {
            MetaBehaviorType::Nothing => {
                created = Some(NothingBehavior::new_parameters(&Self::parameters_of(info)))
            }
            MetaBehaviorType::Trade => {
                created = Some(TradeBehavior::new_parameters(&Self::parameters_of(info)))
            }
            MetaBehaviorType::PatrolPath => {
                created = Some(PatrolBehavior::new(&Self::parameters_of(info)))
            }
            MetaBehaviorType::Wander => {
                created = Some(WanderBehavior::new_parameters(&Self::parameters_of(info)))
            }
            MetaBehaviorType::GotoGuide => {
                created = Some(GotoGuideBehaviorBase::new_definition_rc(
                    &goto_guide_definition_of(info).expect("Specified cast is not valid."),
                ))
            }
            MetaBehaviorType::DockGuide => {
                let definition = (info.clone() as Rc<dyn Any>)
                    .downcast::<DockGuideDefinition>()
                    .expect("Specified cast is not valid.");
                created = Some(DockGuideBehavior::new(&definition));
            }
            _ => {}
        }

        behavior.copy_from_other(created);
        let object = behavior.object.borrow().clone();
        if let Some(object) = object {
            object.release();
        }
    }
    fn parameters_of(info: &Rc<dyn MetaBehaviorInfo>) -> Rc<MetaBehaviorParameters> {
        (info.clone() as Rc<dyn Any>)
            .downcast::<MetaBehaviorParameters>()
            .expect("Specified cast is not valid.")
    }
    pub fn read_definitions(
        ini: &mut IniReader,
        definitions: &mut Vec<Rc<dyn MetaBehaviorDefinition>>,
        nickname: &mut IdString,
    ) {
        while ini.read_value() {
            if ini.is_value("nickname") {
                *nickname = IdString::from(ini.value().as_str());
            } else if !ini.is_value("system") {
                let definition: Rc<dyn MetaBehaviorDefinition>;
                if eq_ignore_case(ini.name(), "MB_GOTOGUIDE") {
                    definition = GotoGuideDefinitionBase::new_rc();
                    definition
                        .meta_behavior_info_base()
                        .r#type
                        .set(MetaBehaviorType::GotoGuide);
                } else if eq_ignore_case(ini.name(), "MB_DOCKGUIDE") {
                    definition = DockGuideDefinition::new();
                    definition
                        .meta_behavior_info_base()
                        .r#type
                        .set(MetaBehaviorType::DockGuide);
                } else {
                    continue;
                }

                definition.read_section(ini);
                definitions.push(definition);
            }
        }
    }
}

pub trait MetaBehavior: Any + IReferenceCounted {
    fn meta_behavior_base(&self) -> &MetaBehaviorBase;
    fn meta_behavior_rc(&self) -> Rc<dyn MetaBehavior>;
    fn clone_behavior(&self) -> Option<Rc<dyn MetaBehavior>>;
    fn apply(&self);
    fn reset(&self);
    fn directive_event(&self);
    fn handle_event(&self, message: &Rc<dyn ControllerMessage>) {
        meta_behavior_handle_event(self, message)
    }
    fn set_owner(&self, owner: Option<Rc<NpcShip>>) {
        meta_behavior_set_owner(self, owner)
    }
    fn is_done(&self) -> bool {
        meta_behavior_is_done(self)
    }
    fn get_behavior_type(&self) -> MetaBehaviorType {
        meta_behavior_get_behavior_type(self)
    }
    fn scan_state_change(&self, scanning: bool) {
        meta_behavior_scan_state_change(self, scanning)
    }
    fn get_destination(
        &self,
        kind: &mut FleeDestinationType,
        position: &mut Vector,
        object_id: &mut ObjectId,
        radius: &mut f32,
    ) -> bool {
        meta_behavior_get_destination(self, kind, position, object_id, radius)
    }
    fn get_route(
        &self,
        home: &mut ObjectId,
        destination: &mut ObjectId,
        home_base: &mut Option<Rc<BaseInfo>>,
        destination_base: &mut Option<Rc<BaseInfo>>,
    ) {
        meta_behavior_get_route(self, home, destination, home_base, destination_base)
    }
    fn destruct(&self) {
        meta_behavior_destruct(self)
    }
    fn required_owner(&self) -> Rc<NpcShip> {
        self.meta_behavior_base()
            .owner()
            .expect("The behavior has no ship.")
    }
}

pub fn meta_behavior_handle_event<This: MetaBehavior + ?Sized>(
    _this: &This,
    _message: &Rc<dyn ControllerMessage>,
) {
}

pub fn meta_behavior_set_owner<This: MetaBehavior + ?Sized>(
    this: &This,
    owner: Option<Rc<NpcShip>>,
) {
    *this.meta_behavior_base().owner.borrow_mut() = owner.as_ref().map(Rc::downgrade);
}

pub fn meta_behavior_is_done<This: MetaBehavior + ?Sized>(this: &This) -> bool {
    this.meta_behavior_base().done.get()
}

pub fn meta_behavior_get_behavior_type<This: MetaBehavior + ?Sized>(
    this: &This,
) -> MetaBehaviorType {
    this.meta_behavior_base().r#type
}

pub fn meta_behavior_scan_state_change<This: MetaBehavior + ?Sized>(_this: &This, _scanning: bool) {
}

pub fn meta_behavior_get_destination<This: MetaBehavior + ?Sized>(
    _this: &This,
    _kind: &mut FleeDestinationType,
    _position: &mut Vector,
    _object_id: &mut ObjectId,
    _radius: &mut f32,
) -> bool {
    false
}

pub fn meta_behavior_get_route<This: MetaBehavior + ?Sized>(
    _this: &This,
    home: &mut ObjectId,
    destination: &mut ObjectId,
    home_base: &mut Option<Rc<BaseInfo>>,
    destination_base: &mut Option<Rc<BaseInfo>>,
) {
    *destination = ObjectId::none();
    *home = ObjectId::none();
    *home_base = None;
    *destination_base = None;
}

pub fn meta_behavior_destruct<This: MetaBehavior + ?Sized>(_this: &This) {}

pub fn meta_behavior_delete<This: MetaBehavior + ?Sized>(this: &This) {
    this.destruct()
}

pub fn meta_behavior_eference_count<This: MetaBehavior + ?Sized>(this: &This) -> i32 {
    this.meta_behavior_base().reference_count.get()
}

pub fn meta_behavior_set_reference_count<This: MetaBehavior + ?Sized>(this: &This, value: i32) {
    this.meta_behavior_base().reference_count.set(value);
}
