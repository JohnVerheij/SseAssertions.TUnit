using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SseAssertions;
using TUnit.Assertions.Exceptions;

namespace SseAssertions.TUnit.Tests;

/// <summary>
/// <c>HasFirstSseEvent</c> and <c>HasSseRetryDirectiveFirst</c> on an open <see cref="SseStream"/> assert on
/// <see cref="SseStream.FirstFrame"/> only, so an idle stream does not wait for more frames and a busy stream is not
/// judged by its second frame.
/// </summary>
[Category("Smoke")]
[Timeout(10_000)]
internal sealed class SseStreamFirstFrameAssertionTests
{
    private static readonly Uri Events = new("/events", UriKind.Relative);

    private const string AspNetRetryControlFrame = "event: retry\ndata:\nretry: 5000\n\n";
    private const string DataFirstFrame = "event: tick\ndata: 1\n\n";

    private static async Task<(SseStream Stream, ScriptedStream Body)> OpenAsync(string first, CancellationToken ct)
    {
        var body = new ScriptedStream();
        body.Send(first);
        using var client = StubHandler.Client(() => StubHandler.Sse(body), out _);
        var stream = await SseStream.OpenAsync(client, Events, ct);
        return (stream, body);
    }

    [Test]
    public async Task HasFirstSseEvent_RetryControlFrame_IdleStream_PassesWithoutReading(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, body) = await OpenAsync(AspNetRetryControlFrame, ct);
        await using var stream = sse;
        _ = body.NextPendingRead();

        await Assert.That(stream).HasFirstSseEvent("retry", ct);
    }

    [Test]
    public async Task HasFirstSseEvent_RetryControlFrame_BusyStream_Passes(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, body) = await OpenAsync(AspNetRetryControlFrame, ct);
        await using var stream = sse;
        body.Send("event: tick\ndata: x\n\n");

        await Assert.That(stream).HasFirstSseEvent("retry", ct);
    }

    [Test]
    public async Task HasFirstSseEvent_WrongName_FailsOnFirstFrame(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, _) = await OpenAsync(DataFirstFrame, ct);
        await using var stream = sse;

        var message = await FailureOf(async () => await Assert.That(stream).HasFirstSseEvent("retry", ct));

        await Assert.That(message).Contains("the first event was \"tick\"");
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_AnyValue_IdleStream_PassesWithoutReading(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, body) = await OpenAsync(AspNetRetryControlFrame, ct);
        await using var stream = sse;
        _ = body.NextPendingRead();

        await Assert.That(stream).HasSseRetryDirectiveFirst(ct);
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_Value_IdleStream_PassesWithoutReading(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, body) = await OpenAsync(AspNetRetryControlFrame, ct);
        await using var stream = sse;
        _ = body.NextPendingRead();

        await Assert.That(stream).HasSseRetryDirectiveFirst(5000, ct);
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_Value_BusyStream_Passes(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, body) = await OpenAsync(AspNetRetryControlFrame, ct);
        await using var stream = sse;
        body.Send("event: tick\ndata: x\n\n");

        await Assert.That(stream).HasSseRetryDirectiveFirst(5000, ct);
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_NoRetryOnFirstFrame_Fails(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, _) = await OpenAsync(DataFirstFrame, ct);
        await using var stream = sse;

        var message = await FailureOf(async () => await Assert.That(stream).HasSseRetryDirectiveFirst(ct));

        await Assert.That(message).Contains("no retry directive was found");
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_WrongValue_Fails(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, _) = await OpenAsync(AspNetRetryControlFrame, ct);
        await using var stream = sse;

        var message = await FailureOf(async () => await Assert.That(stream).HasSseRetryDirectiveFirst(9, ct));

        await Assert.That(message).Contains("the leading retry directive was \"retry: 5000\"");
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_NullStream_Throws(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        SseStream nullStream = null!;
        await Assert.That(async () => await nullStream.HasSseRetryDirectiveFirst(ct)).Throws<ArgumentNullException>();
        await Assert.That(async () => await nullStream.HasSseRetryDirectiveFirst(5, ct)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task HasFirstSseEvent_NullStream_Throws(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        SseStream nullStream = null!;
        await Assert.That(async () => await nullStream.HasFirstSseEvent("retry", ct)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_DataBeforeRetryInTheFirstFrame_Fails(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, _) = await OpenAsync("data: x\nretry: 5\n\n", ct);
        await using var stream = sse;

        var message = await FailureOf(async () => await Assert.That(stream).HasSseRetryDirectiveFirst(ct));

        await Assert.That(message).Contains("a data field appeared before the first retry directive");
        await Assert.That(async () => await Assert.That(stream).HasSseRetryDirectiveFirst(5, ct)).Throws<AssertionException>();
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_TwoRetryDirectives_ComparesTheLeadingOne(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, _) = await OpenAsync("retry: 5\nretry: 9\n\n", ct);
        await using var stream = sse;

        await Assert.That(stream).HasSseRetryDirectiveFirst(5, ct);
        var message = await FailureOf(async () => await Assert.That(stream).HasSseRetryDirectiveFirst(9, ct));
        await Assert.That(message).Contains("the leading retry directive was \"retry: 5\"");
    }

    [Test]
    public async Task HasSseRetryDirectiveFirst_RetryBeforeDataInTheFirstFrame_Passes(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (sse, _) = await OpenAsync("retry: 5\ndata: x\n\n", ct);
        await using var stream = sse;

        await Assert.That(stream).HasSseRetryDirectiveFirst(5, ct);
    }

    private static async Task<string> FailureOf(Func<Task> assertion)
    {
        try
        {
            await assertion();
            throw new InvalidOperationException("Expected assertion to fail.");
        }
        catch (AssertionException ex)
        {
            return ex.Message;
        }
    }
}
