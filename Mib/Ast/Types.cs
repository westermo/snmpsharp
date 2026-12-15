using System.Collections.Generic;
using System.Linq;

namespace SnmpSharpNet.Mib.Ast;

public class AstType(
    TypeKind? kind,
    Refinement? refinement = null,
    IReadOnlyList<(MibText, long)>? values = null,
    MibText? name = null
) {
    public TypeKind? Kind { get; } = kind;
    public Refinement? Refinement { get; } = refinement;
    public IReadOnlyList<(MibText, long)>? Values { get; } = values;
    public MibText? Name { get; } = name;

    public override string ToString() =>
        Kind switch
        {
            TypeKind.Integer32Enum => $"INTEGER {{{string.Join(", ", Values?.Cast<(MibText, long)>().Select(v => $"{v.Item1}({v.Item2})") ?? [])}}}",
            TypeKind.Integer32 => Refinement?.Constraints.Count > 0 ? $"INTEGER {Refinement}" : "INTEGER",
            TypeKind.Unsigned32 => Refinement?.Constraints.Count > 0 ? $"Unsigned32 {Refinement}" : "Unsigned32",
            TypeKind.OctetString => Refinement?.IsSize == true ? $"OCTET STRING {Refinement}" : "OCTET STRING",
            TypeKind.IpAddress => "IpAddress",
            TypeKind.ObjectIdentifier => "OBJECT IDENTIFIER",
            TypeKind.Opaque => "Opaque",
            TypeKind.Bits => $"BITS {{{string.Join(", ", Values?.Cast<(MibText, long)>().Select(v => $"{v.Item1}({v.Item2})") ?? [])}}}",
            TypeKind.Counter32 => "Counter32",
            TypeKind.Counter64 => "Counter64",
            TypeKind.Gauge32 => Refinement?.Constraints.Count > 0 ? $"Gauge32 {Refinement}" : "Gauge32",
            TypeKind.TimeTicks => "TimeTicks",
            null => Name?.ToString() ?? "?",
            _ => "Unknown"
        };

    public override bool Equals(object? obj)
    {
        if (obj is not AstType other) return false;
        
        return Kind == other.Kind
            && Equals(Refinement, other.Refinement)
            && (Values ?? []).SequenceEqual(other.Values ?? [])
            && Name == other.Name;
    }

    public override int GetHashCode() =>
        Kind.GetHashCode()
            ^ (Refinement?.GetHashCode() ?? 0)
            ^ (Values?.Count ?? 0)
            ^ (Name?.GetHashCode() ?? 0);
}
