use crate::flight::HudItemState;
use crate::interface::WindowControlBase;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use std::any::Any;
use std::rc::Rc;

pub trait IHudItem: Any {
    fn item_state(&self) -> Rc<HudItemState>;
    fn hud_item_rc(&self) -> Rc<dyn IHudItem>;
    fn tool_tip_ids(&self) -> StringId {
        self.item_state().tool_tip_ids.get()
    }
    fn next(&self) -> Option<Rc<dyn IHudItem>> {
        self.item_state().next.borrow().clone()
    }
    fn delete(&self);
    fn keep(&self) -> bool {
        true
    }
    fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        self.item_state().target.copy_from(object);
    }
    fn render(&self, _delta: f32) {}
    fn request_tool_tip(&self) {
        let ids = self.tool_tip_ids();
        if ids != StringId::None {
            let tip = ToolTipInfo::new();
            tip.text_id.set(ids);
            let item: Rc<dyn Any> = self.hud_item_rc();
            tip.id
                .set(WindowControlBase::tool_tip_object_id(&item, 0).wrapping_add(ids.0 as i32));
            ToolTip::request_tip(&tip);
            tip.dispose();
        }
    }
}
