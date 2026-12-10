using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Liberty.Files.Ini;

namespace Liberty.Game.Runtime;

public static class CRuntime
{
    public const int RAND_MAX = 0x7FFF;

    public const int INT_MAX = int.MaxValue;

    public const int INT_MIN = int.MinValue;

    public const int MAX_PATH = 260;

    [ThreadStatic]
    private static uint randState;

    [ThreadStatic]
    private static bool randSeeded;

    [ThreadStatic]
    private static string? tokenText;

    [ThreadStatic]
    private static int tokenNext;

    private static readonly Encoding AnsiEncoding = Encoding.Latin1;

    private static readonly Encoding AcpEncoding = CreateAcpEncoding();

    public static readonly IComparer<string> AnsiOrder = Comparer<string>.Create(StrCmp);

    public static readonly IComparer<string> StrICmpOrder = Comparer<string>.Create((left, right) => StrICmp(left, right));

    public static int rand()
    {
        if (!randSeeded)
        {
            randState = 1;
            randSeeded = true;
        }
        randState = unchecked(randState * 214013 + 2531011);
        return (int)((randState >> 16) & RAND_MAX);
    }

    public static void srand(uint seed)
    {
        randState = seed;
        randSeeded = true;
    }

    public static char CharAt(string text, int index) => (uint)index < (uint)text.Length ? text[index] : '\0';

    public static byte[] Ansi(string text) => AnsiEncoding.GetBytes(text);

    public static string FromAnsi(ReadOnlySpan<byte> bytes) => AnsiEncoding.GetString(CNumbers.CString(bytes));

    public static byte AnsiByte(char character) => character <= 0xFF ? (byte)character : (byte)'?';

    public static char FromAnsiByte(byte value) => (char)value;

    public static string AcpToWide(ReadOnlySpan<byte> bytes) => AcpEncoding.GetString(CNumbers.CString(bytes));

    public static byte[] WideToAcp(string text) => AcpEncoding.GetBytes(text);

    public static int StrCmp(string? left, string? right)
    {
        left ??= "";
        right ??= "";
        int length = Math.Min(left.Length, right.Length);
        for (int index = 0; index < length; index++)
        {
            int difference = AnsiByte(left[index]) - AnsiByte(right[index]);
            if (difference != 0)
            {
                return difference < 0 ? -1 : 1;
            }
        }
        return left.Length.CompareTo(right.Length);
    }

    public static int WcsCmp(string? left, string? right) => Math.Sign(string.CompareOrdinal(left ?? "", right ?? ""));

    public static int StrICmp(string? left, string? right) => IgnoreCaseDifference(left, right, int.MaxValue);

    public static int StrICmp(string? left, string? right, int count)
    {
        int difference = IgnoreCaseDifference(left, right, count);
        return Environment.Is64BitProcess ? difference : Math.Sign(difference);
    }

    public static int WcsICmp(string? left, string? right) => WcsICmp(left, right, int.MaxValue);

    public static int WcsICmp(string? left, string? right, int count)
    {
        left ??= "";
        right ??= "";
        for (int index = 0; index < count; index++)
        {
            int f = AsciiLower(index < left.Length ? left[index] : 0);
            int l = AsciiLower(index < right.Length ? right[index] : 0);
            if (f == 0 || f != l)
            {
                return f - l;
            }
        }
        return 0;
    }

    public static int tolower(int c) => AsciiLower(c);

    public static int toupper(int c) => c is >= 'a' and <= 'z' ? c - ('a' - 'A') : c;

    public static char tolower(char c) => (char)AsciiLower(c);

    public static char toupper(char c) => (char)toupper((int)c);

    public static bool isdigit(int c) => c is >= '0' and <= '9';

    public static bool isxdigit(int c) => isdigit(c) || c is >= 'a' and <= 'f' or >= 'A' and <= 'F';

