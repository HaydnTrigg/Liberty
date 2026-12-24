use crate::common::EffectArchetype;
use crate::flight::ClientFuseAction;
use crate::flight::ClientFuseActionBase;
use crate::flight::CreateEffectFactory;
use crate::flight::EffectInstance;
use glam::{Affine3, Mat3};
use liberty_engine::scene::HardpointInfo;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::CacheString;
use liberty_game::common::FuseAction;
use liberty_game::common::FuseActionBase;
use liberty_game::common::Hierarchy;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::SpaceObject;
use liberty_game::common::fuse_action_copy_archetype_properties;
use liberty_game::common::fuse_action_trigger;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static START_EFFECT_ACTION_ROOT_HARDPOINT: RefCell<Option<String>> = RefCell::new(Some("ROOT".to_string()));
}

pub struct StartEffectAction {
    pub this: Weak<Self>,
    pub base: ClientFuseActionBase,
    pub effect: Cell<IdString>,
    pub attached: Cell<bool>,
    pub attachments: RefCell<Vec<Rc<StartEffectActionAttachment>>>,
    pub loaded_effect: RefCell<Option<Rc<EffectArchetype>>>,
    pub instance: Rc<EffectInstance>,
}

impl StartEffectAction {
    pub fn with_root_hardpoint<R>(f: impl FnOnce(&RefCell<Option<String>>) -> R) -> R {
        START_EFFECT_ACTION_ROOT_HARDPOINT.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientFuseActionBase::new(),
            effect: Cell::new(IdString::new()),
            attached: Cell::new(false),
            attachments: RefCell::new(Vec::new()),
            loaded_effect: RefCell::new(None),
            instance: EffectInstance::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_start_effect_action(&self, source: &Rc<StartEffectAction>) {
        fuse_action_copy_archetype_properties(self, &source.fuse_action_rc());
        self.effect.set(source.effect.get());
        self.attached.set(source.attached.get());
        let attachments = source
            .attachments
            .borrow()
            .iter()
            .map(|attachment| StartEffectActionAttachment::duplicate(attachment))
            .collect();
        *self.attachments.borrow_mut() = attachments;
    }
}

impl FuseAction for StartEffectAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn destruct(&self) {
        self.instance.release();
        self.instance.delete();
        liberty_game::common::fuse_action_destruct(self);
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = Self::new();
        action.copy_archetype_properties_start_effect_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }
            if ini.is_value("effect") {
                self.effect.set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("attached") {
                self.attached.set(ini.get_bool(0));
            } else if ini.is_value("hardpoint") {
                let attachment = StartEffectActionAttachment::new();
                *attachment.hardpoint.borrow_mut() = CacheString::new_text(Some(&ini.value()));
                self.attachments.borrow_mut().push(attachment);
            } else if ini.is_value("pos_offset") {
                if let Some(attachment) = self.attachments.borrow().last() {
                    let mut offset = attachment.offset.get();
                    offset.translation = ClientFuseActionBase::read_vector(ini);
                    attachment.offset.set(offset);
                }
            } else if ini.is_value("ori_offset")
                && let Some(attachment) = self.attachments.borrow().last()
            {
                let pitch = ini.get_float(0);
                let roll = ini.get_float(1);
                let yaw = ini.get_float(2);
                let mut offset = attachment.offset.get();
                offset.matrix3 = Mat3::from_rotation_z(roll.to_radians())
                    * Mat3::from_rotation_x(pitch.to_radians())
                    * Mat3::from_rotation_y(yaw.to_radians());
                attachment.offset.set(offset);
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let owner = self.owner();
            let mut instance = None;
            let mut transform = Affine3::IDENTITY;
            let mut found = false;

            let attachments = self.attachments.borrow().clone();
            if attachments.is_empty() {
                instance = owner.get_instance();
                found = true;
            } else {
                let count = attachments.len() as i32;
                let mut attachment_index = GameRandom::next(count);
                let first_attachment_index = attachment_index;
                loop {
                    let attachment = &attachments[attachment_index as usize];
                    let hardpoint = attachment.hardpoint.borrow().value();
                    if eq_ignore_case(&hardpoint, "ROOT") {
                        instance = owner.get_instance();
                        transform = attachment.offset.get();
                        found = true;
                    } else {
                        let mut placement = HardpointInfo::default();
                        let mut placement_instance = None;
                        if Hierarchy::find_hardpoint_in_object_space(
                            owner.get_instance().as_ref(),
                            Some(&hardpoint),
                            &mut placement_instance,
                            &mut placement,
                        ) {
                            instance = placement_instance;
                            transform.translation = placement.orientation
                                * attachment.offset.get().translation
                                + placement.point;
                            transform.matrix3 =
                                placement.orientation * attachment.offset.get().matrix3;
                            found = true;
                        }
                    }

                    attachment_index += 1;
                    if attachment_index == count {
                        attachment_index = 0;
                    }
                    if attachment_index == first_attachment_index || found {
                        break;
                    }
                }
            }

            if found && self.attached.get() && instance.is_some() {
                let space_object: Rc<dyn SpaceObject> = owner.clone();
                CreateEffectFactory::basic().create_owner_engine_instance(
                    self.effect.get(),
                    Some(&space_object),
                    instance.as_ref(),
                    transform,
                    Some(&self.instance),
                );
            } else if found {
                let world_transform =
                    instance.map_or(Affine3::IDENTITY, |instance| instance.transform()) * transform;
                CreateEffectFactory::basic().create(
                    self.effect.get(),
                    world_transform,
                    owner.get_velocity(),
                    None,
                );
            }
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
    fn untrigger(&self, sub_object: u16) {
        liberty_game::common::fuse_action_untrigger(self, sub_object);
        if self
            .fuse_action_base()
            .triggered_sub_objects
            .borrow()
            .is_empty()
        {
            if !self
                .owner()
                .client_game_object_base()
                .effects
                .remove(&self.instance)
            {
                self.instance.release();
            }
            self.fuse_action_base().triggered.set(false);
        }
    }
    fn load(&self) -> i32 {
        let effect = EffectArchetype::find(self.effect.get().id);
        if let Some(effect) = &effect {
            effect.add_ref();
        }
        *self.loaded_effect.borrow_mut() = effect;
        liberty_game::common::fuse_action_load(self)
    }
    fn unload(&self) -> i32 {
        let effect = self.loaded_effect.borrow().clone();
        if let Some(effect) = effect {
            effect.release();
        }
        liberty_game::common::fuse_action_unload(self)
    }
}

impl ClientFuseAction for StartEffectAction {
    fn client_fuse_action_base(&self) -> &ClientFuseActionBase {
        &self.base
    }
    fn client_fuse_action_rc(&self) -> Rc<dyn ClientFuseAction> {
        self.rc()
    }
}

#[derive(Default)]
pub struct StartEffectActionAttachment {
    pub this: Weak<Self>,
    pub hardpoint: RefCell<CacheString>,
    pub offset: Cell<Affine3>,
}

impl StartEffectActionAttachment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hardpoint: RefCell::new(CacheString::new()),
            offset: Cell::new(Affine3::IDENTITY),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<StartEffectActionAttachment> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<StartEffectActionAttachment>) {
        let hardpoint = other.hardpoint.borrow().clone();
        *self.hardpoint.borrow_mut() = hardpoint;
        self.offset.set(other.offset.get());
    }
}
