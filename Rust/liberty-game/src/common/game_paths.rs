use liberty_files::file_systems::FileSystem;
use liberty_platform::UserFolder;
use liberty_platform::UserFolders;

pub struct GamePaths;

impl GamePaths {
    pub fn get_user_data_path(path: &mut String) {
        GamePaths::get_user_folder(UserFolder::Data, path);
    }
    pub fn get_user_local_data_path(path: &mut String) -> bool {
        GamePaths::get_user_folder(UserFolder::LocalData, path)
    }
    pub fn get_screen_shot_path(path: &mut String) -> bool {
        GamePaths::get_user_folder(UserFolder::ScreenShots, path)
    }
    pub fn create_directory(path: &str) {
        let _ = FileSystem::create_directory(path);
    }
    pub fn get_user_folder(folder: UserFolder, path: &mut String) -> bool {
        let found = UserFolders::get(folder);
        *path = found.clone().unwrap_or_default();
        found.is_some()
    }
}
