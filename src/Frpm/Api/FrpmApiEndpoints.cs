using System.Text.Json;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Application;
using Frpm.Infrastructure.Services;

namespace Frpm.Api;

public static class FrpmApiEndpoints
{
    public sealed record BatchTunnelIdsRequest(IReadOnlyCollection<Guid> TunnelIds);
    public sealed record SetAllTunnelsRequest(bool Running);
    public sealed record CleanupLogsRequest(IReadOnlyCollection<Guid>? ExcludedRunIds, Guid? TunnelId = null);

    public static IEndpointRouteBuilder MapFrpmApi(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/oauth/lolia/callback", async (HttpContext context, string? code, string? state, string? error, IProviderOAuthCallback oauthService, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(state))
                return OAuthPopupResult(context, false, "OAuth 回调缺少 state，请重新授权。");

            try
            {
                if (!string.IsNullOrWhiteSpace(error))
                {
                    oauthService.CancelLolia(state);
                    return OAuthPopupResult(context, false, $"LoliaFrp 拒绝授权：{error}");
                }

                if (string.IsNullOrWhiteSpace(code))
                {
                    oauthService.CancelLolia(state);
                    return OAuthPopupResult(context, false, "OAuth 回调缺少授权码，请重新授权。");
                }

                await oauthService.CompleteLoliaAsync(code, state, ct);
                return OAuthPopupResult(context, true, "LoliaFrp OAuth 授权成功。");
            }
            catch (Exception ex)
            {
                return OAuthPopupResult(context, false, ex.Message);
            }
        }).AllowAnonymous();

        var tunnels = endpoints.MapGroup("/api/tunnels").RequireAuthorization();
        tunnels.MapPost("/batch/start", async (BatchTunnelIdsRequest req, IFrpmWorkspace workspace, CancellationToken ct) =>
            Results.Ok(await workspace.StartTunnelsAsync(req.TunnelIds, ct)));
        tunnels.MapPost("/batch/stop", async (BatchTunnelIdsRequest req, IFrpmWorkspace workspace, CancellationToken ct) =>
            Results.Ok(await workspace.StopTunnelsAsync(req.TunnelIds, ct)));
        tunnels.MapPost("/batch/kick", async (BatchTunnelIdsRequest req, IFrpmWorkspace workspace, CancellationToken ct) =>
            Results.Ok(await workspace.KickTunnelsAsync(req.TunnelIds, ct)));
        tunnels.MapPost("/batch/delete", async (BatchTunnelIdsRequest req, IFrpmWorkspace workspace, CancellationToken ct) =>
            Results.Ok(await workspace.DeleteTunnelsAsync(req.TunnelIds, ct)));
        tunnels.MapPost("/batch/hidden", async (BatchTunnelHiddenRequest req, IFrpmWorkspace workspace, CancellationToken ct) =>
            Results.Ok(await workspace.SetTunnelsHiddenAsync(req.TunnelIds, req.IsHidden, ct)));
        tunnels.MapPost("/batch/all", async (SetAllTunnelsRequest req, IFrpmWorkspace workspace, CancellationToken ct) =>
        {
            await workspace.SetAllTunnelsRunningAsync(req.Running, ct);
            return Results.NoContent();
        });

        var logs = endpoints.MapGroup("/api/logs").RequireAuthorization();
        logs.MapGet("/{runId:guid}/export", async (Guid runId, HttpContext context, LogFileExportService exportService, CancellationToken ct) =>
        {
            context.Response.ContentType = "text/plain; charset=utf-8";
            context.Response.Headers.ContentDisposition = $"attachment; filename=\"frpm-run-{runId:N}.log\"";
            await exportService.CopyAsync(runId, context.Response.Body, ct);
        });
        logs.MapPost("/cleanup", async (CleanupLogsRequest? req, LogCleanupService cleanupService, CancellationToken ct) =>
        {
            var (deleted, skipped) = await cleanupService.CleanupAsync(req?.ExcludedRunIds ?? [], req?.TunnelId, ct);
            return Results.Ok(new LogCleanupResult(deleted, skipped));
        });

        var catalog = endpoints.MapGroup("/api/catalog").RequireAuthorization();
        catalog.MapGet("/providers", () => Results.Ok(BuiltInProviderCatalog.All));
        catalog.MapGet("/cli-downloads", (string? os, string? arch) =>
        {
            var items = BuiltInCliDownloadCatalog.All.Select(guide => new
            {
                guide.ProviderType,
                guide.OfficialDownloadUrl,
                guide.Steps,
                Recommendation = BuiltInCliDownloadCatalog.Recommend(guide.ProviderType, os, arch)
            });
            return Results.Ok(items);
        });

        return endpoints;
    }

    private static IResult OAuthPopupResult(HttpContext context, bool success, string message)
    {
        var origin = $"{context.Request.Scheme}://{context.Request.Host}";
        var fallback = success
            ? "/providers?oauthSuccess=true"
            : $"/providers?oauthError={Uri.EscapeDataString(message)}";
        var payload = JsonSerializer.Serialize(new { type = "frpm:lolia-oauth", success, message });
        var originJson = JsonSerializer.Serialize(origin);
        var fallbackJson = JsonSerializer.Serialize(fallback);
        var html = $$"""
            <!doctype html>
            <html lang="zh-CN">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>FRPM OAuth</title></head>
            <body>
              <p>{{System.Net.WebUtility.HtmlEncode(message)}}</p>
              <script>
                (() => {
                  const payload = {{payload}};
                  if (window.opener && !window.opener.closed) {
                    window.opener.postMessage(payload, {{originJson}});
                    window.close();
                    return;
                  }
                  window.location.replace({{fallbackJson}});
                })();
              </script>
            </body>
            </html>
            """;
        return Results.Content(html, "text/html; charset=utf-8");
    }
}

public sealed record BatchTunnelHiddenRequest(IReadOnlyCollection<Guid> TunnelIds, bool IsHidden);
