namespace Liberty.Client.Interface;

public record struct KeyModifiers(bool Shift = false, bool Control = false, bool Alt = false)
{
    public readonly bool Includes(KeyModifiers other)
    {
        return (Shift || !other.Shift) && (Control || !other.Control) && (Alt || !other.Alt);
    }

    public readonly uint CensusValue => (Shift ? 0x01u : 0) + (Control ? 0x04u : 0) + (Alt ? 0x10u : 0);
}
