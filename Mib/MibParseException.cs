using System;

namespace SnmpSharpNet.Mib;

/// <summary>
/// Thrown when MIB source text cannot be parsed.
/// </summary>
public sealed class MibParseException : FormatException
{
    internal MibParseException(string moduleName, string reason, int offset, int line, int column, string message)
        : base(message)
    {
        ModuleName = moduleName;
        Reason = reason;
        Offset = offset;
        Line = line;
        Column = column;
    }

    /// <summary>The module name or file hint passed to the parser.</summary>
    public string ModuleName { get; }

    /// <summary>Why the text could not be parsed, without location details.</summary>
    public string Reason { get; }

    /// <summary>The zero-based offset of the unexpected text in the MIB source.</summary>
    public int Offset { get; }

    /// <summary>The one-based line of <see cref="Offset"/>. Lines end at <c>\n</c>.</summary>
    public int Line { get; }

    /// <summary>The one-based column of <see cref="Offset"/>.</summary>
    public int Column { get; }
}
