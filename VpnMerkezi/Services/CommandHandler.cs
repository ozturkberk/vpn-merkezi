using System;
using System.Collections.Generic;
using System.Text.Json;
using VpnMerkezi.Models;

namespace VpnMerkezi.Services;

/// <summary>Pipe'tan gelen tek satırlık JSON komutunu işler. Yanıtta şifre asla yer almaz.</summary>
public static class CommandHandler
{
    sealed record Request(string? Cmd, string? Profile);

    static readonly JsonSerializerOptions Opts = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string Handle(string requestLine, IReadOnlyList<VpnProfile> profiles, Action<VpnProfile> connect)
    {
        Request? req;
        try { req = JsonSerializer.Deserialize<Request>(requestLine, Opts); }
        catch (JsonException) { return Fail("bad-request"); }
        if (req is null || req.Cmd != "connect" || string.IsNullOrWhiteSpace(req.Profile)) return Fail("bad-request");

        var (p, err) = ProfileMatcher.Find(profiles, req.Profile);
        if (p is null) return Fail(err ?? "not-found");

        // Bağlı, bağlanıyor ya da işlem sürüyorsa tekrar bağlanma: 2FA'nın ortasında ikinci deneme başlatılmaz
        if (p.State is not (VpnState.Connected or VpnState.Connecting) && !p.IsBusy) connect(p);
        return JsonSerializer.Serialize(new { ok = true, id = p.Id, name = p.Name, notes = p.Notes ?? "" }, Opts);
    }

    static string Fail(string error) => JsonSerializer.Serialize(new { ok = false, error }, Opts);
}
