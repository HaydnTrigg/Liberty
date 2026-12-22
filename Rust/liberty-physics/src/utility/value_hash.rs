use super::ValueHashElement;

pub struct ValueHash<T> {
    pub size_mask: i32,
    element_count_bits: u32,
    pub elements: Vec<ValueHashElement<T>>,
    are_equal: fn(&T, &T) -> bool,
}

impl ValueHash<()> {
    pub const TOUCH_BIT: u32 = 0x80000000;

    pub const CRC_TABLE: [u32; 512] = [
        0x00000000, 0x77073096, 0xee0e612c, 0x990951ba, 0x076dc419, 0x706af48f, 0xe963a535,
        0x9e6495a3, 0x0edb8832, 0x79dcb8a4, 0xe0d5e91e, 0x97d2d988, 0x09b64c2b, 0x7eb17cbd,
        0xe7b82d07, 0x90bf1d91, 0x1db71064, 0x6ab020f2, 0xf3b97148, 0x84be41de, 0x1adad47d,
        0x6ddde4eb, 0xf4d4b551, 0x83d385c7, 0x136c9856, 0x646ba8c0, 0xfd62f97a, 0x8a65c9ec,
        0x14015c4f, 0x63066cd9, 0xfa0f3d63, 0x8d080df5, 0x3b6e20c8, 0x4c69105e, 0xd56041e4,
        0xa2677172, 0x3c03e4d1, 0x4b04d447, 0xd20d85fd, 0xa50ab56b, 0x35b5a8fa, 0x42b2986c,
        0xdbbbc9d6, 0xacbcf940, 0x32d86ce3, 0x45df5c75, 0xdcd60dcf, 0xabd13d59, 0x26d930ac,
        0x51de003a, 0xc8d75180, 0xbfd06116, 0x21b4f4b5, 0x56b3c423, 0xcfba9599, 0xb8bda50f,
        0x2802b89e, 0x5f058808, 0xc60cd9b2, 0xb10be924, 0x2f6f7c87, 0x58684c11, 0xc1611dab,
        0xb6662d3d, 0x76dc4190, 0x01db7106, 0x98d220bc, 0xefd5102a, 0x71b18589, 0x06b6b51f,
        0x9fbfe4a5, 0xe8b8d433, 0x7807c9a2, 0x0f00f934, 0x9609a88e, 0xe10e9818, 0x7f6a0dbb,
        0x086d3d2d, 0x91646c97, 0xe6635c01, 0x6b6b51f4, 0x1c6c6162, 0x856530d8, 0xf262004e,
        0x6c0695ed, 0x1b01a57b, 0x8208f4c1, 0xf50fc457, 0x65b0d9c6, 0x12b7e950, 0x8bbeb8ea,
        0xfcb9887c, 0x62dd1ddf, 0x15da2d49, 0x8cd37cf3, 0xfbd44c65, 0x4db26158, 0x3ab551ce,
        0xa3bc0074, 0xd4bb30e2, 0x4adfa541, 0x3dd895d7, 0xa4d1c46d, 0xd3d6f4fb, 0x4369e96a,
        0x346ed9fc, 0xad678846, 0xda60b8d0, 0x44042d73, 0x33031de5, 0xaa0a4c5f, 0xdd0d7cc9,
        0x5005713c, 0x270241aa, 0xbe0b1010, 0xc90c2086, 0x5768b525, 0x206f85b3, 0xb966d409,
        0xce61e49f, 0x5edef90e, 0x29d9c998, 0xb0d09822, 0xc7d7a8b4, 0x59b33d17, 0x2eb40d81,
        0xb7bd5c3b, 0xc0ba6cad, 0xedb88320, 0x9abfb3b6, 0x03b6e20c, 0x74b1d29a, 0xead54739,
        0x9dd277af, 0x04db2615, 0x73dc1683, 0xe3630b12, 0x94643b84, 0x0d6d6a3e, 0x7a6a5aa8,
        0xe40ecf0b, 0x9309ff9d, 0x0a00ae27, 0x7d079eb1, 0xf00f9344, 0x8708a3d2, 0x1e01f268,
        0x6906c2fe, 0xf762575d, 0x806567cb, 0x196c3671, 0x6e6b06e7, 0xfed41b76, 0x89d32be0,
        0x10da7a5a, 0x67dd4acc, 0xf9b9df6f, 0x8ebeeff9, 0x17b7be43, 0x60b08ed5, 0xd6d6a3e8,
        0xa1d1937e, 0x38d8c2c4, 0x4fdff252, 0xd1bb67f1, 0xa6bc5767, 0x3fb506dd, 0x48b2364b,
        0xd80d2bda, 0xaf0a1b4c, 0x36034af6, 0x41047a60, 0xdf60efc3, 0xa867df55, 0x316e8eef,
        0x4669be79, 0xcb61b38c, 0xbc66831a, 0x256fd2a0, 0x5268e236, 0xcc0c7795, 0xbb0b4703,
        0x220216b9, 0x5505262f, 0xc5ba3bbe, 0xb2bd0b28, 0x2bb45a92, 0x5cb36a04, 0xc2d7ffa7,
        0xb5d0cf31, 0x2cd99e8b, 0x5bdeae1d, 0x9b64c2b0, 0xec63f226, 0x756aa39c, 0x026d930a,
        0x9c0906a9, 0xeb0e363f, 0x72076785, 0x05005713, 0x95bf4a82, 0xe2b87a14, 0x7bb12bae,
        0x0cb61b38, 0x92d28e9b, 0xe5d5be0d, 0x7cdcefb7, 0x0bdbdf21, 0x86d3d2d4, 0xf1d4e242,
        0x68ddb3f8, 0x1fda836e, 0x81be16cd, 0xf6b9265b, 0x6fb077e1, 0x18b74777, 0x88085ae6,
        0xff0f6a70, 0x66063bca, 0x11010b5c, 0x8f659eff, 0xf862ae69, 0x616bffd3, 0x166ccf45,
        0xa00ae278, 0xd70dd2ee, 0x4e048354, 0x3903b3c2, 0xa7672661, 0xd06016f7, 0x4969474d,
        0x3e6e77db, 0xaed16a4a, 0xd9d65adc, 0x40df0b66, 0x37d83bf0, 0xa9bcae53, 0xdebb9ec5,
        0x47b2cf7f, 0x30b5ffe9, 0xbdbdf21c, 0xcabac28a, 0x53b39330, 0x24b4a3a6, 0xbad03605,
        0xcdd70693, 0x54de5729, 0x23d967bf, 0xb3667a2e, 0xc4614ab8, 0x5d681b02, 0x2a6f2b94,
        0xb40bbe37, 0xc30c8ea1, 0x5a05df1b, 0x2d02ef8d, 0x8350e449, 0xe2438426, 0xe5338a1b,
        0xc460be49, 0xe77abe1a, 0x8b40b91b, 0xde7da649, 0xec719f49, 0x9a2af45c, 0x862af447,
        0x8b56bb08, 0xc770a219, 0xd2339b59, 0x852af447, 0x8b47a500, 0xd833b90c, 0xd367ed1e,
        0xca60ed0c, 0xc570bf10, 0xdb67a80d, 0x8b64a41d, 0xc3338826, 0xf933fd11, 0xea51fc5a,
        0xe857fb50, 0x852da8a9, 0x5bc46db8, 0x304ef5ce, 0x19beb02b, 0xd31fabc6, 0x51c967db,
        0x8a6559ac, 0x5caf5e87, 0x50eb6284, 0x7a437207, 0x05ebdb0b, 0x0d806876, 0x0b1f02f2,
        0x4d698260, 0x5bf00380, 0x0a7115f7, 0xf09b4147, 0x725e51e0, 0xeda02684, 0xe381c380,
        0x35ce48ef, 0xf3c74223, 0x124df932, 0x6a1d3474, 0x3d948118, 0x7ffb3775, 0x36f5c78c,
        0xd20b0270, 0x5e455226, 0x873c578f, 0x25dd8f39, 0x772ea31d, 0x6fa928f3, 0x0ff37b2a,
        0x63d3e42a, 0x72ea90b9, 0xfaefed17, 0x86a9a8d2, 0x21bbc001, 0x4d6810c5, 0x9cd08ab5,
        0x0eeeed06, 0x14597ff0, 0xee02a7ff, 0xa498db55, 0xec6f35bb, 0x8d15f664, 0x290a74d3,
        0x76115aea, 0xaaa43ea9, 0xa9b4962e, 0x13d513ae, 0xf9e6c9f3, 0xd9eea0f0, 0xaebb6bee,
        0x69728ec9, 0xcfc9e80c, 0x390aebfc, 0x6b911013, 0xe2ae8ff5, 0x1854fa4e, 0xeeb70d22,
        0xe57b1e7b, 0x62047f46, 0x5acb59ec, 0x5aa8d6da, 0x95ebe3ee, 0x1d62e802, 0x134f5f97,
        0xa9408739, 0x100dafef, 0x9e05784e, 0x45586188, 0xacdb5b2f, 0x6ad60310, 0x9ce02986,
        0xfb6b223b, 0x60296ee1, 0xf314dde7, 0xb5d57b64, 0xb9772273, 0x8694ac86, 0xe623a7ec,
        0x8f5cbb1c, 0x637505fd, 0x0b7ed390, 0xdf3c45fb, 0x5e536d60, 0x0f82e9bb, 0xb2960f0e,
        0x1e3d21b3, 0xd5709c2e, 0x62091602, 0x2ce9a895, 0x81fd5d48, 0x8422e6ba, 0x695c6bb5,
        0x7f7988e2, 0x3321aa7e, 0x3dab9308, 0x79280132, 0x9c209408, 0x89fa4e38, 0xb0bdebb7,
        0x56de71ba, 0x9211adb8, 0x9ed424a5, 0x2a5ae23c, 0x2eef7dd5, 0x9b18d23a, 0x5fb16878,
        0xf9d82239, 0x31bee8ba, 0x1b966b8c, 0xe5837eb9, 0x71f1eb08, 0x74c4d378, 0x492da9be,
        0x4a18255d, 0x7cca491b, 0x2cb98b51, 0x9afed2e9, 0xd4c09c33, 0x1d6476fe, 0xe4c9655a,
        0xb21dc693, 0xb2e7fd99, 0x65a7a93e, 0xcbb85df8, 0x32a3de70, 0x2f77be52, 0x77231e45,
        0xa06ead4c, 0x207feccc, 0xca425a58, 0xace8450e, 0x0309342b, 0x611e9626, 0xd9dc4626,
        0xab4cb165, 0x77cfff00, 0xe240ddc3, 0x0fbb11c5, 0x0f76d827, 0x2b1c5d22, 0xb6f856e6,
        0x173413d4, 0x2c48040c, 0x92e802eb, 0xfbcce39c, 0x23186f47, 0xdaabb198, 0x631df38c,
        0x51cabbde, 0xaa46b8e0, 0x1a532382, 0x96ada3e7, 0x348e4940, 0x033b9a72, 0x4bc7c0c0,
        0x49585db4, 0x8e145b4e, 0xf61e7d79, 0xe6b336e2, 0xcb78d769, 0xa28de4db, 0x6c9200c1,
        0xfcc99e53, 0x8cf0d424, 0x40a3b820, 0x16359465, 0x6c455a41, 0x6aa2e4a2, 0xfa40b370,
        0x7f5e0f45, 0x8204aa39, 0x5192508f, 0x9907fc99, 0x9098316a, 0x4a86e1cd, 0xe346bcf3,
        0x03fc7917, 0x9664670f, 0x24007ae3, 0x3f45bfae, 0xc1b774cc, 0x9ba5657a, 0xe6c675fc,
        0x8039fdbd, 0xb1f79e31, 0xf6ee7285, 0xb964b5cf, 0x66f8a250, 0x3b3a13a9, 0x4b9b1947,
        0xf59e0ee0, 0x1ce792b8, 0x71a1e650, 0x1bf9ebab, 0xc98ca758, 0x20c9a775, 0xaf59108d,
        0x79a1d95b, 0xebcb719e, 0x650f07c0, 0x65e62fe9, 0x4a19892c, 0x01bdbb5f, 0x21f29ee7,
        0x8622b969, 0x489afe4c, 0xc9fcd058, 0xa7fb16b2, 0x75ac91a9, 0x62b3ca1c, 0xfb6e66b3,
        0xcbeda7e4, 0x9acc437f, 0xc2d2f6a5, 0x194a30d6, 0xe9c9564b, 0x31e42e0c, 0x32f91783,
        0xc29508a3, 0x2d2295d1, 0xbaf50313, 0x02188a35, 0xce55d1c1, 0x8aab06d5, 0x1aa3ef22,
        0x30effb6f,
    ];

