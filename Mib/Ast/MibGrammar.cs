using System;

namespace SnmpSharpNet.Mib.Ast;

// The grammar is in MibGrammar.parlot.cs, a build-only file the Parlot source generator compiles into this method.
internal static partial class MibGrammar
{
    // Fails with the furthest position a mismatch reached; grammar errors throw MibGrammarException instead.
    internal static partial bool TryParseModule(
        string input,
        out ModuleDefinition value,
        out (int Offset, int Line, int Column) failure);
}

// Thrown by the generated parser's callbacks where the grammar expects a clause, ending the parse.
internal sealed class MibGrammarException(string reason, int offset) : Exception(reason)
{
    internal static T Throw<T>(string reason, int offset) => throw new MibGrammarException(reason, offset);

    public string Reason { get; } = reason;

    // Where the expected clause was missing, before any white space or comments.
    public int Offset { get; } = offset;
}
