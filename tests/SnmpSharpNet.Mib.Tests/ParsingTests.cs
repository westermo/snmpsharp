using SnmpSharpNet.Mib.Ast;
using System.Linq;

namespace SnmpSharpNet.Mib.Tests;

public abstract class ParseTestCase(string Name)
{
    public static IEnumerable<ParseTestCase> AllCases()
    {
        yield return EmptyModule;
        yield return TableEntryDef;
        yield return TextualConvention;
        yield return ObjectIdentifierAssignment;
        yield return ModuleIdentityAssignment;
        yield return ConceptualTableAssignment;
        yield return ConceptualRowAssignment;
        yield return LeafObjectAssignment;
        yield return NotificationTypeAssignment;
        yield return IgnoredObjectGroup;
        yield return IgnoredModuleCompliance;
        yield return MacroDefinitionItem;
        yield return ChoiceTypeAssignment;
        yield return TaggedTypeAssignment;
        yield return UnsignedRangeBeyondInt64;
    }

    public static readonly ParseTestCase MacroDefinitionItem = new ItemParseTestCase<MacroDefinition>(
        nameof(MacroDefinitionItem),
        """
        MODULE-IDENTITY MACRO ::=
        BEGIN
            TYPE NOTATION ::=
                          "LAST-UPDATED" value(Update ExtUTCTime)
                          "ORGANIZATION" Text
                          RevisionPart
            VALUE NOTATION ::=
                          value(VALUE OBJECT IDENTIFIER)
            RevisionPart ::=
                          Revisions
                        | empty
            -- END inside a comment does not terminate the macro
            Text ::= value(IA5String)
        END
        $
        """
    );

    public static readonly ParseTestCase ChoiceTypeAssignment = new ItemParseTestCase<TypeAssignment>(
        nameof(ChoiceTypeAssignment),
        """
        SimpleSyntax ::=
            CHOICE {
                integer-value
                    INTEGER (-2147483648..2147483647),
                string-value
                    OCTET STRING (SIZE (0..65535)),
                objectID-value
                    OBJECT IDENTIFIER
            }
        $
        """
    );

    public static readonly ParseTestCase TaggedTypeAssignment = new ItemParseTestCase<TypeAssignment>(
        nameof(TaggedTypeAssignment),
        """
        Counter32 ::=
            [APPLICATION 1]
                IMPLICIT INTEGER (0..4294967295)
        $
        """
    );

    public static readonly ParseTestCase UnsignedRangeBeyondInt64 = new ItemParseTestCase<TypeAssignment>(
        nameof(UnsignedRangeBeyondInt64),
        """
        Counter64 ::=
            [APPLICATION 6]
                IMPLICIT INTEGER (0..18446744073709551615)
        $
        """
    );

    public static readonly ParseTestCase EmptyModule = new ModuleParseTestCase(
        nameof(EmptyModule),
        "WESTERMO-INTERFACE-MIB DEFINITIONS ::= BEGIN END$"
    );

    public static readonly ParseTestCase TableEntryDef = new ItemParseTestCase<EntryDef>(
        nameof(TableEntryDef),
        """
        IfRefEntry ::= SEQUENCE {
            ifRefIndex      IfaceRefIndex,
            ifRefifIndex    InterfaceIndex,
            ifRefifName     DisplayString,
            ifRefifDescr    DisplayString,
            ifRefifType     IANAifType
        }
        $
        """
    );

    public static readonly ParseTestCase TextualConvention = new ItemParseTestCase<TextualConvention>(
        nameof(TextualConvention),
        """
        IfaceRefIndex ::= TEXTUAL-CONVENTION
            DISPLAY-HINT "d"
            STATUS       current
            DESCRIPTION
                    "A unique value, greater than zero, for each interface."
            SYNTAX       Integer32 (1..1000)
        $
        """
    );

    public static readonly ParseTestCase ObjectIdentifierAssignment = new ItemParseTestCase<ObjectIdentifier>(
        nameof(ObjectIdentifierAssignment),
        """
        wmoInterfaceObjects OBJECT IDENTIFIER ::= { wmoInterface 1 }
        $
        """
    );

