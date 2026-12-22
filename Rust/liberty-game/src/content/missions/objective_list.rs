use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectiveListBase {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<dyn MissionObjective>>>,
}

impl ObjectiveListBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: Default::default(),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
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

pub trait ObjectiveList: Any {
    fn objective_list_base(&self) -> &ObjectiveListBase;
    fn objective_list_rc(&self) -> Rc<dyn ObjectiveList>;
    fn destruct(&self) {
        objective_list_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn copy_from(&self, other: &Rc<dyn ObjectiveList>) {
        self.delete_all();
        let others = other.objective_list_base().base.borrow().clone();
        for objective in &others {
            let clone = objective.clone_objective();
            self.objective_list_base().base.borrow_mut().push(clone);
        }
    }
    fn delete_all(&self) {
        let objectives = self.objective_list_base().base.borrow().clone();
        for objective in &objectives {
            objective.delete();
        }
        self.objective_list_base().base.borrow_mut().clear();
    }
    fn delete_range(&self, first: i32, last: i32) {
        for index in first..last {
            let objective = self.objective_list_base().base.borrow()[index as usize].clone();
            objective.delete();
        }
        self.objective_list_base()
            .base
            .borrow_mut()
            .drain(first as usize..last as usize);
    }
    fn insert_clones(
        &self,
        r#where: i32,
        other: &Rc<dyn ObjectiveList>,
        mission: Option<Rc<dyn Mission>>,
    ) {
        let others = other.objective_list_base().base.borrow().clone();
        for (r#where, objective) in (r#where..).zip(others.iter()) {
            let clone = objective.clone_objective();
            *clone.mission_objective_base().mission.borrow_mut() =
                mission.as_ref().map(Rc::downgrade);
            self.objective_list_base()
                .base
                .borrow_mut()
                .insert(r#where as usize, clone);
        }
    }
    fn create(
        &self,
        r#type: MissionObjectiveType,
        mission: Option<&Rc<dyn Mission>>,
    ) -> Option<Rc<dyn MissionObjective>> {
        let mut objective = None;
        MissionObjectiveBase::create(r#type, mission, &mut objective);
        if let Some(objective) = &objective {
            self.objective_list_base()
                .base
                .borrow_mut()
                .push(objective.clone());
        }
        objective
    }
    fn delete_front(&self) {
        let front = self.objective_list_base().base.borrow().first().cloned();
        if let Some(front) = front {
            front.delete();
            self.objective_list_base().base.borrow_mut().remove(0);
        }
    }
    fn front_type(&self) -> MissionObjectiveType {
        let front = self.front();
        match front {
            Some(front) => front.get_objective_type(),
            None => MissionObjectiveType::None,
        }
    }
    fn front(&self) -> Option<Rc<dyn MissionObjective>> {
        self.objective_list_base().base.borrow().first().cloned()
    }
}

pub fn objective_list_destruct<This: ObjectiveList + ?Sized>(this: &This) {
    this.delete_all();
}

impl ObjectiveList for ObjectiveListBase {
    fn objective_list_base(&self) -> &ObjectiveListBase {
        self
    }
    fn objective_list_rc(&self) -> Rc<dyn ObjectiveList> {
        self.rc()
    }
}
