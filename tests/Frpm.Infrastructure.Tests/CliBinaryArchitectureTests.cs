using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Frpm.Infrastructure.Runtime;

namespace Frpm.Infrastructure.Tests;

public sealed class CliBinaryArchitectureTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"frpm-arch-tests-{Guid.NewGuid():N}");

    public CliBinaryArchitectureTests() => Directory.CreateDirectory(_tempDir);

    [Theory]
    [InlineData(0x3E, "amd64")]
    [InlineData(0xB7, "arm64")]
    [InlineData(0x03, "386")]
    [InlineData(0x28, "arm")]
    [InlineData(0x102, "loong64")]
    public void Detects_elf_architecture_from_header(ushort machine, string expectedArch)
    {
        var path = Path.Combine(_tempDir, $"elf-{expectedArch}");
        var bytes = new byte[64];
        bytes[0] = 0x7f;
        bytes[1] = (byte)'E';
        bytes[2] = (byte)'L';
        bytes[3] = (byte)'F';
        bytes[4] = 2; // 64-bit
        bytes[5] = 1; // little-endian
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(18, 2), machine);
        File.WriteAllBytes(path, bytes);

        var detected = CliPackageManager.TryDetectBinaryPlatform(path);

        Assert.Equal(("linux", expectedArch), detected);
    }

    [Theory]
    [InlineData(0x8664, "amd64")]
    [InlineData(0xAA64, "arm64")]
    [InlineData(0x014C, "386")]
    [InlineData(0x01C4, "arm")]
    public void Detects_pe_architecture_from_header(ushort machine, string expectedArch)
    {
        var path = Path.Combine(_tempDir, $"pe-{expectedArch}.exe");
        var bytes = new byte[128];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(60, 4), 0x40);
        bytes[0x40] = (byte)'P';
        bytes[0x41] = (byte)'E';
        bytes[0x42] = 0;
        bytes[0x43] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x44, 2), machine);
        File.WriteAllBytes(path, bytes);

        var detected = CliPackageManager.TryDetectBinaryPlatform(path);

        Assert.Equal(("windows", expectedArch), detected);
    }

    [Fact]
    public async Task VerifyExecutableAsync_rejects_mismatched_architecture_for_current_platform()
    {
        var hostArch = TunnelProcessSupervisor.CurrentArchitecture();
        var wrongArch = hostArch == "arm64" ? "amd64" : "arm64";
        var path = Path.Combine(_tempDir, "wrong-arch-bin");

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var bytes = new byte[128];
            bytes[0] = (byte)'M';
            bytes[1] = (byte)'Z';
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(60, 4), 0x40);
            bytes[0x40] = (byte)'P';
            bytes[0x41] = (byte)'E';
            ushort machine = wrongArch == "arm64" ? (ushort)0xAA64 : (ushort)0x8664;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x44, 2), machine);
            File.WriteAllBytes(path, bytes);
        }
        else
        {
            var bytes = new byte[64];
            bytes[0] = 0x7f;
            bytes[1] = (byte)'E';
            bytes[2] = (byte)'L';
            bytes[3] = (byte)'F';
            bytes[4] = 2;
            bytes[5] = 1;
            ushort machine = wrongArch == "arm64" ? (ushort)0xB7 : (ushort)0x3E;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(18, 2), machine);
            File.WriteAllBytes(path, bytes);
        }

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CliPackageManager.VerifyExecutableAsync(path, CancellationToken.None));

        Assert.Contains(wrongArch, ex.Message);
        Assert.Contains("不匹配", ex.Message);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
    }
}
