using System.Collections.Generic;
using System.Linq;

namespace SnmpSharpNet.Mib.Ast;

using Import = (IReadOnlyList<MibText> symbols, MibText fromModule);

public enum SMIv2Status
{
    Current,
    Obsolete,
    Deprecated
}

public enum SMIv2Accessibility
{
    NotAccessible,
    AccessibleForNotify,
    ReadOnly,
    ReadWrite,
    ReadCreate
}

public static class SMIv2AccessibilityExtensions
{
    extension(SMIv2Accessibility accessibility)
    {
        public bool CanRead() =>
            accessibility >= SMIv2Accessibility.ReadOnly;
    }
}

/// <summary>Presentation fields shared by OBJECT-TYPE definitions.</summary>
public sealed class ObjectTypeMetadata(
    SMIv2Accessibility accessibility,
    SMIv2Status status,
    MibText? units,
    MibText? description,
    MibText? reference)
{
    public SMIv2Accessibility Accessibility { get; } = accessibility;
    public SMIv2Status Status { get; } = status;
    public MibText? Units { get; } = units;
    public MibText? Description { get; } = description;
    public MibText? Reference { get; } = reference;
}

/// <summary>Presentation fields declared by a TEXTUAL-CONVENTION.</summary>
public sealed class TextualConventionMetadata(
    MibText? displayHint,
    SMIv2Status status,
    MibText description,
    MibText? reference)
{
    public MibText? DisplayHint { get; } = displayHint;
    public SMIv2Status Status { get; } = status;
    public MibText Description { get; } = description;
    public MibText? Reference { get; } = reference;
}

public class UnresolvedOid(
    MibText parent,
    IReadOnlyList<(MibText Name, long Number)> components,
    long oid
)
{
    public MibText Parent { get; } = parent;
    public IReadOnlyList<long>? NumericArcs { get; }
    public IReadOnlyList<(MibText Name, long Number)> Components { get; } = components;
    public long Oid { get; } = oid;

    public UnresolvedOid(IReadOnlyList<long> numericArcs)
        : this(default, [], numericArcs[numericArcs.Count - 1])
    {
        NumericArcs = numericArcs;
    }
};

public class ModuleDefinition(
    MibText identifier,
    IReadOnlyList<Import> imports,
    IReadOnlyList<ModuleItem> items
)
{
    public MibText Identifier { get; } = identifier;
    public IReadOnlyList<Import> Imports { get; } = imports;
    public IReadOnlyList<ModuleItem> Items { get; } = items;

    public IEnumerable<string> Dependencies => Imports.Select(x => x.fromModule.ToString());
};

public abstract class ModuleItem;

public abstract class OidAssigner(
    MibText name,
    UnresolvedOid oid
) : ModuleItem
{
    public MibText Name { get; } = name;
    public UnresolvedOid Oid { get; } = oid;
}

// Common ancestor for all OBJECT-TYPE based definitions
public abstract class ObjectType(
    MibText name,
    UnresolvedOid oid,
    ObjectTypeMetadata metadata
) : OidAssigner(name, oid)
{
    public ObjectTypeMetadata Metadata { get; } = metadata;
    public SMIv2Accessibility Accessibility => Metadata.Accessibility;
    public SMIv2Status Status => Metadata.Status;
    public MibText? Units => Metadata.Units;
    public MibText? Description => Metadata.Description;
    public MibText? Reference => Metadata.Reference;
}

// A <EntryType> defintion in 7.1.12 "Conceptual Tables" of RFC2578
// https://www.rfc-editor.org/rfc/rfc2578.html#section-7.1.12
// OBJECT-TYPE with SYNTAX SEQUENCE OF <EntryType>
public class EntryDef(
    MibText name,
    IReadOnlyList<(MibText name, AstType type)> fields
) : ModuleItem
{
    public MibText Name { get; } = name;
    public IReadOnlyList<(MibText name, AstType type)> Fields { get; } = fields;
}

