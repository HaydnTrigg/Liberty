crate::open_enum! {
    pub struct UserFolder(i32) {
        Data = 0,
        LocalData = 1,
        ScreenShots = 2,
        Logs = 3,
    }
}

pub struct UserFolders;

impl UserFolders {
    pub const DATA_VARIABLE: &str = "LIBERTY_USER_DATA";

    pub fn get(folder: UserFolder) -> Option<String> {
        make(match folder {
            UserFolder::Data => data(),
            UserFolder::LocalData => under(SpecialFolder::LocalApplicationData, "Liberty"),
            UserFolder::ScreenShots => under(SpecialFolder::MyPictures, "LibertyShots"),
            UserFolder::Logs => {
                if data_variable().is_none() {
                    under(SpecialFolder::LocalApplicationData, "Liberty")
                } else {
                    data()
                }
            }
            _ => None,
        })
    }
}

#[derive(Clone, Copy)]
enum SpecialFolder {
    LocalApplicationData,
    MyPictures,
    MyDocuments,
}

fn data_variable() -> Option<String> {
    std::env::var(UserFolders::DATA_VARIABLE)
        .ok()
        .filter(|folder| !folder.is_empty())
}

fn data() -> Option<String> {
    match data_variable() {
        Some(folder) => Some(folder),
        None => under(
            SpecialFolder::MyDocuments,
            &format!("My Games{}Freelancer", std::path::MAIN_SEPARATOR),
        ),
    }
}

#[cfg(not(target_arch = "wasm32"))]
fn under(parent: SpecialFolder, name: &str) -> Option<String> {
    let folder = match parent {
        SpecialFolder::LocalApplicationData => dirs::data_local_dir(),
        SpecialFolder::MyPictures => {
            dirs::picture_dir().or_else(|| dirs::home_dir().map(|home| home.join("Pictures")))
        }
        SpecialFolder::MyDocuments => dirs::document_dir().or_else(dirs::home_dir),
    }?;
    let _ = std::fs::create_dir_all(&folder);
    Some(folder.join(name).to_string_lossy().into_owned())
}

#[cfg(target_arch = "wasm32")]
fn under(parent: SpecialFolder, name: &str) -> Option<String> {
    let folder = match parent {
        SpecialFolder::LocalApplicationData => "/user/LocalAppData",
        SpecialFolder::MyPictures => "/user/Pictures",
        SpecialFolder::MyDocuments => "/user/Documents",
    };
    Some(format!("{folder}/{name}"))
}

#[cfg(not(target_arch = "wasm32"))]
fn make(folder: Option<String>) -> Option<String> {
    let folder = folder?;
    match std::fs::create_dir_all(&folder) {
        Ok(()) => Some(folder),
        Err(_) => None,
    }
}

#[cfg(target_arch = "wasm32")]
fn make(folder: Option<String>) -> Option<String> {
    folder
}
