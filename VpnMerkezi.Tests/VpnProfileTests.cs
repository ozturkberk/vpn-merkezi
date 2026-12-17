using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using VpnMerkezi.Models;
using Xunit;

namespace VpnMerkezi.Tests;

public class VpnProfileTests
{
    // Storage.Opts ile aynı biçim (Storage gerçek %APPDATA% klasörünü kullandığı için testte çağrılmaz)
    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public void Notes_RoundTripsJson()
    {
        var p = new VpnProfile { Name = "Forti · ABL", Notes = "Token Authenticator'da\nŞUBE İZMİR" };
        var back = JsonSerializer.Deserialize<List<VpnProfile>>(JsonSerializer.Serialize(new[] { p }, Opts), Opts)![0];
        Assert.Equal("Token Authenticator'da\nŞUBE İZMİR", back.Notes);
    }

    [Fact]
    public void OldJsonWithoutNotes_LoadsEmpty()
    {
        var back = JsonSerializer.Deserialize<List<VpnProfile>>("[{\"Id\":\"1\",\"Name\":\"A\",\"Kind\":\"FortiClient\"}]", Opts)![0];
        Assert.Equal("", back.Notes);
        Assert.False(back.HasNotes);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("  \n ", false)]
    [InlineData("x", true)]
    public void HasNotes(string notes, bool expected) => Assert.Equal(expected, new VpnProfile { Notes = notes }.HasNotes);

    [Fact]
    public void Notes_NullBecomesEmpty() => Assert.Equal("", new VpnProfile { Notes = null! }.Notes);

    [Fact]
    public void CloneAndCopyFrom_KeepNotes()
    {
        var p = new VpnProfile { Notes = "n" };
        Assert.Equal("n", p.Clone().Notes);
        var q = new VpnProfile(); q.CopyFrom(p);
        Assert.Equal("n", q.Notes);
    }

    [Fact]
    public void HasNotes_RaisesPropertyChanged()
    {
        var p = new VpnProfile(); var raised = new List<string?>();
        p.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        p.Notes = "x";
        Assert.Contains("HasNotes", raised);
    }
}
