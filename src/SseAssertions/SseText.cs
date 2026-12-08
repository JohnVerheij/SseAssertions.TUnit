using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SseAssertions;

/// <summary>Text helpers shared by both packages: the line-break escape and the detail lines of the failure
/// messages, and the <c>retry:</c> value rule (this file is also compiled into <c>SseAssertions.TUnit</c>).</summary>
internal static class SseText
{
    /// <summary>The number of characters of an event's data that a failure message quotes; longer data is cut there
    /// and ends in <see cref="TruncationSuffix"/>.</summary>
    internal const int DataTruncationLimit = 80;

    /// <summary>The ellipsis that ends a value a failure message cut short.</summary>
    internal const string TruncationSuffix = "…";

    /// <summary>Replaces each carriage return and line feed in <paramref name="value"/> with the two-character
    /// escapes <c>\r</c> and <c>\n</c>, so a value rendered inside a one-line clause or a list row of a failure
    /// message cannot break that line structure. An event's data is multi-line by design and an exception message
    /// often is, so both pass through here wherever a message quotes them.</summary>
    /// <param name="value">The text to render.</param>
    /// <returns><paramref name="value"/> itself when it holds no line break; otherwise the escaped text.</returns>
    internal static string EscapeLineBreaks(string value)
        => value.AsSpan().IndexOfAny('\r', '\n') < 0
            ? value
            : value.Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);

    /// <summary>Parses a <c>retry:</c> field value. The specification takes the value only when it consists of
    /// ASCII digits. Every character is checked first, because
    /// <see cref="int.TryParse(ReadOnlySpan{char}, NumberStyles, IFormatProvider, out int)"/> also accepts trailing
    /// NUL characters. A value too large for an <see cref="int"/> is ignored too.</summary>
    /// <param name="value">The field value, after the optional single space.</param>
    /// <param name="parsed">The milliseconds when the value is valid; otherwise 0.</param>
    /// <returns><see langword="true"/> when the value is a valid reconnection time.</returns>
    internal static bool TryParseRetry(ReadOnlySpan<char> value, out int parsed)
    {
        parsed = 0;

        // An empty value passes the loop, and int.TryParse rejects it.
        foreach (var c in value)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parsed);
    }

    /// <summary>Renders an event's data for one line of a failure message: cut at
    /// <see cref="DataTruncationLimit"/> characters first, then escaped.</summary>
    /// <param name="data">The data.</param>
    /// <returns>The rendered data, without quotes.</returns>
    internal static string RenderData(string data)
        => EscapeLineBreaks(
            data.Length <= DataTruncationLimit ? data : string.Concat(data.AsSpan(0, DataTruncationLimit), TruncationSuffix));

    /// <summary>Appends one detail line per data value, each on a line of its own: <c>    data: "..."</c>.</summary>
    /// <param name="sb">The message being built.</param>
    /// <param name="dataValues">The data values.</param>
    internal static void AppendDataLines(StringBuilder sb, IReadOnlyList<string> dataValues)
    {
        for (var i = 0; i < dataValues.Count; i++)
        {
            sb.Append("\n    data: \"").Append(RenderData(dataValues[i])).Append('"');
        }
    }

    /// <summary>Appends one detail line per id, each on a line of its own: <c>    id: "..."</c>, or
    /// <c>    id: &lt;absent&gt;</c> for a frame without an <c>id:</c>.</summary>
    /// <param name="sb">The message being built.</param>
    /// <param name="idValues">The ids; <see langword="null"/> for a frame without an <c>id:</c>.</param>
    internal static void AppendIdLines(StringBuilder sb, IReadOnlyList<string?> idValues)
    {
        for (var i = 0; i < idValues.Count; i++)
        {
            var value = idValues[i];
            sb.Append("\n    id: ").Append(value is null ? "<absent>" : string.Concat("\"", EscapeLineBreaks(value), "\""));
        }
    }

    /// <summary>Appends one detail line per retry value, each on a line of its own: <c>    retry: 5</c>, or
    /// <c>    retry: &lt;absent&gt;</c> for a frame without a valid <c>retry:</c>.</summary>
    /// <param name="sb">The message being built.</param>
    /// <param name="retryValues">The retry values; <see langword="null"/> for a frame without one.</param>
    internal static void AppendRetryLines(StringBuilder sb, IReadOnlyList<int?> retryValues)
    {
        for (var i = 0; i < retryValues.Count; i++)
        {
            var value = retryValues[i];
            sb.Append("\n    retry: ").Append(value is null ? "<absent>" : value.Value.ToString(CultureInfo.InvariantCulture));
        }
    }
}
