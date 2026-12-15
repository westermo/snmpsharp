# SnmpSharpNet
Simple Network Management Protocol (SNMP) .Net library written in C# (csharp). Implements protocol version 1, 2 and 3. Original site: https://www.snmpsharpnet.com.

Code was originally forked by https://github.com/rqx110 from https://sourceforge.net/projects/snmpsharpnet/, then forked from https://sourceforge.net/projects/snmpsharpnet/ to https://github.com/westermo/snmpsharp.

## Westermo
A product at Westermo was dependent on the original package authored by Milan Sinadinovic. As the product evolved, the package had to be recompiled to not lock onto the .NET Framework. The core library now targets .NET 11; the MIB parser (`Westermo.SnmpSharpNet.Mib`) and the MIB source generator target .NET Standard 2.0.

Westermo does not actively develop this package, but does not oppose collaboration. Even though the package is fairly complete (SNMP v1 and v2 is not going to change!), PRs are welcome should they benefit any users of SnmpSharpNet.

The namespace has been prefixed with `Westermo`.

# Document
[see wiki](https://github.com/rqx110/SnmpSharpNet/wiki) 

## Async UDP requests (.NET 11)

UDP requests now use asynchronous socket I/O at their core:

```csharp
using var target = new UdpTarget(IPAddress.Parse("192.0.2.1"), 161, timeout: 2000, retry: 2);
var parameters = new AgentParameters(SnmpVersion.Ver2, new OctetString("public"));
var pdu = Pdu.GetPdu();
pdu.VbList.Add(new Oid("1.3.6.1.2.1.1.1.0"));
SnmpPacket reply = await target.RequestAsync(pdu, parameters, cancellationToken);
```

**Breaking API change:** replace callback-based `RequestAsync(pdu, parameters, callback)` with
`await RequestAsync(pdu, parameters, cancellationToken)`. `DiscoveryAsync(parameters, cancellationToken)`
now returns `Task<bool>` and resets/updates the supplied SNMPv3 parameters just like `Discovery`.
The callback delegates and `AsyncRequestResult` have been removed; send, receive, encode, decode and
validation failures now propagate as exceptions. SNMPv3 validation failures throw rather than returning null.

`UdpTransport.RequestAsync(peer, port, ReadOnlyMemory<byte>, timeout, retries, cancellationToken)`
provides the raw datagram API. Synchronous `Request` and `Discovery` are obsolete blocking wrappers.
A target allows one transport request at a time; overlapping sync/async requests throw
`InvalidOperationException`. Do not modify request data, security parameters or target settings
during a request.

The timeout covers each send/receive attempt; `retries: 0` sends once. Zero or -1 disables the timeout.
Exhausting attempts throws `SnmpException` with `ErrorCode == SnmpException.RequestTimedOut`.
Caller cancellation throws `OperationCanceledException` without retrying, and `Close`/`Dispose` aborts pending
I/O and rejects future requests with `ObjectDisposedException`. No pending receive is left behind after timeout
or cancellation. Replies from other IP addresses/ports are ignored within the attempt's timeout unless
`AgentParameters.DisableReplySourceCheck` is enabled (v1/v2c only). Async requests now validate community and
request ID using the same rules as synchronous requests.

`SimpleSnmp` also exposes `GetAsync`, `GetNextAsync`, `GetBulkAsync`, `SetAsync` and
`WalkAsync`. The request methods return non-null dictionaries on success and report failures as
exceptions. A walk streams ordered bindings and completes normally when it leaves the subtree
or reaches the end of the MIB, including with SNMPv1. String-host constructors defer DNS
lookup until a request, where resolution errors propagate. `ResolveAsync` checks the peer
explicitly and returns `false` for invalid or unresolved names; cancellation still throws.

`TrapAgent` provides async send methods, implements `IDisposable` and `IAsyncDisposable`,
and its `IPAddress` overloads support both IPv4 and IPv6 destinations. The static
`TrapAgent.SendTrapAsync` helper disposes its socket after sending. Existing synchronous
send methods remain as obsolete blocking wrappers.

### Upgrading to 11.0

- Replace `Snmp` with `UdpTransport` for raw datagrams. Replace `CTarget`, `UTarget`, and
  `ITarget` with `UdpTarget` plus `AgentParameters` for SNMPv1/v2c or
  `SecureAgentParameters` for SNMPv3.
- Replace obsolete synchronous `SimpleSnmp` operations with their async counterparts.
  `SuppressExceptions` affects only the legacy synchronous operations. They now wrap the async
  operations, so an SNMPv3 Report reply still present after the time-window retry fails the request
  instead of returning the report's bindings.

## Diagnostics

The library emits `snmp.request` and `udp.request` activities from the
`Westermo.SnmpSharpNet` activity source. Its `Westermo.SnmpSharpNet` meter records
`snmpsharp.requests` (tagged with SNMP version, operation, and outcome),
`snmpsharp.request.duration` (milliseconds), `snmpsharp.retries`, `snmpsharp.timeouts`,
and `snmpsharp.authentication.failures`. Listen to the source/meter with
`ActivityListener`/`MeterListener` or configure them through OpenTelemetry. Peer addresses,
community strings, usernames, and credentials are not included in diagnostic tags.

# Pipeline statuses
[![Docker Image CI](https://github.com/westermo/snmpsharp/actions/workflows/docker-image.yml/badge.svg)](https://github.com/westermo/snmpsharp/actions/workflows/docker-image.yml)
[![CodeQL](https://github.com/westermo/snmpsharp/actions/workflows/codeql-analysis.yml/badge.svg)](https://github.com/westermo/snmpsharp/actions/workflows/codeql-analysis.yml)

# SNMPv3 security

SNMP privacy salts are now initialized with cryptographic randomness, and SNMPv1/v2c packets
that need a request ID no longer generate it with a time-seeded `Random` instance.

**Breaking change in 11.0:** SNMPv3 HMAC-SHA224 authentication now follows RFC 7860 (`usmHMAC128SHA224AuthProtocol`):
correct SHA-224 key localization and a 16-byte MAC. Earlier versions derived non-standard keys
and 21-byte MACs, so they could not interoperate with other SNMP implementations and can't
communicate with this version. `AuthenticationSHA224.Name` is now `HMAC-SHA224`.

# Type conversions

The SMI value types convert to and from the corresponding .NET types:

```csharp
Integer32 i = 42;                  int n = i;
UInteger32 u = 42u;                uint m = u;          // also Counter32, Gauge32, TimeTicks
Counter64 c = 42ul;                ulong l = c;
OctetString s = "public";          string text = s;     // non-printable data yields a hex dump
OctetString b = new byte[] { 1 };  byte[] bytes = b;
Oid oid = "1.3.6.1.2.1.1";         string dotted = oid;
Oid fromIds = new uint[] { 1, 3 }; uint[] ids = oid;    // returns a copy
IPAddress addr = IpAddress.Parse("10.0.0.1", provider: null);
var ip = (IpAddress)IPAddress.Loopback;                 // throws OverflowException for IPv6
var ticks = (TimeTicks)TimeSpan.FromSeconds(5);         // throws OverflowException if out of range
```

`Integer32`, `UInteger32` and `Counter64` can also be compared with (`==`, `!=`, and `<`/`>` for unsigned types) and added to/subtracted from their primitive counterparts directly, e.g. `if (counter > 100u)`.

Converting a `string` to `Oid` throws `FormatException`/`OverflowException` for malformed input. Comparing an `OctetString` or `Oid` directly with a string literal still requires an explicit conversion, e.g. `oid == (Oid)"1.3.6"`.

Breaking changes to the value types in 11.0:

- ASN.1 values no longer implement `ICloneable`. Call `Clone()` on the `AsnType` or
  concrete value directly; the return type is still `object`.
- Replace `new IpAddress(string)` with `IpAddress.Parse` for IPv4 literals, or create an
  `IpAddress` and call `SetAsync` for host names. `IpAddress.Set(string)` remains a virtual
  override and can block on DNS, even when called through an `OctetString` reference.
- `Counter64` values with the high bit set now encode with the leading `0x00` that BER requires,
  so strict decoders no longer read them as negative.
- `OctetString.ToString()` now shows valid non-ASCII UTF-8, such as `café`, as text instead of
  hexadecimal. Invalid UTF-8 and control characters other than line breaks and a trailing NUL
  still produce hexadecimal.

# MIB Source Generator

`SnmpSharpNet.Mib.SourceGenerator` is a Roslyn incremental source generator that reads `.mib` files at compile time and emits a strongly typed, global C# representation of the complete OID tree. No attributes or hand-written partial classes are required.

The packaged generator supports Roslyn 5.0 or later on a .NET 9 or later compiler host and emits C# 14 code, independently of the core library's target framework.

## Basic usage

Add the generator as an `Analyzer` reference and list your MIB files as `AdditionalFiles`:

```xml
<ItemGroup>
  <ProjectReference Include="../Mib.SourceGenerator/SnmpSharpNet.Mib.SourceGenerator.csproj"
                    OutputItemType="Analyzer" ReferenceOutputAssembly="true"/>
</ItemGroup>

<ItemGroup>
  <AdditionalFiles Include="mibs/*.mib"/>
</ItemGroup>
```

Every named OID arc is generated automatically. Branches are namespaces with a `Id.Oid` property; scalar leaves and tables are static classes in their parent namespace. Names are PascalCased, the redundant module prefix is removed from descendants, and C# keywords are escaped.

```csharp
// LLDP-MIB's lldpObjects branch:
Snmp.Iso.Std.Iso8802.Ieee802dot1.Ieee802dot1mibs.Lldp.Objects.Constants.Oid

// A scalar leaf:
Snmp.Iso.Std.Iso8802.Ieee802dot1.Ieee802dot1mibs.Lldp.Objects.LocalSystemData
    .LocChassisIdSubtype.InstanceOid;

// A table:
Snmp.Iso.Org.Dod.Internet.Private.Enterprises.WestermoOid.Common
    .WestermoInterface.WmoInterfaceObjects.IfRefTable.FromValues(values);
```

## Builtin modules

The core modules `SNMPv2-SMI`, `SNMPv2-TC`, `SNMPv2-CONF`, `SNMPv2-MIB` and `RMON2-MIB` are built into the generator, so MIBs importing from them work without supplying those files. When one of your MIBs imports from a builtin module, the generator also emits the OID arcs that module defines, even if your MIBs don't use them:

```csharp
Snmp.Iso.Org.Dod.Internet.Private.Enterprises.Id.Oid; // 1.3.6.1.4.1
Snmp.Iso.Org.Dod.Internet.Mgmt.Mib2.Transmission.Id.Oid; // 1.3.6.1.2.1.10
Snmp.Itu.ZeroDotZero.Id.Oid; // 0.0
```

You can also supply your own copies of these modules as `AdditionalFiles`, for example the standard `SNMPv2-SMI`, `SNMPv2-TC` and `SNMPv2-CONF` files shipped with net-snmp. A supplied file replaces the builtin module of the same name.

## Generated binding mechanics

Generated table entries preserve the distinction between an SNMP row's identity and the bindings returned for that row:

- `INDEX` members are emitted as C# `required` fields. They are decoded from the instance OID and are needed to recreate the row's OIDs.
- Non-index table columns are nullable. An agent or a retrieval operation is not required to provide every column, so `Table.Parse(...)` retains partial rows and assigns only bindings that are present with the expected ASN type.
- `Populate(IDictionary<Oid, AsnType>)` writes only non-null table columns. This makes partial rows safe to round-trip without inventing values for absent bindings.

`NOTIFICATION-TYPE` objects have different semantics. Every object occurrence in its MIB `OBJECTS` clause is required and ordered, including repeated occurrences of the same object. Generated notification members therefore remain `required`, and parsing rejects a missing object or an object with the wrong ASN type.

Use the `VbCollection` overloads to preserve notification order and duplicates:

```csharp
var bindings = new VbCollection();
linkUp.Populate(bindings); // Adds MIB OBJECTS in declaration order.

LinkUp? parsed = LinkUp.Parse(bindings);
```

## Runtime MIB modules

When the consuming project also references `SnmpSharpNet.Mib`, the generator emits an internal `Snmp.GeneratedMibModules` class. It embeds the source text of every compiled MIB, so the module ASTs are available at runtime. You can use them for tree viewers or to combine compiled MIBs with MIBs loaded at runtime. Without the `SnmpSharpNet.Mib` reference, nothing extra is generated.

```csharp
using SnmpSharpNet.Mib;

// Module identifiers, embedded sources and lazily parsed ASTs.
IReadOnlyList<string> names = global::Snmp.GeneratedMibModules.ModuleNames;
IReadOnlyDictionary<string, string> sources = global::Snmp.GeneratedMibModules.Sources;
var asts = global::Snmp.GeneratedMibModules.Asts;

// Combine with MIBs imported at runtime (runtime modules replace compiled modules with the same name).
var runtime = new[] { MibParser.ParseAstFile("mibs/MY-RUNTIME-MIB.mib") };
IReadOnlyDictionary<string, MibModule> modules = global::Snmp.GeneratedMibModules.Resolve(runtime);

// Build a merged OID tree, e.g. for a tree viewer.
MibTreeNode root = global::Snmp.GeneratedMibModules.BuildTree(runtime);
foreach (var node in root.Descendants())
{
    Console.WriteLine($"{node.DottedOid} {node.Name} ({node.ModuleName})");
}
```

The tree can also be built directly from any resolved modules with `MibTree.Build(...)`. `MibParser.ParseModules(...)` resolves a set of ASTs. `BuildTree` also includes the [builtin modules](#builtin-modules) that are imported but not supplied; to do the same with `MibTree.Build`, pass `MibTree.GetBuiltinDependencies(asts)`.

Embedding the MIB sources increases the assembly size. To opt out, set:

```xml
<PropertyGroup>
  <SnmpSharpNetEmbedMibSources>false</SnmpSharpNetEmbedMibSources>
</PropertyGroup>
```

The NuGet package makes this property visible to the generator. When you reference the generator as a `ProjectReference`, also add:

```xml
<ItemGroup>
  <CompilerVisibleProperty Include="SnmpSharpNetEmbedMibSources"/>
</ItemGroup>
```

## Parsing MIB source

`MibParser.ParseAst` and `MibParser.ParseAstFile` parse one MIB module into the AST types in `SnmpSharpNet.Mib.Ast`. The parser is generated at build time by the Parlot source generator, so neither `Westermo.SnmpSharpNet.Mib` nor the source generator package depends on Parlot at runtime. Parsing no longer compiles a parser on first use, and works in Native AOT applications.

Breaking changes to `Westermo.SnmpSharpNet.Mib` 11.0:

- Text in the AST, such as names and descriptions, is a `MibText` instead of a `Parlot.TextSpan`. Unlike `TextSpan`, it has no implicit conversion from `string`; create one with `new MibText(text)`. `MibText` compares by content, including with a `string` through `==` and `Equals(string)`, and `ToString()` returns the text.
- A missing optional clause (`UNITS`, `REFERENCE`, `DISPLAY-HINT`, or an object's `DESCRIPTION`) is `null` in the AST; it was previously empty text. Resolved `MibModule` items are unchanged.
- The grammar is internal. `SMIv2`, the `Parser` and `InnerParser` fields of the AST types, and `Mib.Ast.ParserExtension` and `Named<T>` were removed; parse whole modules with `MibParser`.
- A parse failure throws `MibParseException`, a `FormatException`, instead of `Parlot.ParseException`. Its `Reason`, `Offset`, `Line` and `Column` locate the unexpected token, after any white space or comments. Input that isn't a module, such as an empty file, now throws instead of returning `null`.
- Generator `SNMP001` parse diagnostics are located at the unexpected token. They were previously off by one line and one column.

## Interoperability tests

The source-generator integration tests receive an SNMPv2 `linkUp` trap emitted by
Net-SNMP in Docker, decode its BER payload, and parse it through the generated
IF-MIB notification type. Its table-column varbinds use instance OIDs with the
row index suffix (for example, `ifIndex.99`), as required by SMIv2. Run them with:

```powershell
.\tests\SnmpSharpNet.Mib.SourceGenerator.IntegrationTests\run-integration-tests.ps1
```

These overloads operate on the MIB-defined notification-object sequence. For a decoded SNMPv2 Trap or Inform, use the generated namespace helper with the decoded `Pdu`: `Id.ParseNotifications(pdu)`. It identifies the notification from `pdu.TrapObjectID` and binds its remaining `pdu.VbList` in order; `Pdu.Decode` has already separated the protocol-defined `sysUpTime.0` and `snmpTrapOID.0` varbinds. The older dictionary notification-discovery overload is obsolete because it requires a non-standard synthetic notification-OID dictionary key and cannot preserve ordering or duplicate OIDs.

Generated notifications retain their instance-OID suffix in `NotificationIndexes`
and expose it as `InstanceOid`. `ToTrapPdu()` uses that instance OID as the
`snmpTrapOID`, allowing generated notifications to round-trip. If the MIB resolves
all notification columns to one table, the generator also emits typed properties
for that table's `INDEX` members. A name that would collide with a
notification-object property is prefixed with `Index`, so IF-MIB `linkUp` exposes
`IndexIfIndex` alongside its `IfIndex` value.

Notification parsing accepts a complete `Pdu`. It reads indexes from an instance
`snmpTrapOID`; for interoperating with senders such as Net-SNMP that use a bare
notification OID, it falls back to a common validated table-varbind suffix.

For interoperability, parsing is lenient in two further ways:

- Scalar notification objects are accepted both with the SMIv2 `.0` instance suffix
  and without it (some agents send e.g. `lldpStatsRemTablesInserts` for
  `lldpRemTablesChange`). `Populate` always emits the `.0` instance.
- Declared objects are matched in MIB order, but unrelated varbinds before, between
  or after them (e.g. `sysUpTime.0`, `sysDescr.0`) are tolerated. They are kept in
  original order in the notification's `AdditionalBindings` and appended after the
  declared objects by `Populate`.

`DEFVAL` is parsed as structured data and validated against its resolved syntax, including integer ranges, named enum/BITS values, OCTET STRING sizes, and object identifiers. `Counter32` and `Counter64` defaults are rejected. When a validated default can be represented by an SNMP runtime type, the generated leaf includes an explicit `CreateDefaultValue()` factory. It always returns a fresh mutable ASN.1 value:

```csharp
Integer32 first = MyMib.SomeLeaf.CreateDefaultValue();
Integer32 second = MyMib.SomeLeaf.CreateDefaultValue();
// first and second have the same value but are different instances.
```

For enumerated and BITS leaves `CreateDefaultValue()` returns the generated enum value instead (for example `Mode.Values.On` or `Flags.Bits.First | Flags.Bits.Ninth`).

## Enumerations, BITS and constraints

Named values are generated as C# enums, and leaves, table columns and notification objects use them instead of the raw ASN.1 type:

| MIB syntax | Generated type | Location |
| --- | --- | --- |
| Inline `INTEGER { ... }` on a scalar | `enum Values : int` | Nested in the leaf class, e.g. `Mode.Values.AutoDetect` |
| Inline `BITS { ... }` on a scalar | `[Flags] enum Bits : ulong` | Nested in the leaf class, e.g. `Flags.Bits.Ninth` |
| Inline enum/BITS on a table column | `{Column}Values` / `{Column}Bits` | Nested in the table entry, e.g. `IfTableEntry.AdminStatusValues.Up` |
| `TEXTUAL-CONVENTION` with enum/BITS syntax | `enum {Name}` | `Snmp.TextualConventions.{Module}`, e.g. `Snmp.TextualConventions.SNMPv2Tc.TruthValue` |

Labels are PascalCased (`auto-detect` becomes `AutoDetect`), and labels that format to the same identifier get a numeric suffix (`FooBar`, `FooBar_2`). Textual conventions whose names collide the same way (`Foo-Bar` and `FooBar` in one module) are suffixed too, in ordinal order of their MIB names. If the nested name would clash with its leaf class, `Enum` is appended (`Values.ValuesEnum`). BITS enums always include `None = 0` (a named bit such as `none(3)` is suffixed to `None_3`), and bit `n` maps to `1UL << n`.

Enumerated leaves parse to `TEnum?` and expose a `ToAsn(TEnum)` helper that produces the wire value. Values that are not named in the MIB still round-trip as unnamed enum values. On the wire, BITS remain an `OctetString` (first octet, most significant bit = bit 0). The runtime `SnmpBits.ToMask(...)` and `SnmpBits.FromMask(...)` helpers convert between the two forms. A BITS type with a named bit above 63 cannot fit in a `ulong`, so it keeps the `OctetString` type.

```csharp
Mode.Values? mode = Mode.Parse(values);
values[Mode.InstanceOid] = Mode.ToAsn(Mode.Values.AutoDetect);

Flags.Bits? flags = Flags.Parse(values);
OctetString wire = Flags.ToAsn(Flags.Bits.First | Flags.Bits.Ninth);
```

Range and size refinements on leaves that keep their ASN.1 type are exposed as constants and validators:

```csharp
long min = Percent.MinValue;          // INTEGER (0..100)
bool ok = Percent.IsValidValue(42);
int maxSize = Name.MaxSize;           // OCTET STRING (SIZE (0 | 4..8))
bool valid = Name.IsValidSize(2);     // false: the validator honours every range
```

Table entries expose the same members prefixed with the column name, for example `LabelMinSize`, `LabelMaxSize` and `IsValidLabelSize(int)`.

> **Breaking change:** leaves, table-entry fields and notification fields with enumerated or BITS syntax were previously typed as `Integer32` / `OctetString`. They now use the generated enums. To get the ASN.1 value, call the leaf's `ToAsn(...)` (or `new Integer32((int)value)` / `SnmpBits.FromMask((ulong)value)`).

# Benchmarks

Run from the repository root with the .NET 11 SDK:

```powershell
dotnet run -c Release --project .\benchmark\SnmpSharpNet.Benchmarks
dotnet run -c Release --project .\benchmark\SnmpSharpNet.Mib.Benchmarks -- --filter '*'
```

The first command runs the authentication benchmarks under both .NET 11 JIT and Native AOT.
The AOT job needs the [platform's Native AOT prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).
Both projects accept BenchmarkDotNet arguments after `--`, such as `--list flat` or `--filter`.