// SNMP `TEXTUAL-CONVENTION`
// Basically a typedef with a display hint
// See https://www.rfc-editor.org/rfc/rfc2579.html#section-3
public class TextualConvention(
    MibText name,
    AstType syntax,
    TextualConventionMetadata metadata
) : ModuleItem
{
    public MibText Name { get; } = name;
    public AstType Syntax { get; } = syntax;
    public TextualConventionMetadata Metadata { get; } = metadata;
}

// ASN.1 `OBJECT IDENTIFIER`, or an `OBJECT-IDENTITY` with its metadata dropped
public class ObjectIdentifier(
    MibText name,
    UnresolvedOid oid
) : OidAssigner(name, oid);

// SNMP `MODULE-IDENTITY`
public class ModuleIdentity(
    MibText name,
    UnresolvedOid oid,
    MibText lastUpdated,
    MibText organization,
    MibText contactInfo,
    MibText description,
    IReadOnlyList<(MibText, MibText)> revisions
) : OidAssigner(name, oid)
{
    public MibText LastUpdated { get; } = lastUpdated;
    public MibText Organization { get; } = organization;
    public MibText ContactInfo { get; } = contactInfo;
    public MibText Description { get; } = description;
    public IReadOnlyList<(MibText, MibText)> Revisions { get; } = revisions;
}

// SNMP `NOTIFICATION-TYPE`
public class NotificationType(
    MibText name,
    UnresolvedOid oid,
    SMIv2Status status,
    IReadOnlyList<MibText> objects,
    MibText? description,
    MibText? reference
) : OidAssigner(name, oid)
{
    public SMIv2Status Status { get; } = status;
    public IReadOnlyList<MibText> Objects { get; } = objects;
    public MibText? Description { get; } = description;
    public MibText? Reference { get; } = reference;
}

// A "Conceptual Table" in 7.1.12 "Conceptual Tables" of RFC2578
// https://www.rfc-editor.org/rfc/rfc2578.html#section-7.1.12
// OBJECT-TYPE with SYNTAX SEQUENCE OF <EntryType>
public class ConceptualTable(
    MibText name,
    UnresolvedOid oid,
    AstType entryType,
    ObjectTypeMetadata metadata
) : ObjectType(name, oid, metadata)
{
    public AstType EntryType { get; } = entryType;
}

// A "Conceptual Row" in 7.1.12 "Conceptual Tables" of RFC2578
// https://www.rfc-editor.org/rfc/rfc2578.html#section-7.1.12
// OBJECT-TYPE with SYNTAX <EntryType> and INDEX clause.
// IMPLIED means the last index value is not length-prefixed in the OID encoding, see
// "7.7.  Mapping of the INDEX clause" of RFC2578.
public class ConceptualRow(
    MibText name,
    UnresolvedOid oid,
    AstType entryType,
    ObjectTypeMetadata metadata,
    IReadOnlyList<(MibText Name, bool IsImplied)> index
) : ObjectType(name, oid, metadata)
{
    public AstType EntryType { get; } = entryType;
    public IReadOnlyList<(MibText Name, bool IsImplied)> Index { get; } = index;
}

// A "Conceptual Row Augmentation" in 7.8 "Mapping of the AUGMENTS clause" of RFC2578
// https://www.rfc-editor.org/rfc/rfc2578.html#section-7.8
// OBJECT-TYPE with SYNTAX <EntryType> and AUGMENTS clause
public class AugmentingConceptualRow(
    MibText name,
    UnresolvedOid oid,
    AstType entryType,
    ObjectTypeMetadata metadata,
    MibText augments
) : ObjectType(name, oid, metadata)
{
    public AstType EntryType { get; } = entryType;
    public MibText Augments { get; } = augments;
}

// OBJECT-TYPE for leafs
public enum AstDefaultValueKind
{
    Number,
    Identifier,
    String,
    Bits,
    ObjectIdentifier,
    HexString,
    BinaryString
}

/// <summary>One numeric or named component in an OBJECT IDENTIFIER DEFVAL.</summary>
public sealed class AstOidComponent(MibText? name = null, long? number = null)
{
    public MibText? Name { get; } = name;
    public long? Number { get; } = number;
}

