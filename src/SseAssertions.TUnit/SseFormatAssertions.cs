using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SseAssertions;
using TUnit.Assertions.Attributes;
using TUnit.Assertions.Core;

namespace SseAssertions.TUnit;

/// <summary>
/// TUnit-native fluent entry points for asserting on Server-Sent Events streams represented as
/// text: the <c>IsServerSentEventsStream()</c> discriminator, the first-event check, and the
/// retry-directive checks. The <c>HasSseEvent</c> chain and the stream and response receivers live in
/// <see cref="SseStreamAndHttpAssertions"/> and the chain classes.
/// </summary>
/// <remarks>
/// Source methods carry the <c>[GenerateAssertion]</c> attribute; TUnit's source generator emits
/// the fluent <c>Assert.That(...).&lt;Method&gt;()</c> entry point at consumer build time. The
/// generated chain is AOT-clean (no runtime reflection in the assertion path).
/// </remarks>
public static class SseFormatAssertions
{
    /// <summary>
    /// Asserts that the supplied text has the shape of a Server-Sent Events stream: a line that starts
    /// with an SSE field marker (<c>event:</c>, <c>data:</c>, <c>id:</c>, or <c>retry:</c>) and a blank
    /// line, the frame separator, with lines ending in LF, CRLF or CR (see
    /// <see cref="SseFormat.LooksLikeServerSentEvents(string)"/>). The check is intentionally lightweight; use
    /// <c>HasSseEvent</c> for per-frame assertions.
    /// </summary>
    /// <param name="body">The text to inspect, as the receiver of the fluent assertion.</param>
    /// <returns>A passing assertion when the text looks like an SSE stream; otherwise a failing
    /// assertion identifying the shape mismatch.</returns>
    [GenerateAssertion(ExpectationMessage = "to have the shape of a Server-Sent Events stream")]
    public static AssertionResult IsServerSentEventsStream(this string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SseFormat.LooksLikeServerSentEvents(body)
            ? AssertionResult.Passed
            : AssertionResult.Failed(
                "no line started with an SSE field marker (event:, data:, id:, retry:), or no line was blank");
    }

    /// <summary>Asserts the first SSE frame parsed from <paramref name="body"/> has
    /// <c>event:</c> equal to <paramref name="eventName"/>. Unlabeled frames match
    /// <c>HasFirstSseEvent("message")</c> per the WHATWG default-event-name rule.</summary>
    /// <param name="body">The SSE wire-format body to inspect.</param>
    /// <param name="eventName">The event-type name expected on the first frame.</param>
    /// <returns>A passing assertion when the first parsed frame matches; otherwise a failing
    /// assertion naming the observed first event or reporting "no events".</returns>
    /// <exception cref="ArgumentNullException"><paramref name="body"/> or
    /// <paramref name="eventName"/> is <see langword="null"/>.</exception>
    [GenerateAssertion(ExpectationMessage = "to have the first event named '{eventName}'")]
    public static AssertionResult HasFirstSseEvent(this string body, string eventName)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(eventName);

