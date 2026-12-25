namespace Frpm.Domain.Entities;

public sealed class UserAccount
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserName { get; set; } = string.Empty;
    public string NormalizedUserName { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public bool MustChangePassword { get; set; }
    public int SessionVersion { get; set; } = 1;
    public string ThemeMode { get; set; } = "auto";
    public string ThemePrimaryColor { get; set; } = "#4f46e5";
    public string ThemeSecondaryColor { get; set; } = "#52606d";
    public string ThemeDarkPrimaryColor { get; set; } = "#6366f1";
    public string ThemeDarkSecondaryColor { get; set; } = "#a1a1aa";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
