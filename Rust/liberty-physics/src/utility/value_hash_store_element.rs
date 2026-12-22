#[derive(Clone, Debug)]
pub struct ValueHashStoreElement<K, V> {
    pub hash_index: u32,
    pub key: Option<K>,
    pub value: V,
}