    pub fn hash_index(key: &[i32]) -> i32 {
        let mut index: u32 = 0xffffffff;
        for &value in key {
            let mut shift = 0;
            while shift < 32 {
                let byte_value = ((value as u32) >> shift) & 0xff;
                index = ValueHash::CRC_TABLE
                    [(((index as i32) ^ (byte_value as i32)) & 0xff) as usize]
                    ^ (index >> 8);
                shift += 8;
            }
        }
        (index | ValueHash::TOUCH_BIT) as i32
    }

    pub fn hash_index_int(key: i32) -> i32 {
        ValueHash::hash_index(&[key])
    }

    pub fn fast_hash_index(key: i32) -> i32 {
        let index = (key.wrapping_mul(1001) >> 16).wrapping_add(key.wrapping_mul(75));
        ((index as u32) | ValueHash::TOUCH_BIT) as i32
    }
}

impl<T: Clone> ValueHash<T> {
    pub fn element_count(&self) -> u32 {
        self.element_count_bits
    }

    pub fn set_element_count(&mut self, value: u32) {
        self.element_count_bits = value & 0xffffff;
    }

    pub fn slot_count(&self) -> i32 {
        self.size_mask + 1
    }

    pub fn element_at(&self, slot: i32) -> Option<T> {
        self.elements[slot as usize].element.clone()
    }

