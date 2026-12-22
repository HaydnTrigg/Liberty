use crate::common::StringId;
use crate::content::ContentData;
use crate::content::mission_scripts::MissionBase;
use crate::content::missions::StoryMissionInfo;
use liberty_files::ini::IniReader;
use std::rc::Rc;

pub struct StoryMissions;

impl StoryMissions {
    pub const IDS_STORY_COMPLETE: StringId = StringId(24490);
    pub fn start_story_mission(mission: &Rc<dyn MissionBase>, info: &Rc<StoryMissionInfo>) {
        let base = mission.mission_base_base();
        base.story_state.set(info.story_state);
        base.save_text_id.set(info.save_text_id);
        let mut ini = IniReader::new();
        ContentData::open_ini(Some(&info.script_file), &mut ini);
        mission.read_ini(&mut ini);
        ini.close();
    }
}
