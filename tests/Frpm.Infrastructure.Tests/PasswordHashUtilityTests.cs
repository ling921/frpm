using System.Buffers.Binary;
using System.Security.Cryptography;
using Frpm.Infrastructure.Security;

namespace Frpm.Infrastructure.Tests;

public sealed class PasswordHashUtilityTests
{
    [Fact]
    public void Hash_and_verify_current_format_succeeds_and_rejects_wrong_password()
    {
        var hash = PasswordHashUtility.HashPassword("StrongPass!123");

        Assert.StartsWith("v1$", hash, StringComparison.Ordinal);
        Assert.Equal(PasswordVerificationOutcome.Success, PasswordHashUtility.VerifyPassword(hash, "StrongPass!123"));
        Assert.Equal(PasswordVerificationOutcome.Failed, PasswordHashUtility.VerifyPassword(hash, "WrongPass!123"));
        Assert.Equal(PasswordVerificationOutcome.Failed, PasswordHashUtility.VerifyPassword(null, "StrongPass!123"));
    }

    [Fact]
    public void Verify_supports_legacy_aspnet_identity_v3_pbkdf2_hashes_and_flags_rehash()
    {
        const string password = "LegacyPassword@2026";
        var salt = RandomNumberGenerator.GetBytes(16);
        var subkey = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA512, 32);

        var bytes = new byte[13 + salt.Length + subkey.Length];
        bytes[0] = 0x01; // Identity v3 marker
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(1, 4), 2); // HMACSHA512
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(5, 4), 100_000);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(9, 4), (uint)salt.Length);
        salt.CopyTo(bytes.AsSpan(13));
        subkey.CopyTo(bytes.AsSpan(13 + salt.Length));

        var legacyHash = Convert.ToBase64String(bytes);

        Assert.Equal(PasswordVerificationOutcome.SuccessRehashNeeded, PasswordHashUtility.VerifyPassword(legacyHash, password));
        Assert.Equal(PasswordVerificationOutcome.Failed, PasswordHashUtility.VerifyPassword(legacyHash, "not-the-password"));
    }
}