    public static readonly ParseTestCase ModuleIdentityAssignment = new ItemParseTestCase<ModuleIdentity>(
        nameof(ModuleIdentityAssignment),
        """
        wmoInterface MODULE-IDENTITY
            LAST-UPDATED "201908300000Z"
            ORGANIZATION "Westermo"
            CONTACT-INFO "Contact info here"
            DESCRIPTION "Description here"
            REVISION "201908300000Z"
            DESCRIPTION "Initial version."
        ::= { common 4 }
        $
        """
    );

    public static readonly ParseTestCase ConceptualTableAssignment = new ItemParseTestCase<ConceptualTable>(
        nameof(ConceptualTableAssignment),
        """
        ifRefTable OBJECT-TYPE
            SYNTAX      SEQUENCE OF IfRefEntry
            MAX-ACCESS  not-accessible
            STATUS      current
            DESCRIPTION
                    "A list of interface entries."
            ::= { wmoInterfaceObjects 1 }
        $
        """
    );

    public static readonly ParseTestCase ConceptualRowAssignment = new ItemParseTestCase<ConceptualRow>(
        nameof(ConceptualRowAssignment),
        """
        ifRefEntry OBJECT-TYPE
            SYNTAX      IfRefEntry
            MAX-ACCESS  not-accessible
            STATUS      current
            DESCRIPTION
                    "Interface entry"
            INDEX   { ifRefIndex }
            ::= { ifRefTable 1 }
        $
        """
    );

    public static readonly ParseTestCase LeafObjectAssignment = new ItemParseTestCase<LeafObject>(
        nameof(LeafObjectAssignment),
        """
        ifRefIndex OBJECT-TYPE
            SYNTAX      Integer32
            MAX-ACCESS  not-accessible
            STATUS      current
            DESCRIPTION
            "A unique value, greater than zero, for each interface."
            ::= { ifRefEntry 1 }
        $
        """
    );

    public static readonly ParseTestCase NotificationTypeAssignment = new ItemParseTestCase<NotificationType>(
        nameof(NotificationTypeAssignment),
        """
        linkDown NOTIFICATION-TYPE
            OBJECTS { ifIndex, ifAdminStatus, ifOperStatus }
            STATUS  current
            DESCRIPTION
                    "A linkDown trap."
            ::= { snmpTraps 3 }
        $
        """
    );

    public static readonly ParseTestCase IgnoredObjectGroup = new ItemParseTestCase<MacroObjectGroup>(
        nameof(IgnoredObjectGroup),
        """
        wmoInterfaceGroup OBJECT-GROUP
            OBJECTS {
            ifRefifIndex,
            ifRefifName,
            ifRefifDescr,
            ifRefifType
            }
            STATUS  current
            DESCRIPTION
            "The wmoInterfaceGroup"
            ::= { wmoInterfaceGroups 1 }
        $
        """
    );

    public static readonly ParseTestCase IgnoredModuleCompliance = new ItemParseTestCase<MacroModuleCompliance>(
        nameof(IgnoredModuleCompliance),
        """
        wmoInterfaceCompliance MODULE-COMPLIANCE
            STATUS  current
            DESCRIPTION
            "The compliance statement"
            MODULE
            MANDATORY-GROUPS {
            wmoInterfaceGroup
            }
            ::= { wmoInterfaceCompliances 1 }
        $
        """
    );

    public abstract void Run();

    public override string ToString() => Name;

    // Each case's text ends with a '$' sentinel, after the text its parser must consume.
    protected static string BeforeSentinel(string text)
    {
        var expectedEnd = text.IndexOf('$');
        if (expectedEnd < 0)
        {
            throw new Exception("Test case ToParse must contain a '$' sentinel");
        }

        return text[..expectedEnd];
    }
}

// The grammar rules are private, so an item is parsed as the only definition of a module: text the item's
// rule doesn't consume makes the module fail, or adds an item.
class ItemParseTestCase<T>(string Name, string ToParse) : ParseTestCase(Name) where T : ModuleItem
{
    public override void Run()
    {
        var module = MibParser.ParseAst($"TEST-MIB DEFINITIONS ::= BEGIN\n{BeforeSentinel(ToParse)}\nEND", "TEST-MIB");
        if (module.Items is not [T])
        {
            throw new Exception(
                $"Expected a single {typeof(T).Name}, got [{string.Join(", ", module.Items.Select(item => item.GetType().Name))}]");
        }
    }
}

