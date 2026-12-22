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
pub struct GcsPatrolWaypoints {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsPatrolWaypoints {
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
        let waypoints_left = NpcRoutes::get_waypoints_left(&npc);
        if waypoints_left == 0 {
            GcsLineParts::begin_line(&line, 1);
            line.add_line(&GcsLineParts::get_line_variant(
                &GcsLineParts::number_line(
                    "gcs_patrol_finished",
                    GcsSpeakers::in_group(&npc.npc_directives_rc()),
                    "",
                ),
                "-",
                base.voice.get(),
            ));
            return;
        }
        GcsLineParts::begin_line(&line, 3);
        if GcsSpeakers::in_group(&npc.npc_directives_rc()) {
            line.add_line(if waypoints_left == 1 {
                "gcs_patrol_wehaveonly+"
            } else {
                "gcs_patrol_wehave+"
            });
        } else {
            line.add_line(if waypoints_left == 1 {
                "gcs_patrol_ihaveonly+"
            } else {
                "gcs_patrol_ihave+"
            });
        }
        line.add_line(&GcsLineParts::number_text(waypoints_left, ""));
        line.add_line(if waypoints_left == 1 {
            "gcs_patrol_morewptogo-"
        } else {
            "gcs_patrol_morewpstogo-"
        });
    }
}

impl GcsLine for GcsPatrolWaypoints {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
