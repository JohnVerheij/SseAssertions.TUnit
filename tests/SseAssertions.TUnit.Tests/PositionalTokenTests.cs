using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions.Core;
using TUnit.Assertions.Exceptions;
using Forms = global::TUnit.Assertions.Extensions.SseStreamAndHttpAssertions;

namespace SseAssertions.TUnit.Tests;

/// <summary>
/// The shorter forms that take the cancellation token right after the required arguments, so a test passes it
/// positionally: <c>HasSseEventsInOrder(names, ct)</c> and <c>HasSseRetryDirective(ct)</c> on a <see cref="Stream"/>, and
/// on an <see cref="HttpResponseMessage"/> the token-only and shorter forms of <c>EndsCleanlyOnCancellation</c>,
/// <c>HasFirstSseEvent</c>, <c>HasSseEventsInOrder</c>, <c>HasSseRetryDirective</c> and
/// <c>HasSseRetryDirectiveFirst</c>. Each one runs the full form with the defaults it leaves out (same class, same
/// failure text, <c>Content-Type</c> check on), names the call as written, and never takes a call the full form
/// accepts: <see langword="default"/> in an optional position and a named token still bind the full form.
/// </summary>
[Category("Smoke")]
[Timeout(10_000)]
internal sealed class PositionalTokenTests
{
    private const string Abc = "event: a\ndata: 1\n\nevent: b\ndata: 2\n\nevent: c\ndata: 3\n\n";
    private const string RetryThenTick = "event: retry\ndata:\nretry: 5000\n\nevent: tick\ndata: 1\nid: 1\n\n";

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private static HttpResponseMessage Response(string body, string? contentType = "text/event-stream")
        => Response(Bytes(body), contentType);

