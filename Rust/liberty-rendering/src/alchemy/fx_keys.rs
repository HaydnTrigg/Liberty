use std::cmp::Ordering;

use super::IFxTimedKey;

pub(crate) struct FxKeys;

impl FxKeys {
    pub fn insert<TKey: IFxTimedKey>(keys: &mut Vec<TKey>, key: TKey) -> i32 {
        let mut index = 0;
        while index < keys.len()
            && key.time().partial_cmp(&keys[index].time()) != Some(Ordering::Less)
        {
            index += 1;
        }
        keys.insert(index, key);
        index as i32
    }
}
