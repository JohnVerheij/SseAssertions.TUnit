using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SseAssertions;

namespace SseAssertions.Tests;

/// <summary>
/// Framework-agnostic tests for the <see cref="SseFailureMessage"/> public factories. Covers the
/// happy-path output of each public factory plus argument-validation null guards.
/// </summary>
[Category("Smoke")]
[Timeout(5_000)]
internal sealed class SseFailureMessageTests
{
    /// <summary>The id-predicate message without any observed event has no id list.</summary>
    [Test]
    public async Task IdPredicateNotMatched_NoEvents_HasNoIdList(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var message = SseFailureMessage.IdPredicateNotMatched("tick", []);

        await Assert.That(message).Contains("observed 0 event(s)");
        await Assert.That(message).DoesNotContain("id:");
    }

    /// <summary>The id-predicate message lists each observed id, one per line, with a frame without an
    /// <c>id:</c> directive shown as absent.</summary>
    [Test]
    public async Task IdPredicateNotMatched_ObservedEvents_ListsEachId(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var message = SseFailureMessage.IdPredicateNotMatched("tick", ["7", null]);

        await Assert.That(message).IsEqualTo("observed 2 event(s) of type \"tick\", none whose id satisfied the predicate:\n    id: \"7\"\n    id: <absent>");
    }

