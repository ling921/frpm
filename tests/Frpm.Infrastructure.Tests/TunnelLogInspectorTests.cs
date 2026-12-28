using Frpm.Infrastructure.Runtime;

namespace Frpm.Infrastructure.Tests;

public sealed class TunnelLogInspectorTests
{
    [Theory]
    [InlineData("2026-12-28 07:52:48.960 [I] [1494b9010ff4f58d] 登录节点成功, RunId: [1494b9010ff4f58d]")]
    [InlineData("2026-12-28 10:12:04.412 [I] [9b4f21c8a03e7d11] 登录节点成功，RunId: [9b4f21c8a03e7d11]")]
    [InlineData("2026-12-28 07:52:49.124 [I] [1494b9010ff4f58d] 启动 [tcp] 隧道 [***.terraria] 成功, 您可以使用 [8.148.27.215:39320] 访问您的服务")]
    [InlineData("2026-12-28 10:12:04.588 [I] [9b4f21c8a03e7d11] 启动 [https] 隧道 [Web-Gateway] 成功，已绑定 4 个自定义域名")]
    [InlineData("2026/08/25 13:28:49 [I] 隧道启动成功")]
    [InlineData("2026-12-28 09:40:10.351 [I] [Dev-SSH] TCP 映射就绪 -> cn-sh-03.example.net:24822 -> 127.0.0.1:22")]
    [InlineData("2026/08/25 13:28:49 [I] [proxy_service.go:100] [abc] [web] start proxy success")]
    [InlineData("2026/08/25 13:28:49 [I] [service.go:290] [abc] login to server success, get run id [abc]")]
    [InlineData("2026/08/25 13:28:49 [I] [proxy_manager.go:150] [abc] proxy added: [web]")]
    public void Inspect_RecognisesConnectedLines_EnglishAndChinese(string line)
    {
        var result = TunnelLogInspector.Inspect(line);

        Assert.Equal(TunnelLogInspectionKind.Connected, result.Kind);
    }

    [Theory]
    [InlineData("2026-12-28 07:52:48.960 [I] [1494b9010ff4f58d] 隧道 [***.terraria] 登记成功")]
    [InlineData("2026-12-28 07:52:48.960 [I] [1494b9010ff4f58d] 隧道 [error] 登记成功")]
    [InlineData("2026-12-28 07:52:48.960 [I] [1494b9010ff4f58d] 隧道 [failed-test] 登记成功")]
    [InlineData("2026-12-28 07:52:48.960 [W] 隧道 [my-err] 重试提示")]
    [InlineData("2026-12-28 07:52:48.960 [D] override timeout setting for berry")]
    [InlineData("tunnel name is terraria")]
    [InlineData("current override deferred interrupt preferred errorpage")]
    [InlineData("")]
    public void Inspect_DoesNotFlagBenignLinesOrSubstringsAsErrors(string line)
    {
        var result = TunnelLogInspector.Inspect(line);

        Assert.Equal(TunnelLogInspectionKind.None, result.Kind);
    }

    [Theory]
    [InlineData("2026-12-28 07:52:48.960 [E] [1494b9010ff4f58d] 连接节点失败")]
    [InlineData("2026-12-28 07:52:48.960 [ERR] dial tcp 1.2.3.4:7000: i/o timeout")]
    [InlineData("2026-12-28 07:52:48.960 [ERROR] unexpected EOF")]
    [InlineData("2026-12-28 07:52:48.960 [F] fatal crash")]
    [InlineData("Error: connection refused")]
    [InlineData("ERR failed to connect to server")]
    [InlineData("dial tcp 127.0.0.1:7000 failed")]
    [InlineData("panic: runtime exception")]
    public void Inspect_FlagsStructuredAndUnstructuredErrorLines(string line)
    {
        var result = TunnelLogInspector.Inspect(line);

        Assert.Equal(TunnelLogInspectionKind.Error, result.Kind);
        Assert.Equal(line, result.ErrorMessage);
    }

    [Fact]
    public void Inspect_RecognisesOnlineConflict()
    {
        var result = TunnelLogInspector.Inspect("2026-12-28 07:52:48.960 [E] API 错误: 隧道当前在线");

        Assert.Equal(TunnelLogInspectionKind.OnlineConflict, result.Kind);
        Assert.Equal("远端隧道当前在线，存在残留会话", result.ErrorMessage);
    }

    [Theory]
    [InlineData("2026-12-28 07:52:48.960 [E] 获取隧道 [12345] 配置失败", "获取隧道配置失败")]
    [InlineData("2026-12-28 07:52:48.960 [W] 请使用“生成启动配置”", "提示需在控制台生成启动配置")]
    [InlineData("2026-12-28 07:52:48.960 [I] authorization failed", "FRP 认证失败，请检查密钥")]
    [InlineData("2026-12-28 07:52:48.960 [E] token is not valid", "FRP 认证失败，请检查密钥")]
    public void Inspect_RecognisesFatalErrorsEvenWithNonErrorLevel(string line, string expectedMessage)
    {
        var result = TunnelLogInspector.Inspect(line);

        Assert.Equal(TunnelLogInspectionKind.FatalError, result.Kind);
        Assert.Equal(expectedMessage, result.ErrorMessage);
    }
}
