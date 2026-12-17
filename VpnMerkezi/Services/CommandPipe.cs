using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VpnMerkezi.Services;

/// <summary>Çalışan örneğe komut iletmek için named pipe: tek satır istek, tek satır yanıt (UTF-8).</summary>
public static class CommandPipe
{
    public const string Name = "VpnMerkezi.Command";
    static readonly UTF8Encoding Utf8 = new(false);

    /// <summary>Sunucu döngüsünü arka planda başlatır; tek bağlantı sırayla işlenir, bir bağlantıdaki hata döngüyü durdurmaz.</summary>
    public static void Start(Func<string, string> handle, CancellationToken ct, string name = Name) =>
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                    using var reader = new StreamReader(server, Utf8, false, 1024, leaveOpen: true);
                    using var writer = new StreamWriter(server, Utf8, 1024, leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
                    using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    readCts.CancelAfter(TimeSpan.FromSeconds(5));
                    string? line = await reader.ReadLineAsync(readCts.Token).ConfigureAwait(false);
                    if (line is null) continue;
                    await writer.WriteLineAsync(handle(line)).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch { /* bu bağlantı düştü; sıradakine geç */ }
            }
        }, ct);

    /// <summary>Komutu gönderir, yanıt satırını döner. Sunucu yoksa, zaman aşımında veya hata olursa null.</summary>
    public static async Task<string?> SendAsync(string line, TimeSpan timeout, string name = Name)
    {
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(cts.Token).ConfigureAwait(false);
            using var writer = new StreamWriter(client, Utf8, 1024, leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
            using var reader = new StreamReader(client, Utf8, false, 1024, leaveOpen: true);
            await writer.WriteLineAsync(line.AsMemory(), cts.Token).ConfigureAwait(false);
            return await reader.ReadLineAsync(cts.Token).ConfigureAwait(false);
        }
        catch { return null; }
    }
}
