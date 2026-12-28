using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Frpm.Abstractions.Models;

namespace Frpm.Desktop;

internal sealed class NodeSelectorDialog : Window
{
    private readonly IReadOnlyList<ProviderNodeModel> _allNodes;
    private readonly bool _isSelectionMode;
    private readonly TextBox _searchBox;
    private readonly ComboBox _protocolBox;
    private readonly CheckBox _onlyOnlineBox;
    private readonly CheckBox _onlyLowLoadBox;
    private readonly Button _toggleAllButton;
    private readonly TextBlock _matchCountText;
    private readonly TextBlock _selectedSummaryText;
    private readonly Button _confirmButton;
    private readonly Button _closeButton;
    private readonly StackPanel _groupsContainer;
    private readonly HashSet<string> _collapsedGroups = new(StringComparer.OrdinalIgnoreCase);

    public ProviderNodeModel? SelectedNode { get; private set; }

    public NodeSelectorDialog(
        IReadOnlyList<ProviderNodeModel> nodes,
        string? selectedNodeId = null,
        string? defaultProtocol = null,
        string title = "选择服务器节点",
        bool isSelectionMode = true)
    {
        _allNodes = nodes ?? Array.Empty<ProviderNodeModel>();
        _isSelectionMode = isSelectionMode;

        if (!string.IsNullOrWhiteSpace(selectedNodeId))
        {
            SelectedNode = _allNodes.FirstOrDefault(n => string.Equals(n.Id, selectedNodeId, StringComparison.OrdinalIgnoreCase));
        }

        Title = title;
        Width = 820;
        Height = 680;
        MinWidth = 600;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Icon = DesktopShell.Icon();
        this[!BackgroundProperty] = this.GetResourceObservable("FrpmCanvasBrush").ToBinding();

        // 1. Header
        var titleBlock = new TextBlock { Text = title, Classes = { "pageTitle" } };
        var headerSubtitle = new TextBlock
        {
            Text = $"共有 {_allNodes.Count} 个可用节点{(SelectedNode is not null ? $" · 当前已选: {SelectedNode.Name}" : "")}",
            Classes = { "pageSubtitle" }
        };
        var titleStack = new StackPanel { Spacing = 3 };
        titleStack.Children.Add(titleBlock);
        titleStack.Children.Add(headerSubtitle);

        // 2. Filters Row
        _searchBox = new TextBox
        {
            Watermark = "搜索节点名称、地区、描述或地址...",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var availableProtocols = GetAvailableProtocols(_allNodes);
        _protocolBox = new ComboBox
        {
            ItemsSource = availableProtocols.ToArray(),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _protocolBox.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((val, _) =>
            new TextBlock { Text = string.IsNullOrEmpty(val) ? "全部协议" : val.ToUpperInvariant() });

        if (!string.IsNullOrWhiteSpace(defaultProtocol) && availableProtocols.Contains(defaultProtocol, StringComparer.OrdinalIgnoreCase))
        {
            _protocolBox.SelectedItem = availableProtocols.First(p => string.Equals(p, defaultProtocol, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            _protocolBox.SelectedItem = string.Empty;
        }

        var filterGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,160"),
            ColumnSpacing = 12,
            VerticalAlignment = VerticalAlignment.Bottom
        };
        var searchField = FormDialog.Field("搜索节点", _searchBox);
        var protocolField = FormDialog.Field("协议筛选", _protocolBox);
        Grid.SetColumn(searchField, 0);
        Grid.SetColumn(protocolField, 1);
        filterGrid.Children.Add(searchField);
        filterGrid.Children.Add(protocolField);

        // 3. Quick filters row
        _onlyOnlineBox = new CheckBox { Content = "仅看在线", Cursor = new Cursor(StandardCursorType.Hand) };
        _onlyLowLoadBox = new CheckBox { Content = "仅看低负载 (≤50%)", Margin = new Thickness(14, 0, 0, 0), Cursor = new Cursor(StandardCursorType.Hand) };
        _toggleAllButton = new Button
        {
            Content = "全部折叠",
            Classes = { "ghost" },
            Margin = new Thickness(12, 0, 0, 0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        _matchCountText = new TextBlock
        {
            Text = $"匹配 {_allNodes.Count} / {_allNodes.Count} 个节点",
            Classes = { "muted" },
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var quickBar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*,Auto"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_onlyOnlineBox, 0);
        Grid.SetColumn(_onlyLowLoadBox, 1);
        Grid.SetColumn(_toggleAllButton, 2);
        Grid.SetColumn(_matchCountText, 4);
        quickBar.Children.Add(_onlyOnlineBox);
        quickBar.Children.Add(_onlyLowLoadBox);
        quickBar.Children.Add(_toggleAllButton);
        quickBar.Children.Add(_matchCountText);

        var topHeaderPanel = new Border
        {
            Padding = new Thickness(22, 18, 22, 14),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new StackPanel
            {
                Spacing = 12,
                Children = { titleStack, filterGrid, quickBar }
            }
        };
        topHeaderPanel[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmSurfaceBrush").ToBinding();
        topHeaderPanel[!Border.BorderBrushProperty] = this.GetResourceObservable("FrpmBorderBrush").ToBinding();

        // 4. Scrollable Groups Container
        _groupsContainer = new StackPanel { Spacing = 10 };
        var scrollViewer = new ScrollViewer
        {
            Content = new Border
            {
                Padding = new Thickness(20, 16, 18, 16),
                Child = _groupsContainer
            },
            AllowAutoHide = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        // 5. Dialog Actions footer
        _selectedSummaryText = new TextBlock
        {
            Classes = { "muted" },
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        _closeButton = new Button
        {
            Content = "取消",
            Classes = { "secondary" },
            Cursor = new Cursor(StandardCursorType.Hand),
            IsCancel = true
        };
        _closeButton.Click += (_, _) => Close(null);

        _confirmButton = new Button
        {
            Content = "确认选择",
            Classes = { "primary" },
            Cursor = new Cursor(StandardCursorType.Hand),
            IsEnabled = SelectedNode is not null
        };
        _confirmButton.Click += (_, _) =>
        {
            if (SelectedNode is not null)
            {
                Close(SelectedNode);
            }
        };

        if (!_isSelectionMode)
        {
            _confirmButton.IsVisible = false;
            _closeButton.Content = "关闭";
        }

        // Now that both _selectedSummaryText and _confirmButton are initialized, update state safely.
        UpdateSelectedSummary();

        var actionButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children = { _closeButton, _confirmButton }
        };

        var footerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12
        };
        Grid.SetColumn(_selectedSummaryText, 0);
        Grid.SetColumn(actionButtons, 1);
        footerGrid.Children.Add(_selectedSummaryText);
        footerGrid.Children.Add(actionButtons);

        var footerBar = new Border
        {
            Padding = new Thickness(22, 14),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footerGrid
        };
        footerBar[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmSurfaceBrush").ToBinding();
        footerBar[!Border.BorderBrushProperty] = this.GetResourceObservable("FrpmBorderBrush").ToBinding();

        // Assemble main layout
        var mainLayout = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto")
        };
        Grid.SetRow(topHeaderPanel, 0);
        Grid.SetRow(scrollViewer, 1);
        Grid.SetRow(footerBar, 2);

        mainLayout.Children.Add(topHeaderPanel);
        mainLayout.Children.Add(scrollViewer);
        mainLayout.Children.Add(footerBar);

        Content = mainLayout;

        // Wire event handlers
        _searchBox.TextChanged += (_, _) => RefreshList();
        _protocolBox.SelectionChanged += (_, _) => RefreshList();
        _onlyOnlineBox.IsCheckedChanged += (_, _) => RefreshList();
        _onlyLowLoadBox.IsCheckedChanged += (_, _) => RefreshList();
        _toggleAllButton.Click += (_, _) => ToggleAllGroups();

        RefreshList();
    }

    private static IReadOnlyList<string> GetAvailableProtocols(IReadOnlyList<ProviderNodeModel> nodes)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in nodes)
        {
            foreach (var proto in ParseProtocols(node.AllowedTypes))
            {
                set.Add(proto);
            }
        }

        var result = new List<string> { string.Empty };
        string[] preferredOrder = { "tcp", "udp", "http", "https", "xtcp", "stcp" };
        foreach (var p in preferredOrder)
        {
            if (set.Contains(p)) result.Add(p);
        }
        foreach (var p in set.Where(p => !preferredOrder.Contains(p)).OrderBy(p => p))
        {
            result.Add(p);
        }
        return result;
    }

    private static IReadOnlyList<string> ParseProtocols(string? allowedTypes)
    {
        if (string.IsNullOrWhiteSpace(allowedTypes)) return Array.Empty<string>();
        return allowedTypes
            .Split(new[] { ',', '/', ' ', '|', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim().ToLowerInvariant())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void UpdateSelectedSummary()
    {
        if (SelectedNode is not null)
        {
            _selectedSummaryText.Text = $"已选节点：{SelectedNode.Name} ({SelectedNode.RegionGroup}" +
                $"{(string.IsNullOrWhiteSpace(SelectedNode.Bandwidth) ? "" : $" · {SelectedNode.Bandwidth}")})";
            _confirmButton.IsEnabled = true;
        }
        else
        {
            _selectedSummaryText.Text = _isSelectionMode ? "点击卡片选中节点（双击可直接确认）" : string.Empty;
            _confirmButton.IsEnabled = false;
        }
    }

    private void RefreshList()
    {
        var query = _allNodes.AsEnumerable();

        var selectedProto = (_protocolBox.SelectedItem as string)?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(selectedProto))
        {
            query = query.Where(n =>
            {
                var protos = ParseProtocols(n.AllowedTypes);
                return protos.Count == 0 || protos.Any(t => string.Equals(t, selectedProto, StringComparison.OrdinalIgnoreCase));
            });
        }

        if (_onlyOnlineBox.IsChecked == true)
        {
            query = query.Where(n => n.IsOnline);
        }

        if (_onlyLowLoadBox.IsChecked == true)
        {
            query = query.Where(n => n.LoadPercent is null || n.LoadPercent <= 50);
        }

        var search = _searchBox.Text?.Trim();
        var hasSearch = !string.IsNullOrWhiteSpace(search);
        if (hasSearch)
        {
            query = query.Where(n =>
                (n.Name?.Contains(search!, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (n.Description?.Contains(search!, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (n.Address?.Contains(search!, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (n.Region?.Contains(search!, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (n.AllowedTypes?.Contains(search!, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var filtered = query.OrderBy(n => NodeRegionClassifier.GetDisplayOrder(n.RegionGroup))
            .ThenByDescending(n => n.IsOnline)
            .ThenBy(n => n.LoadPercent ?? 50)
            .ThenBy(n => n.Name)
            .ToList();

        _matchCountText.Text = $"匹配 {filtered.Count} / {_allNodes.Count} 个节点";
        _groupsContainer.Children.Clear();

        if (filtered.Count == 0)
        {
            _groupsContainer.Children.Add(new TextBlock
            {
                Text = "没有找到匹配条件的节点。",
                Classes = { "muted" },
                Margin = new Thickness(0, 32, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            return;
        }

        foreach (var (groupId, displayName) in NodeRegionClassifier.DisplayGroups)
        {
            var groupNodes = filtered
                .Where(n => string.Equals(n.RegionGroup, groupId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (groupNodes.Count == 0) continue;

            var onlineInGroup = groupNodes.Count(n => n.IsOnline);
            var isCollapsed = !hasSearch && _collapsedGroups.Contains(groupId);

            var chevron = new TextBlock
            {
                Text = isCollapsed ? "▸" : "▾",
                FontSize = 12,
                Classes = { "muted" },
                VerticalAlignment = VerticalAlignment.Center
            };
            var groupTitle = new TextBlock
            {
                Text = displayName,
                FontWeight = FontWeight.SemiBold,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };
            groupTitle[!TextBlock.ForegroundProperty] = this.GetResourceObservable("FrpmInkBrush").ToBinding();

            var groupBadge = new TextBlock
            {
                Text = $"{groupNodes.Count} 个节点 · {onlineInGroup} 在线",
                Classes = { "muted" },
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };

            var headerLeft = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { chevron, groupTitle, groupBadge }
            };

            var groupHeader = new Border
            {
                Padding = new Thickness(14, 10),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = headerLeft
            };
            groupHeader[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmSubtleBrush").ToBinding();

            var cardsStack = new StackPanel
            {
                Spacing = 8,
                Margin = new Thickness(12, 10, 12, 12),
                IsVisible = !isCollapsed
            };

            var groupPanel = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                Child = new StackPanel { Children = { groupHeader, cardsStack } }
            };
            groupPanel[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmSurfaceBrush").ToBinding();
            groupPanel[!Border.BorderBrushProperty] = this.GetResourceObservable("FrpmBorderBrush").ToBinding();

            var capturedGroupId = groupId;
            groupHeader.PointerPressed += (_, _) =>
            {
                if (!_collapsedGroups.Add(capturedGroupId))
                {
                    _collapsedGroups.Remove(capturedGroupId);
                }
                var nowCollapsed = _collapsedGroups.Contains(capturedGroupId);
                chevron.Text = nowCollapsed ? "▸" : "▾";
                cardsStack.IsVisible = !nowCollapsed;
            };

            foreach (var node in groupNodes)
            {
                cardsStack.Children.Add(CreateNodeCard(node, selectedProto));
            }

            _groupsContainer.Children.Add(groupPanel);
        }
    }

    private Control CreateNodeCard(ProviderNodeModel node, string selectedProto)
    {
        var isSelected = SelectedNode is not null && string.Equals(node.Id, SelectedNode.Id, StringComparison.OrdinalIgnoreCase);

        var cardBorder = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 11),
            Cursor = node.Available ? new Cursor(StandardCursorType.Hand) : new Cursor(StandardCursorType.No),
            Opacity = node.Available ? 1.0 : 0.55
        };

        void ApplyCardStyle(bool selected, bool hovered = false)
        {
            if (selected)
            {
                cardBorder[!Border.BorderBrushProperty] = this.GetResourceObservable("FrpmAccentBrush").ToBinding();
                cardBorder.BorderThickness = new Thickness(1.5);
                cardBorder[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmAccentSoftBrush").ToBinding();
            }
            else
            {
                cardBorder.BorderThickness = new Thickness(1);
                cardBorder[!Border.BorderBrushProperty] = this.GetResourceObservable(hovered ? "FrpmAccentBrush" : "FrpmBorderBrush").ToBinding();
                cardBorder[!Border.BackgroundProperty] = this.GetResourceObservable(hovered ? "FrpmSubtleBrush" : "FrpmSurfaceBrush").ToBinding();
            }
        }

        ApplyCardStyle(isSelected);

        cardBorder.PointerEntered += (_, _) =>
        {
            if (node.Available && !(SelectedNode is not null && string.Equals(node.Id, SelectedNode.Id, StringComparison.OrdinalIgnoreCase)))
            {
                ApplyCardStyle(false, hovered: true);
            }
        };
        cardBorder.PointerExited += (_, _) =>
        {
            var currentSelected = SelectedNode is not null && string.Equals(node.Id, SelectedNode.Id, StringComparison.OrdinalIgnoreCase);
            ApplyCardStyle(currentSelected);
        };

        var contentStack = new StackPanel { Spacing = 6 };

        // Top line: Status dot + Name + Node ID + Selected badge
        var topLine = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        var titleLeft = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        var statusDot = new Ellipse
        {
            Width = 8,
            Height = 8,
            Fill = new SolidColorBrush(Color.Parse(node.IsOnline ? "#16A34A" : "#DC2626")),
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(statusDot, node.IsOnline ? "节点在线" : "节点离线/维护");

        var nameText = new TextBlock
        {
            Text = node.Name,
            FontWeight = FontWeight.SemiBold,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };
        nameText[!TextBlock.ForegroundProperty] = this.GetResourceObservable("FrpmInkBrush").ToBinding();

        var idText = new TextBlock
        {
            Text = $"#{node.Id}",
            Classes = { "mono", "muted" },
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        };

        titleLeft.Children.Add(statusDot);
        titleLeft.Children.Add(nameText);
        titleLeft.Children.Add(idText);

        var titleRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        if (isSelected)
        {
            var selectedPill = new Border
            {
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(8, 2),
                Child = new TextBlock { Text = "✓ 已选中", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White }
            };
            selectedPill[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmAccentBrush").ToBinding();
            titleRight.Children.Add(selectedPill);
        }

        Grid.SetColumn(titleLeft, 0);
        Grid.SetColumn(titleRight, 1);
        topLine.Children.Add(titleLeft);
        topLine.Children.Add(titleRight);
        contentStack.Children.Add(topLine);

        // Load progress bar (if present)
        if (node.LoadPercent is not null)
        {
            var loadStack = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("64,*"),
                ColumnSpacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };
            var loadLabel = new TextBlock
            {
                Text = $"负载 {node.LoadPercent}%",
                Classes = { "muted" },
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            var barColor = node.LoadPercent < 50 ? "#16A34A" : node.LoadPercent < 80 ? "#D97706" : "#DC2626";
            var loadBar = new ProgressBar
            {
                Value = node.LoadPercent.Value,
                Maximum = 100,
                Height = 5,
                MinHeight = 5,
                CornerRadius = new CornerRadius(3),
                Foreground = new SolidColorBrush(Color.Parse(barColor)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(loadLabel, 0);
            Grid.SetColumn(loadBar, 1);
            loadStack.Children.Add(loadLabel);
            loadStack.Children.Add(loadBar);
            contentStack.Children.Add(loadStack);
        }

        // Single compact row: Protocols | Other capability/meta pills
        var protos = ParseProtocols(node.AllowedTypes);
        var metaPills = new List<Control>();
        if (node.IsVip)
        {
            metaPills.Add(CreateBadge("VIP", "#26D97706", "#B45309", "#55D97706", FontWeight.SemiBold));
        }
        if (!string.IsNullOrWhiteSpace(node.Bandwidth))
        {
            metaPills.Add(CreateNeutralBadge(node.Bandwidth));
        }
        if (node.TrafficRatio is not null)
        {
            metaPills.Add(CreateNeutralBadge($"{node.TrafficRatio:0.#}x 倍率"));
        }
        if (node.NeedKyc)
        {
            metaPills.Add(CreateBadge("需实名", "#1AD97706", "#B45309", "#44D97706"));
        }
        if (node.NeedBeian)
        {
            metaPills.Add(CreateBadge("需备案", "#1A2563EB", "#2563EB", "#442563EB"));
        }

        if (protos.Count > 0 || metaPills.Count > 0)
        {
            var tagWrap = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 5, LineSpacing = 4 };
            foreach (var proto in protos)
            {
                var isMatched = !string.IsNullOrWhiteSpace(selectedProto) &&
                                string.Equals(proto, selectedProto, StringComparison.OrdinalIgnoreCase);
                tagWrap.Children.Add(CreateProtocolBadge(proto.ToUpperInvariant(), isMatched));
            }

            if (protos.Count > 0 && metaPills.Count > 0)
            {
                var divider = new Border
                {
                    Width = 1,
                    Height = 14,
                    Margin = new Thickness(3, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                divider[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmBorderBrush").ToBinding();
                tagWrap.Children.Add(divider);
            }

            foreach (var pill in metaPills)
            {
                tagWrap.Children.Add(pill);
            }
            contentStack.Children.Add(tagWrap);
        }

        // Description: 2 lines max, hover shows full tooltip
        if (!string.IsNullOrWhiteSpace(node.Description))
        {
            var desc = new TextBlock
            {
                Text = node.Description,
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Classes = { "muted" },
                FontSize = 11
            };
            ToolTip.SetTip(desc, node.Description);
            contentStack.Children.Add(desc);
        }

        cardBorder.Child = contentStack;

        if (_isSelectionMode && node.Available)
        {
            cardBorder.PointerPressed += (_, _) =>
            {
                SelectedNode = node;
                UpdateSelectedSummary();
                RefreshList();
            };

            cardBorder.DoubleTapped += (_, _) =>
            {
                SelectedNode = node;
                Close(SelectedNode);
            };
        }

        return cardBorder;
    }

    private Border CreateProtocolBadge(string text, bool highlighted)
    {
        var label = new TextBlock
        {
            Text = text,
            Classes = { "mono" },
            FontSize = 10,
            FontWeight = highlighted ? FontWeight.SemiBold : FontWeight.Medium
        };
        label[!TextBlock.ForegroundProperty] = this.GetResourceObservable(highlighted ? "FrpmAccentBrush" : "FrpmSecondaryInkBrush").ToBinding();

        var border = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2),
            BorderThickness = new Thickness(1),
            Child = label
        };
        border[!Border.BackgroundProperty] = this.GetResourceObservable(highlighted ? "FrpmAccentSoftBrush" : "FrpmSubtleBrush").ToBinding();
        border[!Border.BorderBrushProperty] = this.GetResourceObservable(highlighted ? "FrpmAccentBrush" : "FrpmBorderBrush").ToBinding();
        return border;
    }

    private Border CreateNeutralBadge(string text)
    {
        var label = new TextBlock { Text = text, FontSize = 10 };
        label[!TextBlock.ForegroundProperty] = this.GetResourceObservable("FrpmSecondaryInkBrush").ToBinding();
        var border = new Border
        {
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(7, 2),
            BorderThickness = new Thickness(1),
            Child = label
        };
        border[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmSubtleBrush").ToBinding();
        border[!Border.BorderBrushProperty] = this.GetResourceObservable("FrpmBorderBrush").ToBinding();
        return border;
    }

    private static Border CreateBadge(string text, string bgHex, string fgHex, string borderHex, FontWeight weight = FontWeight.Medium)
    {
        return new Border
        {
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(7, 2),
            Background = new SolidColorBrush(Color.Parse(bgHex)),
            BorderBrush = new SolidColorBrush(Color.Parse(borderHex)),
            BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10,
                FontWeight = weight,
                Foreground = new SolidColorBrush(Color.Parse(fgHex))
            }
        };
    }

    private void ToggleAllGroups()
    {
        var allGroups = NodeRegionClassifier.DisplayGroups.Select(g => g.GroupId).ToList();
        var allCollapsed = allGroups.All(g => _collapsedGroups.Contains(g));

        if (allCollapsed)
        {
            _collapsedGroups.Clear();
            _toggleAllButton.Content = "全部折叠";
        }
        else
        {
            foreach (var g in allGroups) _collapsedGroups.Add(g);
            _toggleAllButton.Content = "全部展开";
        }
        RefreshList();
    }
}
