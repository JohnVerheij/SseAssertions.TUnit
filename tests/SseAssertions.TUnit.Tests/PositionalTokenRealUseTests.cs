using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace SseAssertions.TUnit.Tests;

/// <summary>
/// Real-use pass for the positional-token forms and <c>WithAnyId()</c>, the way a test of a live endpoint calls them:
/// an <see cref="SseStream"/> opened in a <c>[Before(Test)]</c> hook, events that arrive after the assertion started,
/// successive assertions on one stream, an assertion in an <c>[After(Test)]</c> hook, repeated tests that run in
/// parallel, and several streams asserted at once.
/// </summary>
[Category("Smoke")]
[Timeout(20_000)]
internal sealed class PositionalTokenRealUseTests : IAsyncDisposable
{
    private static readonly Uri Events = new("/events", UriKind.Relative);

    private ScriptedStream _body = null!;
    private HttpClient _client = null!;
    private SseStream _sse = null!;

    [Before(Test)]
    public async Task OpenTheStream(CancellationToken ct)
    {
        _body = new ScriptedStream();
        _body.Send("event: retry\ndata:\nretry: 5000\n\n");
        _client = StubHandler.Client(() => StubHandler.Sse(_body), out _);
        _sse = await SseStream.OpenAsync(_client, Events, ct);
        await Assert.That(_sse).HasFirstSseEvent("retry", ct);
        await Assert.That(_sse).HasSseRetryDirectiveFirst(5000, ct);

        using var greeting = StubHandler.Sse(new System.IO.MemoryStream("event: ready\ndata:\n\n"u8.ToArray()));
        await Assert.That(greeting).HasFirstSseEvent("ready", ct);
    }

    [After(Test)]
    public async Task TheStreamEndsCleanly(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        await Assert.That(_sse.Response).EndsCleanlyOnCancellation(stop.Token);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _sse.DisposeAsync();
        await _body.DisposeAsync();
        _client.Dispose();
    }

    [Test]
    [Repeat(5)]
    public async Task EventsTriggeredAfterTheAssertionStarted_AreReadInOrder(CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        var waiting = _body.NextPendingRead();

        var inOrder = Task.Run(async () => await Assert.That(_sse).HasSseEventsInOrder(["jobStarted", "jobCompleted"], cts.Token), ct);
        await waiting;
        _body.Send("event: jobStarted\ndata: 1\nid: 1\n\nevent: keepalive\ndata:\nid: 2\n\n");
        _body.Send("event: jobCompleted\ndata: 1\nid: 3\n\nevent: tick\ndata: a\n\nevent: tick\ndata: b\nid: 4\n\n");
        await inOrder;

        // The next assertions continue after jobCompleted.
        await Assert.That(_sse).HasSseEvent("tick", cts.Token).WithAnyId();
        await Assert.That(_sse).HasSseEventsInOrder([], cts.Token);
    }

    [Test]
    [Repeat(3)]
    public async Task SeveralStreams_AssertedAtOnce(CancellationToken ct)
    {
        const int Streams = 8;
        var opened = await Task.WhenAll(Enumerable.Range(0, Streams).Select(async i =>
        {
            var body = new ScriptedStream();
            body.Send("retry: 1000\n\n");
            var client = StubHandler.Client(() => StubHandler.Sse(body), out _);
            var sse = await SseStream.OpenAsync(client, Events, ct);
            return (Body: body, Client: client, Sse: sse, Id: i);
        }));

        try
        {
            await Task.WhenAll(opened.Select(s => Task.Run(async () =>
            {
                s.Body.Send($"event: a\ndata: {s.Id}\n\nevent: b\ndata: {s.Id}\nid: {s.Id}\n\n");
                await Assert.That(s.Sse).HasSseEventsInOrder(["a"], ct);
                await Assert.That(s.Sse).HasSseEvent("b", ct).WithAnyId().Exactly(1).Until("b");
            }, ct)));
        }
        finally
        {
            foreach (var (body, client, sse, _) in opened)
            {
                await sse.DisposeAsync();
                await body.DisposeAsync();
                client.Dispose();
            }
        }
    }
}