/// <summary>Structured DEFVAL syntax, before it is checked against a resolved MIB type.</summary>
public sealed class AstDefaultValue(
    AstDefaultValueKind kind,
    long? number = null,
    MibText? text = null,
    IReadOnlyList<MibText>? names = null,
    IReadOnlyList<AstOidComponent>? objectIdentifier = null)
{
    public AstDefaultValueKind Kind { get; } = kind;
    public long? Number { get; } = number;
    public MibText? Text { get; } = text;
    public IReadOnlyList<MibText> Names { get; } = names ?? [];
    public IReadOnlyList<AstOidComponent> ObjectIdentifier { get; } = objectIdentifier ?? [];
}

public class LeafObject(
    MibText name,
    UnresolvedOid oid,
    AstType syntax,
    ObjectTypeMetadata metadata,
    AstDefaultValue? defaultValue
) : ObjectType(name, oid, metadata)
{
    public AstType Syntax { get; } = syntax;
    public AstDefaultValue? DefaultValue { get; } = defaultValue;
}

// SNMP `OBJECT-GROUP`
// Note: Since we don't care about compliance, the parser skips its body
public class MacroObjectGroup : ModuleItem
{
    internal static readonly MacroObjectGroup Instance = new();
}

// SNMP `NOTIFICATION-GROUP`
// Note: Since we don't care about compliance, the parser skips its body
public class MacroNotificationGroup : ModuleItem
{
    internal static readonly MacroNotificationGroup Instance = new();
}

// SNMP `MODULE-COMPLIANCE` macro
// Note: Since we don't care about compliance, the parser skips its body
public class MacroModuleCompliance : ModuleItem
{
    internal static readonly MacroModuleCompliance Instance = new();
}

// SNMP `AGENT-CAPABILITIES` macro (RFC 2580)
// We don't use this for code generation, so the parser skips it entirely.
public class MacroAgentCapabilities : ModuleItem
{
    internal static readonly MacroAgentCapabilities Instance = new();
}

// SNMPv1 `TRAP-TYPE` macro (RFC 1215)
// Legacy construct; it is skipped but still consumed to avoid parse errors.
public class MacroTrapType : ModuleItem
{
    internal static readonly MacroTrapType Instance = new();
}

// ASN.1 `MACRO` definition, e.g. `OBJECT-TYPE MACRO ::= BEGIN ... END`.
// These only appear in the core SMI modules (SNMPv2-SMI, SNMPv2-TC, SNMPv2-CONF), whose macros
// are understood natively by the parser, so the body is skipped.
public class MacroDefinition(MibText name) : ModuleItem
{
    public MibText Name { get; } = name;
}

// Plain ASN.1 type assignment, e.g. `Integer32 ::= INTEGER (-2147483648..2147483647)`.
// Used by the core SMI modules (and SMIv1-style MIBs) to define base types.
// `Syntax` is null for CHOICE types, which can't be used as an object syntax.
public class TypeAssignment(MibText name, AstType? syntax) : ModuleItem
{
    public MibText Name { get; } = name;
    public AstType? Syntax { get; } = syntax;

    // The SMI application types are defined in SNMPv2-SMI as tagged INTEGERs and OCTET STRINGs,
    // see section 7.1 of RFC 2578 and RFC 3416.
    internal static AstType? ApplyTag(MibText name, long? applicationTag, AstType? syntax) =>
        syntax is null
            ? null
            : applicationTag switch
            {
                0 => new AstType(TypeKind.IpAddress),
                1 => new AstType(TypeKind.Counter32),
                2 when name == "Unsigned32" => new AstType(TypeKind.Unsigned32, Refinement.AllValues),
                2 => new AstType(TypeKind.Gauge32, Refinement.AllValues),
                3 => new AstType(TypeKind.TimeTicks),
                4 => new AstType(TypeKind.Opaque),
                6 => new AstType(TypeKind.Counter64),
                _ => syntax
            };
}
