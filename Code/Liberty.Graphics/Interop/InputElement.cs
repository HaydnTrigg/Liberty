namespace Liberty.Graphics.Interop;

public readonly record struct InputElement(string SemanticName, uint SemanticIndex, DxgiFormat Format, uint InputSlot, uint AlignedByteOffset);