    public static bool isalpha(int c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    public static bool isalnum(int c) => isalpha(c) || isdigit(c);

    public static bool isupper(int c) => c is >= 'A' and <= 'Z';

    public static bool islower(int c) => c is >= 'a' and <= 'z';

    public static bool isspace(int c) => c == ' ' || c is >= '\t' and <= '\r';

    public static bool ispunct(int c) => c is > ' ' and < 0x7F && !isalnum(c);

    public static bool isprint(int c) => c is >= ' ' and < 0x7F;

    public static bool iscntrl(int c) => c is >= 0 and < ' ' or 0x7F;

    public static int atoi(string? text) => strtol(text, out _, 10);

    public static int _wtoi(string? text) => atoi(text);

    public static double atof(string? text)
    {
        double value = text is null ? 0.0 : CNumbers.Atof(Ansi(text));
        if (!double.IsNaN(value))
        {
            return value;
        }
        string rest = text!.TrimStart(' ', '\t', '\n', '\v', '\f', '\r');
        bool negative = rest.StartsWith('-');
        rest = rest.TrimStart('+', '-');
        if (rest.Length >= 8 && StrICmp(rest[3..8], "(ind)", 5) == 0)
        {
            return BitConverter.Int64BitsToDouble(unchecked((long)0xFFF8000000000000));
        }
        if (rest.Length >= 9 && StrICmp(rest[3..9], "(snan)", 6) == 0)
        {
            return BitConverter.Int64BitsToDouble(unchecked((long)(negative ? 0xFFF0000000000001 : 0x7FF0000000000001)));
        }
        return value;
    }

    public static int strtol(string? text, out int end, int radix)
    {
        (ulong magnitude, bool negative, bool overflow) = ParseInteger(text, out end, radix);
        if (overflow || (!negative && magnitude > int.MaxValue) || (negative && magnitude > 0x80000000UL))
        {
            return negative ? int.MinValue : int.MaxValue;
        }
        return negative ? (int)(0 - (long)magnitude) : (int)magnitude;
    }

    public static int strtol(string? text, int radix) => strtol(text, out _, radix);

    public static uint strtoul(string? text, out int end, int radix)
    {
        (ulong magnitude, bool negative, bool overflow) = ParseInteger(text, out end, radix);
        if (overflow || magnitude > uint.MaxValue)
        {
            return uint.MaxValue;
        }
        return negative ? unchecked((uint)(0 - (uint)magnitude)) : (uint)magnitude;
    }

    public static uint strtoul(string? text, int radix) => strtoul(text, out _, radix);

    public static int StrCmp(string? left, string? right, int count)
    {
        left ??= "";
        right ??= "";
        return StrCmp(left.Length > count ? left[..count] : left, right.Length > count ? right[..count] : right);
    }

    public static int WcsCmp(string? left, string? right, int count) =>
        Math.Sign(string.CompareOrdinal(left ?? "", 0, right ?? "", 0, Math.Max(count, 0)));

    public static string _strlwr(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        for (int index = 0; index < span.Length; index++)
        {
            span[index] = (char)AsciiLower(source[index]);
        }
    });