class ModuleParseTestCase(string Name, string ToParse) : ParseTestCase(Name)
{
    public override void Run()
    {
        var text = BeforeSentinel(ToParse);
        var module = MibParser.ParseAst(text);
        if (!text.StartsWith(module.Identifier.ToString(), StringComparison.Ordinal) || module.Items.Count != 0)
        {
            throw new Exception($"Unexpected module {module.Identifier} with {module.Items.Count} items");
        }
    }
}

public class ParsingTests
{
    private static Dictionary<string, Ast.ModuleDefinition> LoadAllAsts()
    {
        var asts = new Dictionary<string, Ast.ModuleDefinition>();
        foreach (var mibFile in Directory.GetFiles(AppContext.BaseDirectory, "*.mib"))
        {
            var contents = File.ReadAllText(mibFile);
            var ast = MibParser.ParseAst(contents, Path.GetFileName(mibFile));
            asts[ast.Identifier.ToString()] = ast;
        }

        return asts;
    }

    [Test]
    //[Arguments("TEST.mib")]
    [Arguments("IANAifType-MIB.mib", "IF-MIB.mib", "WESTERMO-OID-MIB.mib", "WESTERMO-INTERFACE-MIB.mib")]
    [Arguments("SNMP-FRAMEWORK-MIB.mib", "IANA-ADDRESS-FAMILY-NUMBERS-MIB.mib", "LLDP-MIB.mib")]
    public async Task CanParseMibs(params string[] mibs)
    {
        var importCache = new Dictionary<string, IMibThatExports>(BuiltinMib.All);

        foreach (var mib in mibs)
        {
            var module = MibParser.ParseModule(await File.ReadAllTextAsync(mib), "mib", importCache);
            importCache.Add(module.Identifier, module);
            Console.WriteLine("\n-----------------");
            Console.WriteLine($"-- {module.Identifier}");
            Console.WriteLine("-----------------");
            Console.WriteLine(module);
        }
    }

    [Test]
    public async Task TableColumns_CanBeSparse()
    {
        var importCache = new Dictionary<string, IMibThatExports>(BuiltinMib.All);
        foreach (var dep in new[] { "IANAifType-MIB.mib", "IF-MIB.mib" })
        {
            var depModule = MibParser.ParseModule(await File.ReadAllTextAsync(dep), dep, importCache);
            importCache.Add(depModule.Identifier, depModule);
        }

        var module = MibParser.ParseModule(await File.ReadAllTextAsync("MAU-MIB.mib"), "mib", importCache);
        var table = module.Items.Values
            .OfType<MibTable>()
            .First(x => x.Ident.Name == "ifMauAutoNegTable");

        await Assert.That(table.Columns.Any(x => x.Ident.Oid[^1] == 4)).IsTrue();
        await Assert.That(table.Columns.Any(x => x.Ident.Oid[^1] == 3)).IsFalse();
    }

    [Test]
    public async Task QBridgeObjectTypeDescriptions_ArePreservedInAst()
    {
        var asts = LoadAllAsts();
        var module = asts["Q-BRIDGE-MIB"];

        var table = module.Items.OfType<ConceptualTable>()
            .Single(x => x.Name.ToString() == "dot1qVlanStaticTable");
        var row = module.Items.OfType<ConceptualRow>()
            .Single(x => x.Name.ToString() == "dot1qVlanStaticEntry");
        var augmentingRow = module.Items.OfType<AugmentingConceptualRow>()
            .Single(x => x.Name.ToString() == "dot1qPortVlanEntry");
        var leaf = module.Items.OfType<LeafObject>()
            .Single(x => x.Name.ToString() == "dot1qVlanStaticName");

        await Assert.That(table.Description?.ToString()).IsEqualTo("""
A table containing static configuration information for
        each VLAN configured into the device by (local or
        network) management.  All entries are permanent and will
        be restored after the device is reset.
""");
        await Assert.That(row.Description?.ToString()).IsEqualTo("""
Static information for a VLAN configured into the
        device by (local or network) management.
""");
        await Assert.That(augmentingRow.Description?.ToString()).IsEqualTo("""
Information controlling VLAN configuration for a port
        on the device.  This is indexed by dot1dBasePort.
""");
        await Assert.That(leaf.Description?.ToString()).IsEqualTo("""
An administratively assigned string, which may be used
        to identify the VLAN.
""");
    }