    /// <summary>The new factories reject null arguments.</summary>
    [Test]
    public async Task NewFactories_NullArguments_Throw(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.IdPredicateNotMatched(null!, [])).Throws<System.ArgumentNullException>();
        await Assert.That(() => SseFailureMessage.IdPredicateNotMatched("tick", null!)).Throws<System.ArgumentNullException>();
        await Assert.That(() => SseFailureMessage.UntilEventNotReached(null!, 0)).Throws<System.ArgumentNullException>();
        await Assert.That(() => SseFailureMessage.EventIdsNotAsExpected(null!, "v", [])).Throws<System.ArgumentNullException>();
        await Assert.That(() => SseFailureMessage.EventIdsNotAsExpected("e", null!, [])).Throws<System.ArgumentNullException>();
        await Assert.That(() => SseFailureMessage.EventIdsNotAsExpected("e", "v", null!)).Throws<System.ArgumentNullException>();
    }

    [Test]
    public async Task ParseFailure_IncludesTruncatedBody(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.ParseFailure("event: tick\ndata: 1\n\nnot a valid sse line");

        await Assert.That(msg).IsEqualTo("the body could not be parsed as SSE wire format\n  body: event: tick\ndata: 1\n\nnot a valid sse line");
    }

    [Test]
    public async Task ParseFailure_TruncatesBodyAt256Chars(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var longBody = new string('a', 500);
        var msg = SseFailureMessage.ParseFailure(longBody);

        await Assert.That(msg).Contains("…");
        await Assert.That(msg.Contains(new string('a', 500), StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    public async Task ParseFailure_NullBody_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.ParseFailure(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task EventNotFound_RendersAllObservedEvents(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var available = new List<SseEvent>
        {
            new("ping", "alive"),
            new("heartbeat", string.Empty),
        };

        var msg = SseFailureMessage.EventNotFound("tick", available);

        await Assert.That(msg).Contains("\"tick\"");
        await Assert.That(msg).Contains("event=ping");
        await Assert.That(msg).Contains("event=heartbeat");
    }

    [Test]
    public async Task EventNotFound_TruncatesPerEventDataAt80Chars(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var available = new List<SseEvent>
        {
            new("update", new string('x', 200)),
        };

        var msg = SseFailureMessage.EventNotFound("tick", available);

        await Assert.That(msg).Contains("…");
        await Assert.That(msg.Contains(new string('x', 200), StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    public async Task EventNotFound_EmptyAvailable_OmitsListSuffix(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.EventNotFound("tick", Array.Empty<SseEvent>());

        await Assert.That(msg).Contains("0 total event");
    }

    [Test]
    public async Task EventNotFound_NullEventName_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.EventNotFound(null!, Array.Empty<SseEvent>()))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task EventNotFound_NullAvailable_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.EventNotFound("tick", null!))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task EventCountMismatch_AtLeast_RendersAtLeastLabel(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.EventCountMismatch("tick", expected: 3, actual: 2, SseCountComparison.AtLeast);

        await Assert.That(msg).IsEqualTo("observed 2 event(s) of type \"tick\"");
    }

    [Test]
    public async Task EventCountMismatch_AtMost_RendersAtMostLabel(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.EventCountMismatch("tick", expected: 1, actual: 5, SseCountComparison.AtMost);

        await Assert.That(msg).IsEqualTo("observed 5 event(s) of type \"tick\"");
    }

    [Test]
    public async Task EventCountMismatch_Exactly_RendersExactlyLabel(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.EventCountMismatch("tick", expected: 2, actual: 3, SseCountComparison.Exactly);

        await Assert.That(msg).IsEqualTo("observed 3 event(s) of type \"tick\"");
    }

    [Test]
    public async Task EventCountMismatch_UnknownComparisonValue_FallsBackToExactlyLabel(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.EventCountMismatch("tick", expected: 2, actual: 3, (SseCountComparison)999);

        await Assert.That(msg).IsEqualTo("observed 3 event(s) of type \"tick\"");
    }

    [Test]
    public async Task EventCountMismatch_NullEventName_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.EventCountMismatch(null!, 1, 0, SseCountComparison.AtLeast))
            .Throws<ArgumentNullException>();
    }

    private static readonly string[] DataValuesSample = ["1", "2", "3"];

    [Test]
    public async Task DataPredicateNotMatched_ListsObservedDataValues(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.DataPredicateNotMatched("tick", DataValuesSample);

        await Assert.That(msg).Contains("\"tick\"");
        await Assert.That(msg).Contains("data: \"1\"");
        await Assert.That(msg).Contains("data: \"2\"");
        await Assert.That(msg).Contains("data: \"3\"");
    }

    [Test]
    public async Task DataPredicateNotMatched_TruncatesEachDataValueAt80Chars(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var bigData = new string('a', 200);

        var msg = SseFailureMessage.DataPredicateNotMatched("tick", new[] { bigData });

        await Assert.That(msg).Contains("…");
        await Assert.That(msg.Contains(bigData, StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    public async Task DataPredicateNotMatched_NullEventName_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.DataPredicateNotMatched(null!, Array.Empty<string>()))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task DataPredicateNotMatched_NullDataValues_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.DataPredicateNotMatched("tick", null!))
            .Throws<ArgumentNullException>();
    }

    private static readonly string?[] IdValuesSample = ["a", "b", null];

    [Test]
    public async Task IdNotMatched_ListsObservedIdValuesIncludingAbsent(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.IdNotMatched("tick", "z", IdValuesSample);

        await Assert.That(msg).IsEqualTo(
            "observed 3 event(s) of type \"tick\", none with id \"z\":\n    id: \"a\"\n    id: \"b\"\n    id: <absent>");
    }

    [Test]
    public async Task IdNotMatched_EmptyIdValues_OmitsList(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.IdNotMatched("tick", "z", Array.Empty<string?>());

        await Assert.That(msg).IsEqualTo("observed 0 event(s) of type \"tick\", none with id \"z\"");
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    public async Task IdNotMatched_NullArguments_ThrowArgumentNullException(int whichNull, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.IdNotMatched(
                whichNull == 0 ? null! : "tick",
                whichNull == 1 ? null! : "z",
                whichNull == 2 ? null! : Array.Empty<string?>()))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task DataDeserializationFailed_IncludesExceptionTypeMessageAndTruncatedData(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var inner = new InvalidOperationException("the json was malformed");

        var msg = SseFailureMessage.DataDeserializationFailed("order-update", "{\"bad", inner);

        await Assert.That(msg).IsEqualTo(
            "the deserializer threw InvalidOperationException: the json was malformed\n  data: \"{\"bad\"");
    }

    [Test]
    public async Task DataDeserializationFailed_NullArguments_ThrowArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.DataDeserializationFailed(null!, "x", new InvalidOperationException()))
            .Throws<ArgumentNullException>();
        await Assert.That(() => SseFailureMessage.DataDeserializationFailed("x", null!, new InvalidOperationException()))
            .Throws<ArgumentNullException>();
        await Assert.That(() => SseFailureMessage.DataDeserializationFailed("x", "y", null!))
            .Throws<ArgumentNullException>();
    }

    private static readonly int?[] RetryValuesMixed = [100, null, 5000];

    [Test]
    public async Task RetryMillisPredicateNotMatched_RendersAbsentForNullValues(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.RetryMillisPredicateNotMatched("tick", RetryValuesMixed);

        await Assert.That(msg).Contains("retry: 100");
        await Assert.That(msg).Contains("retry: <absent>");
        await Assert.That(msg).Contains("retry: 5000");
    }

    [Test]
    public async Task RetryMillisPredicateNotMatched_NullEventName_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.RetryMillisPredicateNotMatched(null!, Array.Empty<int?>()))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task RetryMillisPredicateNotMatched_NullRetryValues_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.RetryMillisPredicateNotMatched("tick", null!))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task UnexpectedContentType_NonNullActual_RendersValue(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.UnexpectedContentType("application/json");

        await Assert.That(msg).IsEqualTo("the response Content-Type was \"application/json\" (expected \"text/event-stream\")");
    }

    [Test]
    public async Task UnexpectedContentType_NullActual_RendersAbsentToken(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.UnexpectedContentType(null);

        await Assert.That(msg).IsEqualTo("the response had no Content-Type header (expected \"text/event-stream\")");
    }

    [Test]
    public async Task CancellationCutRead_IncludesByteAndEventCounts(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var msg = SseFailureMessage.CancellationCutRead(1247, 3, "event: tick\ndata: 1");

        await Assert.That(msg).Contains("1247 byte");
        await Assert.That(msg).Contains("3 event");
        await Assert.That(msg).Contains("event: tick");
    }

    [Test]
    public async Task CancellationCutRead_TruncatesExcerptAt256Chars(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var longExcerpt = new string('z', 500);

        var msg = SseFailureMessage.CancellationCutRead(500, 0, longExcerpt);

        await Assert.That(msg).Contains("…");
        await Assert.That(msg.Contains(longExcerpt, StringComparison.Ordinal)).IsFalse();
    }

    /// <summary>Every value a factory quotes (names, ids, data, exception messages) stays on its line when it holds
    /// a CR or LF, so list rows and one-line clauses keep their structure.</summary>
    [Test]
    public async Task Factories_EscapeLineBreaksInQuotedValues(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var events = new List<SseEvent> { new("a\nb", "x\r\ny") };

        await Assert.That(SseFailureMessage.EventNotFound("n\nm", events))
            .IsEqualTo("observed 0 events of type \"n\\nm\" out of 1 total event(s) captured:\n    [0] event=a\\nb data=\"x\\r\\ny\"");
        await Assert.That(SseFailureMessage.EventCountMismatch("n\nm", 1, 2, SseCountComparison.Exactly))
            .IsEqualTo("observed 2 event(s) of type \"n\\nm\"");
        await Assert.That(SseFailureMessage.DataPredicateNotMatched("n\nm", ["x\ny"]))
            .IsEqualTo("observed 1 event(s) of type \"n\\nm\", none whose Data satisfied the predicate:\n    data: \"x\\ny\"");
        await Assert.That(SseFailureMessage.IdNotMatched("n\nm", "e\rd", ["o\nd", null]))
            .IsEqualTo("observed 2 event(s) of type \"n\\nm\", none with id \"e\\rd\":\n    id: \"o\\nd\"\n    id: <absent>");
        await Assert.That(SseFailureMessage.IdPredicateNotMatched("n\nm", ["o\nd"]))
            .IsEqualTo("observed 1 event(s) of type \"n\\nm\", none whose id satisfied the predicate:\n    id: \"o\\nd\"");
        await Assert.That(SseFailureMessage.UntilEventNotReached("u\nv", 2))
            .IsEqualTo("the read was canceled after 2 event(s), before an event of type \"u\\nv\" arrived to end the observation window");
        await Assert.That(SseFailureMessage.EventIdsNotAsExpected("e", "event 1\nhas no id", ["o\nd"]))
            .IsEqualTo("event 1\\nhas no id\n  ids: \"o\\nd\"");
        await Assert.That(SseFailureMessage.DataDeserializationFailed("n", "x\ny", new InvalidOperationException("p\r\nq")))
            .IsEqualTo("the deserializer threw InvalidOperationException: p\\r\\nq\n  data: \"x\\ny\"");
        await Assert.That(SseFailureMessage.RetryMillisPredicateNotMatched("n\nm", [5]))
            .IsEqualTo("observed 1 event(s) of type \"n\\nm\", none whose RetryMillis satisfied the predicate:\n    retry: 5");
        await Assert.That(SseFailureMessage.UnexpectedContentType("text/a\nb"))
            .IsEqualTo("the response Content-Type was \"text/a\\nb\" (expected \"text/event-stream\")");
        await Assert.That(SseFailureMessage.UncleanCancellation(new InvalidOperationException("p\r\nq")))
            .IsEqualTo("the read threw InvalidOperationException instead of ending with cooperative cancellation: p\\r\\nq");
    }

    /// <summary>Data is truncated to 80 characters before it is escaped, so the documented length holds for
    /// multi-line data too.</summary>
    [Test]
    public async Task DataPredicateNotMatched_TruncatesBeforeEscaping(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var data = new string('a', 79) + "\n" + "tail";

        var message = SseFailureMessage.DataPredicateNotMatched("n", [data]);

        await Assert.That(message).EndsWith("    data: \"" + new string('a', 79) + "\\n…\"");
    }

    [Test]
    public async Task CancellationCutRead_NullExcerpt_ThrowsArgumentNullException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Assert.That(() => SseFailureMessage.CancellationCutRead(0, 0, null!))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task EventIdsNotAsExpected_RendersTheViolationAndUpToTwentyIds(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var ids = new List<string?> { null, "a" + Environment.NewLine + "b" };
        for (var i = 0; i < 20; i++)
        {
            ids.Add(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        var none = SseFailureMessage.EventIdsNotAsExpected("e", "no event arrived", []);
        var listed = SseFailureMessage.EventIdsNotAsExpected("e", "event 1 carries no id", ["7", null]);
        var cut = SseFailureMessage.EventIdsNotAsExpected("e", "event 1 carries no id", ids);

        await Assert.That(none).IsEqualTo("no event arrived");
        await Assert.That(listed).IsEqualTo("event 1 carries no id" + LineFeed + "  ids: \"7\", <absent>");
        await Assert.That(cut).StartsWith("event 1 carries no id" + LineFeed + "  ids: <absent>, \"a");
        await Assert.That(cut).EndsWith("\"17\", … (2 more)");
    }

    private static readonly string LineFeed = ((char)10).ToString();
}
