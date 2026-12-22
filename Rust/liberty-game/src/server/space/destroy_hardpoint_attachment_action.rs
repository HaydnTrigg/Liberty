use crate::GameRandom;
use crate::common::CacheString;
use crate::common::DamageEntrySubObjectFate;
use crate::common::EquipType;
use crate::common::ExternalEquipBase;
use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use crate::server::space::equipment_list;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DestroyHardpointAttachmentAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub hardpoint: RefCell<CacheString>,
    pub fate: Cell<DamageEntrySubObjectFate>,
}

impl DestroyHardpointAttachmentAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            hardpoint: RefCell::new(CacheString::new()),
            fate: Cell::new(DamageEntrySubObjectFate::Alive),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_destroy_hardpoint_attachment_action(
        &self,
        other: &Rc<DestroyHardpointAttachmentAction>,
    ) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        *self.hardpoint.borrow_mut() = other.hardpoint.borrow().clone();
        self.fate.set(other.fate.get());
    }
}

impl FuseAction for DestroyHardpointAttachmentAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = DestroyHardpointAttachmentAction::new();
        action.copy_archetype_properties_destroy_hardpoint_attachment_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }

            if ini.is_value("hardpoint") {
                *self.hardpoint.borrow_mut() = CacheString::new_text(Some(&ini.value()));
            } else if ini.is_value("fate") {
                let mut fate = self.fate.get();
                ServerFuseActionBase::read_fate(Some(&ini.value()), &mut fate, true);
                self.fate.set(fate);
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let random = ServerFuseActionBase::with_random_name(|name| name.borrow().value());
            let hardpoint = self.hardpoint.borrow().value();
            if eq_ignore_case(&hardpoint, &random) {
                let equipped_object = self.required_owner().common_equipped_object();
                let manager = equipped_object.equipped_object_base().equip_manager.clone();
                let mut count = 0;
                for equipment in equipment_list(&manager, EquipType::Attached, false) {
                    if !equipment.is_destroyed() {
                        count += 1;
                    }
                }

                if count != 0 {
                    let pick = GameRandom::next(count);
                    count = 0;
                    for equipment in equipment_list(&manager, EquipType::Attached, false) {
                        count += 1;
                        if count == pick {
                            let external = ExternalEquipBase::cast(Some(&equipment))
                                .expect("Unable to cast the equipment to external equipment.");
                            *self.hardpoint.borrow_mut() = external.get_parent_hardpoint_name();
                            break;
                        }
                    }
                } else {
                    self.hardpoint.borrow_mut().clear();
                }
            }

            let hardpoint = self.hardpoint.borrow().value();
            if !hardpoint.is_empty() {
                let damage = ServerFuseActionBase::fuse_damage(
                    object_id,
                    self.get_inflictor_player(object_id),
                );
                self.required_owner().destroy_hardpoint_attachment(
                    Some(&hardpoint),
                    self.fate.get(),
                    &damage,
                );
                self.required_owner().apply_damage_list(&damage);
            }
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for DestroyHardpointAttachmentAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
