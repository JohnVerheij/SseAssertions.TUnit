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
/// The failure of a <c>HasSseEvent</c> chain in which no event matched, over every combination of the narrowers that
/// rejected frames (data, id, retry; the id narrower as <c>WithId(id)</c>, <c>WithId(predicate)</c> or
/// <c>WithAnyId()</c>). A frame is rejected by the first narrower it fails. When one narrower rejected every frame,
/// the text is that narrower's own; when several did, the text counts every event of the type and names each narrower
/// with the frames it rejected. Each combination is checked on the <see cref="string"/>, <see cref="Stream"/> and
/// <see cref="HttpResponseMessage"/> receivers.
/// </summary>
[Category("Smoke")]
[Timeout(10_000)]
internal sealed class NearMissCombinationTests
{
    /// <summary>Fails the data narrower (data must be <c>ok</c>), passes the others.</summary>
    private const string RejectedByData = "event: tick\ndata: x\nid: 7\nretry: 5\n\n";

    /// <summary>Passes the data narrower, carries no id, so every id narrower rejects it.</summary>
    private const string RejectedById = "event: tick\ndata: ok\nretry: 5\n\n";

    /// <summary>Passes the data and id narrowers, fails the retry narrower (retry must be 5).</summary>
    private const string RejectedByRetry = "event: tick\ndata: ok\nid: 7\nretry: 1\n\n";

    private const string DataLines = "  1 whose Data did not satisfy the predicate:\n    data: \"x\"";
    private const string RetryLines = "  1 whose RetryMillis did not satisfy the predicate:\n    retry: 1";

    /// <summary>The frames of a combination: <c>D</c>, <c>I</c> and <c>R</c> for a frame rejected by the data, id and
    /// retry narrower.</summary>
    private static string Body(string frames)
    {
        var sb = new StringBuilder();
        foreach (var frame in frames)
        {
            sb.Append(frame switch
            {
                'D' => RejectedByData,
                'I' => RejectedById,
                _ => RejectedByRetry,
            });
        }

        return sb.ToString();
    }

    private static string Expectation(string idKind) => idKind switch
    {
        "exact" => "Expected to find at least 1 event(s) of type \"tick\" whose Data satisfies the predicate with id \"7\" whose RetryMillis satisfies the predicate",
        "predicate" => "Expected to find at least 1 event(s) of type \"tick\" whose Data satisfies the predicate whose id satisfies the predicate whose RetryMillis satisfies the predicate",
        _ => "Expected to find at least 1 event(s) of type \"tick\" whose Data satisfies the predicate with an id whose RetryMillis satisfies the predicate",
    };

    private static string IdLines(string idKind) => idKind switch
    {
        "exact" => "  1 without id \"7\":\n    id: <absent>",
        "predicate" => "  1 whose id did not satisfy the predicate:\n    id: <absent>",
        _ => "  1 without an id",
    };

    private static string Mixed(int observed, params string[] parts)
        => string.Concat(
            "observed ",
            observed.ToString(System.Globalization.CultureInfo.InvariantCulture),
            " event(s) of type \"tick\", none that passed every narrower:\n",
            string.Join('\n', parts));

    /// <summary>The <c>but</c> text pinned for one combination of rejecting narrowers.</summary>
    private static string ButText(string frames, string idKind) => frames switch
    {
        "D" => "observed 1 event(s) of type \"tick\", none whose Data satisfied the predicate:\n    data: \"x\"",
        "I" => idKind switch
        {
            "exact" => "observed 1 event(s) of type \"tick\", none with id \"7\":\n    id: <absent>",
            "predicate" => "observed 1 event(s) of type \"tick\", none whose id satisfied the predicate:\n    id: <absent>",
            _ => "observed 1 event(s) of type \"tick\", none with an id",
        },
        "R" => "observed 1 event(s) of type \"tick\", none whose RetryMillis satisfied the predicate:\n    retry: 1",
        "DI" => Mixed(2, DataLines, IdLines(idKind)),
        "DR" => Mixed(2, DataLines, RetryLines),
        "IR" => Mixed(2, IdLines(idKind), RetryLines),
        _ => Mixed(3, DataLines, IdLines(idKind), RetryLines), // DIR
    };

    private static SseHasEventAssertion Narrow(SseHasEventAssertion chain, string idKind)
    {
        chain = chain.WithData(static d => d is "ok");
        chain = idKind switch
        {
            "exact" => chain.WithId("7"),
            "predicate" => chain.WithId(static id => id is "7"),
            _ => chain.WithAnyId(),
        };
        return chain.WithRetryMillis(static r => r is 5);
    }

    private static SseStreamHasEventAssertion Narrow(SseStreamHasEventAssertion chain, string idKind)
    {
        chain = chain.WithData(static d => d is "ok");
        chain = idKind switch
        {
            "exact" => chain.WithId("7"),
            "predicate" => chain.WithId(static id => id is "7"),
            _ => chain.WithAnyId(),
        };
        return chain.WithRetryMillis(static r => r is 5);
    }

    private static SseResponseHasEventAssertion Narrow(SseResponseHasEventAssertion chain, string idKind)
    {
        chain = chain.WithData(static d => d is "ok");
        chain = idKind switch
        {
            "exact" => chain.WithId("7"),
            "predicate" => chain.WithId(static id => id is "7"),
            _ => chain.WithAnyId(),
        };
        return chain.WithRetryMillis(static r => r is 5);
    }

