using System.Text;

namespace SnmpSharpNet.Tests.AuthenticationTests;

public class AuthenticationSHA224Tests
{
    // RFC 4231 test cases 1 and 6. The key of case 6 is longer than the hash block, so it is hashed first.
    [Test]
    [Arguments((byte)0x0b, 20, "Hi There", "896fb1128abbdf196832107cd49df33f47b4b1169912ba4f53684b22")]
    [Arguments((byte)0xaa, 131, "Test Using Larger Than Block-Size Key - Hash Key First",
        "95e9a0db962095adaebe9b2d6f0dbce2d499f112f2d2b7273fa6870e")]
    public async Task HmacSha224MatchesRfc4231(byte keyByte, int keyLength, string data, string expected)
    {
        using var hmac = new HMACSHA224(Enumerable.Repeat(keyByte, keyLength).ToArray());

        var digest = hmac.ComputeHash(Encoding.ASCII.GetBytes(data));

        await Assert.That(Convert.ToHexStringLower(digest)).IsEqualTo(expected);
    }

    // Expected values follow RFC 3414 A.2.2 key localization with SHA-224, and RFC 7860's 16-byte HMAC truncation.
    [Test]
    public async Task PasswordToKeyIsConsistent()
    {
        byte[] knownValue =
        [
            187, 0, 171, 195, 217,
            13, 51, 72, 177, 197,
            180, 205, 204, 197, 45,
            91, 89, 213, 28, 202,
            250, 152, 216, 3, 142,
            27, 5, 151
        ];
        var auth = AuthenticationSHA224.Instance;
        var password = "password"u8.ToArray();
        var engineId = new byte[] { 0x80, 0x00, 0x13, 0x70, 0x02, 0x01 };
        var key = auth.PasswordToKey(password, engineId);
        await Assert.That(key.Length).IsEqualTo(knownValue.Length);
        for (int i = 0; i < knownValue.Length; i++)
        {
            await Assert.That(key[i]).IsEqualTo(knownValue[i]);
        }
    }

    [Test]
    public async Task AuthenticateProducesTruncatedRfc7860Mac()
    {
        var message = Enumerable.Range(0, 1500).Select(i => (byte)i).ToArray();

        var mac = AuthenticationSHA224.Instance.Authenticate("password"u8,
            [0x80, 0x00, 0x13, 0x70, 0x02, 0x01], message);

        await Assert.That(Convert.ToHexStringLower(mac)).IsEqualTo("532655ac5af506f6576d76dda74b93f8");
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(4)]
    [Arguments(8)]
    [Arguments(16)]
    [Arguments(32)]
    [Arguments(64)]
    [Arguments(128)]
    [Arguments(256)]
    [Arguments(512)]
    [Arguments(1024)]
    [Arguments(2048)]
    public async Task AnAuthenticatedBufferIsVerifiedByAuthenticateIncomingMessage(int packetLength)
    {
        var auth = AuthenticationSHA224.Instance;
        var password = "password"u8.ToArray();
        var engineId = new byte[] { 0x80, 0x00, 0x13, 0x70, 0x02, 0x01 };
        var packet = new byte[packetLength];
        Random.Shared.NextBytes(packet);
        var authenticate = auth.Authenticate(password, engineId, packet);
        var result = auth.AuthenticateIncomingMsg(password, engineId, authenticate, packet);
        await Assert.That(result).IsTrue();
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(4)]
    [Arguments(8)]
    [Arguments(16)]
    [Arguments(32)]
    [Arguments(64)]
    [Arguments(128)]
    [Arguments(256)]
    [Arguments(512)]
    [Arguments(1024)]
    [Arguments(2048)]
    public async Task AnAuthenticatedBufferWithTheWrongPasswordIsNotVerifiedByAuthenticateIncomingMessage(
        int packetLength)
    {
        var auth = AuthenticationSHA224.Instance;
        var password = "password"u8.ToArray();
        var password2 = "password2"u8.ToArray();
        var engineId = new byte[] { 0x80, 0x00, 0x13, 0x70, 0x02, 0x01 };
        var packet = new byte[packetLength];
        Random.Shared.NextBytes(packet);
        var authenticate = auth.Authenticate(password, engineId, packet);
        var result = auth.AuthenticateIncomingMsg(password2, engineId, authenticate, packet);
        await Assert.That(result).IsFalse();
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(4)]
    [Arguments(8)]
    [Arguments(16)]
    [Arguments(32)]
    [Arguments(64)]
    [Arguments(128)]
    [Arguments(256)]
    [Arguments(512)]
    [Arguments(1024)]
    [Arguments(2048)]
    public async Task AnAuthenticatedBufferWithTheWrongEngineIdIsNotVerifiedByAuthenticateIncomingMessage(
        int packetLength)
    {
        var auth = AuthenticationSHA224.Instance;
        var password = "password"u8.ToArray();
        var engineId = new byte[] { 0x80, 0x00, 0x13, 0x70, 0x02, 0x01 };
        var engineId2 = new byte[] { 0x80, 0x00, 0x13, 0x70, 0x02, 0x02 };
        var packet = new byte[packetLength];
        Random.Shared.NextBytes(packet);
        var authenticate = auth.Authenticate(password, engineId, packet);
        var result = auth.AuthenticateIncomingMsg(password, engineId2, authenticate, packet);
        await Assert.That(result).IsFalse();
    }
}