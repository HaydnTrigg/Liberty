using System;

namespace Liberty.Game.Common;

public class FormattedText
{
    public const int MaxNesting = 8;

    public class NavigationMarker
    {
        public const int Size = 20;

        public bool Equal(FormattedText.NavigationMarker marker)
        {
            return System == marker.System && IdsName == marker.IdsName && Position.Equal(marker.Position, 0.1f);
        }

        public SystemId System;
        public StringId IdsName;
        public Vector Position;

        public NavigationMarker Clone()
        {
            NavigationMarker copy = new NavigationMarker();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(NavigationMarker other)
        {
            System = other.System;
            IdsName = other.IdsName;
            Position = other.Position;
        }
    }

    public class Argument
    {
        public uint GetFlattenedSize()
        {
            uint size = 3;
            switch (Type)
            {
                case FormattedArgumentType.Text:
                    size += RequiredText.GetFlattenedSize();
                    break;
                case FormattedArgumentType.NavigationMarker:
                    size += NavigationMarker.Size;
                    break;
                default:
                    size += sizeof(uint);
                    break;
            }
            return size;
        }

        public FormattedText.Argument? Next;
        public uint Number;
        public StringId StringId
        {
            get => (StringId)Number;
            set => Number = (uint)value;
        }
        public FormattedText? Text;
        public FormattedText.NavigationMarker? Marker;
        public FormattedText RequiredText => Text ?? throw new InvalidOperationException("The value holds no nested text.");
        public FormattedText.NavigationMarker RequiredMarker => Marker ?? throw new InvalidOperationException("The value holds no navigation marker.");
        public FormattedArgumentType Type;
        public byte Index;

        public Argument Clone()
        {
            Argument copy = new Argument(default, 0, 0);
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Argument other)
        {
            FormattedText? oldText = Text;
            Next = other.Next;
            Number = other.Number;
            Text = other.Text?.Clone();
            Marker = other.Marker?.Clone();
            Type = other.Type;
            Index = other.Index;
            oldText?.Delete();
        }

        public Argument(FormattedArgumentType type, uint number, byte index)
        {
            Type = type;
            Number = number;
            Index = index;
        }

        public Argument(FormattedText text, byte index)
        {
            Type = FormattedArgumentType.Text;
            Text = text;
            Index = index;
        }

        public Argument(FormattedText.NavigationMarker marker, byte index)
        {
            Type = FormattedArgumentType.NavigationMarker;
            Marker = marker;
            Index = index;
        }

        public Argument(global::System.ReadOnlySpan<byte> flattened, ref int size)
        {
            Next = null;
            size = ReadFlattened(flattened);
        }

        protected virtual void Destruct()
        {
            Text?.Delete();
        }

        public void Delete() => Destruct();

        public bool Equal(FormattedText.Argument other)
        {
            if (Type != other.Type)
            {
                return false;
            }
            switch (Type)
            {
                case FormattedArgumentType.NavigationMarker:
                    return RequiredMarker.Equal(other.RequiredMarker);
                case FormattedArgumentType.Text:
                    return RequiredText.Equal(other.RequiredText);
                default:
                    return Number == other.Number;
            }
        }

        public uint Flatten(global::System.Span<byte> buffer, uint size)
        {
            if (GetFlattenedSize() > size)
            {
                return 0;
            }
            global::System.Span<byte> output = buffer;
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(output, (ushort)Type);
            output[2] = Index;
            uint written = 3;
            switch (Type)
            {
                case FormattedArgumentType.Text:
                    written += (uint)RequiredText.Flatten(output[3..], size - 3);
                    break;
                case FormattedArgumentType.NavigationMarker:
                    {
                        NavigationMarker marker = RequiredMarker;
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(output[3..], marker.System.Value);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(output[7..], (uint)marker.IdsName);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(output[11..], marker.Position.X);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(output[15..], marker.Position.Y);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(output[19..], marker.Position.Z);
                        written += NavigationMarker.Size;
                    }
                    break;
                default:
                    global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(output[3..], Number);
                    written += sizeof(uint);
                    break;
            }
            return written;
        }

