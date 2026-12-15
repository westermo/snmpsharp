using System.Collections.Generic;
using Parlot;
using Parlot.Fluent;
using Parlot.SourceGenerator;
using static Parlot.Fluent.Parsers;

namespace SnmpSharpNet.Mib.Ast;

// Build-only SMIv2 grammar, see https://www.rfc-editor.org/rfc/rfc2578.html.
// The Parlot source generator runs these factories at build time and emits a dependency-free parser.
// Callbacks are copied into the generated parser, so they must be inline and only call compiled code.
// Fields are initialized in order: a rule must be declared after the rules it uses.
internal static partial class MibGrammar
{
    // IDENT = [a-zA-Z][a-zA-Z0-9-_]*
    private static readonly Parser<MibText> Ident =
        Terms.Identifier(extraPart: static c => c == '-' || c == '_')
            .Then(static span => new MibText(span.Buffer!, span.Offset, span.Length));

    // ASN.1 string: everything between double quotes, no escape handling
    private static readonly Parser<MibText> QuotedString =
        SkipWhiteSpace(
                Literals.Char('"')
                    .SkipAnd(AnyCharBefore(Literals.Char('"'), canBeEmpty: true, consumeDelimiter: true)))
            .Then(static span => new MibText(span.Buffer!, span.Offset, span.Length));

    private static readonly Parser<IReadOnlyList<MibText>> Idents =
        Separated(Terms.Char(','), Ident);

    // Block[x] = "{" x "}"
    private static Parser<T> Block<T>(Parser<T> inner) =>
        Between(Terms.Char('{'), inner, Terms.Char('}'));

