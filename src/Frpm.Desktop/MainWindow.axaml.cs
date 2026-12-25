using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Application;
using Frpm.Desktop.ViewModels;
using Frpm.Domain.Enums;

namespace Frpm.Desktop;

internal sealed partial class MainWindow : Window
{
    private readonly IFrpmWorkspace _workspace;
    private readonly DesktopOAuthFlow _oauth;
    private readonly string _dataDirectory;
    private readonly Func<Task> _exitApplication;
    private readonly DispatcherTimer _refreshTimer;
    private readonly MainWindowViewModel _vm;

    internal bool AllowClose { get; set; }
    internal bool TrayAvailable { get; set; } = true;

    internal MainWindow(IFrpmWorkspace workspace, DesktopOAuthFlow oauth, string dataDirectory, Func<Task> exitApplication)
    {
        _workspace = workspace;
        _oauth = oauth;
        _dataDirectory = dataDirectory;
        _exitApplication = exitApplication;

        InitializeComponent();

        _vm = new MainWindowViewModel(
            workspace,
            dataDirectory,
            ApplyTheme,
            CopyTextAsync,
            OpenTunnelEditorAsync,
            OpenProviderEditorAsync,
            OpenCliInstallDialogAsync,
            ExportLogAsync,
            ConfirmAsync);

        DataContext = _vm;

        TitleDragRegion.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        TitleDragRegion.DoubleTapped += (_, _) => ToggleWindowState();
        MinimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        MaximizeButton.Click += (_, _) => ToggleWindowState();
        CloseButton.Click += (_, _) => Close();

        KeyDown += OnWindowKeyDown;

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _refreshTimer.Tick += async (_, _) =>
        {
            if (!IsVisible) return;
            if (_vm.ActivePageKey == "runs")
                await _vm.Runs.PollSelectedLogAsync();
            else
                await _vm.RefreshCurrentPageAsync();
        };
    }

    internal async Task InitializeAsync()
    {
        await _vm.InitializeAsync();
        _refreshTimer.Start();
    }

    internal void StopRefreshing() => _refreshTimer.Stop();
    internal Task RunActionAsync(Func<Task> action) => _vm.RunActionAsync(action);
    internal void ReportError(Exception ex) => _vm.ReportError(ex);

    private void ToggleWindowState() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if ((e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
            && e.Key == Key.K)
        {
            e.Handled = true;
            if (_vm.IsPaletteOpen) _vm.ClosePalette();
            else
            {
                _ = _vm.OpenPaletteAsync();
                Dispatcher.UIThread.Post(() => PaletteInput.Focus());
            }
        }
        else if (e.Key == Key.Escape && _vm.IsPaletteOpen)
        {
            e.Handled = true;
            _vm.ClosePalette();
        }
    }

