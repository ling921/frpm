namespace Frpm.Infrastructure.Options;

public sealed class FrpmMeFrpOptions
{
    public const string SectionName = "Frpm:Providers:MeFrp";

    /// <summary>
    /// ME Frp CLI 快捷启动时传递的 --dns-server 策略：
    /// "auto"（默认，Linux/Docker 环境下检测到 /etc/resolv.conf 包含 127.0.0.11 时自动使用）、
    /// "off"/"none"/"disabled"（禁用），或指定 DNS 服务器地址（如 "127.0.0.11"、"223.5.5.5"）。
    /// </summary>
    public string DnsServer { get; set; } = "auto";
}
