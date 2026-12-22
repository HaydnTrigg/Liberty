use crate::flight::ClientGameObject;
use crate::flight::ClientGameObjectBase;
use crate::flight::ObjectKind;
use crate::screens::NeuroNet;
use liberty_game::common::DamageList;
use liberty_game::common::GameMode;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::ObjectType;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::SubObjectIds;
use liberty_game::server::DestroyType;
use std::cell::Cell;
use std::rc::Rc;

pub struct ClientSimpleBase {
    pub base: ClientGameObjectBase,
    pub listed: Cell<bool>,
}

impl ClientSimpleBase {
    pub fn new(kind: ObjectKind) -> Self {
        Self {
            base: ClientGameObjectBase::new(kind),
            listed: Cell::new(false),
        }
    }
}

pub trait ClientSimple: ClientGameObject {
    fn client_simple_base(&self) -> &ClientSimpleBase;
    fn client_simple_rc(&self) -> Rc<dyn ClientSimple>;
    fn get_object_type(&self) -> ObjectType {
        client_simple_get_object_type(self)
    }
    fn set_listed(&self, listed: bool) {
        self.client_simple_base().listed.set(listed);
        if listed {
            NeuroNet::watch(Some(&self.client_simple_rc()));
        } else {
            NeuroNet::unwatch(Some(&self.client_simple_rc()));
        }
    }
    fn common_simple_object(&self) -> Rc<dyn SimpleObject> {
        SimpleObjectBase::cast(ICommonObjectLink::get_common_object(self).as_ref())
            .expect("The client object is linked to no simple object.")
    }
}

pub fn client_simple_apply_damage<This: ClientSimple + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
) {
    if GameMode::is_single_player() {
        return;
    }

    let entries = damage.damage_entries.borrow().clone();
    for entry in entries {
        if entry.sub_object_id == SubObjectIds::ROOT {
            this.common_simple_object().set_hit_points(entry.health);
        }
    }
}

pub fn client_simple_destroy<This: ClientSimple + ?Sized>(this: &This, r#type: DestroyType) {
    this.common_simple_object().set_hit_points(0.0);
    crate::flight::client_game_object_destroy(this, r#type);
}

pub fn client_simple_get_object_type<This: ClientSimple + ?Sized>(this: &This) -> ObjectType {
    this.common_simple_object()
        .simple_object_base()
        .r#type
        .get()
}