    pub fn delete(&mut self) {
        self.elements = Vec::new();
    }

    pub fn new(size: i32, are_equal: fn(&T, &T) -> bool) -> ValueHash<T> {
        let mut hash = ValueHash {
            size_mask: size - 1,
            element_count_bits: 0,
            elements: (0..size).map(|_| ValueHashElement::default()).collect(),
            are_equal,
        };
        hash.set_element_count(0);
        hash
    }

    fn rehash(&mut self, new_size: i32) {
        let old_elements = std::mem::take(&mut self.elements);
        let old_size = self.size_mask + 1;

        self.size_mask = new_size - 1;
        self.elements = (0..new_size).map(|_| ValueHashElement::default()).collect();

        let mut old_slot = 0usize;
        let old_element_count = self.element_count();
        let mut remaining = old_size - 1;
        while remaining >= 0 {
            if let Some(element) = &old_elements[old_slot].element {
                self.add_with_hash_index(element.clone(), old_elements[old_slot].hash_index as i32);
            }
            old_slot += 1;
            remaining -= 1;
        }
        self.set_element_count(old_element_count);
    }

    pub fn add_with_hash_index(&mut self, mut element: T, mut hash_index: i32) {
        if (self.element_count().wrapping_add(self.element_count())) as i32 > self.size_mask {
            self.rehash(self.size_mask + self.size_mask + 2);
        }

        let mut ideal_slot = ((hash_index as u32) & (self.size_mask as u32)) as i32;
        let mut slot = ideal_slot;
        self.set_element_count(self.element_count().wrapping_add(1));
        loop {
            let size_mask = self.size_mask;
            let entry = &mut self.elements[slot as usize];
            if entry.element.is_none() {
                break;
            }
            let entry_ideal_slot = (entry.hash_index & (size_mask as u32)) as i32;
            if ideal_slot >= entry_ideal_slot {
                slot = (slot + 1) & size_mask;
                continue;
            }

            let displaced_hash_index = entry.hash_index as i32;
            let displaced_element = entry.element.replace(element).unwrap();
            entry.hash_index = hash_index as u32;
            element = displaced_element;
            hash_index = displaced_hash_index;
            ideal_slot = entry_ideal_slot;
            slot = (slot + 1) & size_mask;
        }
        self.elements[slot as usize].element = Some(element);
        self.elements[slot as usize].hash_index = hash_index as u32;
    }

