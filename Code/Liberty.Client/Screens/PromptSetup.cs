using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public sealed record PromptSetup(PromptKind Kind) : IWindowSetup;
