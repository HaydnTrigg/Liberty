using System;

namespace Liberty.Client.Common;

public interface IFont
{
    string GetNickname();

    float GetFixedHeight();

    nint GetFontHandle();

    float GetCharWidth(char character);

    int GetHeight();

    int GetPixelHeight();

    TextSize GetSize(string? text, int length);

    int CountFit(uint width, string text, int length);

    void GetWidths(string text, int length, Span<int> widths);
}