    private static HttpResponseMessage Response(Stream body, string? contentType = "text/event-stream")
    {
        var content = new StreamContent(body);
        if (contentType is not null)
        {
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>Runs <paramref name="assertion"/>, which must fail, and returns the whole message with LF line ends.</summary>
    private static async Task<string> FailureOf(Func<Task> assertion)
    {
        var exception = await Assert.That(assertion).Throws<AssertionException>();
        return exception!.Message.ReplaceLineEndings("\n");
    }

    /// <summary>The message without TUnit's trailing <c>at Assert.That(...)</c> line.</summary>
    private static string WithoutExpression(string message)
    {
        var cut = message.IndexOf("\n\nat Assert.That", StringComparison.Ordinal);
        return cut < 0 ? message : message[..cut];
    }

    [Test]
    public async Task Stream_HasSseEventsInOrder_TokenAfterTheNames_Passes(CancellationToken ct)
    {
        using var stream = Bytes(Abc);
        using var sse = Bytes(Abc);

        await Assert.That(stream).HasSseEventsInOrder(["a", "c"], ct);
        await AwaitStreamInOrder(Assert.That(sse).HasSseEventsInOrder(["b"], ct));
    }

    [Test]
    public async Task Stream_HasSseEventsInOrder_ShortForm_FailsAsTheFullFormWithItsDefault(CancellationToken ct)
    {
        using var shortForm = Bytes(Abc);
        using var fullForm = Bytes(Abc);

        var positional = await FailureOf(async () => await Assert.That(shortForm).HasSseEventsInOrder(["a", "z"], ct));
        var full = await FailureOf(async () => await Assert.That(fullForm).HasSseEventsInOrder(["a", "z"], false, ct));

        await Assert.That(WithoutExpression(positional)).IsEqualTo(WithoutExpression(full));
        await Assert.That(positional).StartsWith("Expected to contain the named events in order (strict ordering: False)\n");
        await Assert.That(positional).EndsWith(".HasSseEventsInOrder([\"a\", \"z\"], ct)");
    }

    [Test]
    public async Task Stream_HasSseEventsInOrder_StrictOrderingThenToken_BindsTheFullForm(CancellationToken ct)
    {
        using var stream = Bytes(Abc);

        var message = await FailureOf(async () => await Assert.That(stream).HasSseEventsInOrder(["a", "c"], true, ct));

        await Assert.That(message).StartsWith("Expected to contain the named events in order (strict ordering: True)\n");
        await Assert.That(message).EndsWith(".HasSseEventsInOrder([\"a\", \"c\"], true, ct)");
    }

    [Test]
    public async Task Stream_HasSseRetryDirective_TokenOnly_AcceptsAnyValue(CancellationToken ct)
    {
        using var stream = Bytes(RetryThenTick);
        using var empty = Bytes("data: 1\n\n");

        await Assert.That(stream).HasSseRetryDirective(ct);
        var message = await FailureOf(async () => await Assert.That(empty).HasSseRetryDirective(ct));

        await Assert.That(WithoutExpression(message)).IsEqualTo("Expected to contain a retry directive\nbut no retry directive was found");
        await Assert.That(message).EndsWith(".HasSseRetryDirective(ct)");
    }

    [Test]
    public async Task Stream_HasSseRetryDirective_ValueThenToken_ChecksTheValue(CancellationToken ct)
    {
        using var pass = Bytes(RetryThenTick);
        using var fail = Bytes(RetryThenTick);

        await Assert.That(pass).HasSseRetryDirective(5000, ct);
        var message = await FailureOf(async () => await Assert.That(fail).HasSseRetryDirective(7, ct));

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to contain a retry directive\nbut observed retry value(s): 5000, none equal to 7");
    }

    [Test]
    public async Task Response_HasFirstSseEvent_TokenAfterTheName_ChecksNameAndContentType(CancellationToken ct)
    {
        using var pass = Response(Abc);
        using var wrongName = Response(Abc);
        using var wrongType = Response(Abc, "application/json");
        using var fullType = Response(Abc, "application/json");

        await Assert.That(pass).HasFirstSseEvent("a", ct);
        var name = await FailureOf(async () => await Assert.That(wrongName).HasFirstSseEvent("b", ct));
        var type = await FailureOf(async () => await Assert.That(wrongType).HasFirstSseEvent("a", ct));
        var full = await FailureOf(async () => await Assert.That(fullType).HasFirstSseEvent("a", true, ct));

        await Assert.That(WithoutExpression(name)).IsEqualTo("Expected to have the first event named 'b'\nbut the first event was \"a\"");
        await Assert.That(name).EndsWith(".HasFirstSseEvent(\"b\", ct)");
        await Assert.That(WithoutExpression(type)).IsEqualTo(WithoutExpression(full));
        await Assert.That(type).Contains("but the response Content-Type was \"application/json\" (expected \"text/event-stream\")");
    }

    [Test]
    public async Task Response_HasSseEventsInOrder_TokenAfterTheNames_ChecksOrderAndContentType(CancellationToken ct)
    {
        using var pass = Response(Abc);
        using var missing = Response(Abc);
        using var wrongType = Response(Abc, "text/plain");

        await Assert.That(pass).HasSseEventsInOrder(["a", "c"], ct);
        var order = await FailureOf(async () => await Assert.That(missing).HasSseEventsInOrder(["c", "a"], ct));
        var type = await FailureOf(async () => await Assert.That(wrongType).HasSseEventsInOrder(["a"], ct));

        await Assert.That(order).StartsWith("Expected to contain the named events in order (strict ordering: False)\n");
        await Assert.That(order).EndsWith(".HasSseEventsInOrder([\"c\", \"a\"], ct)");
        await Assert.That(WithoutExpression(type)).IsEqualTo(
            "Expected to contain the named events in order (strict ordering: False)\nbut the response Content-Type was \"text/plain\" (expected \"text/event-stream\")");
    }

    [Test]
    public async Task Response_HasSseEventsInOrder_StrictOrderingThenToken_RequiresContiguousEvents(CancellationToken ct)
    {
        using var contiguous = Response(Abc);
        using var gap = Response(Abc);

        await Assert.That(contiguous).HasSseEventsInOrder(["b", "c"], true, ct);
        var message = await FailureOf(async () => await Assert.That(gap).HasSseEventsInOrder(["a", "c"], true, ct));

        await Assert.That(message).StartsWith("Expected to contain the named events in order (strict ordering: True)\n");
        await Assert.That(message).EndsWith(".HasSseEventsInOrder([\"a\", \"c\"], true, ct)");
    }

    [Test]
    public async Task Response_HasSseRetryDirective_TokenOnly_AndValueThenToken(CancellationToken ct)
    {
        using var any = Response(RetryThenTick);
        using var value = Response(RetryThenTick);
        using var nullValue = Response(RetryThenTick);
        using var wrongValue = Response(RetryThenTick);
        using var wrongType = Response(RetryThenTick, "application/json");

        await Assert.That(any).HasSseRetryDirective(ct);
        await Assert.That(value).HasSseRetryDirective(5000, ct);
        await Assert.That(nullValue).HasSseRetryDirective(null, ct);
        var other = await FailureOf(async () => await Assert.That(wrongValue).HasSseRetryDirective(7, ct));
        var type = await FailureOf(async () => await Assert.That(wrongType).HasSseRetryDirective(ct));

        await Assert.That(WithoutExpression(other)).IsEqualTo(
            "Expected to contain a retry directive\nbut observed retry value(s): 5000, none equal to 7");
        await Assert.That(other).EndsWith(".HasSseRetryDirective(7, ct)");
        await Assert.That(WithoutExpression(type)).IsEqualTo(
            "Expected to contain a retry directive\nbut the response Content-Type was \"application/json\" (expected \"text/event-stream\")");
    }

    [Test]
    public async Task Response_HasSseRetryDirectiveFirst_TokenOnly_AndValueThenToken(CancellationToken ct)
    {
        using var first = Response(RetryThenTick);
        using var firstValue = Response(RetryThenTick);
        using var dataFirst = Response("data: 1\n\nretry: 5000\n\n");
        using var wrongValue = Response(RetryThenTick);
        using var wrongType = Response(RetryThenTick, "text/plain");

        await Assert.That(first).HasSseRetryDirectiveFirst(ct);
        await Assert.That(firstValue).HasSseRetryDirectiveFirst(5000, ct);
        var position = await FailureOf(async () => await Assert.That(dataFirst).HasSseRetryDirectiveFirst(ct));
        var valueMessage = await FailureOf(async () => await Assert.That(wrongValue).HasSseRetryDirectiveFirst(9, ct));
        var type = await FailureOf(async () => await Assert.That(wrongType).HasSseRetryDirectiveFirst(5000, ct));

        await Assert.That(position).StartsWith("Expected to send a retry directive before any data\n");
        await Assert.That(position).EndsWith(".HasSseRetryDirectiveFirst(ct)");
        await Assert.That(valueMessage).StartsWith("Expected to send a retry directive of 9 ms before any data\n");
        await Assert.That(valueMessage).EndsWith(".HasSseRetryDirectiveFirst(9, ct)");
        await Assert.That(type).Contains("but the response Content-Type was \"text/plain\"");
    }

    [Test]
    public async Task Response_EndsCleanlyOnCancellation_TokenOnly_PassesWhenTheTokenEndsTheRead(CancellationToken ct)
    {
        using var body = new ScriptedStream();
        body.Send("event: tick\ndata: 1\n\n");
        using var response = Response(body);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var waiting = body.NextPendingRead();

        // The read waits for the next chunk until the token, passed positionally, ends it.
        var run = Task.Run(async () => await Assert.That(response).EndsCleanlyOnCancellation(cts.Token), ct);
        await waiting;
        await cts.CancelAsync();

        await run;
    }

    [Test]
    public async Task Response_EndsCleanlyOnCancellation_TokenOnly_ChecksTheContentType(CancellationToken ct)
    {
        using var response = Response("data: 1\n\n", "application/json");

        var message = await FailureOf(async () => await Assert.That(response).EndsCleanlyOnCancellation(ct));

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to end cleanly when its read is canceled\nbut the response Content-Type was \"application/json\" (expected \"text/event-stream\")");
        await Assert.That(message).EndsWith(".EndsCleanlyOnCancellation(ct)");
    }

    [Test]
    public async Task Response_EndsCleanlyOnCancellation_TokenOnly_FailsOnATransportError(CancellationToken ct)
    {
        using var response = Response(new FailureMessageTests.FaultingStream(new IOException("reset")));

        var message = await FailureOf(async () => await Assert.That(response).EndsCleanlyOnCancellation(ct));

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to end cleanly when its read is canceled\nbut the read threw IOException instead of ending with cooperative cancellation: reset");
    }

    /// <summary>The shorter forms rank below the full forms, so every call the full form accepts binds there, as in
    /// 0.9.0: a named token, <see langword="default"/> for <c>strictContentType</c> (which turns the <c>Content-Type</c>
    /// check off, as before), and a named <c>strictContentType</c> without <c>strictOrdering</c>.</summary>
    [Test]
    public async Task CallsTheFullFormAccepts_StillBindTheFullForm(CancellationToken ct)
    {
        using var namedToken = Response(Abc);
        using var defaultLiteral = Response("data: 1\n\n", "application/json");
        using var namedContentType = Response(Abc, "application/json");
        using var namedRetry = Response(RetryThenTick, "application/json");

        var named = await FailureOf(async () => await Assert.That(namedToken).HasFirstSseEvent("z", cancellationToken: ct));
        await Assert.That(defaultLiteral).EndsCleanlyOnCancellation(default, ct);
        await Assert.That(namedContentType).HasSseEventsInOrder(["a", "b"], strictContentType: false, cancellationToken: ct);
        await Assert.That(namedRetry).HasSseRetryDirective(strictContentType: false, cancellationToken: ct);

        await Assert.That(named).EndsWith(".HasFirstSseEvent(\"z\", , ct)");
    }

    /// <summary>A shorter form returns the assertion class of the full form, so a variable of that class takes it.</summary>
    [Test]
    public async Task ShortForms_ReturnTheFullFormsAssertionClasses(CancellationToken ct)
    {
        using var ended = Response("data: 1\n\n");
        using var ordered = Response(Abc);
        using var retry = Response(RetryThenTick);
        using var stream = Bytes(RetryThenTick);

        await AwaitEnd(Assert.That(ended).EndsCleanlyOnCancellation(ct));
        await AwaitResponseInOrder(Assert.That(ordered).HasSseEventsInOrder(["a"], ct));
        await AwaitRetryFirst(Assert.That(retry).HasSseRetryDirectiveFirst(5000, ct));
        await AwaitStreamRetry(Assert.That(stream).HasSseRetryDirective(ct));
    }

    // Each parameter has the class of the full form, so a call compiles only when the shorter form returns it.
    private static async Task AwaitEnd(HttpResponseMessage_EndsCleanlyOnCancellation_Bool_CancellationToken_Assertion assertion)
        => await assertion;

    private static async Task AwaitResponseInOrder(HttpResponseMessage_HasSseEventsInOrder_IReadOnlyListString_Bool_Bool_CancellationToken_Assertion assertion)
        => await assertion;

    private static async Task AwaitRetryFirst(HttpResponseMessage_HasSseRetryDirectiveFirst_Int_Bool_CancellationToken_Assertion assertion)
        => await assertion;

    private static async Task AwaitStreamRetry(Stream_HasSseRetryDirective_NullableInt_CancellationToken_Assertion assertion)
        => await assertion;

    private static async Task AwaitStreamInOrder(Stream_HasSseEventsInOrder_IReadOnlyListString_Bool_CancellationToken_Assertion assertion)
        => await assertion;

    /// <summary>A token that is already canceled: the clean-teardown check passes (the read ends with cooperative
    /// cancellation), and the in-order check reports the cut instead of a missing event.</summary>
    [Test]
    public async Task AlreadyCanceledToken_PassedPositionally(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        using var endBody = new ScriptedStream();
        using var orderBody = new ScriptedStream();
        using var response = Response(endBody);

        await Assert.That(response).EndsCleanlyOnCancellation(canceled.Token);
        var message = await FailureOf(async () => await Assert.That(orderBody).HasSseEventsInOrder(["a"], canceled.Token));

        await Assert.That(WithoutExpression(message)).IsEqualTo(
            "Expected to contain the named events in order (strict ordering: False)\nbut the read was canceled after 0 byte(s); parsed 0 event(s) from the partial buffer\n  partial body excerpt: ");
    }

    [Test]
    public async Task NullSource_ThrowsArgumentNullException_FromEveryShortForm(CancellationToken ct)
    {
        IAssertionSource<HttpResponseMessage> response = null!;
        IAssertionSource<Stream> stream = null!;

        await Assert.That(() => Forms.EndsCleanlyOnCancellation(response, ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasFirstSseEvent(response, "a", ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseEventsInOrder(response, ["a"], ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseEventsInOrder(response, ["a"], true, ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseRetryDirective(response, ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseRetryDirective(response, 5, ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseRetryDirectiveFirst(response, ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseRetryDirectiveFirst(response, 5, ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseEventsInOrder(stream, ["a"], ct)).Throws<ArgumentNullException>();
        await Assert.That(() => Forms.HasSseRetryDirective(stream, ct)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task EmptyNames_PassWithoutReading(CancellationToken ct)
    {
        using var stream = new ScriptedStream();
        using var response = Response(new ScriptedStream());

        await Assert.That(stream).HasSseEventsInOrder([], ct);
        await Assert.That(response).HasSseEventsInOrder([], ct);
    }

    /// <summary>The shorter forms compose through <c>.And</c> like the full forms.</summary>
    [Test]
    public async Task ShortForms_ComposeThroughAnd(CancellationToken ct)
    {
        using var response = Response(Abc);

        await Assert.That(response).HasSseContentType().And.HasFirstSseEvent("a", ct);
    }

    /// <summary>Runs <paramref name="assertion"/> and returns <c>PASS</c>, or its failure text without the expression
    /// line, so a shorter form and its full form can be compared whatever the outcome.</summary>
    private static async Task<string> OutcomeOf(Func<Task> assertion)
    {
        try
        {
            await assertion();
            return "PASS";
        }
        catch (AssertionException exception)
        {
            return WithoutExpression(exception.Message.ReplaceLineEndings("\n"));
        }
    }

    /// <summary>After <c>.And</c> and <c>.Or</c> on an <see cref="HttpResponseMessage"/>, a shorter form gives the
    /// outcome and the failure text of the full form with its defaults.</summary>
    [Test]
    public async Task Response_AfterAndOr_ShortFormEqualsFullForm(CancellationToken ct)
    {
        using var orShort = Response(Abc);
        using var orFull = Response(Abc);
        using var orFailShort = Response(Abc, "text/event-stream; charset=utf-8");
        using var orFailFull = Response(Abc, "text/event-stream; charset=utf-8");
        using var andShort = Response(Abc);
        using var andFull = Response(Abc);

        var or = await OutcomeOf(async () => await Assert.That(orShort).HasSseContentType(strict: true).Or.HasSseRetryDirective(ct));
        var orExpected = await OutcomeOf(async () => await Assert.That(orFull).HasSseContentType(strict: true).Or.HasSseRetryDirective(null, true, ct));
        var orFail = await OutcomeOf(async () => await Assert.That(orFailShort).HasSseContentType(strict: true).Or.HasSseRetryDirective(ct));
        var orFailExpected = await OutcomeOf(async () => await Assert.That(orFailFull).HasSseContentType(strict: true).Or.HasSseRetryDirective(null, true, ct));
        var and = await OutcomeOf(async () => await Assert.That(andShort).HasSseContentType(strict: true).And.HasFirstSseEvent("b", ct));
        var andExpected = await OutcomeOf(async () => await Assert.That(andFull).HasSseContentType(strict: true).And.HasFirstSseEvent("b", true, ct));

        await Assert.That(or).IsEqualTo(orExpected);
        await Assert.That(orFail).IsEqualTo(orFailExpected);
        await Assert.That(orFail).IsNotEqualTo("PASS");
        await Assert.That(and).IsEqualTo(andExpected);
        await Assert.That(and).IsNotEqualTo("PASS");
    }

    /// <summary>After <c>.And</c> and <c>.Or</c> on a <see cref="Stream"/>, a shorter form gives the outcome and the
    /// failure text of the full form with its defaults.</summary>
    [Test]
    public async Task Stream_AfterAndOr_ShortFormEqualsFullForm(CancellationToken ct)
    {
        using var orShort = Bytes(Abc);
        using var orFull = Bytes(Abc);
        using var andShort = Bytes(Abc);
        using var andFull = Bytes(Abc);

        var or = await OutcomeOf(async () => await Assert.That(orShort).HasSseRetryDirective(ct).Or.HasSseEventsInOrder(["z"], ct));
        var orExpected = await OutcomeOf(async () => await Assert.That(orFull).HasSseRetryDirective(null, ct).Or.HasSseEventsInOrder(["z"], false, ct));
        var and = await OutcomeOf(async () => await Assert.That(andShort).HasSseEventsInOrder(["a"], ct).And.HasSseRetryDirective(ct));
        var andExpected = await OutcomeOf(async () => await Assert.That(andFull).HasSseEventsInOrder(["a"], false, ct).And.HasSseRetryDirective(null, ct));

        await Assert.That(or).IsEqualTo(orExpected);
        await Assert.That(or).IsNotEqualTo("PASS");
        await Assert.That(and).IsEqualTo(andExpected);
        await Assert.That(and).IsNotEqualTo("PASS");
    }

    /// <summary>The shorter <see cref="HttpResponseMessage"/> forms take an exactly typed response (a generic form
    /// would have the parameters of a <see cref="Stream"/> form in the same class); on a type derived from
    /// <see cref="HttpResponseMessage"/> the full forms, positional or with a named token, give the same assertions.</summary>
    [Test]
    public async Task DerivedResponse_FullForms_GiveTheSameAssertions(CancellationToken ct)
    {
        using var ended = new DerivedResponse("data: 1\n\n");
        using var first = new DerivedResponse(Abc);
        using var ordered = new DerivedResponse(Abc);
        using var retry = new DerivedResponse(RetryThenTick);
        using var retryFirst = new DerivedResponse(RetryThenTick);
        using var retryFirstValue = new DerivedResponse(RetryThenTick);
        using var named = new DerivedResponse(Abc);

        await Assert.That(ended).EndsCleanlyOnCancellation(true, ct);
        await Assert.That(first).HasFirstSseEvent("a", true, ct);
        await Assert.That(ordered).HasSseEventsInOrder(["a", "c"], false, true, ct);
        await Assert.That(retry).HasSseRetryDirective(5000, true, ct);
        await Assert.That(retryFirst).HasSseRetryDirectiveFirst(true, ct);
        await Assert.That(retryFirstValue).HasSseRetryDirectiveFirst(5000, true, ct);
        await Assert.That(named).HasSseEventsInOrder(["b"], cancellationToken: ct);
    }

    /// <summary>A response type derived from <see cref="HttpResponseMessage"/>, with an SSE body.</summary>
    private sealed class DerivedResponse : HttpResponseMessage
    {
        public DerivedResponse(string body)
            : base(HttpStatusCode.OK)
        {
            Content = new StringContent(body);
            Content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
        }
    }
}
