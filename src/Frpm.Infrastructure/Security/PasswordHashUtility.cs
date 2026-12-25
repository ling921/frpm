using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Frpm.Infrastructure.Security;

public enum PasswordVerificationOutcome
{
    Failed = 0,
    Success = 1,
    SuccessRehashNeeded = 2
}

/// <summary>
/// 轻量 PBKDF2 密码哈希工具，兼容旧版 ASP.NET Core Identity v2/v3 哈希以便平滑迁移。
/// </summary>
public static class PasswordHashUtility
{
    private const string CurrentPrefix = "v1";
    private const int CurrentIterations = 210_000;
    private const int SaltSize = 16;
    private const int SubkeySize = 32;

    public static string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var subkey = Rfc2898DeriveBytes.Pbkdf2(password, salt, CurrentIterations, HashAlgorithmName.SHA256, SubkeySize);
        return $"{CurrentPrefix}${CurrentIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(subkey)}";
    }

    public static PasswordVerificationOutcome VerifyPassword(string? hashedPassword, string providedPassword)
    {
        if (string.IsNullOrWhiteSpace(hashedPassword) || string.IsNullOrEmpty(providedPassword))
        {
            return PasswordVerificationOutcome.Failed;
        }

        if (hashedPassword.StartsWith($"{CurrentPrefix}$", StringComparison.Ordinal))
        {
            return VerifyCurrentFormat(hashedPassword, providedPassword);
        }

        return VerifyLegacyIdentityFormat(hashedPassword, providedPassword);
    }

    private static PasswordVerificationOutcome VerifyCurrentFormat(string hashedPassword, string providedPassword)
    {
        var parts = hashedPassword.Split('$');
        if (parts.Length != 4
            || !int.TryParse(parts[1], out var iterations)
            || iterations < 10_000)
        {
            return PasswordVerificationOutcome.Failed;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expectedSubkey = Convert.FromBase64String(parts[3]);
            var actualSubkey = Rfc2898DeriveBytes.Pbkdf2(
                providedPassword,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expectedSubkey.Length);

            if (!CryptographicOperations.FixedTimeEquals(actualSubkey, expectedSubkey))
            {
                return PasswordVerificationOutcome.Failed;
            }

            return iterations < CurrentIterations
                ? PasswordVerificationOutcome.SuccessRehashNeeded
                : PasswordVerificationOutcome.Success;
        }
        catch (FormatException)
        {
            return PasswordVerificationOutcome.Failed;
        }
    }

    private static PasswordVerificationOutcome VerifyLegacyIdentityFormat(string hashedPassword, string providedPassword)
    {
        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(hashedPassword);
        }
        catch (FormatException)
        {
            return PasswordVerificationOutcome.Failed;
        }

        if (decoded.Length == 0)
        {
            return PasswordVerificationOutcome.Failed;
        }

        return decoded[0] switch
        {
            0x00 => VerifyIdentityV2(decoded, providedPassword),
            0x01 => VerifyIdentityV3(decoded, providedPassword),
            _ => PasswordVerificationOutcome.Failed
        };
    }

    private static PasswordVerificationOutcome VerifyIdentityV2(byte[] decoded, string providedPassword)
    {
        const int v2SaltLength = 16;
        const int v2SubkeyLength = 32;
        if (decoded.Length != 1 + v2SaltLength + v2SubkeyLength)
        {
            return PasswordVerificationOutcome.Failed;
        }

        var salt = decoded.AsSpan(1, v2SaltLength);
        var expectedSubkey = decoded.AsSpan(1 + v2SaltLength, v2SubkeyLength);
        var actualSubkey = Rfc2898DeriveBytes.Pbkdf2(providedPassword, salt, 1000, HashAlgorithmName.SHA1, v2SubkeyLength);
        return CryptographicOperations.FixedTimeEquals(actualSubkey, expectedSubkey)
            ? PasswordVerificationOutcome.SuccessRehashNeeded
            : PasswordVerificationOutcome.Failed;
    }

    private static PasswordVerificationOutcome VerifyIdentityV3(byte[] decoded, string providedPassword)
    {
        if (decoded.Length < 13)
        {
            return PasswordVerificationOutcome.Failed;
        }

        var prf = BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(1, 4));
        var iterCount = (int)BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(5, 4));
        var saltLength = (int)BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(9, 4));
        if (iterCount <= 0 || saltLength < 16 || decoded.Length <= 13 + saltLength)
        {
            return PasswordVerificationOutcome.Failed;
        }

        var algorithm = prf switch
        {
            0 => HashAlgorithmName.SHA1,
            1 => HashAlgorithmName.SHA256,
            2 => HashAlgorithmName.SHA512,
            _ => default
        };
        if (algorithm == default)
        {
            return PasswordVerificationOutcome.Failed;
        }

        var salt = decoded.AsSpan(13, saltLength);
        var expectedSubkey = decoded.AsSpan(13 + saltLength);
        if (expectedSubkey.Length < 16)
        {
            return PasswordVerificationOutcome.Failed;
        }

        var actualSubkey = Rfc2898DeriveBytes.Pbkdf2(providedPassword, salt, iterCount, algorithm, expectedSubkey.Length);
        return CryptographicOperations.FixedTimeEquals(actualSubkey, expectedSubkey)
            ? PasswordVerificationOutcome.SuccessRehashNeeded
            : PasswordVerificationOutcome.Failed;
    }
}
