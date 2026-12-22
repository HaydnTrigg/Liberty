#[macro_export]
macro_rules! open_enum {
    ($(#[$meta:meta])* $vis:vis struct $name:ident($raw:ty) { $($variant:ident = $value:expr),* $(,)? }) => {
        $(#[$meta])*
        #[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Default)]
        #[repr(transparent)]
        $vis struct $name(pub $raw);

        #[allow(non_upper_case_globals)]
        impl $name {
            $(pub const $variant: $name = $name($value);)*
        }

        impl ::core::fmt::Display for $name {
            fn fmt(&self, formatter: &mut ::core::fmt::Formatter<'_>) -> ::core::fmt::Result {
                $(if self.0 == $value {
                    return formatter.write_str(stringify!($variant));
                })*
                write!(formatter, "{}", self.0)
            }
        }

        impl ::core::fmt::Debug for $name {
            fn fmt(&self, formatter: &mut ::core::fmt::Formatter<'_>) -> ::core::fmt::Result {
                ::core::fmt::Display::fmt(self, formatter)
            }
        }

        impl ::core::convert::From<$raw> for $name {
            fn from(value: $raw) -> Self {
                $name(value)
            }
        }

        impl ::core::convert::From<$name> for $raw {
            fn from(value: $name) -> Self {
                value.0
            }
        }
    };
}

#[macro_export]
macro_rules! open_flags {
    ($(#[$meta:meta])* $vis:vis struct $name:ident($raw:ty) { $($variant:ident = $value:expr),* $(,)? }) => {
        $(#[$meta])*
        #[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Default)]
        #[repr(transparent)]
        $vis struct $name(pub $raw);

        #[allow(non_upper_case_globals)]
        impl $name {
            $(pub const $variant: $name = $name($value);)*

            pub const fn bits(self) -> $raw {
                self.0
            }

            pub const fn contains(self, other: $name) -> bool {
                self.0 & other.0 == other.0
            }

            pub const fn intersects(self, other: $name) -> bool {
                self.0 & other.0 != 0
            }
        }

        impl ::core::fmt::Display for $name {
            fn fmt(&self, formatter: &mut ::core::fmt::Formatter<'_>) -> ::core::fmt::Result {
                let names: &[(&str, $raw)] = &[$((stringify!($variant), $value)),*];
                for &(name, value) in names {
                    if value == self.0 {
                        return formatter.write_str(name);
                    }
                }
                let mut sorted: ::std::vec::Vec<(&str, $raw)> = names.iter().copied().filter(|&(_, value)| value != 0).collect();
                sorted.sort_by(|left, right| right.1.cmp(&left.1));
                let mut remaining = self.0;
                let mut found: ::std::vec::Vec<(&str, $raw)> = ::std::vec::Vec::new();
                for (name, value) in sorted {
                    if remaining & value == value && value & !remaining == 0 && remaining != 0 {
                        remaining &= !value;
                        found.push((name, value));
                    }
                }
                if remaining != 0 || found.is_empty() {
                    return write!(formatter, "{}", self.0);
                }
                found.sort_by(|left, right| left.1.cmp(&right.1));
                let text: ::std::vec::Vec<&str> = found.iter().map(|&(name, _)| name).collect();
                formatter.write_str(&text.join(", "))
            }
        }

        impl ::core::fmt::Debug for $name {
            fn fmt(&self, formatter: &mut ::core::fmt::Formatter<'_>) -> ::core::fmt::Result {
                ::core::fmt::Display::fmt(self, formatter)
            }
        }

        impl ::core::convert::From<$raw> for $name {
            fn from(value: $raw) -> Self {
                $name(value)
            }
        }

        impl ::core::convert::From<$name> for $raw {
            fn from(value: $name) -> Self {
                value.0
            }
        }

        impl ::core::ops::BitOr for $name {
            type Output = $name;
            fn bitor(self, other: $name) -> $name {
                $name(self.0 | other.0)
            }
        }

        impl ::core::ops::BitOrAssign for $name {
            fn bitor_assign(&mut self, other: $name) {
                self.0 |= other.0;
            }
        }

        impl ::core::ops::BitAnd for $name {
            type Output = $name;
            fn bitand(self, other: $name) -> $name {
                $name(self.0 & other.0)
            }
        }

        impl ::core::ops::BitAndAssign for $name {
            fn bitand_assign(&mut self, other: $name) {
                self.0 &= other.0;
            }
        }

        impl ::core::ops::BitXor for $name {
            type Output = $name;
            fn bitxor(self, other: $name) -> $name {
                $name(self.0 ^ other.0)
            }
        }

        impl ::core::ops::BitXorAssign for $name {
            fn bitxor_assign(&mut self, other: $name) {
                self.0 ^= other.0;
            }
        }

        impl ::core::ops::Not for $name {
            type Output = $name;
            fn not(self) -> $name {
                $name(!self.0)
            }
        }
    };
}
