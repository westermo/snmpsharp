using System.Text;

namespace SnmpSharpNet.Tests.Security;

public class Sha224Tests
{
    [Test]
    [Arguments("", "d14a028c2a3a2bc9476102bb288234c415a2b01f828ea62ac5b3e42f")]
    [Arguments("The quick brown fox jumps over the lazy dog",
        "730e109bd7a8a32b1cb9d9a09aa2325d2430587ddbc0c38bad911525")]
    [Arguments("The quick brown fox jumps over the lazy dog.",
        "619cba8e8e05826e9b8c519c0a5c68f4fb653e8a3d8aa04bb2c8cd4c")]
    [Arguments("hello world", "2f05477fc24bb4faefd86517156dafdecec45b8ad3cf2522a563582b")]
    [Arguments("GeeksForGeeks", "c9e0629b317667db73eaa051cf05f4c5896f5c0c7c2cec4589919d02")]
    [Arguments("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        "fb0bd626a70c28541dfa781bb5cc4d7d7f56622a58f01a0b1ddd646f")]
    public async Task Sha224Test(string input, string output)
    {
        var hash = SHA224.HashData(Encoding.UTF8.GetBytes(input));
        await Assert.That(Convert.ToHexStringLower(hash))
            .IsEqualTo(output);
    }

    [Test]
    [Arguments("", "d14a028c2a3a2bc9476102bb288234c415a2b01f828ea62ac5b3e42f")]
    [Arguments("The quick brown fox jumps over the lazy dog",
        "730e109bd7a8a32b1cb9d9a09aa2325d2430587ddbc0c38bad911525")]
    [Arguments("The quick brown fox jumps over the lazy dog.",
        "619cba8e8e05826e9b8c519c0a5c68f4fb653e8a3d8aa04bb2c8cd4c")]
    [Arguments("hello world", "2f05477fc24bb4faefd86517156dafdecec45b8ad3cf2522a563582b")]
    [Arguments("GeeksForGeeks", "c9e0629b317667db73eaa051cf05f4c5896f5c0c7c2cec4589919d02")]
    public async Task Sha224TestInstance(string input, string output)
    {
        using var sha = SHA224.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
        await Assert.That(Convert.ToHexStringLower(hash))
            .IsEqualTo(output);
    }

    [Test]
    [Arguments("", "d14a028c2a3a2bc9476102bb288234c415a2b01f828ea62ac5b3e42f")]
    [Arguments("The quick brown fox jumps over the lazy dog",
        "730e109bd7a8a32b1cb9d9a09aa2325d2430587ddbc0c38bad911525")]
    [Arguments("The quick brown fox jumps over the lazy dog.",
        "619cba8e8e05826e9b8c519c0a5c68f4fb653e8a3d8aa04bb2c8cd4c")]
    [Arguments("hello world", "2f05477fc24bb4faefd86517156dafdecec45b8ad3cf2522a563582b")]
    [Arguments("GeeksForGeeks", "c9e0629b317667db73eaa051cf05f4c5896f5c0c7c2cec4589919d02")]
    public async Task Sha224TestInstanceInParts(string input, string output)
    {
        using var sha = SHA224.Create();
        var first = input[..(input.Length / 3)];
        var second = input[(input.Length / 3)..(input.Length * 2 / 3)];
        var third = input[(input.Length * 2 / 3)..];
        sha.TransformBlock(Encoding.UTF8.GetBytes(first), 0, first.Length, null, 0);
        sha.TransformBlock(Encoding.UTF8.GetBytes(second), 0, second.Length, null, 0);
        sha.TransformFinalBlock(Encoding.UTF8.GetBytes(third), 0, third.Length);
        var hash = sha.Hash!;
        await Assert.That(Convert.ToHexStringLower(hash))
            .IsEqualTo(output);
    }

    [Test]
    public async Task Sha224StreamsMultiBlockInput()
    {
        // FIPS 180-2 example: one million 'a' bytes, fed in chunks that don't align with the 64-byte block.
        var chunk = Enumerable.Repeat((byte)'a', 1000).ToArray();
        using var sha = SHA224.Create();
        for (var i = 0; i < 1000; i++)
            sha.TransformBlock(chunk, 0, chunk.Length, null, 0);
        sha.TransformFinalBlock([], 0, 0);

        await Assert.That(Convert.ToHexStringLower(sha.Hash!))
            .IsEqualTo("20794655980c91d8bbb4c1ea97618a4bf03f42581948b2ee4ee7ad67");
    }
}