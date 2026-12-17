using System.Collections.Generic;
using VpnMerkezi.Models;
using VpnMerkezi.Services;
using Xunit;

namespace VpnMerkezi.Tests;

public class ProfileMatcherTests
{
    static VpnProfile P(string id, string name, string target) => new() { Id = id, Name = name, Target = target };

    [Fact]
    public void Find_ById()
    {
        var a = P("aa2d", "Forti · ABL BALIK", "ABL BALIK");
        var (m, e) = ProfileMatcher.Find(new[] { a, P("b", "X", "Y") }, "aa2d");
        Assert.Same(a, m); Assert.Null(e);
    }

    [Fact]
    public void Find_ByName_CaseInsensitive()
    {
        var a = P("1", "Forti · ABL BALIK", "ABL BALIK");
        Assert.Same(a, ProfileMatcher.Find(new[] { a }, "forti · abl balik").Match);
    }

    [Fact]
    public void Find_ByTarget()
    {
        var a = P("1", "Forti · ABL BALIK", "ABL BALIK");
        Assert.Same(a, ProfileMatcher.Find(new[] { a, P("2", "Forti · ABC", "ABC") }, "ABL BALIK").Match);
    }

    [Fact]
    public void Find_NameBeatsTarget()
    {
        var a = P("1", "X", "t1");
        var b = P("2", "n2", "X");
        Assert.Same(a, ProfileMatcher.Find(new[] { b, a }, "X").Match);
    }

    [Fact]
    public void Find_Ambiguous()
    {
        var r = ProfileMatcher.Find(new[] { P("1", "A", "MR.DIY"), P("2", "B", "MR.DIY") }, "MR.DIY");
        Assert.Null(r.Match); Assert.Equal("ambiguous", r.Error);
    }

    [Theory]
    [InlineData("YOK")]
    [InlineData("")]
    [InlineData("   ")]
    public void Find_NotFound(string q)
    {
        var r = ProfileMatcher.Find(new[] { P("1", "A", "B") }, q);
        Assert.Null(r.Match); Assert.Equal("not-found", r.Error);
    }

    [Fact]
    public void Find_Turkish()
    {
        var a = P("1", "Forti · ŞUBE İZMİR", "ŞUBE İZMİR");
        Assert.Same(a, ProfileMatcher.Find(new[] { a }, "ŞUBE İZMİR").Match);
    }
}
