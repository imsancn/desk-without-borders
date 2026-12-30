// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MouseWithoutBorders.Class;

internal enum UpdateCheckStatus
{
    UpToDate,
    UpdateAvailable,
    Failed,
}

internal readonly record struct UpdateCheckResult(
    UpdateCheckStatus Status,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseUrl,
    string ReleaseNotesSnippet,
    string ErrorMessage);

internal static class UpdateChecker
{
    internal const string LatestReleaseApiUrl = "https://api.github.com/repos/imsancn/desk-without-borders/releases/latest";
    internal const string ReleasesPageUrl = "https://github.com/imsancn/desk-without-borders/releases/latest";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    internal static bool TryParseVersion(string raw, out Version normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string clean = raw.Trim();
        if (clean.StartsWith('v') || clean.StartsWith('V'))
        {
            clean = clean[1..].Trim();
        }

        int suffix = clean.IndexOfAny(['-', '+']);
        if (suffix > 0)
        {
            clean = clean[..suffix].Trim();
        }

        if (!Version.TryParse(clean, out Version parsed))
        {
            return false;
        }

        normalized = new Version(
            Math.Max(0, parsed.Major),
            Math.Max(0, parsed.Minor),
            Math.Max(0, parsed.Build),
            Math.Max(0, parsed.Revision));
        return true;
    }

    internal static bool IsNewerVersion(string currentRaw, string latestRaw)
    {
        if (!TryParseVersion(currentRaw, out Version current) ||
            !TryParseVersion(latestRaw, out Version latest))
        {
            return false;
        }

        return latest > current;
    }

    internal static UpdateCheckResult ParseGitHubReleaseJson(string json, string currentVersion)
    {
        string curDisplay = (currentVersion ?? string.Empty).Trim().TrimStart('v', 'V');
        if (string.IsNullOrWhiteSpace(json))
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, curDisplay, null, ReleasesPageUrl, null, "Empty response.");
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new UpdateCheckResult(UpdateCheckStatus.Failed, curDisplay, null, ReleasesPageUrl, null, "Invalid response format.");
            }

            string tagName = root.TryGetProperty("tag_name", out JsonElement tagEl) && tagEl.ValueKind == JsonValueKind.String
                ? tagEl.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(tagName) || !TryParseVersion(tagName, out _))
            {
                return new UpdateCheckResult(UpdateCheckStatus.Failed, curDisplay, null, ReleasesPageUrl, null, "Missing or invalid release tag.");
            }

            string latestDisplay = tagName.Trim().TrimStart('v', 'V');

            string htmlUrl = root.TryGetProperty("html_url", out JsonElement urlEl) && urlEl.ValueKind == JsonValueKind.String
                ? urlEl.GetString()
                : null;
            string safeUrl = !string.IsNullOrWhiteSpace(htmlUrl) &&
                             htmlUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)
                ? htmlUrl
                : ReleasesPageUrl;

            string body = root.TryGetProperty("body", out JsonElement bodyEl) && bodyEl.ValueKind == JsonValueKind.String
                ? bodyEl.GetString()?.Trim()
                : null;
            if (!string.IsNullOrEmpty(body) && body.Length > 280)
            {
                body = body[..280].TrimEnd() + "...";
            }

            UpdateCheckStatus status = IsNewerVersion(curDisplay, latestDisplay)
                ? UpdateCheckStatus.UpdateAvailable
                : UpdateCheckStatus.UpToDate;

            return new UpdateCheckResult(status, curDisplay, latestDisplay, safeUrl, body, null);
        }
        catch (JsonException ex)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, curDisplay, null, ReleasesPageUrl, null, ex.Message);
        }
    }

    internal static async Task<UpdateCheckResult> CheckLatestReleaseAsync(string currentVersion, CancellationToken ct = default)
    {
        string curDisplay = (currentVersion ?? string.Empty).Trim().TrimStart('v', 'V');
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            req.Headers.UserAgent.ParseAdd($"DWB/{(string.IsNullOrEmpty(curDisplay) ? "0.0.0" : curDisplay)}");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");

            using HttpResponseMessage resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Failed,
                    curDisplay,
                    null,
                    ReleasesPageUrl,
                    null,
                    $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}".Trim());
            }

            string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return ParseGitHubReleaseJson(json, curDisplay);
        }
        catch (OperationCanceledException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, curDisplay, null, ReleasesPageUrl, null, "Request timed out.");
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, curDisplay, null, ReleasesPageUrl, null, ex.Message);
        }
    }
}