    // Like ElseError, stops the parse at the first error, but keeps the message: a generated parser returns false
    // for an ElseError without it. The message is the value of Always, so the callback captures nothing.
    // Generated callbacks can't be generic, hence an overload per result type.
    private static Parser<string> ElseThrow(this Parser<string> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<string>(reason, offset)));

    private static Parser<char> ElseThrow(this Parser<char> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<char>(reason, offset)));

    private static Parser<long> ElseThrow(this Parser<long> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<long>(reason, offset)));

    private static Parser<MibText> ElseThrow(this Parser<MibText> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<MibText>(reason, offset)));

    private static Parser<AstType> ElseThrow(this Parser<AstType> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<AstType>(reason, offset)));

    private static Parser<SMIv2Accessibility> ElseThrow(this Parser<SMIv2Accessibility> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<SMIv2Accessibility>(reason, offset)));

    private static Parser<SMIv2Status> ElseThrow(this Parser<SMIv2Status> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<SMIv2Status>(reason, offset)));

    private static Parser<AstDefaultValue> ElseThrow(this Parser<AstDefaultValue> parser, string message) =>
        parser.Or(Always(message).Then(static (_, offset, _, reason) => MibGrammarException.Throw<AstDefaultValue>(reason, offset)));

    // A missing or empty text is absent
    private static Parser<MibText?> OptionalText(Parser<MibText> parser) =>
        parser.Optional().Then(static value => value.HasValue && !value.Value.IsEmpty ? value.Value : (MibText?)null);

    // OidAssignment = "::=" "{" IDENT ("(" <number> ")")? ( IDENT "(" <number> ")" )* <number> "}"
    private static readonly Parser<UnresolvedOid> OidAssignment =
        OneOf(
            Terms.Text("::=").ElseThrow("Expected '::='")
                .SkipAnd(Terms.Char('{').ElseThrow("Expected '{' after '::='"))
                .SkipAnd(
                    Terms.Integer()
                        .And(Terms.Integer())
                        .Then(static x => new[] { x.Item1, x.Item2 })
                        .And(Terms.Integer().ZeroOrMany())
                        .Then(static x => new UnresolvedOid([.. x.Item1, .. x.Item2]))
                )
                .AndSkip(Terms.Char('}').ElseThrow("Expected '}'")),
            Terms.Text("::=").ElseThrow("Expected '::='")
                .SkipAnd(Terms.Char('{').ElseThrow("Expected '{' after '::='"))
                .SkipAnd(Ident.ElseThrow("Expected OID parent name"))
                .AndSkip(
                    // Skip optional (number) on the parent ident (e.g. iso(1))
                    Terms.Char('(').SkipAnd(Terms.Integer()).AndSkip(Terms.Char(')')).Optional()
                )
                .And(
                    Ident
                        .AndSkip(Terms.Char('(').ElseThrow("Expected '(' after OID component name"))
                        .And(Terms.Integer().ElseThrow("Expected OID number"))
                        .AndSkip(Terms.Char(')').ElseThrow("Expected ')' after OID component number"))
                        .ZeroOrMany()
                )
                .And(Terms.Integer().ElseThrow("Expected OID number"))
                .AndSkip(Terms.Char('}').ElseThrow("Expected '}'"))
                .Then(static x => new UnresolvedOid(x.Item1, x.Item2, x.Item3))
        );

    //
    // Types, based on https://www.rfc-editor.org/rfc/rfc2578.html#section-11.1
    //

    // Range = <number> | <number> ".." <number>
    // Bounds outside the range of long (e.g. Counter64's 18446744073709551615 in SNMPv2-SMI) are clamped.
    // NumberOptions.AllowLeadingSign omits AllowDecimalSeparator, so fractional bounds such as 1.9 are rejected.
    private static readonly Parser<long> Bound =
        Terms.Decimal(NumberOptions.AllowLeadingSign)
            .Then(static x => x > long.MaxValue ? long.MaxValue : x < long.MinValue ? long.MinValue : (long)x);

    private static readonly Parser<(long Min, long Max)> Range =
        Bound
            .And(Terms.Text("..").SkipAnd(Bound).Optional())
            .Then(static x => (x.Item1, x.Item2.OrSome(x.Item1)));

    // TypeRefinementValue = "(" Range ( "|" Range )* ")"
    private static readonly Parser<Refinement> TypeRefinementValue =
        Terms.Char('(')
            .SkipAnd(Separated(Terms.Char('|'), Range))
            .AndSkip(Terms.Char(')'))
            .Then(static x => new Refinement(x));

    // TypeSizeRefinement = "(" "SIZE" TypeRefinementValue ")"
    private static readonly Parser<Refinement> TypeRefinementSize =
        Terms.Char('(')
            .SkipAnd(Terms.Keyword("SIZE"))
            .SkipAnd(TypeRefinementValue)
            .Then(static x => new Refinement(x.Constraints, true))
            .AndSkip(Terms.Char(')'));

    // TypeRefinementEnum = "{" IDENT "(" <number> ")" ( "," IDENT "(" <number> ")" )* "}"
    private static readonly Parser<IReadOnlyList<(MibText, long)>> TypeRefinementEnum =
        Terms.Char('{')
            .SkipAnd(
                Separated(
                    Terms.Char(','),
                    Ident
                        .AndSkip(Terms.Char('('))
                        .And(Terms.Integer())
                        .AndSkip(Terms.Char(')'))
                )
            )
            .AndSkip(Terms.Char('}'));

    // TypeInteger32Enum = "INTEGER" TypeRefinementEnum
    private static readonly Parser<AstType> TypeInteger32Enum =
        Terms.Keyword("INTEGER")
            .SkipAnd(TypeRefinementEnum)
            .Then(static x => new AstType(TypeKind.Integer32Enum, values: x));

    // TypeInteger32 = "Integer32" | "INTEGER" TypeRefinementValue?
    private static readonly Parser<AstType> TypeInteger32 =
        Terms.Keyword("INTEGER").Or(Terms.Keyword("Integer32"))
            .SkipAnd(TypeRefinementValue.Optional())
            .Then(static x => new AstType(TypeKind.Integer32, refinement: x.OrSome(Refinement.AllValues)));

    // TypeUnsigned32 = "Unsigned32" TypeRefinementValue?
    private static readonly Parser<AstType> TypeUnsigned32 =
        Terms.Keyword("Unsigned32")
            .SkipAnd(TypeRefinementValue.Optional())
            .Then(static x => new AstType(TypeKind.Unsigned32, refinement: x.OrSome(Refinement.AllValues)));

    // TypeOctetString = "OCTET" "STRING" TypeRefinementSize?
    private static readonly Parser<AstType> TypeOctetString =
        Terms.Keyword("OCTET")
            .SkipAnd(Terms.Keyword("STRING"))
            .SkipAnd(TypeRefinementSize.Optional())
            .Then(static x => new AstType(TypeKind.OctetString, refinement: x.OrSome(Refinement.AllSizes)));

    // TypeIpAddress = "IpAddress"
    private static readonly Parser<AstType> TypeIpAddress =
        Terms.Keyword("IpAddress")
            .Then(static _ => new AstType(TypeKind.IpAddress));

    // TypeObjectIdentifier = "OBJECT" "IDENTIFIER"
    private static readonly Parser<AstType> TypeObjectIdentifier =
        Terms.Keyword("OBJECT")
            .AndSkip(Terms.Keyword("IDENTIFIER"))
            .Then(static _ => new AstType(TypeKind.ObjectIdentifier));

    // TypeBits = "BITS" TypeRefinementEnum
    private static readonly Parser<AstType> TypeBits =
        Terms.Keyword("BITS")
            .SkipAnd(TypeRefinementEnum)
            .Then(static x => new AstType(TypeKind.Bits, values: x));

    // TypeOpaque = "Opaque"
    private static readonly Parser<AstType> TypeOpaque =
        Terms.Keyword("Opaque")
            .Then(static _ => new AstType(TypeKind.Opaque));

    // TypeCounter32 = "Counter32"
    private static readonly Parser<AstType> TypeCounter32 =
        Terms.Keyword("Counter32")
            .Then(static _ => new AstType(TypeKind.Counter32));

    // TypeCounter64 = "Counter64"
    private static readonly Parser<AstType> TypeCounter64 =
        Terms.Keyword("Counter64")
            .Then(static _ => new AstType(TypeKind.Counter64));

    // TypeGauge32 = "Gauge32" TypeRefinementValue?
    private static readonly Parser<AstType> TypeGauge32 =
        Terms.Keyword("Gauge32")
            .SkipAnd(TypeRefinementValue.Optional())
            .Then(static x => new AstType(TypeKind.Gauge32, refinement: x.OrSome(Refinement.AllValues)));

    // TypeTimeTicks = "TimeTicks"
    private static readonly Parser<AstType> TypeTimeTicks =
        Terms.Keyword("TimeTicks")
            .Then(static _ => new AstType(TypeKind.TimeTicks));

    // TypeTextualConvention = IDENT TypeRefinementValue?
    private static readonly Parser<AstType> TypeTextualConvention =
        Ident
            .And(TypeRefinementValue.Or(TypeRefinementSize).Optional())
            .Then(static x => new AstType(null, refinement: x.Item2.OrSome(null), name: x.Item1));

    // Type = Integer32Enum // Uses same "INTEGER" keyword as Integer32
    //      | Integer32 | Unsigned32
    //      | OCTET STRING
    //      | IpAddress
    //      | OBJECT IDENTIFIER
    //      | Opaque
    //      | BITS
    //      | Counter32 | Counter64
    //      | Gauge32
    //      | TimeTicks
    //      | TextualConvention
    private static readonly Parser<AstType> Type =
        OneOf(
            TypeInteger32Enum,
            TypeInteger32,
            TypeUnsigned32,
            TypeOctetString,
            TypeIpAddress,
            TypeObjectIdentifier,
            TypeOpaque,
            TypeBits,
            TypeCounter32,
            TypeCounter64,
            TypeGauge32,
            TypeTimeTicks,
            TypeTextualConvention
        );

    //
    // OBJECT-TYPE and NOTIFICATION-TYPE clauses
    //

    // OTSyntaxPart = "SYNTAX" Type
    private static readonly Parser<AstType> OTSyntaxPart =
        Terms.Keyword("SYNTAX")
            .SkipAnd(Type.ElseThrow("Expected type after SYNTAX"));

    // OTMaxAccessPart = "MAX-ACCESS" AccessSpecifier
    // AccessSpecifier = "not-accessible"
    //                 | "accessible-for-notify"
    //                 | "read-only"
    //                 | "read-write"
    //                 | "read-create"
    private static readonly Parser<SMIv2Accessibility> OTMaxAccessPart =
        Terms.Keyword("MAX-ACCESS")
            .SkipAnd(
                OneOf(
                    Terms.Keyword("not-accessible").Then(static _ => SMIv2Accessibility.NotAccessible),
                    Terms.Keyword("accessible-for-notify").Then(static _ => SMIv2Accessibility.AccessibleForNotify),
                    Terms.Keyword("read-only").Then(static _ => SMIv2Accessibility.ReadOnly),
                    Terms.Keyword("read-write").Then(static _ => SMIv2Accessibility.ReadWrite),
                    Terms.Keyword("read-create").Then(static _ => SMIv2Accessibility.ReadCreate)
                ).ElseThrow(
                    "Expected 'not-accessible', 'accessible-for-notify', 'read-only', 'read-write' or 'read-create' after MAX-ACCESS")
            );

    // OTStatusPart = "STATUS" ("current" | "deprecated" | "obsolete")
    private static readonly Parser<SMIv2Status> OTStatusPart =
        Terms.Keyword("STATUS")
            .SkipAnd(
                OneOf(
                    Terms.Keyword("current").Then(static _ => SMIv2Status.Current),
                    Terms.Keyword("deprecated").Then(static _ => SMIv2Status.Deprecated),
                    Terms.Keyword("obsolete").Then(static _ => SMIv2Status.Obsolete)
                ).ElseThrow("Expected 'current', 'deprecated', or 'obsolete' after STATUS")
            );

    // OTDescriptionPart = "DESCRIPTION" <string>
    private static readonly Parser<MibText> OTDescriptionPart =
        Terms.Keyword("DESCRIPTION")
            .SkipAnd(QuotedString.ElseThrow("Expected string after DESCRIPTION"));

    // OTReferPart = "REFERENCE" <string>
    private static readonly Parser<MibText> OTReferPart =
        Terms.Keyword("REFERENCE")
            .SkipAnd(QuotedString.ElseThrow("Expected string after REFERENCE"));

    // OTUnitsPart = "UNITS" <string>
    private static readonly Parser<MibText> OTUnitsPart =
        Terms.Keyword("UNITS")
            .SkipAnd(QuotedString.ElseThrow("Expected string after UNITS"));

    //  OTMiddlePart =
    //      OTUnitsPart?
    //      OTMaxAccessPart
    //      OTStatusPart
    //      OTDescriptionPart?
    //      OTReferPart?
    private static readonly Parser<ObjectTypeMetadata> OTMiddlePart =
        OptionalText(OTUnitsPart)
            .And(OTMaxAccessPart.ElseThrow("Expected 'MAX-ACCESS' in object type"))
            .And(OTStatusPart.ElseThrow("Expected 'STATUS' in object type"))
            .And(OptionalText(OTDescriptionPart))
            .And(OptionalText(OTReferPart))
            .Then(static x => new ObjectTypeMetadata(x.Item2, x.Item3, x.Item1, x.Item4, x.Item5));

    //  TextualConventionMiddlePart =
    //      ("DISPLAY-HINT" <string>)?
    //      OTStatusPart
    //      OTDescriptionPart
    //      OTReferPart?
    private static readonly Parser<TextualConventionMetadata> TextualConventionMiddlePart =
        OptionalText(Terms.Keyword("DISPLAY-HINT").SkipAnd(QuotedString))
            .And(OTStatusPart)
            .And(OTDescriptionPart)
            .And(OptionalText(OTReferPart))
            .Then(static x => new TextualConventionMetadata(x.Item1, x.Item2, x.Item3, x.Item4));

    //
    // Module items
    //

    //  EntryDef = IDENT "::=" "SEQUENCE" "{"
    //      (RowEntryItem ",")* RowEntryItem
    //  "}"
    //  RowEntryItem = IDENT Type
    private static readonly Parser<EntryDef> EntryDefinition =
        Ident
            .AndSkip(Terms.Text("::="))
            .AndSkip(Terms.Keyword("SEQUENCE"))
            .And(Block(Separated(Terms.Char(','), Ident.And(Type))))
            .Then(static x => new EntryDef(x.Item1, x.Item2));

    //  TextualConvention = IDENT "::=" "TEXTUAL-CONVENTION"
    //       ("DISPLAY-HINT" <string>)?
    //       STATUS <status>
    //       DESCRIPTION <string>
    //       (REFERENCE <string>)?
    //       SYNTAX <type>
    private static readonly Parser<TextualConvention> TextualConventionDefinition =
        Ident
            .AndSkip(Terms.Text("::="))
            .AndSkip(Terms.Keyword("TEXTUAL-CONVENTION"))
            .And(TextualConventionMiddlePart)
            .And(OTSyntaxPart)
            .Then(static x => new TextualConvention(x.Item1, x.Item3, x.Item2));

    // Note that this is a single keyword, even if it's 2 words.
    // See `ObjectIdentifierType` in section 32.1 of X.680 (ASN.1 spec)
    // ObjectIdentifier = IDENT "OBJECT" "IDENTIFIER" OidAssignment
    private static readonly Parser<ObjectIdentifier> ObjectIdentifierDefinition =
        Ident
            .AndSkip(Terms.Keyword("OBJECT"))
            .AndSkip(Terms.Keyword("IDENTIFIER"))
            .And(OidAssignment)
            .Then(static x => new ObjectIdentifier(x.Item1, x.Item2));

    // Seldom used variant with some extra metadata
    //
    // ObjectIdentity =
    //      IDENT "OBJECT-IDENTITY"
    //      OTStatusPart OTDescriptionPart OTReferPart?
    //      OidAssignment
    private static readonly Parser<ObjectIdentifier> ObjectIdentity =
        Ident
            .AndSkip(Terms.Keyword("OBJECT-IDENTITY"))
            .AndSkip(OTStatusPart)
            .AndSkip(OTDescriptionPart)
            .AndSkip(OTReferPart.Optional())
            .And(OidAssignment)
            .Then(static x => new ObjectIdentifier(x.Item1, x.Item2));

    // Revision = "REVISION" <string> "DESCRIPTION" <string>
    private static readonly Parser<(MibText, MibText)> Revision =
        Terms.Keyword("REVISION")
            .SkipAnd(QuotedString)
            .AndSkip(Terms.Keyword("DESCRIPTION"))
            .And(QuotedString);

    //  ModuleIdentity = "MODULE-IDENTITY"
    //      "LAST-UPDATED" <string>
    //      "ORGANIZATION" <string>
    //      "CONTACT-INFO" <string>
    //      "DESCRIPTION"  <string>
    //      Revision*
    //      OidAssignment
    private static readonly Parser<ModuleIdentity> ModuleIdentityDefinition =
        Ident
            .AndSkip(Terms.Keyword("MODULE-IDENTITY"))
            .AndSkip(Terms.Keyword("LAST-UPDATED").ElseThrow("Expected 'LAST-UPDATED' in MODULE-IDENTITY"))
            .And(QuotedString.ElseThrow("Expected date string after LAST-UPDATED"))
            .AndSkip(Terms.Keyword("ORGANIZATION").ElseThrow("Expected 'ORGANIZATION' in MODULE-IDENTITY"))
            .And(QuotedString.ElseThrow("Expected string after ORGANIZATION"))
            .AndSkip(Terms.Keyword("CONTACT-INFO").ElseThrow("Expected 'CONTACT-INFO' in MODULE-IDENTITY"))
            .And(QuotedString.ElseThrow("Expected string after CONTACT-INFO"))
            .AndSkip(Terms.Keyword("DESCRIPTION").ElseThrow("Expected 'DESCRIPTION' in MODULE-IDENTITY"))
            .And(QuotedString.ElseThrow("Expected string after DESCRIPTION"))
            .And(Revision.ZeroOrMany())
            .And(OidAssignment)
            .Then(static x => new ModuleIdentity(x.Item1, x.Item7, x.Item2, x.Item3, x.Item4, x.Item5, x.Item6));

    // ObjectsPart = "OBJECTS" "{" Objects "}" | empty
    private static readonly Parser<IReadOnlyList<MibText>> NotificationObjectsPart =
        Terms.Keyword("OBJECTS")
            .SkipAnd(Block(Idents));

    // NotificationType = IDENT "NOTIFICATION-TYPE"
    //      ObjectsPart?
    //      OTStatusPart
    //      OTDescriptionPart
    //      OTReferPart?
    //      OidAssignment
    private static readonly Parser<NotificationType> NotificationTypeDefinition =
        Ident
            .AndSkip(Terms.Keyword("NOTIFICATION-TYPE"))
            .And(NotificationObjectsPart.Optional().Then(static x => x.OrSome([])))
            .And(OTStatusPart)
            .And(OTDescriptionPart)
            .And(OptionalText(OTReferPart))
            .And(OidAssignment)
            .Then(static x => new NotificationType(x.Item1, x.Item6, x.Item3, x.Item2, x.Item4, x.Item5));

    //  ConceptualTable = IDENT "OBJECT-TYPE"
    //      "SYNTAX" "SEQUENCE" "OF" <type>
    //      OTMiddlePart
    //      OidAssignment
    private static readonly Parser<ConceptualTable> ConceptualTableDefinition =
        Ident
            .AndSkip(Terms.Keyword("OBJECT-TYPE"))
            .AndSkip(Terms.Keyword("SYNTAX"))
            .AndSkip(Terms.Keyword("SEQUENCE"))
            .AndSkip(Terms.Keyword("OF"))
            .And(Type.ElseThrow("Expected entry type after SEQUENCE OF"))
            .And(OTMiddlePart)
            .And(OidAssignment)
            .Then(static x => new ConceptualTable(x.Item1, x.Item4, x.Item2, x.Item3));

    // See "7.7.  Mapping of the INDEX clause" of RFC2578
    // https://www.rfc-editor.org/rfc/rfc2578.html#section-7.7
    // IMPLIED means the index value is not length-prefixed in the OID encoding;
    // it can only appear on the last index component.
    //
    // OTIndexPart = "INDEX" "{" OTIndexItems "}"
    // OTIndexItems = (IDENT ",")* "IMPLIED" IDENT
    //              | (IDENT ",")* IDENT
    private static readonly Parser<(MibText Name, bool IsImplied)> IndexItem =
        Terms.Keyword("IMPLIED").Optional()
            .And(Ident)
            .Then(static x => (x.Item2, x.Item1.HasValue));

    private static readonly Parser<IReadOnlyList<(MibText Name, bool IsImplied)>> OTIndexPart =
        Terms.Keyword("INDEX").SkipAnd(Block(Separated(Terms.Char(','), IndexItem)));

    //  ConceptualRow = IDENT "OBJECT-TYPE"
    //      "SYNTAX" <ident>
    //      "MAX-ACCESS" not-accessible
    //      "STATUS" <ident>
    //      ("DESCRIPTION" <string>)?
    //      ("REFERENCE" <string>)?
    //      "INDEX" "{" ident, ... "}"
    //      OidAssignment
    private static readonly Parser<ConceptualRow> ConceptualRowDefinition =
        Ident
            .AndSkip(Terms.Keyword("OBJECT-TYPE"))
            .And(OTSyntaxPart)
            .And(OTMiddlePart)
            .And(OTIndexPart)
            .And(OidAssignment)
            .Then(static x => new ConceptualRow(x.Item1, x.Item5, x.Item2, x.Item3, x.Item4));

    // OTAugmentsPart = "AUGMENTS" "{" Entry "}"
    private static readonly Parser<MibText> OTAugmentsPart =
        Terms.Keyword("AUGMENTS").SkipAnd(Block(Ident));

    //  AugmentingConceptualRow = IDENT "OBJECT-TYPE"
    //      "SYNTAX" <ident>
    //      "MAX-ACCESS" not-accessible
    //      "STATUS" <ident>
    //      ("DESCRIPTION" <string>)?
    //      ("REFERENCE" <string>)?
    //      "AUGMENTS" "{" entryTypeName "}"
    //      OidAssignment
    private static readonly Parser<AugmentingConceptualRow> AugmentingConceptualRowDefinition =
        Ident
            .AndSkip(Terms.Keyword("OBJECT-TYPE"))
            .And(OTSyntaxPart)
            .And(OTMiddlePart)
            .And(OTAugmentsPart)
            .And(OidAssignment)
            .Then(static x => new AugmentingConceptualRow(x.Item1, x.Item5, x.Item2, x.Item3, x.Item4));

    // OTDefValPart = "DEFVAL" "{" "{" IDENT ("," IDENT)* "}""}"
    //              | "DEFVAL" "{" <number> | IDENT | string | binary-string "}"
    private static readonly Parser<AstDefaultValue> BitsDefault =
        Block(Idents.Optional().Then(static x => x.OrSome([])))
            .Then(static names => new AstDefaultValue(AstDefaultValueKind.Bits, names: names));

    private static readonly Parser<AstOidComponent> ObjectIdentifierComponent =
        OneOf(
            Terms.Integer().Then(static number => new AstOidComponent(number: number)),
            Ident
                .AndSkip(Terms.Char('('))
                .And(Terms.Integer())
                .AndSkip(Terms.Char(')'))
                .Then(static value => new AstOidComponent(value.Item1, value.Item2)),
            Ident.Then(static name => new AstOidComponent(name))
        );

    private static readonly Parser<AstDefaultValue> ObjectIdentifierDefault =
        Block(ObjectIdentifierComponent.OneOrMany())
            .Then(static components => new AstDefaultValue(
                AstDefaultValueKind.ObjectIdentifier,
                objectIdentifier: components));

    private static readonly Parser<AstDefaultValue> StringDefault =
        QuotedString.Then(static text => new AstDefaultValue(AstDefaultValueKind.String, text: text));

    private static readonly Parser<AstDefaultValue> BinaryDefault =
        Terms.Char('\'')
            .SkipAnd(AnyCharBefore(Terms.Char('\''), canBeEmpty: true, consumeDelimiter: true))
            .And(OneOf(
                Terms.Keyword("H").Then(static _ => AstDefaultValueKind.HexString),
                Terms.Keyword("B").Then(static _ => AstDefaultValueKind.BinaryString)))
            .Then(static value => new AstDefaultValue(
                value.Item2,
                text: new MibText(value.Item1.Buffer!, value.Item1.Offset, value.Item1.Length)));

    private static readonly Parser<AstDefaultValue> NumberDefault =
        Terms.Integer().Then(static number => new AstDefaultValue(AstDefaultValueKind.Number, number: number));

    private static readonly Parser<AstDefaultValue> IdentifierDefault =
        Ident.Then(static text => new AstDefaultValue(AstDefaultValueKind.Identifier, text: text));

    private static readonly Parser<AstDefaultValue> OTDefValPart =
        Terms.Keyword("DEFVAL").SkipAnd(Block(
            OneOf(
                BitsDefault,
                ObjectIdentifierDefault,
                BinaryDefault,
                StringDefault,
                NumberDefault,
                IdentifierDefault
            ).ElseThrow("Expected DEFVAL value")
        ));

    // LeafObject = IDENT "OBJECT-TYPE"
    //      OTSyntaxPart
    //      OTMiddlePart
    //      OTDefValPart?
    //      OidAssignment
    private static readonly Parser<LeafObject> LeafObjectDefinition =
        Ident
            .AndSkip(Terms.Keyword("OBJECT-TYPE"))
            .And(OTSyntaxPart)
            .And(OTMiddlePart)
            .And(OTDefValPart.Optional().Then(static x => x.OrSome(null)))
            .And(OidAssignment)
            .Then(static x => new LeafObject(x.Item1, x.Item5, x.Item2, x.Item3, x.Item4));

    // The compliance macros are not used for code generation, so their body is skipped:
    // IDENT <keyword> <raw> "::=" "{" <raw> "}"
    private static Parser<MibText> SkippedMacro(string keyword) =>
        Ident
            .AndSkip(Terms.Keyword(keyword))
            .AndSkip(AnyCharBefore(Literals.Text("::="), consumeDelimiter: true))
            .AndSkip(Block(AnyCharBefore(Terms.Char('}'))));

    //  ObjectGroup = IDENT "OBJECT-GROUP"
    //      "OBJECTS" "{" <raw> "}"
    //      "STATUS" <status>
    //      "DESCRIPTION" <string>
    //      ("REFERENCE" <string>)?
    //      "::=" "{" <raw> "}"
    private static readonly Parser<MacroObjectGroup> ObjectGroup =
        SkippedMacro("OBJECT-GROUP").Then(static _ => MacroObjectGroup.Instance);

    //  NotificationGroup = IDENT "NOTIFICATION-GROUP"
    //      "NOTIFICATIONS" "{" <raw> "}"
    //      "STATUS" <status>
    //      "DESCRIPTION" <string>
    //      ("REFERENCE" <string>)?
    //      "::=" "{" <raw> "}"
    private static readonly Parser<MacroNotificationGroup> NotificationGroup =
        SkippedMacro("NOTIFICATION-GROUP").Then(static _ => MacroNotificationGroup.Instance);

    //  ModuleCompliance = IDENT "MODULE-COMPLIANCE"
    //      "STATUS" <status>
    //      "DESCRIPTION" <string>
    //      ("REFERENCE" <string>)?
    //      MCModulePart+
    //      "::=" "{" IDENT <number> "}"
    //  MCModulePart = "MODULE" IDENT?
    //      ("MANDATORY-GROUPS" "{" <raw> "}")?
    //      (ComplianceGroup | ComplianceObject)*
    //  MCGroup = "GROUP" IDENT "DESCRIPTION" <string>
    //  MCObject = "OBJECT" IDENT
    //     ("SYNTAX" <raw>)?
    //     ("WRITE-SYNTAX" <raw>)?
    //     ("MIN-ACCESS" IDENT)?
    //     "DESCRIPTION" <string>
    private static readonly Parser<MacroModuleCompliance> ModuleCompliance =
        SkippedMacro("MODULE-COMPLIANCE").Then(static _ => MacroModuleCompliance.Instance);

    //  AgentCapabilities = IDENT "AGENT-CAPABILITIES"
    //      ... (complex body)
    //      "::=" "{" <raw> "}"
    private static readonly Parser<MacroAgentCapabilities> AgentCapabilities =
        SkippedMacro("AGENT-CAPABILITIES").Then(static _ => MacroAgentCapabilities.Instance);

    //  TrapType = IDENT "TRAP-TYPE"
    //      "ENTERPRISE" IDENT
    //      ("VARIABLES" "{" Idents "}")?
    //      ("DESCRIPTION" <string>)?
    //      ("REFERENCE" <string>)?
    //      "::=" <number>
    private static readonly Parser<MacroTrapType> TrapType =
        Ident
            .AndSkip(Terms.Keyword("TRAP-TYPE"))
            .AndSkip(AnyCharBefore(Literals.Text("::="), consumeDelimiter: true))
            .AndSkip(Terms.Integer())
            .Then(static _ => MacroTrapType.Instance);

    // Body tokens are consumed one at a time so that comments and strings containing "END"
    // don't terminate the macro early.
    private static readonly Parser<MibText> MacroBodyToken =
        Not(Terms.Keyword("END"))
            .SkipAnd(OneOf(
                QuotedString,
                Terms.Pattern(static c => !char.IsWhiteSpace(c) && c != '"')
                    .Then(static span => new MibText(span.Buffer!, span.Offset, span.Length))));

    //  MacroDefinition = IDENT "MACRO" "::=" "BEGIN" <raw> "END"
    private static readonly Parser<MacroDefinition> MacroDefinitionItem =
        Ident
            .AndSkip(Terms.Keyword("MACRO"))
            .AndSkip(Terms.Text("::=").ElseThrow("Expected '::=' after MACRO"))
            .AndSkip(Terms.Keyword("BEGIN").ElseThrow("Expected 'BEGIN' in MACRO definition"))
            .AndSkip(MacroBodyToken.ZeroOrMany())
            .AndSkip(Terms.Keyword("END").ElseThrow("Expected 'END' after MACRO definition"))
            .Then(static x => new MacroDefinition(x));

    // Tag = "[" ("UNIVERSAL" | "APPLICATION" | "PRIVATE")? <number> "]" ("IMPLICIT" | "EXPLICIT")?
    // Returns the tag number for APPLICATION tags, null otherwise.
    private static readonly Parser<long?> Tag =
        Terms.Char('[')
            .SkipAnd(OneOf(
                Terms.Keyword("APPLICATION").Then(static _ => true),
                Terms.Keyword("UNIVERSAL").Then(static _ => false),
                Terms.Keyword("PRIVATE").Then(static _ => false)).Optional())
            .And(Terms.Integer())
            .AndSkip(Terms.Char(']').ElseThrow("Expected ']' after tag number"))
            .AndSkip(OneOf(Terms.Keyword("IMPLICIT"), Terms.Keyword("EXPLICIT")).Optional())
            .Then(static x => x.Item1.OrSome(false) ? x.Item2 : (long?)null);

    // Choice = "CHOICE" "{" IDENT Type ("," IDENT Type)* "}"
    private static readonly Parser<AstType?> Choice =
        Terms.Keyword("CHOICE")
            .SkipAnd(Block(Separated(Terms.Char(','), Ident.And(Type))))
            .Then(static _ => (AstType?)null);

    //  TypeAssignment = IDENT "::=" Tag? (Choice | Type)
    private static readonly Parser<TypeAssignment> TypeAssignmentDefinition =
        Ident
            .AndSkip(Terms.Text("::="))
            .And(Tag.Optional())
            .And(OneOf(Choice, Type.Then(static x => (AstType?)x)))
            .Then(static x => new TypeAssignment(x.Item1, TypeAssignment.ApplyTag(x.Item1, x.Item2.OrSome(null), x.Item3)));

    // ModuleItem = MacroDefinition
    //            | EntryDef
    //            | TextualConvention
    //            // Compliance, ignored
    //            | ObjectGroup
    //            | NotificationGroup
    //            | ModuleCompliance
    //            | AgentCapabilities
    //            | TrapType
    //            // Assignments
    //            | ObjectIdentifier | ObjectIdentity
    //            | ModuleIdentity
    //            | NotificationType
    //            | ConceptualTable
    //            | ConceptualRow | AugmentingConceptualRow
    //            | LeafObject
    //            | TypeAssignment
    private static readonly Parser<ModuleItem> ModuleItemDefinition =
        OneOf<ModuleItem>(
            MacroDefinitionItem.Then<ModuleItem>(static x => x),
            EntryDefinition.Then<ModuleItem>(static x => x),
            TextualConventionDefinition.Then<ModuleItem>(static x => x),
            ObjectGroup.Then<ModuleItem>(static x => x),
            NotificationGroup.Then<ModuleItem>(static x => x),
            ModuleCompliance.Then<ModuleItem>(static x => x),
            AgentCapabilities.Then<ModuleItem>(static x => x),
            TrapType.Then<ModuleItem>(static x => x),
            ObjectIdentifierDefinition.Then<ModuleItem>(static x => x),
            ObjectIdentity.Then<ModuleItem>(static x => x),
            ModuleIdentityDefinition.Then<ModuleItem>(static x => x),
            NotificationTypeDefinition.Then<ModuleItem>(static x => x),
            ConceptualTableDefinition.Then<ModuleItem>(static x => x),
            AugmentingConceptualRowDefinition.Then<ModuleItem>(static x => x),
            ConceptualRowDefinition.Then<ModuleItem>(static x => x),
            LeafObjectDefinition.Then<ModuleItem>(static x => x),
            TypeAssignmentDefinition.Then<ModuleItem>(static x => x)
        );

    //
    // Module
    //

    // ImportsSymbolsFromModule = Symbol ("," Symbol)* "FROM" ModuleIdentifier
    private static readonly Parser<(IReadOnlyList<MibText>, MibText)> ImportsSymbolsFromModule =
        Separated(Terms.Char(','), Ident)
            .AndSkip(Terms.Keyword("FROM").ElseThrow("Expected 'FROM' after import symbols"))
            .And(Ident.ElseThrow("Expected module name after FROM"));

    // Imports = "IMPORTS" ImportsSymbolsFromModule* ";"
    private static readonly Parser<IReadOnlyList<(IReadOnlyList<MibText>, MibText)>> Imports =
        Terms.Keyword("IMPORTS")
            .SkipAnd(ImportsSymbolsFromModule.ZeroOrMany())
            .AndSkip(Terms.Char(';').ElseThrow("Expected ';' after IMPORTS"));

    // EXPORTS is not allowed in SMIv2 (section 3.3 of RFC 2578)
    // but some real-world MIBs include it, so we skip it if present.
    // https://www.rfc-editor.org/rfc/rfc2578.html#section-3.3
    //
    // Exports = "EXPORTS" <raw> ";"
    private static readonly Parser<TextSpan> Exports =
        Terms.Keyword("EXPORTS")
            .SkipAnd(AnyCharBefore(Terms.Char(';'), consumeDelimiter: true));

    // Module     = IDENT "DEFINITIONS" "::=" "BEGIN" ModuleBody? "END"
    // ModuleBody =  Exports? Imports? ModuleItem*
    private static readonly Parser<ModuleDefinition> Module =
        Ident
            .AndSkip(Terms.Keyword("DEFINITIONS").ElseThrow("Expected 'DEFINITIONS' after module name"))
            .AndSkip(Terms.Text("::=").ElseThrow("Expected '::=' after DEFINITIONS"))
            .AndSkip(Terms.Keyword("BEGIN").ElseThrow("Expected 'BEGIN'"))
            .AndSkip(Exports.Optional())
            .And(Imports.Optional().Then(static x => x.OrSome([])))
            .And(ModuleItemDefinition.ZeroOrMany())
            .AndSkip(Terms.Keyword("END").ElseThrow("Expected 'END' or a valid top-level definition"))
            .Then(static x => new ModuleDefinition(x.Item1, x.Item2, x.Item3));

    // White space includes new lines and "--" comments, which run to the end of the line.
    // Like the runtime-compiled parser this replaces, text after the module's END is not read.
    [GenerateParser(nameof(TryParseModule))]
    private static Parser<ModuleDefinition> BuildModule() =>
        Module.WithComments(static comments => comments.WithWhiteSpaceOrNewLine().WithSingleLine("--"));
}
