using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using VpnMerkezi.Models;
using VpnMerkezi.Services;
using Xunit;

namespace VpnMerkezi.Tests;

public class CommandHandlerTests
{
    static VpnProfile P(string id, string name, string target, string notes = "") =>
        new() { Id = id, Name = name, Target = target, Notes = notes };

    static string Req(string profile) => JsonSerializer.Serialize(new { cmd = "connect", profile });

    [Fact]
    public void Connect_Ok()
    {
        var a = P("id1", "Forti · ABL BALIK", "ABL BALIK", "token Authenticator'da");
        var called = new List<VpnProfile>();
        var json = JsonDocument.Parse(CommandHandler.Handle(Req("ABL BALIK"), new[] { a }, called.Add)).RootElement;
        Assert.True(json.GetProperty("ok").GetBoolean());
        Assert.Equal("id1", json.GetProperty("id").GetString());
        Assert.Equal("Forti · ABL BALIK", json.GetProperty("name").GetString());
        Assert.Equal("token Authenticator'da", json.GetProperty("notes").GetString());
        Assert.Same(a, Assert.Single(called));
    }

    [Fact]
    public void Connect_AlreadyConnected()
    {
        var a = P("1", "A", "T"); a.State = VpnState.Connected;
        var called = new List<VpnProfile>();
        var json = JsonDocument.Parse(CommandHandler.Handle(Req("T"), new[] { a }, called.Add)).RootElement;
        Assert.True(json.GetProperty("ok").GetBoolean());
        Assert.Empty(called);
    }

    [Fact]
    public void Connect_AlreadyConnecting_OrBusy_DoesNotConnectAgain()
    {
        var connecting = P("1", "A", "T1"); connecting.State = VpnState.Connecting;
        var busy = P("2", "B", "T2"); busy.IsBusy = true;
        var called = new List<VpnProfile>();
        foreach (var q in new[] { "T1", "T2" })
            Assert.True(JsonDocument.Parse(CommandHandler.Handle(Req(q), new[] { connecting, busy }, called.Add)).RootElement.GetProperty("ok").GetBoolean());
        Assert.Empty(called);
    }

    [Theory]
    [InlineData("YOK", "not-found")]
    [InlineData("MR.DIY", "ambiguous")]
    public void Connect_Errors(string q, string error)
    {
        var list = new[] { P("1", "A", "MR.DIY"), P("2", "B", "MR.DIY") };
        var called = new List<VpnProfile>();
        var json = JsonDocument.Parse(CommandHandler.Handle(Req(q), list, called.Add)).RootElement;
        Assert.False(json.GetProperty("ok").GetBoolean());
        Assert.Equal(error, json.GetProperty("error").GetString());
        Assert.Empty(called);
    }

    [Theory]
    [InlineData("{bozuk")]
    [InlineData("{\"cmd\":\"sil\",\"profile\":\"x\"}")]
    [InlineData("{\"cmd\":\"connect\"}")]
    [InlineData("")]
    public void BadRequest(string line)
    {
        var json = JsonDocument.Parse(CommandHandler.Handle(line, new[] { P("1", "A", "T") }, _ => { })).RootElement;
        Assert.False(json.GetProperty("ok").GetBoolean());
        Assert.Equal("bad-request", json.GetProperty("error").GetString());
    }

    [Fact]
    public void Response_HasOnlyOkIdNameNotes()
    {
        var json = JsonDocument.Parse(CommandHandler.Handle(Req("T"), new[] { P("1", "A", "T") }, _ => { })).RootElement;
        Assert.Equal(new[] { "id", "name", "notes", "ok" }, json.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray());
    }

    [Fact]
    public void Turkish_RoundTrip()
    {
        var a = P("1", "ŞUBE İZMİR", "ŞUBE İZMİR", "çok satır\nnot");
        var json = JsonDocument.Parse(CommandHandler.Handle(Req("ŞUBE İZMİR"), new[] { a }, _ => { })).RootElement;
        Assert.Equal("ŞUBE İZMİR", json.GetProperty("name").GetString());
        Assert.Equal("çok satır\nnot", json.GetProperty("notes").GetString());
    }
}