    public static string _strupr(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        for (int index = 0; index < span.Length; index++)
        {
            span[index] = (char)toupper((int)source[index]);
        }
    });

    public static string _wcslwr(string text) => _strlwr(text);

    public static bool iswspace(int c) => c is >= 0 and <= 0xFFFF && (char.IsWhiteSpace((char)c) || c == 0x180E);

    public static bool iswdigit(int c) => c is 0xB2 or 0xB3 or 0xB9 || (c is >= 0 and <= 0xFFFF && char.IsDigit((char)c));

    public static string? strtok(string? text, string delimiters) => NextToken(text, delimiters, out _);

    public static string? strtok(ref string text, string delimiters)
    {
        string? token = NextToken(text, delimiters, out int end);
        if (token != null)
        {
            text = text[..end];
        }
        return token;
    }

    public static string _itoa(int value, int radix) =>
        radix == 10 && value < 0 ? "-" + _ultoa(unchecked((uint)(0 - (long)value)), radix) : _ultoa(unchecked((uint)value), radix);

    public static string _ultoa(uint value, int radix)
    {
        Span<char> digits = stackalloc char[32];
        int index = digits.Length;
        do
        {
            uint digit = value % (uint)radix;
            digits[--index] = (char)(digit < 10 ? '0' + digit : 'a' + digit - 10);
            value /= (uint)radix;
        }
        while (value != 0);
        return new string(digits[index..]);
    }

    public static int LegacyAtoi(string text) => CNumbers.LegacyAtoi(Ansi(text));

    public static int LegacyFtol(double value) => CNumbers.LegacyFtol(value);

    public static string LegacyExponent(string text)
    {
        int exponent = text.IndexOf('e');
        if (exponent < 0 || (CharAt(text, exponent + 1) != '-' && CharAt(text, exponent + 1) != '+'))
        {
            return text;
        }
        int digits = exponent + 2;
        int count = 0;
        while (isdigit(CharAt(text, digits + count)))
        {
            count++;
        }
        return count < 3 ? text[..digits] + new string('0', 3 - count) + text[digits..] : text;
    }

    public static string LegacyFormatG(double value) => LegacyExponent(CFormat.Sprintf("%g", value));

    public static string _makepath(string? drive, string? dir, string? fname, string? ext)
    {
        StringBuilder path = new();
        if (!string.IsNullOrEmpty(drive))
        {
            path.Append(drive[0]).Append(':');
        }
        if (!string.IsNullOrEmpty(dir))
        {
            path.Append(dir);
            if (dir[^1] is not '\\' and not '/')
            {
                path.Append('\\');
            }
        }
        path.Append(fname);
        if (!string.IsNullOrEmpty(ext))
        {
            if (ext[0] != '.')
            {
                path.Append('.');
            }
            path.Append(ext);
        }
        return path.ToString();
    }

    public static void _splitpath(string path, out string drive, out string dir, out string fname, out string ext)
    {
        int start = path.Length >= 2 && path[1] == ':' ? 2 : 0;
        drive = path[..start];
        int name = path.LastIndexOfAny(['\\', '/']) + 1;
        if (name < start)
        {
            name = start;
        }
        dir = path[start..name];
        int dot = path.LastIndexOf('.');
        if (dot < name)
        {
            dot = path.Length;
        }
        fname = path[name..dot];
        ext = path[dot..];
    }

    public static string? _fullpath(string path, int size)
    {
        string full;
        try
        {
            full = System.IO.Path.GetFullPath(path.Length == 0 ? "." : path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or System.IO.PathTooLongException)
        {
            return null;
        }
        return full.Length < size ? full : null;
    }

    public static int _access(string path, int mode)
    {
        System.IO.FileAttributes attributes;
        try
        {
            attributes = System.IO.File.GetAttributes(path);
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            return -1;
        }
        bool readOnlyFile = (attributes & (System.IO.FileAttributes.ReadOnly | System.IO.FileAttributes.Directory)) ==
            System.IO.FileAttributes.ReadOnly;
        return (mode & 2) != 0 && readOnlyFile ? -1 : 0;
    }

    public static int _mkdir(string path)
    {
        string? parent = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
        if (System.IO.Path.Exists(path) || (parent != null && !System.IO.Directory.Exists(parent)))
        {
            return -1;
        }
        return Try(() => System.IO.Directory.CreateDirectory(path));
    }

    public static int _rmdir(string path) => Try(() => System.IO.Directory.Delete(path, recursive: false));

    public static int _unlink(string path) =>
        System.IO.File.Exists(path) ? Try(() => System.IO.File.Delete(path)) : -1;

    public static int rename(string oldName, string newName)
    {
        if (System.IO.Path.Exists(newName))
        {
            return -1;
        }
        if (System.IO.Directory.Exists(oldName))
        {
            return Try(() => System.IO.Directory.Move(oldName, newName));
        }
        return System.IO.File.Exists(oldName) ? Try(() => System.IO.File.Move(oldName, newName)) : -1;
    }

    public static bool CopyFile(string existingName, string newName, bool failIfExists) =>
        Try(() => System.IO.File.Copy(existingName, newName, overwrite: !failIfExists)) == 0;

    public static uint GetTickCount() => unchecked((uint)Environment.TickCount64);

    public static DateTime GetLocalTime()
    {
        DateTime now = DateTime.Now;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
    }

    public static FILETIME SystemTimeToFileTime(DateTime time) =>
        new(DateTime.SpecifyKind(time, DateTimeKind.Utc).ToFileTimeUtc());

    public static DateTime FileTimeToSystemTime(in FILETIME time) =>
        DateTime.SpecifyKind(DateTime.FromFileTimeUtc(time.ToInt64()), DateTimeKind.Unspecified);

    public static int CompareFileTime(in FILETIME left, in FILETIME right) =>
        ((ulong)left.ToInt64()).CompareTo((ulong)right.ToInt64()) switch { < 0 => -1, > 0 => 1, _ => 0 };

    public static string _strdate() => DateTime.Now.ToString("MM'/'dd'/'yy", CultureInfo.InvariantCulture);

    public static string _strtime() => DateTime.Now.ToString("HH':'mm':'ss", CultureInfo.InvariantCulture);

    public static string GetShortDate(DateTime time) =>
        time.ToString(CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern, CultureInfo.CurrentCulture);

    public static string GetShortTime24(DateTime time)
    {
        string pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Replace('h', 'H').Replace("t", "").Trim();
        return time.ToString(pattern, CultureInfo.CurrentCulture);
    }

    private static readonly long ClockStart = System.Diagnostics.Stopwatch.GetTimestamp();

    public static int clock() => (int)System.Diagnostics.Stopwatch.GetElapsedTime(ClockStart).TotalMilliseconds;

    public static double modf(double x, out double whole)
    {
        whole = Math.Truncate(x);
        return double.IsInfinity(x) ? Math.CopySign(0.0, x) : Math.CopySign(x - whole, x);
    }

    public static bool iswcntrl(int c) =>
        c is >= 0 and <= 0x1F or >= 0x7F and <= 0x9F or 0xAD or >= 0x600 and <= 0x603 or 0x6DD or 0x70F or 0x17B4 or 0x17B5 or
            >= 0x200B and <= 0x200F or >= 0x202A and <= 0x202E or >= 0x2060 and <= 0x2064 or >= 0x206A and <= 0x206F or 0xFEFF or
            >= 0xFFF9 and <= 0xFFFB;

    public static int strspn(ReadOnlySpan<char> text, string set)
    {
        int count = 0;
        while (count < text.Length && text[count] != '\0' && set.Contains(text[count]))
        {
            count++;
        }
        return count;
    }

    public const int _P_WAIT = 0;

    public static int _spawnl(int mode, string path, string arg0)
    {
        if (mode != _P_WAIT)
        {
            throw new NotSupportedException("_spawnl: _P_WAIT only");
        }
        try
        {
            using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(System.IO.Path.GetFullPath(path)) { UseShellExecute = false });
            if (process == null)
            {
                return -1;
            }
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return -1;
        }
    }

    public static bool CreateProcess(string application)
    {
        try
        {
            using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(application) { UseShellExecute = false });
            return process != null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public static bool DACOM_GetDllVersion(string path, ref uint out_major, ref uint out_minor, ref uint out_build)
    {
        out_major = 0;
        out_minor = 0;
        out_build = 0;

        if (!System.IO.File.Exists(path))
        {
            return false;
        }

        System.Diagnostics.FileVersionInfo info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
        if (info.FileVersion == null && info.ProductVersion == null && info.ProductMajorPart == 0 && info.ProductMinorPart == 0 &&
            info.ProductBuildPart == 0 && info.ProductPrivatePart == 0)
        {
            return false;
        }

        out_major = (uint)info.ProductMajorPart;
        out_minor = (uint)info.ProductMinorPart;
        out_build = (uint)info.ProductPrivatePart;
        return true;
    }

    public static uint GetEnvironmentVariable(string name, ref string buffer, int size)
    {
        string? value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrEmpty(value))
        {
            return 0;
        }
        if (value.Length < size)
        {
            buffer = value;
            return (uint)value.Length;
        }
        return (uint)value.Length + 1;
    }

    public static bool RegDeleteKey(Microsoft.Win32.RegistryKey parent, string name)
    {
        try
        {
            parent.DeleteSubKey(name, throwOnMissingSubKey: true);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or UnauthorizedAccessException or
            System.IO.IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    public const uint INADDR_NONE = 0xFFFFFFFF;

    public static uint inet_addr(string text)
    {
        if (System.Net.IPAddress.TryParse(text, out System.Net.IPAddress? address) &&
            address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return BitConverter.ToUInt32(address.GetAddressBytes(), 0);
        }
        return INADDR_NONE;
    }

    private static int IgnoreCaseDifference(string? left, string? right, int count)
    {
        left ??= "";
        right ??= "";
        for (int index = 0; index < count; index++)
        {
            int f = AsciiLower(index < left.Length ? AnsiByte(left[index]) : 0);
            int l = AsciiLower(index < right.Length ? AnsiByte(right[index]) : 0);
            if (f == 0 || f != l)
            {
                return f - l;
            }
        }
        return 0;
    }

    private static string? NextToken(string? text, string delimiters, out int end)
    {
        if (text != null)
        {
            tokenText = text;
            tokenNext = 0;
        }
        end = 0;
        string? source = tokenText;
        if (source == null)
        {
            return null;
        }
        int index = tokenNext;
        while (index < source.Length && delimiters.Contains(source[index]))
        {
            index++;
        }
        if (index >= source.Length)
        {
            tokenText = null;
            return null;
        }
        int start = index;
        while (index < source.Length && !delimiters.Contains(source[index]))
        {
            index++;
        }
        end = index;
        tokenNext = index < source.Length ? index + 1 : index;
        return source[start..index];
    }

    private static int Try(Action operation)
    {
        try
        {
            operation();
            return 0;
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            return -1;
        }
    }

    private static bool IsFileError(Exception exception) =>
        exception is System.IO.IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private static int AsciiLower(int c) => c is >= 'A' and <= 'Z' ? c + ('a' - 'A') : c;

    private static (ulong Magnitude, bool Negative, bool Overflow) ParseInteger(string? text, out int end, int radix)
    {
        end = 0;
        if (text is null || radix is < 0 or 1 or > 36)
        {
            return (0, false, false);
        }
        int index = 0;
        while (index < text.Length && isspace(text[index]))
        {
            index++;
        }
        bool negative = false;
        if (index < text.Length && text[index] is '-' or '+')
        {
            negative = text[index] == '-';
            index++;
        }
        bool prefixed = (radix is 0 or 16) && CharAt(text, index) == '0' && (CharAt(text, index + 1) | 0x20) == 'x';
        if (radix == 0)
        {
            radix = prefixed ? 16 : CharAt(text, index) == '0' ? 8 : 10;
        }
        if (prefixed)
        {
            index += 2;
        }
        int start = index;
        ulong magnitude = 0;
        bool overflow = false;
        while (index < text.Length && DigitValue(text[index]) < radix)
        {
            magnitude = magnitude * (ulong)radix + (ulong)DigitValue(text[index]);
            if (magnitude > uint.MaxValue)
            {
                overflow = true;
                magnitude = uint.MaxValue + 1UL;
            }
            index++;
        }
        if (index == start)
        {
            return (0, false, false);
        }
        end = index;
        return (magnitude, negative, overflow);
    }

    private static int DigitValue(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'z' => c - 'a' + 10,
        >= 'A' and <= 'Z' => c - 'A' + 10,
        _ => 99,
    };

    private static Encoding CreateAcpEncoding()
    {
        Encoding? encoding = CodePagesEncodingProvider.Instance.GetEncoding(0);
        return encoding ?? Encoding.Latin1;
    }
}
