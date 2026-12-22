use crate::common::Costume;
use crate::common::Gender;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::ai::NpcCreationType;
use crate::content::ContentModule;
use crate::content::ContentTime;
use crate::content::GoodCount;
use crate::content::NpcDespawnTime;
use crate::content::NpcDirectivesInfo;
use crate::content::NpcDirectivesInfoBase;
use crate::content::NpcObjectInfo;
use crate::content::NpcObjectInfoBase;
use crate::content::NpcShipArchetype;
use crate::content::ShipClasses;
use crate::content::VoiceFlags;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::personalities::Pilots;
use crate::content::random_missions::FactionProperties;
use crate::server::ShipAiPersonality;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcShipInfo {
    pub this: Weak<Self>,
    pub base: NpcDirectivesInfoBase,
    pub loadout: Cell<u32>,
    pub cargo: RefCell<Vec<GoodCount>>,
    pub orientation: Cell<Matrix3>,
    pub position: Cell<Vector>,
    pub state_graph: Cell<i32>,
    pub costume: RefCell<Costume>,
    pub voice: Cell<u32>,
    pub behavior: RefCell<Option<Rc<dyn MetaBehaviorInfo>>>,
    pub pilot: Cell<IdString>,
    pub despawn_time: Cell<f32>,
    pub despawn_timer: Cell<f32>,
    pub dock_index: Cell<i32>,
    pub spawn_object: Cell<ObjectId>,
    pub labels: RefCell<Vec<u32>>,
    pub personality: Rc<ShipAiPersonality>,
    pub creation_type: Cell<NpcCreationType>,
    pub level: Cell<i32>,
}

