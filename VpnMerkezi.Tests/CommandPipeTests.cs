using System;
using System.Threading;
using System.Threading.Tasks;
using VpnMerkezi.Services;
using Xunit;

namespace VpnMerkezi.Tests;

public class CommandPipeTests
{
    static string NewName() => "VpnMerkezi.Test." + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task RoundTrip_Turkish()
    {
        var name = NewName();
        using var cts = new CancellationTokenSource();
        CommandPipe.Start(l => "yanıt:" + l, cts.Token, name);
        var r = await CommandPipe.SendAsync("ŞUBE İZMİR", TimeSpan.FromSeconds(5), name);
        Assert.Equal("yanıt:ŞUBE İZMİR", r);
        cts.Cancel();
    }

    [Fact]
    public async Task Server_SurvivesHandlerException_AndServesNext()
    {
        var name = NewName();
        using var cts = new CancellationTokenSource();
        int n = 0;
        CommandPipe.Start(l => n++ == 0 ? throw new InvalidOperationException() : "ok", cts.Token, name);
        Assert.Null(await CommandPipe.SendAsync("a", TimeSpan.FromSeconds(2), name));
        Assert.Equal("ok", await CommandPipe.SendAsync("b", TimeSpan.FromSeconds(5), name));
        cts.Cancel();
    }

    [Fact]
    public async Task Send_NoServer_ReturnsNullAfterTimeout()
    {
        Assert.Null(await CommandPipe.SendAsync("x", TimeSpan.FromMilliseconds(300), NewName()));
    }
}