        var events = SseFrameParser.Parse(body);
        return EvaluateFirstEvent(events, eventName);
    }

    internal static AssertionResult EvaluateFirstEvent(IReadOnlyList<SseEvent> events, string expectedEventName)
    {
        if (events.Count is 0)
        {
            return AssertionResult.Failed("the stream contained no events");
        }

        var actualFirst = events[0].EventName;
        return string.Equals(actualFirst, expectedEventName, StringComparison.Ordinal)
            ? AssertionResult.Passed
            : AssertionResult.Failed(string.Concat("the first event was \"", actualFirst, "\""));
    }

    /// <summary>Asserts the SSE stream parsed from <paramref name="body"/> contains a
    /// <c>retry:</c> directive. When <paramref name="millis"/> is supplied, requires at least one
    /// <c>retry:</c> field whose value equals it, in any frame (also one without <c>data:</c>, which is no
    /// event); when <see langword="null"/>, any valid <c>retry:</c> value passes.</summary>
    /// <param name="body">The SSE wire-format body to inspect.</param>
    /// <param name="millis">The required <c>retry:</c> value in milliseconds, or
    /// <see langword="null"/> to accept any value.</param>
    /// <returns>A passing assertion when a matching <c>retry:</c> directive is found; otherwise a
    /// failing assertion describing what was observed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="body"/> is <see langword="null"/>.</exception>
    [GenerateAssertion(ExpectationMessage = "to contain a retry directive")]
    public static AssertionResult HasSseRetryDirective(this string body, int? millis = null)
    {
        ArgumentNullException.ThrowIfNull(body);

        return EvaluateRetryDirective(body, millis);
    }

    /// <summary>Evaluates the <c>retry:</c> directives of a body. The wire-level fields are read, not the dispatched
    /// events: a frame without a <c>data:</c> line is never dispatched, yet a browser applies its <c>retry:</c>
    /// field, and a server commonly sends the directive in such a frame at the start of the stream.</summary>
    /// <param name="body">The SSE body.</param>
    /// <param name="expectedMillis">The required value, or <see langword="null"/> when any value passes.</param>
    /// <returns>The assertion result.</returns>
    internal static AssertionResult EvaluateRetryDirective(string body, int? expectedMillis)
    {
        var observedValues = new List<int>();
        foreach (var line in SplitFieldLines(body))
        {
            if (!IsField(line, "retry") || ParseRetryValue(line) is not { } retry)
            {
                continue;
            }

            observedValues.Add(retry);
            if (expectedMillis is null || retry == expectedMillis.Value)
            {
                return AssertionResult.Passed;
            }
        }

        return AssertionResult.Failed(DescribeRetryDirectiveMiss(expectedMillis, observedValues));
    }

    /// <summary>Describes a missing <c>retry:</c> directive: none at all, or none with the expected value.</summary>
    /// <param name="expectedMillis">The expected value, or <see langword="null"/> when any value would do.</param>
    /// <param name="observedValues">The retry values the frames carried.</param>
    /// <returns>The failure message.</returns>
    private static string DescribeRetryDirectiveMiss(int? expectedMillis, List<int> observedValues)
    {
        if (observedValues.Count is 0)
        {
            return "no retry directive was found";
        }

        var sb = new StringBuilder("observed retry value(s): ");
        for (var i = 0; i < observedValues.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append(observedValues[i].ToString(CultureInfo.InvariantCulture));
        }

        return sb.Append(", none equal to ").Append(expectedMillis.GetValueOrDefault().ToString(CultureInfo.InvariantCulture)).ToString();
    }

    /// <summary>Asserts the SSE stream parsed from <paramref name="body"/> sends a <c>retry:</c>
    /// directive before any data-bearing event. A <c>retry:</c> directive is a reconnection-time
    /// hint, not a named event, so this is distinct from <c>HasFirstSseEvent</c>: the contract is
    /// "the server set the reconnection time before streaming any payload". An empty <c>data:</c>
    /// line carries no payload and does not count as data: the standard ASP.NET Core SSE serializer
    /// emits a reconnection control frame as <c>event: retry</c> + an empty <c>data:</c> line +
    /// <c>retry:</c>, and that empty line must not be read as data preceding the directive.</summary>
    /// <param name="body">The SSE wire-format body to inspect.</param>
    /// <returns>A passing assertion when a <c>retry:</c> directive precedes the first data event;
    /// otherwise a failing assertion (no retry directive at all, or a data event came first).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="body"/> is <see langword="null"/>.</exception>
    [GenerateAssertion(ExpectationMessage = "to send a retry directive before any data")]
    public static AssertionResult HasSseRetryDirectiveFirst(this string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return EvaluateRetryDirectiveFirst(body);
    }

    /// <summary>Asserts the SSE stream parsed from <paramref name="body"/> sends a <c>retry:</c>
    /// directive before any data-bearing event <em>and</em> that the leading directive's value equals
    /// <paramref name="millis"/>. The value-pinning companion to <see cref="HasSseRetryDirectiveFirst(string)"/>:
    /// asserts both position and value in a single pass, where an empty <c>data:</c> control-frame line
    /// does not count as data (see <see cref="HasSseRetryDirectiveFirst(string)"/>).</summary>
    /// <param name="body">The SSE wire-format body to inspect.</param>
    /// <param name="millis">The required <c>retry:</c> value, in milliseconds, of the leading directive.</param>
    /// <returns>A passing assertion when a <c>retry: millis</c> directive precedes the first data event;
    /// otherwise a failing assertion (no retry directive, a data event came first, or the leading
    /// directive carried a different value).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="body"/> is <see langword="null"/>.</exception>
    [GenerateAssertion(ExpectationMessage = "to send a retry directive of {millis} ms before any data")]
    public static AssertionResult HasSseRetryDirectiveFirst(this string body, int millis)
    {
        ArgumentNullException.ThrowIfNull(body);
        return EvaluateRetryDirectiveFirst(body, millis);
    }

    /// <summary>Splits a body into its field lines: a single leading UTF-8 BOM is stripped the same way
    /// <see cref="SseFrameParser.Parse"/> does (so it cannot mask a first <c>retry:</c> field), and the three line
    /// terminators split identically.</summary>
    /// <param name="body">The SSE body.</param>
    /// <returns>The lines, without terminators.</returns>
    private static string[] SplitFieldLines(string body)
    {
        if (body.Length > 0 && body[0] is '\uFEFF')
        {
            body = body[1..];
        }

        return body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
    }

    /// <summary>Finds the first <c>retry:</c> field line and the first line carrying a non-empty <c>data:</c>
    /// value.</summary>
    /// <param name="lines">The field lines.</param>
    /// <returns>Their indexes, each -1 when absent.</returns>
    private static (int FirstRetry, int FirstData) FindFirstRetryAndData(string[] lines)
    {
        var firstRetry = -1;
        var firstData = -1;
        for (var i = 0; i < lines.Length && (firstRetry < 0 || firstData < 0); i++)
        {
            if (firstRetry < 0 && IsField(lines[i], "retry"))
            {
                firstRetry = i;
            }

            if (firstData < 0 && IsNonEmptyDataField(lines[i]))
            {
                firstData = i;
            }
        }

        return (firstRetry, firstData);
    }

    /// <summary>Evaluates whether the first frame of an open <see cref="SseStream"/> carries a <c>retry:</c> directive
    /// before any non-empty <c>data:</c> field, optionally with an exact millisecond value for the leading directive.
    /// Uses the stream's first frame only; it does not read past <see cref="SseStream.FirstFrame"/>.</summary>
    /// <param name="stream">The open stream.</param>
    /// <param name="expectedMillis">The required value, or <see langword="null"/> when any value passes.</param>
    /// <returns>The assertion result.</returns>
    internal static AssertionResult EvaluateRetryDirectiveFirst(SseStream stream, int? expectedMillis = null)
    {
        if (stream.FirstFrame.RetryMillis is null)
        {
            return AssertionResult.Failed("no retry directive was found");
        }

        if (stream.FirstFrameLeadingRetryMillis is not int leading)
        {
            return AssertionResult.Failed("a data field appeared before the first retry directive");
        }

        if (expectedMillis is int expected && leading != expected)
        {
            return AssertionResult.Failed(string.Concat(
                "the leading retry directive was \"retry: ",
                leading.ToString(CultureInfo.InvariantCulture),
                "\""));
        }

        return AssertionResult.Passed;
    }

    internal static AssertionResult EvaluateRetryDirectiveFirst(string body, int? expectedMillis = null)
    {
        // Wire-level check: the first `retry:` field line must precede the first data-bearing line.
        // A `data:` line with an empty value carries no payload and does not count as "data first":
        // the standard ASP.NET Core SSE serializer writes a reconnection control frame as
        // `event: retry` + an empty `data:` line + `retry: <ms>` (the BCL fixes field order to
        // event/data/id/retry), so the empty `data:` precedes `retry:` on the wire even though the
        // directive is the first dispatched event. Only a non-empty `data:` value before the first
        // `retry:` fails. The order is read from the raw field lines rather than the parsed event
        // list because a retry-only frame carries no data and is dropped by the WHATWG parser. Line
        // endings normalize to LF first so \r\n / \r / \n split identically.
        var lines = SplitFieldLines(body);
        var (firstRetry, firstData) = FindFirstRetryAndData(lines);
        if (firstRetry < 0)
        {
            return AssertionResult.Failed("no retry directive was found");
        }

        if (firstData >= 0 && firstData < firstRetry)
        {
            return AssertionResult.Failed("a data field appeared before the first retry directive");
        }

        if (expectedMillis is int expected
            && CheckLeadingRetryValue(lines[firstRetry], expected) is { } mismatch)
        {
            return mismatch;
        }

        return AssertionResult.Passed;
    }

    /// <summary>Verifies the leading <c>retry:</c> directive's value equals <paramref name="expected"/>,
    /// returning a failing <see cref="AssertionResult"/> when it does not (or is unparseable), or
    /// <see langword="null"/> when it matches.</summary>
    /// <param name="retryLine">The leading <c>retry:</c> field line.</param>
    /// <param name="expected">The required <c>retry:</c> value in milliseconds.</param>
    /// <returns>A failing assertion on mismatch; otherwise <see langword="null"/>.</returns>
    private static AssertionResult? CheckLeadingRetryValue(string retryLine, int expected)
    {
        var actual = ParseRetryValue(retryLine);
        if (actual == expected)
        {
            return null;
        }

        return AssertionResult.Failed(string.Concat(
            "the leading retry directive was ",
            actual is null
                ? "unparseable"
                : string.Concat("\"retry: ", actual.Value.ToString(CultureInfo.InvariantCulture), "\"")));
    }

    /// <summary>Parses the integer millisecond value from a <c>retry:</c> field line, by the rule of the parser.
    /// Returns <see langword="null"/> when the value is absent or not all ASCII digits (per the SSE spec such a
    /// <c>retry:</c> value is ignored). <paramref name="line"/> is assumed to be a
    /// <c>retry</c> field line as confirmed by <see cref="IsField"/>.</summary>
    /// <param name="line">The <c>retry:</c> field line.</param>
    /// <returns>The parsed millisecond value, or <see langword="null"/> when not a valid integer.</returns>
    private static int? ParseRetryValue(ReadOnlySpan<char> line)
    {
        var colon = line.IndexOf(':');
        if (colon < 0)
        {
            return null;
        }

        var value = line[(colon + 1)..];
        if (value.Length > 0 && value[0] is ' ')
        {
            value = value[1..];
        }

        return SseText.TryParseRetry(value, out var ms) ? ms : null;
    }

    /// <summary>Reports whether <paramref name="line"/> is a <c>data:</c> field line carrying a
    /// non-empty value. A bare <c>data</c> line (no colon) or a <c>data:</c> line whose value is
    /// empty after stripping the single optional leading space carries no payload and returns
    /// <see langword="false"/>: the standard SSE serializer emits such an empty <c>data:</c> line
    /// alongside a <c>retry:</c> control frame, and it must not count as data preceding the retry
    /// directive.</summary>
    private static bool IsNonEmptyDataField(ReadOnlySpan<char> line)
    {
        if (line.Length is 0 || line[0] is ':')
        {
            return false;
        }

        var colon = line.IndexOf(':');
        if (colon < 0)
        {
            // Bare "data" is a data field with an empty value per spec.
            return false;
        }

        if (line[..colon] is not "data")
        {
            return false;
        }

        var value = line[(colon + 1)..];
        if (value.Length > 0 && value[0] is ' ')
        {
            value = value[1..];
        }

        return value.Length > 0;
    }

    /// <summary>Reports whether <paramref name="line"/> is an SSE field line for
    /// <paramref name="fieldName"/> (its field name, the text before the first colon, equals
    /// <paramref name="fieldName"/>). Comment lines (leading <c>:</c>) and blank lines are not
    /// fields.</summary>
    private static bool IsField(ReadOnlySpan<char> line, ReadOnlySpan<char> fieldName)
    {
        if (line.Length is 0 || line[0] is ':')
        {
            return false;
        }

        var colon = line.IndexOf(':');
        var name = colon < 0 ? line : line[..colon];
        return name.SequenceEqual(fieldName);
    }
}