impl NpcShipInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectivesInfoBase::new(),
            loadout: Cell::new(0),
            cargo: RefCell::new(Vec::new()),
            orientation: Cell::new(Matrix3::identity()),
            position: Cell::new(Vector::default()),
            state_graph: Cell::new(-1),
            costume: RefCell::new(Costume::new()),
            voice: Cell::new(0),
            behavior: RefCell::new(None),
            pilot: Cell::new(IdString::new()),
            despawn_time: Cell::new(ContentTime::NOT_SET),
            despawn_timer: Cell::new(NpcDespawnTime::IN_WING),
            dock_index: Cell::new(-1),
            spawn_object: Cell::new(ObjectId::default()),
            labels: RefCell::new(Vec::new()),
            personality: ShipAiPersonality::new(),
            creation_type: Cell::new(NpcCreationType::default()),
            level: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_behavior(&self) -> Rc<dyn MetaBehaviorInfo> {
        self.behavior
            .borrow()
            .clone()
            .expect("The ship has no behavior.")
    }
    pub fn duplicate(&self) -> Rc<NpcShipInfo> {
        let copy = NpcShipInfo::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<NpcShipInfo>) {
        let object = &self.base.base;
        let other_object = &other.base.base;
        object.reputation.release();
        object
            .reputation
            .copy_from_other(other_object.reputation.object.borrow().clone());
        let other_base = other_object.base_2.borrow().clone();
        *object.base_2.borrow_mut() = other_base;
        self.set_nickname(other.nickname());
        let other_system = other_object.system.borrow().clone();
        *object.system.borrow_mut() = other_system;
        object.hit_points.set(other_object.hit_points.get());
        let other_formation = other.base.formation.borrow().clone();
        *self.base.formation.borrow_mut() = other_formation;
        self.base
            .formation_position
            .set(other.base.formation_position.get());
        self.base.leader.set(other.base.leader.get());
        let members = other.base.members.base.borrow().clone();
        self.base.members.base.borrow_mut().clear();
        self.base.members.base.borrow_mut().extend(members);
        self.base.directives.copy_from(&other.base.directives);
        self.base.controller.set(other.base.controller.get());
        self.base.priority.set(other.base.priority.get());
        self.base
            .ship_archetype
            .set(other.base.ship_archetype.get());
        self.loadout.set(other.loadout.get());
        let cargo = other.cargo.borrow().clone();
        self.cargo.borrow_mut().clear();
        self.cargo.borrow_mut().extend(cargo);
        self.orientation.set(other.orientation.get());
        self.position.set(other.position.get());
        self.state_graph.set(other.state_graph.get());
        let costume = other.costume.borrow().clone();
        *self.costume.borrow_mut() = costume;
        self.voice.set(other.voice.get());
        *self.behavior.borrow_mut() = None;
        let behavior = other.behavior.borrow().clone();
        *self.behavior.borrow_mut() = behavior;
        self.pilot.set(other.pilot.get());
        self.despawn_time.set(other.despawn_time.get());
        self.despawn_timer.set(other.despawn_timer.get());
        self.dock_index.set(other.dock_index.get());
        self.spawn_object.set(other.spawn_object.get());
        let labels = other.labels.borrow().clone();
        self.labels.borrow_mut().clear();
        self.labels.borrow_mut().extend(labels);
        self.personality.copy_from(&other.personality);
        self.creation_type.set(other.creation_type.get());
        self.level.set(other.level.get());
    }
    pub fn apply_archetype(
        info: &Rc<NpcShipInfo>,
        archetype: Option<&Rc<NpcShipArchetype>>,
        pilot: Option<IdString>,
        job_block: Option<IdString>,
    ) {
        let Some(archetype) = archetype else {
            return;
        };

        info.loadout.set(archetype.loadout.get());
        info.base.ship_archetype.set(archetype.ship_archetype.get());
        ShipClasses::get(info.base.ship_archetype.get(), &info.base.members);
        if info.nickname().is_empty() {
            info.set_nickname(archetype.nickname.get().get_string());
        }
        info.state_graph.set(archetype.state_graph.get());
        let npc_class = archetype.npc_class.base.borrow().clone();
        info.base.members.add_unique_values(&npc_class);

        let job = job_block.unwrap_or_default();

        if !archetype.pilot.get().is_empty() {
            info.pilot.set(archetype.pilot.get());
            Pilots::apply(info.pilot.get(), job, &info.personality);
        }

        info.level.set(archetype.level.get());
        if let Some(given) = pilot
            && !given.is_empty()
        {
            info.pilot.set(given);
            Pilots::apply(given, job, &info.personality);
        }
    }
    pub fn set_archetype(info: &Rc<NpcShipInfo>, archetype: u32) -> bool {
        let record = NpcShipArchetype::find(
            archetype,
            &ContentModule::current().npc_ship_archetypes.borrow(),
        );
        Self::apply_archetype(info, record.as_ref(), None, None);
        record.is_some()
    }
    pub fn pick_looks(faction: ReputationGroupId, gender: Gender, info: &Rc<NpcShipInfo>) {
        let Some(properties) = FactionProperties::find(faction) else {
            return;
        };
        properties.pick_costume(gender, &mut info.costume.borrow_mut());
        let mut voice = info.voice.get();
        properties.pick_voice(
            if gender != Gender::Male {
                VoiceFlags::Female
            } else {
                VoiceFlags::Male
            },
            &mut voice,
        );
        info.voice.set(voice);
    }
}

impl NpcObjectInfo for NpcShipInfo {
    fn npc_object_info_base(&self) -> &NpcObjectInfoBase {
        &self.base.base
    }
    fn npc_object_info_rc(&self) -> Rc<dyn NpcObjectInfo> {
        self.rc()
    }
    fn destruct(&self) {
        crate::content::npc_directives_info_destruct(self)
    }
}

impl NpcDirectivesInfo for NpcShipInfo {
    fn npc_directives_info_base(&self) -> &NpcDirectivesInfoBase {
        &self.base
    }
    fn npc_directives_info_rc(&self) -> Rc<dyn NpcDirectivesInfo> {
        self.rc()
    }
}
