using System;

namespace SnmpSharpNet.Mib.Ast;

/// <summary>
/// A slice of the MIB source text a syntax element was parsed from.
/// </summary>
/// <remarks>
/// The value keeps a reference to the parsed source. Equality and hashing compare the text, not its location.
/// </remarks>
public readonly struct MibText : IEquatable<MibText>, IEquatable<string>
{
    private readonly string? _source;

    /// <summary>Creates text that spans the whole of <paramref name="text"/>.</summary>
    public MibText(string text)
    {
        _source = text ?? throw new ArgumentNullException(nameof(text));
        Offset = 0;
        Length = text.Length;
    }

    /// <summary>Creates text that spans <paramref name="length"/> chars of <paramref name="source"/>, starting at <paramref name="offset"/>.</summary>
    public MibText(string source, int offset, int length)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        if ((uint)offset > (uint)source.Length) throw new ArgumentOutOfRangeException(nameof(offset));
        if ((uint)length > (uint)(source.Length - offset)) throw new ArgumentOutOfRangeException(nameof(length));

        _source = source;
        Offset = offset;
        Length = length;
    }

    /// <summary>The offset of the text in its source.</summary>
    public int Offset { get; }

    /// <summary>The number of chars in the text.</summary>
    public int Length { get; }

    public bool IsEmpty => Length == 0;

    public ReadOnlySpan<char> Span => _source is null ? default : _source.AsSpan(Offset, Length);

    public override string ToString() =>
        _source is null ? string.Empty
        : Offset == 0 && Length == _source.Length ? _source
        : _source.Substring(Offset, Length);

    public bool Equals(MibText other) => Span.SequenceEqual(other.Span);

    public bool Equals(string? other) => other is not null && Span.SequenceEqual(other.AsSpan());

    // Like string, only matches its own type, which keeps boxed equality symmetric and consistent with the hash.
    public override bool Equals(object? obj) => obj is MibText text && Equals(text);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = (int)2166136261;
            foreach (var c in Span)
            {
                hash = (hash ^ c) * 16777619;
            }

            return hash;
        }
    }

    public static bool operator ==(MibText left, MibText right) => left.Equals(right);
    public static bool operator !=(MibText left, MibText right) => !left.Equals(right);
    public static bool operator ==(MibText left, string? right) => left.Equals(right);
    public static bool operator !=(MibText left, string? right) => !left.Equals(right);
    public static bool operator ==(string? left, MibText right) => right.Equals(left);
    public static bool operator !=(string? left, MibText right) => !right.Equals(left);
}