    [Test]
    public async Task NumericRootOidAssignment_IsResolved()
    {
        var module = MibParser.ParseModule("""
            TEST-MIB DEFINITIONS ::= BEGIN
            zeroRoot OBJECT IDENTIFIER ::= { 0 0 }
            END
            """);

        await Assert.That(module.AllOids["zeroRoot"].Oid).IsEquivalentTo(new uint[] { 0, 0 });
    }

    [Test]
    public async Task NumericRootOidAssignment_WithMultipleArcsIsResolved()
    {
        var module = MibParser.ParseModule("""
            TEST-MIB DEFINITIONS ::= BEGIN
            numericRoot OBJECT IDENTIFIER ::= { 1 3 6 1 }
            END
            """);

        await Assert.That(module.AllOids["numericRoot"].Oid).IsEquivalentTo(new uint[] { 1, 3, 6, 1 });
    }

    [Test]
    public async Task NumericOidAssignment_WithOutOfRangeArcIsRejected()
    {
        await Assert.That(() => MibParser.ParseModule("""
                TEST-MIB DEFINITIONS ::= BEGIN
                negativeArc OBJECT IDENTIFIER ::= { iso -1 }
                END
                """))
            .Throws<ArgumentOutOfRangeException>();

        await Assert.That(() => MibParser.ParseModule("""
                TEST-MIB DEFINITIONS ::= BEGIN
                tooLargeArc OBJECT IDENTIFIER ::= { iso 4294967296 }
                END
                """))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task QBridgeDescriptions_ArePropagatedToResolvedItems()
    {
        var modules = MibParser.ParseModules(LoadAllAsts());
        var module = modules["Q-BRIDGE-MIB"];

        var standaloneLeaf = module.Items.Values.OfType<MibLeaf>()
            .Single(x => x.Ident.Name == "dot1qVlanNumDeletes");
        var table = module.Items.Values.OfType<MibTable>()
            .Single(x => x.Ident.Name == "dot1qVlanStaticTable");
        var column = module.AllItems.Values.OfType<MibLeaf>()
            .Single(x => x.Ident.Name == "dot1qVlanStaticName");

        await Assert.That(standaloneLeaf.Description).IsEqualTo("""
The number of times a VLAN entry has been deleted from
        the dot1qVlanCurrentTable (for any reason).  If an entry
        is deleted, then inserted, and then deleted, this
        counter will be incremented by 2.
""");
        await Assert.That(table.Description).IsEqualTo("""
A table containing static configuration information for
        each VLAN configured into the device by (local or
        network) management.  All entries are permanent and will
        be restored after the device is reset.
""");
        await Assert.That(table.EntryDescription).IsEqualTo("""
Static information for a VLAN configured into the
        device by (local or network) management.
""");
        await Assert.That(column.Description).IsEqualTo("""
An administratively assigned string, which may be used
        to identify the VLAN.
""");
    }

    [Test]
    public async Task IfMibNotifications_ArePropagatedToResolvedItems()
    {
        var modules = MibParser.ParseModules(LoadAllAsts());
        var module = modules["IF-MIB"];

        var notification = module.Items.Values.OfType<MibNotification>()
            .Single(x => x.Ident.Name == "linkDown");

        await Assert.That(string.Join(",", notification.Objects.Select(x => x.Ident.Name)))
            .IsEqualTo("ifIndex,ifAdminStatus,ifOperStatus");
        await Assert.That(notification.Description?.StartsWith(
            "A linkDown trap signifies that the SNMP entity, acting in",
            StringComparison.Ordinal)).IsTrue();
        await Assert.That(notification.Description?.Contains(
            "of ifOperStatus.",
            StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    public async Task PresentationAndDefaults_ArePreservedAndValidated()
    {
        var module = MibParser.ParseModule("""
            TEST-MIB DEFINITIONS ::= BEGIN

            testRoot OBJECT IDENTIFIER ::= { iso 3 }

            TestDisplay ::= TEXTUAL-CONVENTION
                DISPLAY-HINT "d-2"
                STATUS current
                DESCRIPTION "A displayable test value."
                REFERENCE "RFC test"
                SYNTAX Integer32 (0..10000)

            testValue OBJECT-TYPE
                SYNTAX TestDisplay
                UNITS "centiwidgets"
                MAX-ACCESS read-write
                STATUS deprecated
                DESCRIPTION "A configurable test value."
                REFERENCE "Section 1"
                DEFVAL { 250 }
                ::= { testRoot 1 }

            testBits OBJECT-TYPE
                SYNTAX BITS { enabled(0), alarm(9) }
                MAX-ACCESS read-only
                STATUS current
                DESCRIPTION "A bit set."
                DEFVAL { { enabled, alarm } }
                ::= { testRoot 2 }

            testOid OBJECT-TYPE
                SYNTAX OBJECT IDENTIFIER
                MAX-ACCESS read-only
                STATUS current
                DESCRIPTION "An object identifier."
                DEFVAL { { iso(1) 3 6 } }
                ::= { testRoot 3 }

            END
            """);

        var value = module.Items.Values.OfType<MibLeaf>()
            .Single(item => item.Ident.Name == "testValue");
        var bits = module.Items.Values.OfType<MibLeaf>()
            .Single(item => item.Ident.Name == "testBits");
        var oid = module.Items.Values.OfType<MibLeaf>()
            .Single(item => item.Ident.Name == "testOid");

        await Assert.That(value.Units).IsEqualTo("centiwidgets");
        await Assert.That(value.Description).IsEqualTo("A configurable test value.");
        await Assert.That(value.Reference).IsEqualTo("Section 1");
        await Assert.That(value.Accessibility).IsEqualTo(SMIv2Accessibility.ReadWrite);
        await Assert.That(value.Status).IsEqualTo(SMIv2Status.Deprecated);
        await Assert.That(value.Type.TextualConvention).IsNotNull();
        await Assert.That(value.Type.TextualConvention!.Name).IsEqualTo("TestDisplay");
        await Assert.That(value.Type.TextualConvention.DisplayHint).IsEqualTo("d-2");
        await Assert.That(value.Type.TextualConvention.Description).IsEqualTo("A displayable test value.");
        await Assert.That(value.Type.TextualConvention.Reference).IsEqualTo("RFC test");
        await Assert.That(value.Type.TextualConvention.Status).IsEqualTo(SMIv2Status.Current);
        await Assert.That(value.DefaultValue!.Kind).IsEqualTo(MibDefaultValueKind.Number);
        await Assert.That(value.DefaultValue.Number).IsEqualTo(250);
        await Assert.That(bits.DefaultValue!.Kind).IsEqualTo(MibDefaultValueKind.Bits);
        await Assert.That(bits.DefaultValue.Names).IsEquivalentTo(["enabled", "alarm"]);
        await Assert.That(oid.DefaultValue!.Kind).IsEqualTo(MibDefaultValueKind.ObjectIdentifier);
        await Assert.That(oid.DefaultValue.ObjectIdentifier).IsEquivalentTo([1u, 3u, 6u]);
    }

    [Test]
    public async Task PresentationAndDefaults_AreStructuredInAst()
    {
        var ast = MibParser.ParseAst("""
            TEST-MIB DEFINITIONS ::= BEGIN
            testRoot OBJECT IDENTIFIER ::= { iso 3 }
            TestDisplay ::= TEXTUAL-CONVENTION
                DISPLAY-HINT "1x:"
                STATUS current
                DESCRIPTION "Display description"
                REFERENCE "Display reference"
                SYNTAX OCTET STRING (SIZE (6))
            testValue OBJECT-TYPE
                SYNTAX TestDisplay
                UNITS "octets"
                MAX-ACCESS read-write
                STATUS deprecated
                DESCRIPTION "Object description"
                REFERENCE "Object reference"
                DEFVAL { '001122334455'H }
                ::= { testRoot 1 }
            END
            """);

        var convention = ast.Items.OfType<TextualConvention>().Single();
        var leaf = ast.Items.OfType<LeafObject>().Single();

        await Assert.That(convention.Metadata.DisplayHint?.ToString()).IsEqualTo("1x:");
        await Assert.That(convention.Metadata.Description.ToString()).IsEqualTo("Display description");
        await Assert.That(convention.Metadata.Reference?.ToString()).IsEqualTo("Display reference");
        await Assert.That(leaf.Metadata.Units?.ToString()).IsEqualTo("octets");
        await Assert.That(leaf.Metadata.Accessibility).IsEqualTo(SMIv2Accessibility.ReadWrite);
        await Assert.That(leaf.Metadata.Status).IsEqualTo(SMIv2Status.Deprecated);
        await Assert.That(leaf.Metadata.Reference?.ToString()).IsEqualTo("Object reference");
        await Assert.That(leaf.DefaultValue!.Kind).IsEqualTo(AstDefaultValueKind.HexString);
        await Assert.That(leaf.DefaultValue.Text?.ToString()).IsEqualTo("001122334455");
    }

    [Test]
    public async Task Defaults_RejectInvalidTypesAndRanges()
    {
        await Assert.That(() => MibParser.ParseModule("""
                TEST-MIB DEFINITIONS ::= BEGIN
                testRoot OBJECT IDENTIFIER ::= { iso 3 }
                outOfRange OBJECT-TYPE
                    SYNTAX Integer32 (0..1)
                    MAX-ACCESS read-only
                    STATUS current
                    DESCRIPTION "test"
                    DEFVAL { 2 }
                    ::= { testRoot 1 }
                END
                """))
            .Throws<Exception>();

        await Assert.That(() => MibParser.ParseModule("""
                TEST-MIB DEFINITIONS ::= BEGIN
                testRoot OBJECT IDENTIFIER ::= { iso 3 }
                counterDefault OBJECT-TYPE
                    SYNTAX Counter32
                    MAX-ACCESS read-only
                    STATUS current
                    DESCRIPTION "test"
                    DEFVAL { 1 }
                    ::= { testRoot 1 }
                END
                """))
            .Throws<Exception>();

        await Assert.That(() => MibParser.ParseModule("""
                TEST-MIB DEFINITIONS ::= BEGIN
                testRoot OBJECT IDENTIFIER ::= { iso 3 }
                counterDefault OBJECT-TYPE
                    SYNTAX Counter64
                    MAX-ACCESS read-only
                    STATUS current
                    DESCRIPTION "test"
                    DEFVAL { 1 }
                    ::= { testRoot 1 }
                END
                """))
            .Throws<Exception>();
    }

    [Test]
    [Arguments("(1.9..2.9)")]
    [Arguments("(1..2.5)")]
    [Arguments("(1.5)")]
    public async Task TypeRefinement_RejectsFractionalBounds(string refinement)
    {
        await Assert.That(() => MibParser.ParseModule($"""
                TEST-MIB DEFINITIONS ::= BEGIN
                Fractional ::= INTEGER {refinement}
                END
                """))
            .Throws<Exception>();
    }

    [Test]
    public async Task ObjectIdentifierDefault_RejectsUnknownNamedComponent()
    {
        await Assert.That(() => MibParser.ParseModule("""
                TEST-MIB DEFINITIONS ::= BEGIN
                testRoot OBJECT IDENTIFIER ::= { iso 3 }
                testOid OBJECT-TYPE
                    SYNTAX OBJECT IDENTIFIER
                    MAX-ACCESS read-only
                    STATUS current
                    DESCRIPTION "test"
                    DEFVAL { { iso(1) unknown(3) 6 } }
                    ::= { testRoot 1 }
                END
                """))
            .Throws<Exception>();
    }

    [Test]
    [MethodDataSource(typeof(ParseTestCase), nameof(ParseTestCase.AllCases))]
    public async Task SubParsersTest(ParseTestCase testCase)
    {
        testCase.Run();
    }

    [Test]
    public async Task Ast_KeepsQuotedTextCommentsImportsAndIndexForms()
    {
        var ast = MibParser.ParseAst("""
            TEST-MIB DEFINITIONS ::= BEGIN
            -- A comment with ::= { and END
            IMPORTS
                Integer32, OBJECT-TYPE FROM SNMPv2-SMI -- trailing comment
                DisplayString FROM SNMPv2-TC;
            testRoot OBJECT IDENTIFIER ::= { iso 3 }
            impliedEntry OBJECT-TYPE
                SYNTAX ImpliedEntry
                MAX-ACCESS not-accessible
                STATUS current
                DESCRIPTION "Text with -- dashes
            and a new line"
                INDEX { fixedIndex, IMPLIED nameIndex }
                ::= { testRoot 1 }
            plainEntry OBJECT-TYPE
                SYNTAX PlainEntry
                MAX-ACCESS not-accessible
                STATUS current
                INDEX { fixedIndex }
                ::= { testRoot 2 }
            END
            """);

        await Assert.That(ast.Imports.Select(import =>
                $"{string.Join(",", import.symbols.Select(symbol => symbol.ToString()))} FROM {import.fromModule}"))
            .IsEquivalentTo(["Integer32,OBJECT-TYPE FROM SNMPv2-SMI", "DisplayString FROM SNMPv2-TC"]);

        var rows = ast.Items.OfType<ConceptualRow>().ToArray();
        await Assert.That(rows.Length).IsEqualTo(2);
        await Assert.That(rows[0].Description?.ToString().ReplaceLineEndings("\n"))
            .IsEqualTo("Text with -- dashes\nand a new line");
        await Assert.That(rows[0].Index.Select(index => $"{index.Name}:{index.IsImplied}"))
            .IsEquivalentTo(["fixedIndex:False", "nameIndex:True"]);
        await Assert.That(rows[1].Index.Select(index => $"{index.Name}:{index.IsImplied}"))
            .IsEquivalentTo(["fixedIndex:False"]);

        // Clauses that are missing stay absent rather than becoming empty text.
        await Assert.That(rows[1].Description).IsNull();
        await Assert.That(rows[1].Units).IsNull();
        await Assert.That(rows[1].Reference).IsNull();
    }

    // Errors are located at the unexpected token, after white space and comments.
    [Test]
    [Arguments("TEST-MIB DEFINITIONS ::= BEGIN\n-- comment\nfoo OBJECT-TYPE\n    SYNTAX Integer32\n    MAX-ACCESS read-only\n    STATUS bogus\n    DESCRIPTION \"x\"\n    ::= { bar 1 }\nEND",
        "Expected 'current', 'deprecated', or 'obsolete' after STATUS", 6, 12)]
    // "Foo ::= TEXTUAL-CONVENTION" alone is also a valid type assignment, which must not hide the error.
    [Arguments("TEST-MIB DEFINITIONS ::= BEGIN\nFoo ::= TEXTUAL-CONVENTION\n    STATUS bogus\n    DESCRIPTION \"x\"\n    SYNTAX INTEGER\nEND",
        "Expected 'current', 'deprecated', or 'obsolete' after STATUS", 3, 12)]
    [Arguments(" -- only a comment\n", "Unexpected end of input", 2, 1)]
    public async Task ParseAst_ReportsWhereAndWhyParsingFailed(string source, string reason, int line, int column)
    {
        var exception = await Assert.That(() => MibParser.ParseAst(source, "TEST-MIB")).Throws<MibParseException>();

        await Assert.That(exception!.Reason).IsEqualTo(reason);
        await Assert.That((exception.Line, exception.Column)).IsEqualTo((line, column));
    }

    [Test]
    public async Task MibText_CanBeCreatedFromAString()
    {
        var whole = new MibText("ifIndex");
        var slice = new MibText("-- ifIndex --", 3, 7);

        await Assert.That((whole.Offset, whole.Length, whole.ToString())).IsEqualTo((0, 7, "ifIndex"));
        await Assert.That((slice.Offset, slice.Length, slice.ToString())).IsEqualTo((3, 7, "ifIndex"));
        await Assert.That(() => new MibText("abc", 4, 0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => new MibText("abc", 2, 2)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task MibText_ComparesByContent_AndObjectEqualityIsSymmetric()
    {
        var whole = new MibText("ifIndex");
        var slice = new MibText("-- ifIndex --", 3, 7);

        await Assert.That(whole == slice).IsTrue();
        await Assert.That(whole.GetHashCode()).IsEqualTo(slice.GetHashCode());
        await Assert.That(slice == "ifIndex").IsTrue();
        await Assert.That(slice.Equals("ifIndex")).IsTrue();
        await Assert.That(((object)slice).Equals(whole)).IsTrue();
        await Assert.That(((object)slice).Equals("ifIndex")).IsFalse();
    }
}