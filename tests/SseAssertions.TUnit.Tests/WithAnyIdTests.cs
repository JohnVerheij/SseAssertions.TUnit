using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions.Exceptions;

namespace SseAssertions.TUnit.Tests;

/// <summary>
/// <c>WithAnyId()</c> on the <c>HasSseEvent</c> chains of all three receivers: an event counts when it carries an
/// <c>id:</c>, whatever its value. Covers the expectation and failure texts, an empty and an ignored id, the order in
/// which it and <c>WithId</c> replace each other, the count terminators, <c>Until</c>, the order of the near-miss
/// diagnostics, and a live stream whose matching event arrives after the assertion started.
/// </summary>
[Category("Smoke")]
[Timeout(10_000)]
internal sealed class WithAnyIdTests
{
    private const string MixedIds = "event: tick\ndata: 1\n\nevent: tick\ndata: 2\nid: 7\n\nevent: tick\ndata: 3\nid: 8\n\n";
    private const string NoIds = "event: tick\ndata: 1\n\nevent: tick\ndata: 2\n\n";

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private static HttpResponseMessage Response(Stream body, string? contentType = "text/event-stream")
    {
        var content = new StreamContent(body);
        if (contentType is not null)
        {
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static async Task<string> FailureOf(Func<Task> assertion)
    {
        var exception = await Assert.That(assertion).Throws<AssertionException>();
        return exception!.Message.ReplaceLineEndings("\n");
    }

    private static string WithoutExpression(string message)
    {
        var cut = message.IndexOf("\n\nat Assert.That", StringComparison.Ordinal);
        return cut < 0 ? message : message[..cut];
    }

    [Test]
    public async Task String_CountsOnlyEventsThatCarryAnId(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        await Assert.That(MixedIds).HasSseEvent("tick").WithAnyId();
        await Assert.That(MixedIds).HasSseEvent("tick").WithAnyId().Exactly(2);
        await Assert.That(MixedIds).HasSseEvent("tick").WithAnyId().AtMost(2);
    }

    [Test]
    public async Task String_NoEventCarriesAnId_FailsSayingSo(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var message = await FailureOf(async () => await Assert.That(NoIds).HasSseEvent("tick").WithAnyId());

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" with an id\nbut observed 2 event(s) of type \"tick\", none with an id");
        await Assert.That(message).EndsWith(".HasSseEvent(\"tick\").WithAnyId()");
    }

    [Test]
    public async Task String_CountTerminatorBelowTheMatches_FailsWithTheCount(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var message = await FailureOf(async () => await Assert.That(MixedIds).HasSseEvent("tick").WithAnyId().Exactly(3));

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to find exactly 3 event(s) of type \"tick\" with an id\nbut observed 2 event(s) of type \"tick\"");
    }

    /// <summary>An <c>id:</c> with an empty value counts (as for <c>HasSseEventIds()</c>); one whose value holds U+0000
    /// is ignored by the parser, so the frame has no id.</summary>
    [Test]
    public async Task String_EmptyIdCounts_IdWithNulIsNoId(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string emptyId = "event: tick\ndata: 1\nid:\n\n";
        const string nulId = "event: tick\ndata: 1\nid: a\0b\n\n";

        await Assert.That(emptyId).HasSseEvent("tick").WithAnyId();
        await Assert.That(emptyId).HasSseEventIds();
        var message = await FailureOf(async () => await Assert.That(nulId).HasSseEvent("tick").WithAnyId());

        await Assert.That(message).Contains("none with an id");
    }

    /// <summary>An id is per frame: a frame without <c>id:</c> after one with an id has no id of its own.</summary>
    [Test]
    public async Task String_IdIsPerFrame(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string body = "event: other\ndata: 0\nid: 1\n\nevent: tick\ndata: 1\n\n";

        var message = await FailureOf(async () => await Assert.That(body).HasSseEvent("tick").WithAnyId());

        await Assert.That(message).Contains("but observed 1 event(s) of type \"tick\", none with an id");
    }

    [Test]
    public async Task String_WithAnyIdAndWithId_TheLaterOneApplies(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        await Assert.That(MixedIds).HasSseEvent("tick").WithId("zzz").WithAnyId();
        await Assert.That(MixedIds).HasSseEvent("tick").WithId(static id => id is "zzz").WithAnyId();
        var exact = await FailureOf(async () => await Assert.That(MixedIds).HasSseEvent("tick").WithAnyId().WithId("zzz"));
        var predicate = await FailureOf(async () => await Assert.That(MixedIds).HasSseEvent("tick").WithAnyId().WithId(static id => id is "zzz"));

        await Assert.That(exact).StartsWith("Expected to find at least 1 event(s) of type \"tick\" with id \"zzz\"\n");
        await Assert.That(predicate).StartsWith("Expected to find at least 1 event(s) of type \"tick\" whose id satisfies the predicate\n");
        await Assert.That(predicate).Contains("    id: <absent>");
    }