    private void OnPaletteItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CommandPaletteItem item })
        {
            item.Execute();
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!AllowClose && TrayAvailable)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        if (!AllowClose && !TrayAvailable)
        {
            e.Cancel = true;
            _ = ConfirmExitWithoutTrayAsync();
            return;
        }
        base.OnClosing(e);
    }

    private async Task ConfirmExitWithoutTrayAsync()
    {
        if (await ConfirmAsync("当前桌面环境不支持系统托盘。确定退出 FRPM 并停止本地隧道吗？"))
        {
            await _exitApplication();
        }
    }

    private void ApplyTheme(UserPreferencesModel prefs)
    {
        DesktopApplication.SetAccent(prefs.ThemeLightPrimaryColor, prefs.ThemeDarkPrimaryColor);
        var variant = prefs.ThemeMode.ToLowerInvariant() switch
        {
            "dark" => ThemeVariant.Dark,
            "light" => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };
        RequestedThemeVariant = variant;
        if (Avalonia.Application.Current is not null)
            Avalonia.Application.Current.RequestedThemeVariant = variant;
    }

    private async Task CopyTextAsync(string text)
    {
        if (Clipboard is not null)
        {
            await Clipboard.SetTextAsync(text);
            _vm.ShowStatus($"已复制：{text}", isError: false);
        }
    }

    private async Task<bool> ConfirmAsync(string message)
    {
        var dialog = new Window
        {
            Title = "确认操作",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };
        var confirmed = false;
        var cancel = new Button { Content = "取消" };
        cancel.Classes.Add("secondary");
        cancel.Click += (_, _) => dialog.Close();

        var ok = new Button { Content = "确认" };
        ok.Classes.Add("primary");
        ok.Click += (_, _) => { confirmed = true; dialog.Close(); };

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 13 },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancel, ok }
                }
            }
        };
        await dialog.ShowDialog(this);
        return confirmed;
    }

    private async Task OpenProviderEditorAsync(ProviderAccountModel? editing)
    {
        var providers = BuiltInProviderCatalog.All;
        var typeBox = new ComboBox
        {
            ItemsSource = providers.Select(p => p.DisplayName).ToList(),
            SelectedIndex = editing is null ? 0 : providers.ToList().FindIndex(p => p.Type == editing.ProviderType),
            IsEnabled = editing is null
        };
        var nameBox = new TextBox { Text = editing?.DisplayName ?? "", Watermark = "例如：主账号" };
        var urlBox = new TextBox { Text = editing?.ApiBaseUrl ?? providers[0].DefaultApiBaseUrl };
        var tokenBox = new TextBox { PasswordChar = '•', Watermark = editing is null ? "输入 API Access Token" : "留空表示保持原有令牌不变" };
        tokenBox.Classes.Add("revealPasswordButton");
        var clientIdBox = new TextBox { Text = editing?.ClientId ?? "", Watermark = "LoliaFrp OAuth Client ID（可选）" };
        var clientSecretBox = new TextBox { PasswordChar = '•', Watermark = editing?.HasClientSecret == true ? "已保存（留空不变）" : "OAuth Client Secret（可选）" };
        clientSecretBox.Classes.Add("revealPasswordButton");
        var enabledCheck = new CheckBox { Content = "启用此账号并参与后台自动同步", IsChecked = editing?.Enabled ?? true };

        typeBox.SelectionChanged += (_, _) =>
        {
            if (editing is null && typeBox.SelectedIndex >= 0 && typeBox.SelectedIndex < providers.Count)
                urlBox.Text = providers[typeBox.SelectedIndex].DefaultApiBaseUrl;
        };

        var oauthBtn = new Button { Content = "使用 LoliaFrp OAuth 授权", HorizontalAlignment = HorizontalAlignment.Left };
        oauthBtn.Classes.Add("secondary");

        var form = new FormDialog(editing is null ? "添加供应商账号" : "编辑供应商账号", "保存账号");
        form.AddField("供应商类型", typeBox);
        form.AddField("账号显示名称", nameBox);
        form.AddField("API 基础地址", urlBox);
        form.AddField("访问令牌 (Access Token)", tokenBox);
        form.AddField("LoliaFrp OAuth Client ID", clientIdBox);
        form.AddField("LoliaFrp OAuth Client Secret", clientSecretBox);
        form.AddControl(oauthBtn);
        form.AddControl(enabledCheck);

        oauthBtn.Click += async (_, _) =>
        {
            try
            {
                await _oauth.AuthorizeLoliaAsync(
                    new StartLoliaOAuthRequest
                    {
                        AccountId = editing?.Id,
                        DisplayName = string.IsNullOrWhiteSpace(nameBox.Text) ? "LoliaFrp" : nameBox.Text.Trim(),
                        ApiBaseUrl = urlBox.Text?.Trim() ?? "",
                        ClientId = clientIdBox.Text?.Trim() ?? "",
                        ClientSecret = string.IsNullOrWhiteSpace(clientSecretBox.Text) ? null : clientSecretBox.Text.Trim(),
                        CallbackUrl = "http://127.0.0.1:18181/oauth/lolia/callback",
                        Enabled = enabledCheck.IsChecked ?? true
                    },
                    url => { DesktopShell.OpenUrl(url); return Task.CompletedTask; });
                form.Close();
                _vm.ShowStatus("LoliaFrp OAuth 授权成功", isError: false);
                await _vm.RefreshCurrentPageAsync();
            }
            catch (Exception ex)
            {
                _vm.ReportError(ex);
            }
        };

        if (await form.ShowDialog<bool>(this))
        {
            var selectedProvider = providers[Math.Max(0, typeBox.SelectedIndex)].Type;
            await _vm.RunActionAsync(() => _workspace.SaveAccountAsync(new SaveProviderAccountRequest
            {
                Id = editing?.Id,
                ProviderType = selectedProvider,
                DisplayName = nameBox.Text?.Trim() ?? "",
                ApiBaseUrl = urlBox.Text?.Trim() ?? "",
                Enabled = enabledCheck.IsChecked ?? true,
                AccessToken = string.IsNullOrWhiteSpace(tokenBox.Text) ? null : tokenBox.Text.Trim(),
                ClientId = string.IsNullOrWhiteSpace(clientIdBox.Text) ? null : clientIdBox.Text.Trim(),
                ClientSecret = string.IsNullOrWhiteSpace(clientSecretBox.Text) ? null : clientSecretBox.Text.Trim()
            }), editing is null ? "供应商账号已添加" : "供应商账号已更新");
        }
    }

    private async Task OpenTunnelEditorAsync(TunnelModel? editing, IReadOnlyList<ProviderAccountModel> accounts)
    {
        if (accounts.Count == 0)
        {
            _vm.ShowStatus("请先在「供应商账号」页添加账号。", isError: true);
            return;
        }

        var accBox = new ComboBox
        {
            ItemsSource = accounts.Select(a => a.DisplayName).ToList(),
            SelectedIndex = editing is null ? 0 : Math.Max(0, accounts.ToList().FindIndex(a => a.Id == editing.ProviderAccountId)),
            IsEnabled = editing is null
        };
        var nameBox = new TextBox { Text = editing?.Name ?? "", Watermark = "例如：Home-SSH" };
        var typeBox = new ComboBox { ItemsSource = new[] { "tcp", "udp", "http", "https" }, SelectedItem = editing?.Type ?? "tcp" };
        var selectedNodeId = editing?.NodeId;
        var nodeDisplay = new TextBox { Text = editing?.NodeName ?? editing?.NodeId ?? "", IsReadOnly = true, Watermark = "点击右侧选择节点" };
        var pickNodeBtn = new Button { Content = "选择节点", IsEnabled = editing is null };
        pickNodeBtn.Classes.Add("secondary");
        var localAddrBox = new TextBox { Text = editing?.LocalAddress ?? "127.0.0.1" };
        var localPortBox = new TextBox { Text = editing?.LocalPort?.ToString() ?? "", Watermark = "1–65535" };
        var remotePortBox = new TextBox { Text = "", Watermark = "留空自动分配" };
        var domainBox = new TextBox { Text = editing?.ProviderDomain ?? "", Watermark = "HTTP/HTTPS 绑定域名" };
        var remarkBox = new TextBox { Text = editing?.Remark ?? "", Watermark = "可选备注" };
        var probeStatus = new TextBlock { FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var probeBtn = new Button { Content = "测试本地连通性", HorizontalAlignment = HorizontalAlignment.Left };
        probeBtn.Classes.Add("secondary");

        pickNodeBtn.Click += async (_, _) =>
        {
            var acc = accounts[Math.Max(0, accBox.SelectedIndex)];
            try
            {
                var nodes = await _workspace.GetNodesAsync(acc.Id);
                var picker = new NodeSelectorDialog(nodes, selectedNodeId, defaultProtocol: typeBox.SelectedItem?.ToString());
                var picked = await picker.ShowDialog<ProviderNodeModel?>(this);
                if (picked is not null)
                {
                    selectedNodeId = picked.Id;
                    nodeDisplay.Text = picked.Name;
                }
            }
            catch (Exception ex) { _vm.ReportError(ex); }
        };

        probeBtn.Click += async (_, _) =>
        {
            if (!int.TryParse(localPortBox.Text?.Trim(), out var port))
            {
                probeStatus.Text = "请先填写有效的本地端口。";
                return;
            }
            try
            {
                var res = await _workspace.TestEndpointAsync(new LocalEndpointTestRequest(
                    localAddrBox.Text?.Trim() ?? "127.0.0.1",
                    port,
                    typeBox.SelectedItem?.ToString() ?? "tcp"));
                probeStatus.Text = res.Message;
            }
            catch (Exception ex) { probeStatus.Text = ex.Message; }
        };

        var nodeRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(nodeDisplay, 0);
        Grid.SetColumn(pickNodeBtn, 1);
        nodeRow.Children.Add(nodeDisplay);
        nodeRow.Children.Add(pickNodeBtn);

        var form = new FormDialog(editing is null ? "新建隧道" : $"编辑隧道 · {editing.Name}", "保存隧道");
        form.AddField("所属供应商账号", accBox);
        form.AddField("隧道名称", nameBox);
        form.AddField("协议类型", typeBox);
        if (editing is null) form.AddField("远端节点", nodeRow);
        form.AddField("本地目标地址", localAddrBox);
        form.AddField("本地端口", localPortBox);
        form.AddControl(probeBtn);
        form.AddControl(probeStatus);
        form.AddField("远程端口（TCP/UDP 可选）", remotePortBox);
        form.AddField("绑定域名（HTTP/HTTPS）", domainBox);
        form.AddField("备注", remarkBox);

        if (await form.ShowDialog<bool>(this))
        {
            var acc = accounts[Math.Max(0, accBox.SelectedIndex)];
            var tunnelType = typeBox.SelectedItem?.ToString() ?? "tcp";
            await _vm.RunActionAsync(() => _workspace.SaveTunnelAsync(new SaveTunnelRequest
            {
                ProviderAccountId = acc.Id,
                TunnelId = editing?.Id,
                RemoteId = editing?.RemoteId,
                Name = nameBox.Text?.Trim() ?? "",
                Remark = string.IsNullOrWhiteSpace(remarkBox.Text) ? null : remarkBox.Text.Trim(),
                Type = tunnelType,
                NodeId = selectedNodeId,
                LocalAddress = localAddrBox.Text?.Trim() ?? "127.0.0.1",
                LocalPort = int.TryParse(localPortBox.Text?.Trim(), out var lp) ? lp : null,
                RemotePort = int.TryParse(remotePortBox.Text?.Trim(), out var rp) ? rp : null,
                CustomDomain = string.IsNullOrWhiteSpace(domainBox.Text) ? null : domainBox.Text.Trim()
            }), editing is null ? "隧道已创建" : "隧道配置已更新");
        }
    }

    private async Task OpenCliInstallDialogAsync(bool fromUrl)
    {
        var providers = BuiltInProviderCatalog.All;
        var typeBox = new ComboBox { ItemsSource = providers.Select(p => p.DisplayName).ToList(), SelectedIndex = 0 };
        var versionBox = new TextBox { Watermark = "例如：0.51.0" };
        var urlBox = new TextBox { Watermark = "https://.../frpc.zip 或 .tar.gz" };
        var shaBox = new TextBox { Watermark = "可选 64 位 SHA-256" };
        var activateCheck = new CheckBox { Content = "安装完成后立即激活", IsChecked = true };
        var replaceCheck = new CheckBox { Content = "若同版本已存在则覆盖替换", IsChecked = false };

        IStorageFile? pickedFile = null;
        var fileLabel = new TextBlock { Text = "未选择文件", FontSize = 12 };
        var pickFileBtn = new Button { Content = "选择本地安装包" };
        pickFileBtn.Classes.Add("secondary");
        pickFileBtn.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "选择 frpc 安装包", AllowMultiple = false });
            pickedFile = files.FirstOrDefault();
            fileLabel.Text = pickedFile?.Name ?? "未选择文件";
        };

        var form = new FormDialog(fromUrl ? "从直链安装 frpc" : "上传本地 frpc 安装包", "开始安装");
        form.AddField("供应商", typeBox);
        form.AddField("版本号", versionBox);
        if (fromUrl)
        {
            form.AddField("文件直链 (HTTP/HTTPS)", urlBox);
        }
        else
        {
            form.AddControl(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { pickFileBtn, fileLabel } });
        }
        form.AddField("期望 SHA-256（可选）", shaBox);
        form.AddControl(activateCheck);
        form.AddControl(replaceCheck);

        if (await form.ShowDialog<bool>(this))
        {
            var provider = providers[Math.Max(0, typeBox.SelectedIndex)].Type;
            var version = versionBox.Text?.Trim() ?? "";
            var sha = string.IsNullOrWhiteSpace(shaBox.Text) ? null : shaBox.Text.Trim();
            var replace = replaceCheck.IsChecked ?? false;
            var activate = activateCheck.IsChecked ?? true;

            if (fromUrl)
            {
                await _vm.RunActionAsync(() => _workspace.InstallCliAsync(new InstallCliFromUrlRequest
                {
                    ProviderType = provider,
                    Version = version,
                    Url = urlBox.Text?.Trim() ?? "",
                    Sha256 = sha,
                    ReplaceExisting = replace,
                    ActivateAfterInstall = activate
                }), "CLI 软件包安装成功");
            }
            else if (pickedFile is not null)
            {
                await _vm.RunActionAsync(async () =>
                {
                    await using var stream = await pickedFile.OpenReadAsync();
                    var length = stream.CanSeek ? stream.Length : 0;
                    await _workspace.InstallCliFileAsync(provider, version, pickedFile.Name, stream, length, sha, replace, activate);
                }, "CLI 软件包上传并安装成功");
            }
        }
    }

    private async Task ExportLogAsync(Guid runId)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出运行日志",
            SuggestedFileName = $"frpm-run-{runId:N}.log",
            DefaultExtension = "log"
        });
        if (file is null) return;
        await _vm.RunActionAsync(async () =>
        {
            await using var stream = await file.OpenWriteAsync();
            await _workspace.ExportLogAsync(runId, stream);
        }, $"日志已导出至 {file.Name}");
    }
}
