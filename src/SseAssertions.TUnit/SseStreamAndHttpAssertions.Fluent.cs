using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using TUnit.Assertions.Core;

namespace TUnit.Assertions.Extensions;

/// <summary>
/// The extensions that TUnit generates for <see cref="SseAssertions.TUnit.SseStreamAndHttpAssertions"/>, here joined by
/// shorter forms written by hand. Each one leaves out the optional arguments that precede the
/// <see cref="CancellationToken"/> in a generated form and takes the token, required, right after the remaining
/// arguments, so a test can pass it positionally: <c>Assert.That(response).EndsCleanlyOnCancellation(ct)</c>.
/// </summary>
/// <remarks>
/// <para>Each shorter form returns the assertion of the full form, built with the defaults of the arguments it leaves
/// out, so the read and the failure text are those of the full form; only the expression line names the call as
/// written.</para>
/// <para>Their priority is lower than that of the generated forms (<see cref="OverloadResolutionPriorityAttribute"/>),
/// so a call that a generated form accepts binds there, as before these forms existed: <see langword="default"/> in an optional
/// position, a named token and a call without the token are unchanged. The <see cref="HttpResponseMessage"/> forms take
/// <c>IAssertionSource&lt;HttpResponseMessage&gt;</c>, so they apply to an exactly typed response (for a type derived
/// from it, use the full forms): a generic form would have the same parameters as a <see cref="Stream"/> form in this
/// class.</para>
/// </remarks>
public static partial class SseStreamAndHttpAssertions
{
    /// <summary>Asserts the response body tears down cleanly when its read is canceled, with the <c>Content-Type</c>
    /// check on: the generated <c>EndsCleanlyOnCancellation(strictContentType, cancellationToken)</c> with
    /// <c>strictContentType</c> <see langword="true"/>, with the token as the only argument.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="cancellationToken">The token expected to cancel the read mid-stream.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_EndsCleanlyOnCancellation_Bool_CancellationToken_Assertion EndsCleanlyOnCancellation(
        this IAssertionSource<HttpResponseMessage> source,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".EndsCleanlyOnCancellation(").Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_EndsCleanlyOnCancellation_Bool_CancellationToken_Assertion(
            Response(source), strictContentType: true, cancellationToken);
    }

    /// <summary>Asserts the first event of the response body has the given name, with the <c>Content-Type</c> check
    /// on: the generated <c>HasFirstSseEvent(eventName, strictContentType, cancellationToken)</c> with
    /// <c>strictContentType</c> <see langword="true"/>, with the token right after the name.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="eventName">The event-type name expected on the first frame.</param>
    /// <param name="cancellationToken">Flows to the response-body read.</param>
    /// <param name="eventNameExpression">The caller's expression for <paramref name="eventName"/>.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_HasFirstSseEvent_String_Bool_CancellationToken_Assertion HasFirstSseEvent(
        this IAssertionSource<HttpResponseMessage> source,
        string eventName,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(eventName))] string? eventNameExpression = null,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasFirstSseEvent(").Append(eventNameExpression).Append(", ")
            .Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_HasFirstSseEvent_String_Bool_CancellationToken_Assertion(
            Response(source), eventName, strictContentType: true, cancellationToken);
    }

    /// <summary>Asserts the stream contains the named SSE events in order, other events allowed between them: the
    /// generated <c>HasSseEventsInOrder(eventNames, strictOrdering, cancellationToken)</c> with <c>strictOrdering</c>
    /// off, with the token right after the names.</summary>
    /// <typeparam name="TActual">The stream type, for example an <see cref="SseAssertions.SseStream"/>.</typeparam>
    /// <param name="source">The assertion source.</param>
    /// <param name="eventNames">The event-type names expected in order. An empty list trivially passes.</param>
    /// <param name="cancellationToken">Flows to the stream read.</param>
    /// <param name="eventNamesExpression">The caller's expression for <paramref name="eventNames"/>.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static Stream_HasSseEventsInOrder_IReadOnlyListString_Bool_CancellationToken_Assertion HasSseEventsInOrder<TActual>(
        this IAssertionSource<TActual> source,
        IReadOnlyList<string> eventNames,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(eventNames))] string? eventNamesExpression = null,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
        where TActual : Stream
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseEventsInOrder(").Append(eventNamesExpression).Append(", ")
            .Append(cancellationTokenExpression).Append(')');
        return new Stream_HasSseEventsInOrder_IReadOnlyListString_Bool_CancellationToken_Assertion(
            source.Context.Map<Stream>(static x => x), eventNames, strictOrdering: false, cancellationToken);
    }

    /// <summary>Asserts the response body contains the named SSE events in order, other events allowed between them,
    /// with the <c>Content-Type</c> check on: the generated
    /// <c>HasSseEventsInOrder(eventNames, strictOrdering, strictContentType, cancellationToken)</c> with
    /// <c>strictOrdering</c> off and <c>strictContentType</c> on, with the token right after the names.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="eventNames">The event-type names expected in order. An empty list trivially passes.</param>
    /// <param name="cancellationToken">Flows to the response-body read.</param>
    /// <param name="eventNamesExpression">The caller's expression for <paramref name="eventNames"/>.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_HasSseEventsInOrder_IReadOnlyListString_Bool_Bool_CancellationToken_Assertion HasSseEventsInOrder(
        this IAssertionSource<HttpResponseMessage> source,
        IReadOnlyList<string> eventNames,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(eventNames))] string? eventNamesExpression = null,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseEventsInOrder(").Append(eventNamesExpression).Append(", ")
            .Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_HasSseEventsInOrder_IReadOnlyListString_Bool_Bool_CancellationToken_Assertion(
            Response(source), eventNames, strictOrdering: false, strictContentType: true, cancellationToken);
    }

    /// <summary>Asserts the response body contains the named SSE events in order, with the <c>Content-Type</c> check
    /// on: the generated <c>HasSseEventsInOrder(eventNames, strictOrdering, strictContentType, cancellationToken)</c>
    /// with <c>strictContentType</c> on, with the token right after <paramref name="strictOrdering"/>.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="eventNames">The event-type names expected in order. An empty list trivially passes.</param>
    /// <param name="strictOrdering">Pass <see langword="true"/> to require the named events to appear contiguously
    /// with no other events between them.</param>
    /// <param name="cancellationToken">Flows to the response-body read.</param>
    /// <param name="eventNamesExpression">The caller's expression for <paramref name="eventNames"/>.</param>
    /// <param name="strictOrderingExpression">The caller's expression for <paramref name="strictOrdering"/>.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_HasSseEventsInOrder_IReadOnlyListString_Bool_Bool_CancellationToken_Assertion HasSseEventsInOrder(
        this IAssertionSource<HttpResponseMessage> source,
        IReadOnlyList<string> eventNames,
        bool strictOrdering,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(eventNames))] string? eventNamesExpression = null,
        [CallerArgumentExpression(nameof(strictOrdering))] string? strictOrderingExpression = null,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseEventsInOrder(").Append(eventNamesExpression).Append(", ")
            .Append(strictOrderingExpression).Append(", ").Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_HasSseEventsInOrder_IReadOnlyListString_Bool_Bool_CancellationToken_Assertion(
            Response(source), eventNames, strictOrdering, strictContentType: true, cancellationToken);
    }

    /// <summary>Asserts the stream contains a <c>retry:</c> directive with any value: the generated
    /// <c>HasSseRetryDirective(millis, cancellationToken)</c> with <c>millis</c> <see langword="null"/>, with the token
    /// as the only argument.</summary>
    /// <typeparam name="TActual">The stream type, for example an <see cref="SseAssertions.SseStream"/>.</typeparam>
    /// <param name="source">The assertion source.</param>
    /// <param name="cancellationToken">Flows to the stream read. When it ends the read, a line it cut off is left
    /// out.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static Stream_HasSseRetryDirective_NullableInt_CancellationToken_Assertion HasSseRetryDirective<TActual>(
        this IAssertionSource<TActual> source,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
        where TActual : Stream
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseRetryDirective(").Append(cancellationTokenExpression).Append(')');
        return new Stream_HasSseRetryDirective_NullableInt_CancellationToken_Assertion(
            source.Context.Map<Stream>(static x => x), millis: null, cancellationToken);
    }

    /// <summary>Asserts the response body contains a <c>retry:</c> directive with any value, with the
    /// <c>Content-Type</c> check on: the generated <c>HasSseRetryDirective(millis, strictContentType, cancellationToken)</c>
    /// with <c>millis</c> <see langword="null"/> and <c>strictContentType</c> on, with the token as the only
    /// argument.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="cancellationToken">Flows to the response-body read. When it ends the read, a line it cut off is
    /// left out.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_HasSseRetryDirective_NullableInt_Bool_CancellationToken_Assertion HasSseRetryDirective(
        this IAssertionSource<HttpResponseMessage> source,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseRetryDirective(").Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_HasSseRetryDirective_NullableInt_Bool_CancellationToken_Assertion(
            Response(source), millis: null, strictContentType: true, cancellationToken);
    }

    /// <summary>Asserts the response body contains a <c>retry:</c> directive, with the <c>Content-Type</c> check on:
    /// the generated <c>HasSseRetryDirective(millis, strictContentType, cancellationToken)</c> with
    /// <c>strictContentType</c> on, with the token right after <paramref name="millis"/>.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="millis">The required <c>retry:</c> value in milliseconds, or <see langword="null"/> to accept any
    /// value.</param>
    /// <param name="cancellationToken">Flows to the response-body read. When it ends the read, a line it cut off is
    /// left out.</param>
    /// <param name="millisExpression">The caller's expression for <paramref name="millis"/>.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_HasSseRetryDirective_NullableInt_Bool_CancellationToken_Assertion HasSseRetryDirective(
        this IAssertionSource<HttpResponseMessage> source,
        int? millis,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(millis))] string? millisExpression = null,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseRetryDirective(").Append(millisExpression).Append(", ")
            .Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_HasSseRetryDirective_NullableInt_Bool_CancellationToken_Assertion(
            Response(source), millis, strictContentType: true, cancellationToken);
    }

    /// <summary>Asserts the response body sends a <c>retry:</c> directive before any data-bearing event, with the
    /// <c>Content-Type</c> check on: the generated <c>HasSseRetryDirectiveFirst(strictContentType, cancellationToken)</c>
    /// with <c>strictContentType</c> on, with the token as the only argument.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="cancellationToken">Flows to the response-body read. When it ends the read, a line it cut off is
    /// left out.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_HasSseRetryDirectiveFirst_Bool_CancellationToken_Assertion HasSseRetryDirectiveFirst(
        this IAssertionSource<HttpResponseMessage> source,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseRetryDirectiveFirst(").Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_HasSseRetryDirectiveFirst_Bool_CancellationToken_Assertion(
            Response(source), strictContentType: true, cancellationToken);
    }

    /// <summary>Asserts the response body sends a <c>retry:</c> directive of <paramref name="millis"/> before any
    /// data-bearing event, with the <c>Content-Type</c> check on: the generated
    /// <c>HasSseRetryDirectiveFirst(millis, strictContentType, cancellationToken)</c> with <c>strictContentType</c> on,
    /// with the token right after <paramref name="millis"/>.</summary>
    /// <param name="source">The assertion source.</param>
    /// <param name="millis">The required <c>retry:</c> value, in milliseconds, of the leading directive.</param>
    /// <param name="cancellationToken">Flows to the response-body read. When it ends the read, a line it cut off is
    /// left out.</param>
    /// <param name="millisExpression">The caller's expression for <paramref name="millis"/>.</param>
    /// <param name="cancellationTokenExpression">The caller's expression for <paramref name="cancellationToken"/>.</param>
    /// <returns>The assertion of the full form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public static HttpResponseMessage_HasSseRetryDirectiveFirst_Int_Bool_CancellationToken_Assertion HasSseRetryDirectiveFirst(
        this IAssertionSource<HttpResponseMessage> source,
        int millis,
        CancellationToken cancellationToken,
        [CallerArgumentExpression(nameof(millis))] string? millisExpression = null,
        [CallerArgumentExpression(nameof(cancellationToken))] string? cancellationTokenExpression = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Context.ExpressionBuilder.Append(".HasSseRetryDirectiveFirst(").Append(millisExpression).Append(", ")
            .Append(cancellationTokenExpression).Append(')');
        return new HttpResponseMessage_HasSseRetryDirectiveFirst_Int_Bool_CancellationToken_Assertion(
            Response(source), millis, strictContentType: true, cancellationToken);
    }

    /// <summary>The context of <paramref name="source"/> mapped to <see cref="HttpResponseMessage"/>, as TUnit's generated
    /// full forms map it, so a shorter form after <c>.And</c> or <c>.Or</c> behaves as the full form does.</summary>
    /// <param name="source">The assertion source.</param>
    /// <returns>The mapped context.</returns>
    private static AssertionContext<HttpResponseMessage> Response(IAssertionSource<HttpResponseMessage> source)
        => source.Context.Map<HttpResponseMessage>(static (HttpResponseMessage? response) => response);
}