    pub fn remove_with_hash_index(&mut self, element: &T, hash_index: u32) -> T {
        let index = (hash_index & (self.size_mask as u32)) as i32;
        let mut slot = index;

        let stored: T;
        loop {
            let entry = &self.elements[slot as usize];
            let Some(entry_element) = &entry.element else {
                unreachable!();
            };
            if (entry.hash_index | ValueHash::TOUCH_BIT) != hash_index {
                slot = (slot + 1) & self.size_mask;
                continue;
            }
            if (self.are_equal)(entry_element, element) {
                stored = entry_element.clone();
                break;
            }
            slot = (slot + 1) & self.size_mask;
        }
        self.set_element_count(self.element_count().wrapping_sub(1));
        let mut free_slot = slot;

        let mut ideal_slot_of_last_element = self.size_mask;
        if self.elements[self.size_mask as usize].element.is_some() {
            ideal_slot_of_last_element = (self.elements[self.size_mask as usize].hash_index
                & (self.size_mask as u32)) as i32;
        }

        slot = (slot + 1) & self.size_mask;
        loop {
            let next_entry = &self.elements[slot as usize];
            if next_entry.element.is_none() {
                break;
            }
            let ideal_slot = (next_entry.hash_index & (self.size_mask as u32)) as i32;

            let mut keep = false;
            if slot > free_slot {
                if ideal_slot < ideal_slot_of_last_element {
                    if ideal_slot > free_slot {
                        keep = true;
                    }
                } else if ideal_slot == ideal_slot_of_last_element
                    && ideal_slot <= slot
                    && ideal_slot > free_slot
                {
                    keep = true;
                }
            } else {
                if free_slot != self.size_mask {
                    break;
                }
                if ideal_slot < ideal_slot_of_last_element {
                    keep = true;
                }
            }

            if !keep {
                self.elements[free_slot as usize] = self.elements[slot as usize].clone();
                free_slot = slot;
            }
            slot = (slot + 1) & self.size_mask;
        }
        self.elements[free_slot as usize].element = None;
        self.elements[free_slot as usize].hash_index = 0;

        stored
    }

    pub fn find_element(&self, element: &T, hash_index: u32) -> Option<T> {
        let mut slot = (hash_index & (self.size_mask as u32)) as i32;

        loop {
            let entry = &self.elements[slot as usize];
            let Some(entry_element) = &entry.element else {
                break;
            };
            if (entry.hash_index | ValueHash::TOUCH_BIT) != hash_index
                || !(self.are_equal)(entry_element, element)
            {
                slot = (slot + 1) & self.size_mask;
                continue;
            }
            return Some(entry_element.clone());
        }
        None
    }
}