    /// <summary>The data narrower runs before the id narrower: a frame it rejects is a data near miss, never one without
    /// an id. When every frame fails the data narrower the failure is about the data only, and when every frame passes
    /// it the failure says that none carried an id.</summary>
    [Test]
    public async Task String_DataNarrowerRejectsFirst(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var data = await FailureOf(async () => await Assert.That(NoIds).HasSseEvent("tick").WithData(static d => d is "9").WithAnyId());
        var id = await FailureOf(async () => await Assert.That(NoIds).HasSseEvent("tick").WithData(static d => d.Length > 0).WithAnyId());

        await Assert.That(WithoutExpression(data)).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" whose Data satisfies the predicate with an id\n"
            + "but observed 2 event(s) of type \"tick\", none whose Data satisfied the predicate:\n    data: \"1\"\n    data: \"2\"");
        await Assert.That(WithoutExpression(id)).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" whose Data satisfies the predicate with an id\n"
            + "but observed 2 event(s) of type \"tick\", none with an id");
    }

    [Test]
    public async Task String_Until_EndsTheWindowBeforeTheEventWithAnId(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string body = "event: tick\ndata: 1\n\nevent: done\ndata: -\n\nevent: tick\ndata: 2\nid: 3\n\n";

        var message = await FailureOf(async () => await Assert.That(body).HasSseEvent("tick").WithAnyId().Until("done"));

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" with an id, observed until an event of type \"done\"\n"
            + "but observed 1 event(s) of type \"tick\", none with an id");
    }

    [Test]
    public async Task String_EventNameWithLineBreak_StaysOnOneLine(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string body = "event: a\ndata: 1\n\n";

        var message = await FailureOf(async () => await Assert.That(body).HasSseEvent("a").WithAnyId());
        var escaped = await FailureOf(async () => await Assert.That(body).HasSseEvent("a\nb").WithAnyId());

        await Assert.That(message).Contains("of type \"a\", none with an id");
        await Assert.That(escaped).Contains("of type \"a\\nb\" with an id");
    }

    [Test]
    public async Task Stream_CountsOnlyEventsThatCarryAnId(CancellationToken ct)
    {
        using var pass = Bytes(MixedIds);
        using var fail = Bytes(NoIds);

        await Assert.That(pass).HasSseEvent("tick", ct).WithAnyId().Exactly(2);
        var message = await FailureOf(async () => await Assert.That(fail).HasSseEvent("tick", ct).WithAnyId());

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" with an id\nbut observed 2 event(s) of type \"tick\", none with an id");
        await Assert.That(message).Contains(".WithAnyId()");
    }

    /// <summary>On a stream the read stops at the first event with an id, so the frames after it stay unread.</summary>
    [Test]
    public async Task Stream_StopsAtTheFirstEventWithAnId(CancellationToken ct)
    {
        using var body = new ScriptedStream();
        body.Send("event: tick\ndata: 1\n\nevent: tick\ndata: 2\nid: 5\n\n");

        // The stream is never completed: a read past the decided outcome would wait until the timeout.
        await Assert.That(body).HasSseEvent("tick", ct).WithAnyId();
    }

    /// <summary>The token ends the read before an event with an id arrived: the cut is reported, not the near miss.</summary>
    [Test]
    public async Task Stream_TokenEndsTheReadFirst_ReportsTheCut(CancellationToken ct)
    {
        using var body = new ScriptedStream();
        body.Send("event: tick\ndata: 1\n\n");
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var waiting = body.NextPendingRead();

        var run = Task.Run(async () => await FailureOf(async () => await Assert.That(body).HasSseEvent("tick", cts.Token).WithAnyId()), ct);
        await waiting;
        await cts.CancelAsync();
        var message = await run;

        await Assert.That(message).StartsWith(
            "Expected to find at least 1 event(s) of type \"tick\" with an id\nbut the read was canceled after 21 byte(s); parsed 1 event(s)");
    }

    [Test]
    public async Task Response_CountsOnlyEventsThatCarryAnId_AndChecksTheContentType(CancellationToken ct)
    {
        using var pass = Response(Bytes(MixedIds));
        using var fail = Response(Bytes(NoIds));
        using var wrongType = Response(Bytes(MixedIds), "application/json");

        await Assert.That(pass).HasSseEvent("tick", ct).WithAnyId().AtLeast(2);
        var none = await FailureOf(async () => await Assert.That(fail).HasSseEvent("tick", ct).WithAnyId());
        var type = await FailureOf(async () => await Assert.That(wrongType).HasSseEvent("tick", ct).WithAnyId());

        await Assert.That(WithoutExpression(none)).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" with an id\nbut observed 2 event(s) of type \"tick\", none with an id");
        await Assert.That(WithoutExpression(type)).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" with an id\nbut the response Content-Type was \"application/json\" (expected \"text/event-stream\")");
    }

    [Test]
    public async Task Response_StrictContentTypeOff_WithAnyId(CancellationToken ct)
    {
        using var response = Response(Bytes(MixedIds), "application/json");

        await Assert.That(response).HasSseEvent("tick", strictContentType: false, ct).WithAnyId().Exactly(2);
    }
}
