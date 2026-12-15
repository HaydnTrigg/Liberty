using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public sealed record LoadSaveSetup(LoadSaveMode Mode) : IWindowSetup;