    private static async Task<string> FailureOf(Func<Task> assertion)
    {
        var exception = await Assert.That(assertion).Throws<AssertionException>();
        var message = exception!.Message.ReplaceLineEndings("\n");
        var cut = message.IndexOf("\n\nat Assert.That", StringComparison.Ordinal);
        return cut < 0 ? message : message[..cut];
    }

    private static HttpResponseMessage Response(string body)
    {
        var content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(body)));
        content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    [Test]
    [Arguments("D", "any")]
    [Arguments("D", "exact")]
    [Arguments("D", "predicate")]
    [Arguments("I", "any")]
    [Arguments("I", "exact")]
    [Arguments("I", "predicate")]
    [Arguments("R", "any")]
    [Arguments("R", "exact")]
    [Arguments("R", "predicate")]
    [Arguments("DI", "any")]
    [Arguments("DI", "exact")]
    [Arguments("DI", "predicate")]
    [Arguments("DR", "any")]
    [Arguments("DR", "exact")]
    [Arguments("DR", "predicate")]
    [Arguments("IR", "any")]
    [Arguments("IR", "exact")]
    [Arguments("IR", "predicate")]
    [Arguments("DIR", "any")]
    [Arguments("DIR", "exact")]
    [Arguments("DIR", "predicate")]
    public async Task EveryCombinationOfRejectingNarrowers_IsDescribedTruly(string frames, string idKind, CancellationToken ct)
    {
        var body = Body(frames);
        var expected = string.Concat(Expectation(idKind), "\nbut ", ButText(frames, idKind));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(body));
        using var response = Response(body);

        var onString = await FailureOf(async () => await Narrow(Assert.That(body).HasSseEvent("tick"), idKind));
        var onStream = await FailureOf(async () => await Narrow(Assert.That(stream).HasSseEvent("tick", ct), idKind));
        var onResponse = await FailureOf(async () => await Narrow(Assert.That(response).HasSseEvent("tick", ct), idKind));

        await Assert.That(onString).IsEqualTo(expected);
        await Assert.That(onStream).IsEqualTo(expected);
        await Assert.That(onResponse).IsEqualTo(expected);
    }

    /// <summary>Each narrower's line counts its own frames, in the order of the narrowers, whatever the order of the
    /// frames.</summary>
    [Test]
    public async Task SeveralFramesPerNarrower_AreCountedPerNarrower(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var body = Body("RDIRD");

        var message = await FailureOf(async () => await Narrow(Assert.That(body).HasSseEvent("tick"), "any"));

        await Assert.That(message).IsEqualTo(string.Concat(
            Expectation("any"),
            "\nbut observed 5 event(s) of type \"tick\", none that passed every narrower:\n",
            "  2 whose Data did not satisfy the predicate:\n    data: \"x\"\n    data: \"x\"\n",
            "  1 without an id\n",
            "  2 whose RetryMillis did not satisfy the predicate:\n    retry: 1\n    retry: 1"));
    }

    /// <summary>The CHANGELOG example: one frame without an id, one with an id and no retry value.</summary>
    [Test]
    public async Task AnyIdAndRetry_EachNamedWithItsFrames(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string body = "event: tick\ndata: 1\n\nevent: tick\ndata: 2\nid: 1\n\n";

        var message = await FailureOf(async () => await Assert.That(body).HasSseEvent("tick").WithAnyId().WithRetryMillis(static r => r == 5));

        await Assert.That(message).IsEqualTo(
            "Expected to find at least 1 event(s) of type \"tick\" with an id whose RetryMillis satisfies the predicate\n"
            + "but observed 2 event(s) of type \"tick\", none that passed every narrower:\n"
            + "  1 without an id\n"
            + "  1 whose RetryMillis did not satisfy the predicate:\n    retry: <absent>");
    }

    /// <summary>In the combined text, data is cut at 80 characters and line breaks are escaped, as in the
    /// single-narrower texts, and a parsed-data narrower reports its frames as data.</summary>
    [Test]
    public async Task CombinedText_CutsAndEscapesLikeTheSingleTexts(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var longData = new string('a', 90);
        var body = $"event: t\ndata: {longData}\n\nevent: t\ndata: line1\ndata: line2\n\nevent: t\ndata: ok\nid: x\n\n";

        var message = await FailureOf(async () => await Assert.That(body).HasSseEvent("t")
            .WithDataParsedAs(static d => d, static d => d is "ok")
            .WithId("a\nb"));

        await Assert.That(message).EndsWith(string.Concat(
            "but observed 3 event(s) of type \"t\", none that passed every narrower:\n",
            "  2 whose Data did not satisfy the predicate:\n",
            "    data: \"", new string('a', 80), "…\"\n",
            "    data: \"line1\\nline2\"\n",
            "  1 without id \"a\\nb\":\n",
            "    id: \"x\""));
    }

    /// <summary>Only the frames inside the observation window count.</summary>
    [Test]
    public async Task Until_CountsOnlyTheWindow(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var body = string.Concat(RejectedByData, RejectedByRetry, "event: done\ndata: -\n\n", RejectedById);

        var message = await FailureOf(async () => await Narrow(Assert.That(body).HasSseEvent("tick"), "any").Until("done"));

        await Assert.That(message).EndsWith(string.Concat(
            "but observed 2 event(s) of type \"tick\", none that passed every narrower:\n", DataLines, "\n", RetryLines));
    }
}