        private int ReadFlattened(global::System.ReadOnlySpan<byte> flattened)
        {
            global::System.ReadOnlySpan<byte> input = flattened;
            Type = (FormattedArgumentType)global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(input);
            Index = input[2];
            switch (Type)
            {
                case FormattedArgumentType.Text:
                    {
                        Text = new FormattedText();
                        return Text.Unflatten(input[3..], 0) + 3;
                    }
                case FormattedArgumentType.NavigationMarker:
                    {
                        NavigationMarker marker = new NavigationMarker();
                        marker.System = new SystemId(global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(input[3..]));
                        marker.IdsName = (StringId)global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(input[7..]);
                        marker.Position = global::System.Runtime.InteropServices.MemoryMarshal.Read<Vector>(input[11..]);
                        Marker = marker;
                        return 3 + NavigationMarker.Size;
                    }
                default:
                    Number = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(input[3..]);
                    return 3 + sizeof(uint);
            }
        }
    }

    public FormattedText()
    {
        Arguments = null;
        StringId = StringId.None;
        NavigationMarkers = 0;
        Systems = 0;
        Bases = 0;
        Strings = 0;
        Goods = 0;
        Ints = 0;
        ReputationInstances = 0;
        ReputationGroups = 0;
        Zones = 0;
        FormattedTexts = 0;
        Installations = 0;
        Loots = 0;
    }

    public void Clear()
    {
        Destroy();
        Zero();
    }

    public uint GetFlattenedSize()
    {
        uint size = 6;
        for (Argument? argument = Arguments; argument != null; argument = argument.Next)
        {
            size += argument.GetFlattenedSize();
        }
        return size;
    }

    public FormattedText.Argument? FindArgument(byte index, FormattedArgumentType type)
    {
        for (Argument? argument = Arguments; argument != null; argument = argument.Next)
        {
            if (argument.Type == type && argument.Index == index)
            {
                return argument;
            }
        }
        return null;
    }

    public FormattedText.Argument? Arguments;
    public StringId StringId;

    public byte NavigationMarkers;
    public byte Systems;
    public byte Bases;
    public byte Strings;
    public byte Goods;
    public byte Ints;
    public byte ReputationInstances;
    public byte ReputationGroups;
    public byte Zones;
    public byte FormattedTexts;
    public byte Installations;
    public byte Loots;

