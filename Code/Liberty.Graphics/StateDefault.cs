using System;

namespace Liberty.Graphics;

internal readonly record struct StateDefault<TState>(TState State, string Key, StateValue Value) where TState : struct, Enum;
