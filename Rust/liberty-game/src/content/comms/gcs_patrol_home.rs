use crate::common::ObjectId;
use crate::content::NpcDirectives;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::comms::GcsSpeakers;
use crate::content::comms::NpcRoutes;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsPatrolHome {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsPatrolHome {
    pub fn new(system: &Rc<SystemInfo>, sender: ObjectId, receiver: ObjectId) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, system: &Rc<SystemInfo>) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        let npc = match system.find_npc_ship(base.sender.get()) {
            Some(npc)
                if npc.get_behavior().is_some()
                    && GcsLineParts::use_sender_voice(&line, VoiceFlags::HailHailee) =>
            {
                npc
            }
            _ => {
                base.system.replace(None);
                return;
            }
        };
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 2);
        line.add_line(&GcsLineParts::get_line_variant(
            &GcsLineParts::number_line(
                "gcs_patrol_idhome",
                GcsSpeakers::in_group(&npc.npc_directives_rc()),
                "",
            ),
            "+",
            base.voice.get(),
        ));
        let mut home = ObjectId::none();
        let mut destination = ObjectId::none();
        NpcRoutes::get_route(&npc, &mut home, &mut destination);
        line.add_line(&GcsLineParts::get_destination_line(home));
    }
}

impl GcsLine for GcsPatrolHome {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
