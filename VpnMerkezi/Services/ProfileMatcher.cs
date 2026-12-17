using System;
using System.Collections.Generic;
using System.Linq;
using VpnMerkezi.Models;

namespace VpnMerkezi.Services;

/// <summary>--connect / pipe komutundaki profil adını profile çevirir: önce Id, sonra Name, sonra Target.</summary>
public static class ProfileMatcher
{
    public static (VpnProfile? Match, string? Error) Find(IEnumerable<VpnProfile> profiles, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return (null, "not-found");
        var list = profiles.ToList();
        foreach (var pick in new Func<VpnProfile, string>[] { p => p.Id, p => p.Name, p => p.Target })
        {
            var hits = list.Where(p => string.Equals(pick(p), query, StringComparison.OrdinalIgnoreCase)).ToList();
            if (hits.Count == 1) return (hits[0], null);
            if (hits.Count > 1) return (null, "ambiguous");
        }
        return (null, "not-found");
    }
}
