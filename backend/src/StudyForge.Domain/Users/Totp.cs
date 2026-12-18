using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace StudyForge.Domain.Users;

/// <summary>
/// Time-based one-time codes as authenticator apps make them (RFC 6238 on top of RFC 4226): HMAC-SHA1, 6 digits, a new code every 30 seconds.
/// These are the only parameters that every app supports. SHA-1 is safe here: HMAC does not depend on collision resistance.
/// </summary>
public static class Totp
{
    /// <summary>Length of the shared secret in bytes (160 bits, as RFC 4226 recommends).</summary>
    public const int SecretBytes = 20;

    /// <summary>Digits of a code.</summary>
    public const int Digits = 6;

    /// <summary>Seconds one code lasts.</summary>
    public const int StepSeconds = 30;

    /// <summary>Codes before and after the present one that are accepted, because clocks differ a little.</summary>
    public const int Tolerance = 1;

    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>Makes a random secret.</summary>
    public static byte[] GenerateSecret() => RandomNumberGenerator.GetBytes(SecretBytes);

    /// <summary>Number of the 30-second step a moment belongs to.</summary>
    public static long StepAt(DateTimeOffset moment) => moment.ToUnixTimeSeconds() / StepSeconds;

    /// <summary>The code of a step.</summary>
    public static string CodeFor(byte[] secret, long step)
    {
        ArgumentNullException.ThrowIfNull(secret);
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
#pragma warning disable CA5350 // required by RFC 6238 and by the apps, see the summary of the class
        var hash = HMACSHA1.HashData(secret, counter);
#pragma warning restore CA5350
        var offset = hash[^1] & 0x0f;
        var number = (BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset)) & 0x7fffffff) % 1_000_000;
        return number.ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>Finds the step whose code was typed, looking at the present step and <see cref="Tolerance"/> steps around it.</summary>
    /// <returns>The step, or <c>null</c> when the code is wrong.</returns>
    public static long? FindStep(byte[] secret, string code, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(code);
        var typed = Encoding.UTF8.GetBytes(code);
        long? found = null;
        for (var step = StepAt(now) - Tolerance; step <= StepAt(now) + Tolerance; step++)
        {
            // Every step is compared, in constant time, so that the duration says nothing about the code.
            if (CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(CodeFor(secret, step)), typed))
            {
                found = step;
            }
        }

        return found;
    }

    /// <summary>Writes a secret the way authenticator apps read it (RFC 4648, without padding).</summary>
    public static string ToBase32(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var text = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = ((buffer << 8) | b) & 0xfff;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                text.Append(Base32[(buffer >> bits) & 31]);
            }
        }

        if (bits > 0)
        {
            text.Append(Base32[(buffer << (5 - bits)) & 31]);
        }

        return text.ToString();
    }
}