    public FormattedText Clone()
    {
        FormattedText copy = new FormattedText();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(FormattedText other)
    {
        StringId = other.StringId;
        CopyValues(other.Arguments);
        ReputationGroups = other.ReputationGroups;
        ReputationInstances = other.ReputationInstances;
        NavigationMarkers = other.NavigationMarkers;
        Systems = other.Systems;
        Bases = other.Bases;
        Strings = other.Strings;
        Goods = other.Goods;
        Ints = other.Ints;
        Zones = other.Zones;
        FormattedTexts = other.FormattedTexts;
        Installations = other.Installations;
        Loots = other.Loots;
    }

    public void Zero()
    {
        Arguments = null;
        StringId = StringId.None;
        NavigationMarkers = 0;
        Systems = 0;
        Bases = 0;
        Strings = 0;
        Goods = 0;
        Ints = 0;
        ReputationInstances = 0;
        ReputationGroups = 0;
        Zones = 0;
        FormattedTexts = 0;
        Installations = 0;
        Loots = 0;
    }

    internal static int FlattenedSize(global::System.ReadOnlySpan<byte> flattened, uint size, int depth = 0)
    {
        if (size < 6)
        {
            return -1;
        }
        ushort count;
        count = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(flattened[4..]);
        uint read = 6;
        for (int argumentIndex = 0; argumentIndex < count; argumentIndex++)
        {
            if (size - read < 3)
            {
                return -1;
            }
            FormattedArgumentType type = (FormattedArgumentType)global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(flattened[(int)read..]);
            read += 3;
            int bytes = sizeof(uint);
            if (type == FormattedArgumentType.Text)
            {
                bytes = depth < FormattedText.MaxNesting ? FlattenedSize(flattened[(int)read..], size - read, depth + 1) : -1;
            }
            else if (type == FormattedArgumentType.NavigationMarker)
            {
                bytes = FormattedText.NavigationMarker.Size;
            }
            if (bytes < 0 || size - read < (uint)bytes)
            {
                return -1;
            }
            read += (uint)bytes;
        }
        return (int)read;
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public bool Equal(FormattedText other)
    {
        if (StringId != other.StringId)
        {
            return false;
        }
        Argument? argument = Arguments;
        Argument? otherArgument = other.Arguments;
        while (argument != null && otherArgument != null)
        {
            if (!argument.Equal(otherArgument))
            {
                return false;
            }
            argument = argument.Next;
            otherArgument = otherArgument.Next;
        }
        return argument == otherArgument;
    }

    public void Append(FormattedText.Argument? value)
    {
        if (value == null)
        {
            return;
        }
        if (Arguments == null)
        {
            Arguments = value;
            return;
        }
        Argument link = Arguments;
        while (link.Next != null)
        {
            link = link.Next;
        }
        link.Next = value;
    }

    public void AppendNavigationMarker(FormattedText.NavigationMarker marker)
    {
        Append(new Argument(marker.Clone(), NavigationMarkers++));
    }

    public void AppendSystem(SystemId system)
    {
        Append(new Argument(FormattedArgumentType.System, system.Value, Systems++));
    }

    public void AppendBase(BaseId @base)
    {
        Append(new Argument(FormattedArgumentType.Base, @base.Value, Bases++));
    }

    public void AppendString(StringId stringId)
    {
        Append(new Argument(FormattedArgumentType.String, (uint)stringId, Strings++));
    }

    public void AppendGood(GoodId good)
    {
        Append(new Argument(FormattedArgumentType.Good, good.Value, Goods++));
    }

    public void AppendInt(uint number)
    {
        Append(new Argument(FormattedArgumentType.Int, number, Ints++));
    }

    public void AppendReputationInstance(int vibe)
    {
        Append(new Argument(FormattedArgumentType.ReputationInstance, (uint)vibe, ReputationInstances++));
    }

    public void AppendReputationGroup(ReputationGroupId group)
    {
        Append(new Argument(FormattedArgumentType.ReputationGroup, group.Value, ReputationGroups++));
    }

    public void AppendZoneId(uint zone)
    {
        Append(new Argument(FormattedArgumentType.Zone, zone, Zones++));
    }

    public void AppendFormattedText(FormattedText text)
    {
        Append(new Argument(text.Clone(), FormattedTexts++));
    }

    public void AppendInstallation(int installation)
    {
        Append(new Argument(FormattedArgumentType.Installation, (uint)installation, Installations++));
    }

    public void AppendLoot(int loot)
    {
        Append(new Argument(FormattedArgumentType.Loot, (uint)loot, Loots++));
    }

    public void BeginMadLib(StringId stringId)
    {
        StringId = stringId;
    }

    public void Destroy()
    {
        Argument? value = Arguments;
        while (value != null)
        {
            Argument? next = value.Next;
            value.Delete();
            value = next;
        }
        Arguments = null;
    }

    private void CopyValues(FormattedText.Argument? first)
    {
        Argument? copies = null;
        Argument? link = null;
        for (Argument? value = first; value != null; value = value.Next)
        {
            Argument copy = value.Clone();
            if (link == null)
            {
                copies = copy;
            }
            else
            {
                link.Next = copy;
            }
            link = copy;
        }
        Destroy();
        Arguments = copies;
    }

    public int Flatten(global::System.Span<byte> buffer, uint size)
    {
        if (GetFlattenedSize() > size)
        {
            return 0;
        }
        global::System.Span<byte> output = buffer;
        uint left = size;

        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(output, (uint)StringId);
        output = output[4..];
        left -= 4;

        ushort count = 0;
        for (Argument? value = Arguments; value != null; value = value.Next)
        {
            count++;
        }
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(output, count);
        output = output[2..];
        left -= 2;

        for (Argument? value = Arguments; value != null; value = value.Next)
        {
            uint written = value.Flatten(output, left);
            output = output[(int)written..];
            left -= written;
        }
        return (int)(size - left);
    }

    public int Unflatten(global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        Clear();
        if (buffer.IsEmpty)
        {
            return 0;
        }
        if (size != 0 && FlattenedSize(buffer, size) < 0)
        {
            return (int)size;
        }

        global::System.ReadOnlySpan<byte> input = buffer;
        StringId = (StringId)global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(input);
        input = input[4..];
        ushort count;
        count = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(input);
        input = input[2..];

        Argument? link = null;
        for (int argumentIndex = 0; argumentIndex < count; argumentIndex++)
        {
            int read = 0;
            Argument argument = new Argument(input, ref read);
            if (link == null)
            {
                Arguments = argument;
            }
            else
            {
                link.Next = argument;
            }
            input = input[read..];
            link = argument;
        }
        return buffer.Length - input.Length;
    }
}
