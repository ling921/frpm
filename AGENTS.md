# AGENTS.md

FRPM 开发与协作约定，适用于所有 AI Agent 与贡献者。

## 项目架构与红线

- **后端与公共核心**：`Frpm.Domain`、`Frpm.Abstractions`、`Frpm.Infrastructure`、`Frpm.Application`（.NET 11 + EF Core SQLite + 轻量 Cookie 鉴权，**不要引入 Blazor 或 ASP.NET Core Identity**）。
- **Web 控制台**：`src/Frpm.Web`（React 19 + TypeScript + Tailwind CSS v4，构建产物输出至 `src/Frpm/wwwroot`）。修改前端后必须执行 `npm run build` 并同步提交产物；需兼顾桌面与手机端响应式体验。
- **原生桌面端**：`src/Frpm.Desktop`（Avalonia 11 + FluentAvalonia + CommunityToolkit.Mvvm，进程内直连 `IFrpmWorkspace`）。**严禁使用 WebView / 浏览器嵌入**。
- **跨平台边界**：桌面端同时面向 Windows 与 Linux（`net11.0` / `net11.0-windows10.0.19041.0`）。任何 Windows 专有调用必须隔离在 `OperatingSystem.IsWindows()` 或 `#if WINDOWS` 内，文案与行为不得硬编码仅限 Windows。

## 提交代码前必做检查

1. **格式化代码（必需）**：提交任何 C# 改动前必须执行：
   ```bash
   dotnet format Frpm.slnx
   ```
2. **构建与测试**：
   ```bash
   # 如修改了前端
   cd src/Frpm.Web && npm run build && cd ../..

   # 运行全量测试（确保零错误、无新增编译警告）
   dotnet test Frpm.slnx --nologo
   ```
3. **EF Core 迁移**：修改领域实体后，须同步新增迁移文件、`.Designer.cs` 并更新 `ApplicationDbContextModelSnapshot.cs`（含 `LastMigrationId`）。

## 分支、PR 与发布规范

- **分支命名统一规范**（全小写 kebab-case）：
  - 功能 / 修复 / 杂项 / 文档：`feat/<topic>`、`fix/<topic>`、`chore/<topic>`、`docs/<topic>`
  - 发布分支：**统一带 `v` 前缀**，格式为 `release/v<X.Y.Z>`（与 Git Tag `v<X.Y.Z>` 保持一致）
- **线性提交历史（必需）**：
  - `master` 受分支保护，所有改动必须通过新分支提交 PR 且 `test` 工作流通过后再合并。
  - 合并到 `master` **必须使用 Squash Merge**（`gh pr merge --squash --delete-branch`），禁止 Merge Commit，保持 `master` 严格线性历史，合并后自动删除源分支。
  - PR 标题 / Squash 提交信息使用 Conventional Commits（`feat:`、`fix:`、`chore:`、`docs:`）。
- **版本号同步**：发布新版本时同步更新 `Directory.Build.props`、`Dockerfile`（`APP_VERSION`）、`DOCKERHUB.md` 与 `release-notes/<X.Y.Z>.json`。
- **GitHub Release 说明统一格式**：
  - Tag：`v<X.Y.Z>`，标题：`FRPM v<X.Y.Z>`
  - 正文固定使用以下结构（空分组省略，不混写杂乱标题）：
    ```markdown
    ## 更新内容 (vX.Y.Z)

    ### 新增
    - ...

    ### 优化与改进
    - ...

    ### 修复
    - ...
    ```
- **Microsoft Store 更新日志**：`release-notes/<X.Y.Z>.json`（须包含 `zh-cn` 与 `en-us`）**仅面向 Windows 商店桌面端用户**，只写桌面端自身的功能与修复，不要混入 Web / Docker / CI 改动。
- **商店截图**：桌面端展示截图位于 `assets/store-screenshots/`（分辨率 ≥ `1366×768`），发布工作流通过 `installer/msix/Submit-FrpmStore.ps1` 自动随 `.msixupload` 上传。重生成命令：
  ```powershell
  $env:FRPM_STORE_SCREENSHOT_DIR = "assets/store-screenshots"; dotnet test tests/Frpm.Desktop.Tests/Frpm.Desktop.Tests.csproj -c Release --filter "Generate_store_screenshots_when_requested"
  ```
