using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SnmpSharpNet.Mib.Ast;

namespace SnmpSharpNet.Mib;

public class MibConstructionException(string moduleName, Exception innerException)
    : Exception($"Failed to construct MIB module '{moduleName}'", innerException)
{
    public string ModuleName => moduleName;
}

public static class MibParser
{
    /// <summary>Parses MIB source text into an AST.</summary>
    /// <exception cref="MibParseException">The text is not a valid MIB module.</exception>
    public static ModuleDefinition ParseAst(string contents, string moduleHint = "?")
    {
        if (contents is null) throw new ArgumentNullException(nameof(contents));

        int failureOffset;
        string? reason = null;
        try
        {
            if (MibGrammar.TryParseModule(contents, out var module, out (int Offset, int Line, int Column) failure))
            {
                return module;
            }

            failureOffset = failure.Offset;
        }
        catch (MibGrammarException e)
        {
            failureOffset = e.Offset;
            reason = e.Reason;
        }

        throw CreateParseException(contents, moduleHint, failureOffset, reason);
    }

    private static MibParseException CreateParseException(string contents, string moduleHint, int failureOffset, string? reason)
    {
        var offset = SkipTrivia(contents, failureOffset);
        reason ??= offset == contents.Length ? "Unexpected end of input" : "Unexpected input";

        var (line, column) = GetLineAndColumn(contents, offset);
        var next = contents.Substring(offset, Math.Min(32, contents.Length - offset))
            .Replace("\r", "\\r")
            .Replace("\n", "\\n");
        return new MibParseException(
            moduleHint,
            reason,
            offset,
            line,
            column,
            $"Failed to parse MIB module '{moduleHint}' at ({line}:{column}): {reason}. Next: '{next}'");
    }

    // Moves past the white space and "--" comments that precede the unexpected token.
    private static int SkipTrivia(string contents, int offset)
    {
        while (offset < contents.Length)
        {
            if (char.IsWhiteSpace(contents[offset]))
            {
                offset++;
            }
            else if (offset + 1 < contents.Length && contents[offset] == '-' && contents[offset + 1] == '-')
            {
                var end = contents.IndexOf('\n', offset);
                offset = end < 0 ? contents.Length : end;
            }
            else
            {
                break;
            }
        }

        return offset;
    }

    // One-based like Parlot positions: only '\n' ends a line.
    private static (int Line, int Column) GetLineAndColumn(string contents, int offset)
    {
        var line = 1;
        var lineStart = 0;
        for (var index = contents.IndexOf('\n'); index >= 0 && index < offset; index = contents.IndexOf('\n', index + 1))
        {
            line++;
            lineStart = index + 1;
        }

        return (line, offset - lineStart + 1);
    }

    public static MibModule ParseModule(
        string contents, string moduleHint = "?",
        IReadOnlyDictionary<string, IMibThatExports>? importables = null
    )
    {
        return new MibModule(ParseAst(contents, moduleHint), importables ?? BuiltinMib.All);
    }


    /// <summary>Parses the MIB module in the file at <paramref name="path"/> into an AST.</summary>
    public static ModuleDefinition ParseAstFile(string path) =>
        ParseAst(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));

    /// <summary>
    /// Resolves a set of module ASTs (for example source-generated ones combined with MIBs loaded at runtime)
    /// into <see cref="MibModule"/>s. Modules are keyed by their identifier; when several ASTs share an
    /// identifier the last one wins, which allows runtime-loaded modules to replace earlier ones.
    /// </summary>
    public static Dictionary<string, MibModule> ParseModules(IEnumerable<ModuleDefinition> asts)
    {
        var byName = new Dictionary<string, ModuleDefinition>();
        foreach (var ast in asts)
        {
            byName[ast.Identifier.ToString()] = ast;
        }

        return ParseModules(byName);
    }

    public static Dictionary<string, MibModule> ParseModules(
        IReadOnlyDictionary<string, ModuleDefinition> asts
    )
    {
        // Builtin modules don't need to be ordered, unless they are overridden by a supplied module
        var orderedAsts = TopologicalSort(
            asts,
            mod => mod.Dependencies.Where(dep => !BuiltinMib.All.ContainsKey(dep) || asts.ContainsKey(dep))
        );

        var cache = BuiltinMib.All.ToDictionary(x => x.Key, x => x.Value);
        foreach (var mod in orderedAsts)
        {
            var name = mod.Identifier.ToString();
            try
            {
                cache[name] = new MibModule(mod, cache);
            }
            catch (Exception e)
            {
                throw new MibConstructionException(name, e);
            }
        }

        return cache
            .Where(kvp => kvp.Value is MibModule && asts.ContainsKey(kvp.Key))
            .ToDictionary(kvp => kvp.Key, kvp => (MibModule)kvp.Value);
    }

    private static IEnumerable<ModuleDefinition> TopologicalSort(
        IReadOnlyDictionary<string, ModuleDefinition> asts,
        Func<ModuleDefinition, IEnumerable<string>> getDeps
    )
    {
        var visited = new HashSet<string>();
        var stack = new HashSet<string>();
        var result = new List<ModuleDefinition>();

        foreach (var key in asts.Keys)
        {
            Visit(key);
        }

        return result;

        void Visit(string key)
        {
            if (visited.Contains(key))
            {
                return;
            }

            if (!stack.Add(key))
            {
                throw new InvalidOperationException($"Module '{key}' has a circular dependency");
            }

            if (!asts.TryGetValue(key, out var module))
            {
                throw new KeyNotFoundException($"Module '{key}' is not found");
            }

            foreach (var dep in getDeps(module))
            {
                Visit(dep);
            }

            stack.Remove(key);
            visited.Add(key);
            result.Add(module);
        }
    }
}
