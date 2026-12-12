namespace Liberty.Client.Images;

public delegate void BigImageRenderCallback(uint texture, uint color, BigImageRectangle? destination, global::System.Span<BigImageUv> tileCoordinates);
