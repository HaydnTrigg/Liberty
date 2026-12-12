using System;
using Liberty.Client.Screens;
using static Liberty.Client.Common.FormattedStringIds;

namespace Liberty.Client.Common;

public static class FormattedStringExtensions
{
    public static int Format(this FormattedText self, ref string buffer, int count)
    {
        int start = 0;
        int end = count;
        if (end == start)
        {
            return 0;
        }

        char[] characters = new char[count];
        int position = start;
        characters[position] = '\0';
        buffer = "";
        if (self.StringId == 0)
        {
            return 0;
        }

        string format = "";
        ResourceStrings.Load(self.StringId, ref format, 4096);

        int formatIndex = 0;
        bool afterPercent = false;
        bool tooLong = true;
        while (position < end)
        {
            if (formatIndex == format.Length)
            {
                tooLong = false;
                break;
            }

            char valueType = format[formatIndex++];
            if (valueType == '%')
            {
                afterPercent = true;
                continue;
            }

            if (!afterPercent)
            {
                characters[position++] = valueType;
                if (position == end)
                {
                    tooLong = false;
                    break;
                }

                characters[position] = '\0';
                continue;
            }

            afterPercent = false;
            long indexNumber = 0;
            while (formatIndex < format.Length && char.IsAsciiDigit(format[formatIndex]))
            {
                indexNumber = Math.Min(indexNumber * 10 + format[formatIndex] - '0', int.MaxValue);
                formatIndex++;
            }

            byte index = (byte)indexNumber;

            int variant = -1;
            if (formatIndex + 1 < format.Length && format[formatIndex] == 'v' && char.IsAsciiDigit(format[formatIndex + 1]))
            {
                variant = format[formatIndex + 1] - '0';
                formatIndex += 2;
            }

            FormattedText.Argument? formatValue = self.FindArgument(index, valueType);
            if (formatValue == null)
            {
                continue;
            }

            uint value = formatValue.Value is uint bits ? bits : 0;
            switch (valueType)
            {
                case 's':
                    if (value != IdsNone)
                    {
                        ResourceStrings.Append(characters, ref position, end, value);
                    }
                    break;

                case 'd':
                    {
                        string number = "";
                        NeuroNetInventory.FormatNumber(ref number, (int)value, IdsNumberPrefix);
                        int length = number.Length;
                        if (position + length < end)
                        {
                            number.CopyTo(0, characters, position, length);
                            characters[position + length] = '\0';
                            position += length;
                        }
                    }
                    break;

                case 'S':
                    if (Universe.GetSystem(value) is Universe.StarSystem system)
                    {
                        ResourceStrings.Append(characters, ref position, end, system.GetName());
                    }
                    break;

                case 'B':
                    if (Universe.GetBase(value) is Universe.Base @base)
                    {
                        ResourceStrings.Append(characters, ref position, end, @base.GetName());
                    }
                    break;

                case 'R':
                    AppendReputationName((int)value, characters, ref position, end);
                    break;

                case 'F':
                    {
                        uint id = Reputation.GetName(value);
                        if (id == unchecked((uint)-1))
                        {
                            break;
                        }

                        if (variant < 0)
                        {
                            ResourceStrings.Append(characters, ref position, end, id);
                        }
                        else if (id - IdsFactionFirst < FactionCount)
                        {
                            ResourceStrings.Append(characters, ref position, end, FactionCount * (uint)variant + (id - IdsFactionFirst) + IdsFactionVariants);
                        }
                    }
                    break;

                case 'G':
                    if (GoodList.FindById(value) is GoodInfo good)
                    {
                        ResourceStrings.Append(characters, ref position, end, (uint)good.IdsName);
                    }
                    break;

                case 'N':
                    if (formatValue.Value != null)
                    {
                        ResourceStrings.Append(characters, ref position, end, ((FormattedText.NavigationMarker)formatValue.Value).IdsName);
                    }
                    break;

                case 'Z':
                    {
                        Universe.Zone? zone = Universe.GetZone(value);
                        if (zone != null)
                        {
                            uint name = zone.GetName();
                            if (variant < 0)
                            {
                                ResourceStrings.Append(characters, ref position, end, name);
                            }
                            else if (name - IdsZoneFirst < ZoneCount)
                            {
                                ResourceStrings.Append(characters, ref position, end, (uint)(200 * variant) + (name - IdsZoneFirst) + IdsZoneVariants);
                            }
                        }
                        else if (value < MapGridCells)
                        {
                            uint gridLetter = ((value >> 3) & 7) + IdsGridLetters;
                            uint gridDigit = (value & 7) + IdsGridDigits;
                            ResourceStrings.Append(characters, ref position, end, variant < 0 ? IdsSector : (uint)(200 * variant) + IdsSectorVariants);
                            ResourceStrings.Append(characters, ref position, end, IdsSpace);
                            ResourceStrings.Append(characters, ref position, end, gridDigit);
                            ResourceStrings.Append(characters, ref position, end, gridLetter);
                        }
                    }
                    break;

                case '!':
                    if (formatValue.Value != null)
                    {
                        FormattedText nested = (FormattedText)formatValue.Value;
                        string text = "";
                        int written = nested.Format(ref text, end - position);
                        global::System.MemoryExtensions.AsSpan(characters, position, written + 1).Clear();
                        text.CopyTo(global::System.MemoryExtensions.AsSpan(characters, position));
                        position += written;
                    }
                    break;

                case 'I':
                    if (value < DescriptionCount)
                    {
                        int variantIndex = variant > 0 ? variant : 0;
                        ResourceStrings.Append(characters, ref position, end, DescriptionCount * (uint)variantIndex + value + IdsInstallations);
                    }
                    break;

                case 'L':
                    if (value < DescriptionCount)
                    {
                        int variantIndex = variant > 0 ? variant : 0;
                        ResourceStrings.Append(characters, ref position, end, DescriptionCount * (uint)variantIndex + value + IdsLoot);
                    }
                    break;
            }
        }

        if (tooLong)
        {
            GameLog.Warning($"FormattedStringExtensions.Format: string {self.StringId} ({new string(characters, 0, position)}) was too long, please shorten");
        }

        if (position >= end)
        {
            position = end - 1;
        }

        buffer = new string(characters, 0, position);
        return position - start;
    }

    internal static void AppendReputationName(int reputation, char[] characters, ref int position, int end)
    {
        FormattedText first = new FormattedText();
        FormattedText last = new FormattedText();
        string? name = null;
        Reputation.Vibe.GetName(reputation, first, last, ref name);

        string buffer = "";
        if (name == null || name.Length == 0)
        {
            last.Format(ref buffer, 24);
            Reputation.Vibe.SetName(reputation, first, last, buffer);
            name = buffer;
        }

        uint room = (uint)(end - position - 1);
        int length = (int)(room < (uint)name.Length ? room : (uint)name.Length);
        name.CopyTo(0, characters, position, length);
        position += length;
        characters[position] = '\0';
    }
}
