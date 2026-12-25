# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

> *History note:* All version sections were reformatted on 2026-07-05 for one-time
> [CONVENTIONS &sect;CHANGELOG](CONVENTIONS.md) conformance: forbidden sub-headers folded into
> the six Keep a Changelog headers, non-user-facing content removed (internal refactors, test
> counts, coverage numbers, CI and build hygiene, governance churn, roadmap notes), bullets
> kept in past-tense active voice with code-formatted API leads. The nuget.org Release Notes
> tab and the GitHub Release for each shipped version are unchanged. A CI `family-lint` gate
> keeps future sections conforming; each is frozen per Rule 7 once shipped.

## [Unreleased]

## [0.11.1] - 2026-12-25: failures keep the exception that caused them

### Changed

- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.92.1 to 1.95.10.

### Fixed

- **`HasSseEvent`** lost the exception that the parser of `WithDataParsedAs` threw, and **`EndsCleanlyOnCancellation`** the one that ended the read. It is now the inner exception of the failure, so the test output shows its stack trace.
- **`HasSseContentType`**, **`IsServerSentEventsStream`**, **`HasFirstSseEvent`**, **`HasSseRetryDirective`**, **`HasSseRetryDirectiveFirst`**, **`EndsCleanlyOnCancellation`**, and **`HasSseEventsInOrder`** on a stream or a response, lost the exception of a source that threw, such as a request that failed. It is now the inner exception too.

## [0.11.0] - 2026-12-14: the first-frame assertions on an SseStream start from FirstFrame

### Changed

- **BREAKING:** **`HasFirstSseEvent` and `HasSseRetryDirectiveFirst` on an `SseStream`** now assert on `SseStream.FirstFrame` only. They no longer read from the stream's current position, so they do not wait on an idle stream for the cancellation token and they do not treat the second frame as the first. Overloads on `string`, `Stream`, and `HttpResponseMessage` are unchanged. A test that opened a stream and used `HasFirstSseEvent` to judge the event right after the server's retry control frame keeps that check by casting the stream, so the `Stream` overload reads from the current position: `Assert.That((Stream)sse).HasFirstSseEvent("target", ct)` (like before, it waits on an idle stream until the token cancels). `HasSseEvent` finds the event at any later position, so it does not check that nothing came first. `HasSseRetryDirectiveFirst` on an `SseStream` passes only when the first frame has a `retry:` directive before any non-empty `data:` field, and with several directives it compares the leading one.
- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.90.6 to 1.92.1.

## [0.10.0] - 2026-12-08: the token without its name, WithAnyId, a producer-test recipe

### BREAKING

- **A method group whose delegate type the compiler has to infer** no longer compiles where the group now holds a shorter form too (see Added): `var f = Assert.That(response).EndsCleanlyOnCancellation;`, and the same for `HasFirstSseEvent`, `HasSseEventsInOrder` and `HasSseRetryDirective` on an `HttpResponseMessage`; `var f = Assert.That(stream).HasSseEventsInOrder;` and `HasSseRetryDirective` on a `Stream`; and `var f = SseStreamAndHttpAssertions.HasSseRetryDirective<MemoryStream>;` and `HasSseEventsInOrder<MemoryStream>` in `TUnit.Assertions.Extensions` (CS8917), also assigned to `object` or `Delegate` (CS8917) or cast to `Delegate` (CS0030). Migration: give the delegate type, such as a `Func<...>` with the full form's parameters. A method group with a given delegate type, and one of the source class `SseAssertions.TUnit.SseStreamAndHttpAssertions`, are unaffected.
- **In a project that sets `LangVersion` below 13**, where the compiler ignores the overload resolution priority of the shorter forms (see Added), a call that names the token (`cancellationToken: ct`) or passes `default` for an optional argument is ambiguous (CS0121), and a call whose trailing arguments are all `default` (after any leading arguments) can bind a shorter form, which turns the `Content-Type` check on, as `HasSseRetryDirective(5, default, default, default)` does. A .NET 10 or .NET 11 project uses C# 14 or later unless it lowers the version. Migration: use C# 13 or later, or pass every argument.

### Added

- **`EndsCleanlyOnCancellation(cancellationToken)`**, **`HasFirstSseEvent(eventName, cancellationToken)`**, **`HasSseEventsInOrder(eventNames, cancellationToken)`**, **`HasSseEventsInOrder(eventNames, strictOrdering, cancellationToken)`**, **`HasSseRetryDirective(cancellationToken)`**, **`HasSseRetryDirective(millis, cancellationToken)`**, **`HasSseRetryDirectiveFirst(cancellationToken)`** and **`HasSseRetryDirectiveFirst(millis, cancellationToken)`** on an `HttpResponseMessage`, and **`HasSseEventsInOrder(eventNames, cancellationToken)`** and **`HasSseRetryDirective(cancellationToken)`** on a `Stream` (an `SseStream` included), take the token right after the required arguments, so a test passes it positionally: `Assert.That(response).EndsCleanlyOnCancellation(ct)` instead of `EndsCleanlyOnCancellation(cancellationToken: ct)`. Each one is the full form with the arguments it leaves out at their defaults (`strictContentType` on, `strictOrdering` off, any `retry:` value): it returns the full form's assertion class and gives the same failure text. They are extension methods in `TUnit.Assertions.Extensions.SseStreamAndHttpAssertions` with a lower overload resolution priority than the full forms, so every call that compiled against 0.9.0 binds as before (see BREAKING for method groups). The `HttpResponseMessage` forms apply to an exactly typed `HttpResponseMessage` (they take `IAssertionSource<HttpResponseMessage>`, because a generic form would have the parameters of a `Stream` form in the same class); for a type derived from it, use the full forms. The priority needs C# 13 or later at the call site (see BREAKING for a project that sets a lower `LangVersion`).
- **`WithAnyId()`** on the `HasSseEvent` chains (`string`, `Stream`, `HttpResponseMessage`) counts the events that carry an `id:`, whatever its value, in place of `WithId(id => id is not null)`. The expectation says `with an id`, and a failure says `but observed 2 event(s) of type "tick", none with an id`. An `id:` with an empty value counts, as it does for `HasSseEventIds()`. It replaces an earlier `WithId`, and a later `WithId` replaces it.

### Changed

- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.85.0 to 1.90.6, the TUnit version the package is built and tested against.
- **README:** cookbook pattern 8 tests a producer without HTTP: the `IAsyncEnumerable<SseItem<T>>` that an endpoint passes to `TypedResults.ServerSentEvents` is written with the runtime's `SseFormatter` into a buffer, with the data serialized as the endpoint does (JSON with the web defaults, camelCase), and the text is asserted with the `string` receiver. Pattern 2 says to give the JSON context the endpoint's options, the failure diagnostics show the text for several rejecting narrowers, the entry-point tables list the shorter forms and `WithAnyId()`, and the samples pass the token positionally.

### Fixed

- **`HasSseEvent`** with more than one narrower, on every receiver: when no event matched and different narrowers rejected the events of the type, the failure named only the first of those narrowers and counted only the events it rejected, so it was false. For two events of type `tick`, one without an id and one without the required `retry:` value, `WithId(id => id is not null).WithRetryMillis(r => r == 5)` said `observed 1 event(s) of type "tick", none whose id satisfied the predicate:` with `id: <absent>`. The failure now counts every event of the type and names each narrower with the number of events it rejected and its usual detail lines: `observed 2 event(s) of type "tick", none that passed every narrower:`, then `1 whose id did not satisfy the predicate:` with `id: <absent>` and `1 whose RetryMillis did not satisfy the predicate:` with `retry: <absent>`. An event counts for the first narrower it failed (data, then id, then retry). When one narrower rejected every event, the text is unchanged, and so are the `SseFailureMessage` factories.

## [0.9.0] - 2026-11-15: content-type assertion, .NET 11, one-line failure texts

### Added

- **`HasSseContentType(bool strict = false)`** on an open `SseStream`, so a stream test keeps one subject (`Assert.That(sse).HasSseContentType()`) instead of switching to `sse.Response`. It is the header-only check of the `HttpResponseMessage` form, with the same failure text, and it does not read the stream. `SseStream.OpenAsync` already throws when the response is not `text/event-stream`, so on a stream only `strict: true` (no `Content-Type` parameters) can fail.
- **Targets .NET 10 and .NET 11.** Both packages target `net10.0` and `net11.0`; the TUnit and runtime dependencies are the same for both.
- **Two README recipes.** Cookbook pattern 6 tests an endpoint with two subscribers (one `SseStream` per subscriber, trigger once, assert each stream on its own), and pattern 7 tests an ASP.NET Core `TypedResults.ServerSentEvents` endpoint end to end through `WebApplicationFactory`.

### Changed

- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.77.0 to 1.85.0: 1.83.0 is the first TUnit with a `net11.0` asset, and 1.85.0 keeps TUnit's OpenTelemetry and ASP.NET Core packages on OpenTelemetry 1.20.x for `net10.0`, so a project with one version for all its TUnit packages gets no .NET 11 packages there.
- **Every failure text states the expectation once.** The `Expected ...` line comes from the assertion (`ExpectationMessage` on the flat assertions, `GetExpectation()` on the chains) and the `but ...` line says only what was found. Before, most `but` lines repeated the expectation, so a failure read `Expected to satisfy HasFirstSseEvent(other, True, System.Threading.CancellationToken)` followed by `but the first event to be "other"` and `but the first event was "tick"`. The flat assertions now read, for example, `Expected to have the first event named 'other'` and `but the first event was "tick"`. The texts of `IsServerSentEventsStream`, `HasSseContentType`, `HasFirstSseEvent`, `HasSseEventsInOrder`, `HasSseRetryDirective`, `HasSseRetryDirectiveFirst` and `EndsCleanlyOnCancellation` all changed, on every receiver. A test that pinned an old text needs its pin updated.
- **The `HasSseEvent` chains name their narrowers in the expectation line.** `WithData`, `WithDataParsedAs<T>`, `WithId` (both forms), `WithRetryMillis` and `Until` now appear there (`Expected to find at least 1 event(s) of type "tick" whose Data satisfies the predicate`), and the `but` line counts the events that passed the narrowers or, for an unmet narrower, the events of that type (`but observed 3 event(s) of type "tick", none whose Data satisfied the predicate:`). When the token cuts an `Until` window and the count itself was met, the failure now reads `but the read was canceled after 4 event(s), before an event of type "done" arrived to end the observation window`. The `HasSseEventsInOrder` and `HasSseEventIds` chain failures no longer repeat their expectation either.
- **`SseFailureMessage` factories return only the text after `but`.** `ParseFailure`, `EventNotFound`, `EventCountMismatch`, `DataPredicateNotMatched`, `IdNotMatched`, `IdPredicateNotMatched`, `UntilEventNotReached`, `EventIdsNotAsExpected`, `DataDeserializationFailed`, `RetryMillisPredicateNotMatched`, `UnexpectedContentType` and `UncleanCancellation` no longer render the expectation; a consumer assertion states it in its own `ExpectationMessage` (the cookbook sample shows it). `EventCountMismatch` still takes `expected` and `comparison`, `EventIdsNotAsExpected` still takes `expectation`, and `DataDeserializationFailed` still takes `eventName`, but none of the four is rendered. `UnexpectedContentType` now reads `the response Content-Type was "application/json" (expected "text/event-stream")`, or `the response had no Content-Type header (expected "text/event-stream")`.
- **`HasSseRetryDirective(millis)`** says `no retry directive was found` when the body has no valid `retry:` field, and `observed retry value(s): 3, 4, none equal to 5` when it has other values.

### Fixed

- **`HasSseRetryDirective`** now counts a `retry:` field in a frame without `data:`, on `string`, `Stream` and `HttpResponseMessage`. A server commonly opens the stream with a bare `retry: 3000` frame; the assertion read only the dispatched events, which never carry such a frame, so it failed although the directive was sent. It now reads the `retry:` fields themselves, like `HasSseRetryDirectiveFirst`. A `retry:` whose value is not a non-negative integer is still ignored by `HasSseRetryDirective`.
- **`HasSseRetryDirectiveFirst(millis)`** read a `retry:` value followed by a NUL character (U+0000) as the number before it. A value with any character other than an ASCII digit is now unparseable there, and `HasSseRetryDirective`, which now reads the fields itself, ignores it, both as the parser does. On a `Stream` or `HttpResponseMessage` whose read the token ended inside a line, the retry-directive assertions read that unfinished line as a field, so `retry: 3`, cut from `retry: 3000`, passed `HasSseRetryDirectiveFirst(3)`. The line the token cut off is now left out.
- **A failing `HasSseEvent`, `HasSseEventIds` or `HasSseEventsInOrder` chain named its entry point twice** in the trailing `at Assert.That(...)` line (`.HasSseEvent("x").HasSseEvent("x")`). It is named once.
- **A multi-line value no longer breaks the line structure of a failure.** Event data is multi-line by design and exception messages often are, yet the near-miss lists (`data: "..."`, `id: "..."`, `[0] event=... data="..."`), the `the deserializer threw ...` and `threw ...` lines, the `the read threw ...` and foreign-cancellation lines, and the names and ids quoted in expectations and in `at Assert.That(...)` expressions printed their raw line breaks. Each carriage return and line feed is now shown as `\r` and `\n`. Data is cut at 80 characters first, then escaped. The `SseFailureMessage` factories do the same for the values they quote; the body excerpts of `ParseFailure` and `CancellationCutRead` are the body itself and keep its lines.
- **`SseFormat.LooksLikeServerSentEvents`** (and so `IsServerSentEventsStream`) recognized only LF and CRLF line endings. A stream whose lines end in CR alone, which the specification allows and the parser reads, returned `false`. It now accepts all three, also mixed in one stream (a blank line that ends in CRLF after a line that ends in LF, for example), and skips a leading byte order mark, as the parser does.
- **README samples** that a consumer could not compile: the JSON samples of cookbook patterns 2 and 4 lacked `using System.Text.Json;`. The failure diagnostics in the README are now real output (the cancellation sample showed a count mismatch with a follow-up, which the assertion never printed).

## [0.8.0] - 2026-11-02: connect to a live stream, stop reading when decided, assert event ids

Minor release. `SseStream.OpenAsync` connects to a live endpoint and returns once its first frame has arrived, so a test can trigger events without a sleep and without missing any. The event assertions now read only until their outcome is decided (the retry-directive assertions still read the whole body), `Until(eventName)` ends the observation window at a named event, and `HasSseEventIds()` asserts the id sequence. Two behavior changes and one constructor change, see Changed.

### Added

- **`SseStream.OpenAsync(HttpClient client, Uri requestUri, CancellationToken cancellationToken)`** and **`SseStream.OpenAsync(HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken)`** send the request (adding `Accept: text/event-stream` when the request has no `Accept` header), throw `HttpRequestException` on a non-success status and `InvalidOperationException` when the response is not `text/event-stream` or ends before its first frame, and return once the first frame has arrived. An endpoint writes that frame after it has subscribed, so the test can trigger events and none is missed.
- **`SseStream`** is the response body as a read-only `Stream`, positioned after the first frame: every `Stream` assertion applies to it, and successive assertions continue where the previous one stopped. **`SseStream.FirstFrame`** exposes the first frame (for example its `retry:`), **`SseStream.Response`** the response, and **`SseStream.ReadEventsAsync(CancellationToken)`** enumerates the events that follow as they arrive.
- **`SseEventReader`** reads events from any `Stream` one at a time as they arrive (**`ReadAsync(CancellationToken)`**), with the rules of `SseFrameParser.Parse`; **`BytesRead`** and **`TextExcerpt`** describe what it read. On an `SseStream`, readers created one after another continue exactly.
- **`Until(string eventName)`** on the `HasSseEvent` chains (`string`, `Stream`, `HttpResponseMessage`) ends the observation window after the first event of that type, so `AtMost` and `Exactly` decide on a stream that never ends. When the token ends the read before that event, the assertion fails naming it.
- **`WithId(Func<string?, bool> predicate)`** on the `HasSseEvent` chains counts frames whose id satisfies the predicate, for example "carries an id, whatever its value".
- **`HasSseEventIds()`** on `string`, `Stream`, and `HttpResponseMessage` asserts that every event carries an `id:`, with **`StrictlyIncreasing()`**, **`Sequential()`**, **`Sequential(long startingAt)`**, and **`Until(string eventName)`**. The failure lists the ids seen.
- **`HasSseEvent(eventName, cancellationToken)`** on `HttpResponseMessage` takes the token positionally.
- **`SseFailureMessage.IdPredicateNotMatched`**, **`SseFailureMessage.UntilEventNotReached`**, and **`SseFailureMessage.EventIdsNotAsExpected`** render the new diagnostics.

### Changed

- **BREAKING:** the four-parameter **`SseResponseHasEventAssertion`** constructor takes `strictContentType` without a default, next to a new `(context, eventName, cancellationToken = default)` constructor, so `HasSseEvent("x", cancellationToken: ct)` binds without ambiguity. Calls through `Assert.That(...)` are unaffected; only code that constructs the class directly and omits `strictContentType` must pass it.
- **`HasSseEvent`**, **`HasFirstSseEvent`**, and **`HasSseEventsInOrder`** on `Stream` and `HttpResponseMessage` read the body event by event and stop as soon as the outcome is decided: `AtLeast(n)` at the n-th match, `AtMost` and `Exactly` once the count is exceeded, `HasFirstSseEvent` after the first event, `HasSseEventsInOrder` once the sequence is complete. Before, they read until the end of the body or until the token ended the read, so an assertion on a stream that never ends took the whole token window. When the token ends the read before the outcome is decided, the failure reports the cancellation cut (bytes read, events parsed, and an excerpt) instead of a missing event. The retry-directive assertions still read the whole body.
- **`AtLeast(n)`** now passes at the n-th matching frame on every receiver, `string` included, so later frames are not evaluated: a `WithDataParsedAs<T>` parser that would throw on a frame after the n-th match no longer fails the assertion.
- **`Stream`** and **`HttpResponseMessage`** bodies are decoded as UTF-8, as the SSE specification requires; a `Content-Type` charset is ignored. Before, the response receivers decoded with the declared charset.
- **`SseFailureMessage.CancellationCutRead`** and **`SseFailureMessage.UncleanCancellation`** spell "canceled" in American English; the cut-read excerpt shows the text the assertion itself read.
- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.54.0 to 1.77.0.

**Upgrade:** a literal `WithId(null)` no longer compiles, because `WithId` now has two overloads with a reference-type parameter; it never matched a frame anyway. To wait for a live endpoint's subscription, replace a fixed delay before the trigger with `SseStream.OpenAsync`.

## [0.7.0] - 2026-06-16: unify HasSseEvent into one chain across all three receivers

Minor release. The frame narrowers that the `string` receiver already had (`WithData`, `WithDataParsedAs<T>`, `WithId`, `WithRetryMillis`) now reach the `Stream` and `HttpResponseMessage` receivers, which is the realistic shape for testing a live SSE endpoint: subscribe to an open response, drive activity, and assert per-frame payload under a cancellation-bounded partial read. Achieving this with one coherent `HasSseEvent(eventName)` surface across all three receivers means the flat `HasSseEvent(eventName, minCount, ...)` methods are replaced by the chainable form, which is a breaking change.

### BREAKING

- **The flat `HasSseEvent(eventName, minCount, ...)` methods on `Stream` and `HttpResponseMessage` are replaced by a chainable `HasSseEvent(eventName)`** matching the `string` receiver. The minimum-count argument moves to the `.AtLeast(n)` terminator, and the narrowers and other terminators (`AtMost`, `Exactly`) are now available on the streaming receivers.
  - Migration: `HasSseEvent("x", minCount: 2)` becomes `HasSseEvent("x").AtLeast(2)`; `HasSseEvent("x")` (default minimum of 1) is unchanged. The `strictContentType` and `cancellationToken` arguments stay on the entry method (`HasSseEvent("x", strictContentType: false, cancellationToken: ct)`).
- **A null `Stream` / `HttpResponseMessage` receiver now fails the assertion** ("the receiver was null") instead of throwing `ArgumentNullException`, matching the long-standing behavior of the `string` receiver. A null `eventName` still throws `ArgumentNullException`, and a negative count still throws `ArgumentOutOfRangeException` (now from the terminator).

### Added

- **Frame narrowers on the `Stream` and `HttpResponseMessage` receivers.** `WithData`, `WithDataParsedAs<T>`, `WithId`, and `WithRetryMillis` constrain which frames count within the cancellation-bounded read, producing the same per-narrower diagnostics as the `string` chain. `WithDataParsedAs<T>` takes a caller-supplied (source-generated) parser so the assertion stays AOT-compatible; a throwing parser fails naming the deserializer exception and the offending data. When the read is cancellation-truncated and the expectation is unmet, the cancellation-cut diagnostic still takes precedence over a count or narrower miss. All three receivers share one internal matching engine, so their diagnostics are identical. No public surface was added to the `SseAssertions` core.

### Fixed

- **A foreign cancellation during a streaming read is no longer reported as a cancellation-cut.** The shared response-read helper caught every `OperationCanceledException` as a caller-driven partial read; an `OperationCanceledException` from a different source (for example an `HttpClient` timeout) was therefore masked by the cancellation-cut diagnostic. It is now captured as a partial read only when the supplied token is the one that fired, otherwise it propagates, matching the distinction `EndsCleanlyOnCancellation` already made in 0.5.1. This applies to every `HttpResponseMessage` read path (`HasSseEvent`, `HasFirstSseEvent`, `HasSseEventsInOrder`, `HasSseRetryDirective`, `HasSseRetryDirectiveFirst`).
- **Stream acquisition no longer pre-empts the cancellation-cut diagnostic.** The `HttpResponseMessage` read paths passed the cancellation token to `ReadAsStreamAsync`, so a token that fired during stream acquisition threw out of the assertion instead of surfacing as the cancellation-cut diagnostic. Acquisition is now uncancellable; the token bounds only the body read, where cancellation is captured.

## [0.6.0] - 2026-06-14: complete the HasSseEvent narrowing chain

Minor release. Adds three narrowers to the `HasSseEvent(eventName)` chain on the `string` receiver: `WithId`, `WithRetryMillis`, and `WithDataParsedAs<T>`. The parser already recorded each frame's `id:` and `retry:` directives on `SseEvent`, and the README and `SseFrameParser` documentation already described these narrowers, but the chain methods did not exist. This release ships them. Purely additive; the `0.5.1` ApiCompat baseline is preserved.

### Added

- **`WithId(string id)`** narrows the chain to frames carrying the given `id:` directive (matched case-sensitively; a frame without an `id:` directive never matches). On no match the failure lists every observed `Id` for events of the requested type, rendering frames without an `id:` directive as `<absent>`.
- **`WithRetryMillis(Func<int?, bool> predicate)`** narrows to frames whose `RetryMillis` satisfies the predicate (`null` for frames without a `retry:` directive). On no match the failure lists every observed retry value.
- **`WithDataParsedAs<T>(Func<string, T> parse, Func<T, bool> predicate)`** deserializes each candidate frame's `Data` with the caller-supplied `parse` delegate and counts frames whose parsed value satisfies `predicate`. Supply a reflection-free parser (for example a source-generated `JsonSerializer.Deserialize` with a `JsonTypeInfo<T>`) to keep the assertion AOT-compatible. If the deserializer throws, the assertion fails naming the exception type, its message, and the offending (truncated) data.

## [0.5.1] - 2026-06-11: correct cancellation-token attribution and BOM handling

Patch release. Two correctness fixes in the cancellation and retry-first assertions. No public API change; the `0.3.0` ApiCompat baseline is preserved.

### Fixed

- **`EndsCleanlyOnCancellation` no longer treats a foreign-token cancellation as a clean teardown.** The read pipeline caught every `OperationCanceledException` as the cooperative-teardown signal, regardless of which token fired it. A `TaskCanceledException` raised by `HttpClient.Timeout` on a stalled server (whose token is the client's internal timeout, not the one supplied to the assertion) was therefore classified as a clean pass, so a hung server could satisfy the assertion. Cancellation now counts as clean only when the supplied `cancellationToken` is the one that was canceled; an `OperationCanceledException` from any other source fails with a message naming the foreign cancellation. **Behavior change:** a test that previously passed because a token other than the supplied one canceled the read will now fail. Token-driven cancellation via the supplied token, normal end-of-stream, and the `IOException` / `HttpRequestException` transport-failure cases are unchanged.
- **`HasSseRetryDirectiveFirst` now strips a leading UTF-8 BOM before scanning for the `retry:` directive.** A body that opens with a byte-order mark (`U+FEFF`) put the mark on the first field line, so `retry` failed the field-name match and the assertion reported "no retry directive was found" even when the directive was present and first. The wire-level scan now strips a single leading BOM the same way `SseFrameParser` does, so a BOM-prefixed stream is handled consistently with the parser.

## [0.5.0] - 2026-06-06: value-pinning retry-first assertion

Minor release. Adds a value-pinning `HasSseRetryDirectiveFirst(int millis)` overload across all three receivers, so the leading `retry:` directive's position and value can be asserted in a single read of a forward-only response body. Purely additive; the `0.3.0` ApiCompat baseline is preserved.

### Added

- **`HasSseRetryDirectiveFirst(int millis)`** on the `string`, `Stream`, and `HttpResponseMessage` receivers asserts that a `retry:` directive precedes the first data-bearing event *and* that the leading directive's value equals `millis`. Position and value were previously assertable only separately (`HasSseRetryDirectiveFirst()` for position, `HasSseRetryDirective(millis)` for value), which a forward-only `HttpResponseMessage` body cannot satisfy across two calls; this overload pins both in a single read. On a value mismatch the failure names the expected and the observed leading `retry:` value.

## [0.4.1] - 2026-06-05: HasSseRetryDirectiveFirst accepts an empty data line before the directive

Patch release. Fixes `HasSseRetryDirectiveFirst` so it no longer rejects the reconnection control frame emitted by the standard ASP.NET Core SSE writer. No public API change; the `0.3.0` ApiCompat baseline is preserved.

### Changed

- README and packed-README correction: `HasSseRetryDirectiveFirst` is documented as matching the first non-empty `data:` field, and the standard ASP.NET Core control frame shape (`event: retry` + empty `data:` + `retry: <ms>`) is called out as a passing case. The note that a named `event: retry` with no `retry:` field fails is unchanged.

### Fixed

- **`HasSseRetryDirectiveFirst` now treats an empty `data:` line as carrying no payload.** `Results.ServerSentEvents` over an `SseItem` with a `ReconnectionInterval` serializes the reconnection control frame as `event: retry`, then an empty `data:` line, then `retry: <ms>` (the runtime fixes the field order to event, data, id, retry). The previous wire-level check read that empty `data:` line as "a data field appeared before the retry directive" and failed, so the assertion rejected the standard server's own output even though the `retry:` directive is present and is the first event. The check now ignores empty `data:` lines (a bare `data` line, or a `data:` line with no value after the optional leading space); only a non-empty `data:` value before the first `retry:` fails. A standalone `retry:`-only frame and a genuine data-bearing event before the directive both behave as before.

## [0.4.0] - 2026-06-04: HttpResponseMessage receiver for EndsCleanlyOnCancellation

Minor release. Adds the `HttpResponseMessage` receiver to `EndsCleanlyOnCancellation`, so a cancellation-teardown assertion can run directly against an HTTP response without first extracting the body stream. The `0.3.0` retry-first surface already covered `string`, `Stream`, and `HttpResponseMessage`; this release closes the matching gap for the clean-cancellation assertion. Purely additive; the `0.3.0` ApiCompat baseline is preserved.

### Added

- **`Assert.That(response).EndsCleanlyOnCancellation(strictContentType, cancellationToken)`** on `HttpResponseMessage`. Reads the response body via `ReadAsStreamAsync(cancellationToken)` and asserts the read tears down via cooperative cancellation (the read completes, or raises `OperationCanceledException`) rather than surfacing a transport exception (`IOException`, `HttpRequestException`). Mirrors the existing `Stream` overload's teardown classification and the content-type handling of the other `HttpResponseMessage` receivers: `strictContentType` defaults to `true` (fails with the unexpected-content-type diagnostic when `Content-Type`'s media type is not `text/event-stream`); a null `Content` passes. Source-generated via `[GenerateAssertion]`.

### Changed

- README and packed-README clarification: `HasSseRetryDirectiveFirst` matches the WHATWG `retry:` directive field, not an `event: retry` named event. A stream that emits `event: retry` followed by a `data:` field carries no `retry:` field line, so the assertion correctly fails ("no retry directive was found"). The check is spec-strict and reads the wire-level field, not the dispatched event name.

## [0.3.0] - 2026-06-02: retry-first and clean-cancellation stream assertions

Feature release. Adds two SSE-correctness refinements on the live-stream surface: `HasSseRetryDirectiveFirst()` asserts the server sent a `retry:` directive before any data, and `EndsCleanlyOnCancellation()` asserts a canceled read tears down cooperatively rather than surfacing a transport exception.

### Added

- **`Assert.That(response).HasSseRetryDirectiveFirst()`** (with `Stream` and `string` receivers) asserts that the SSE stream sends a `retry:` directive before any `data:` field. A `retry:` directive is a reconnection-time hint, not a named event, so the order is checked at the wire-field level: a retry-only frame carries no data and is not dispatched as a parsed event, so it would otherwise be invisible to an event-list check. Source-generated via `[GenerateAssertion]`.
- **`Assert.That(stream).EndsCleanlyOnCancellation(cancellationToken)`** asserts that canceling the read mid-stream tears down via cooperative cancellation (the read completes, or raises `OperationCanceledException`) rather than surfacing a transport exception (`IOException`, `HttpRequestException`). The assertion drains and discards content, checking only teardown behavior.
- **`SseFailureMessage.UncleanCancellation(Exception)`** renders the failure message for `EndsCleanlyOnCancellation`, naming the transport exception that surfaced. Public, matching the existing failure-message factory surface for consumer-authored typed SSE assertions.

## [0.2.0] - 2026-05-20: HasSseContentType, HasFirstSseEvent, HasSseEventsInOrder, HasSseRetryDirective

Minor release. Adds four new assertions covering common SSE smoke-test patterns: a header-only Content-Type discriminator (`HasSseContentType`), a first-event check (`HasFirstSseEvent`), an ordered-sequence check with optional contiguous mode (`HasSseEventsInOrder` + `.WithStrictOrdering()`), and a `retry:`-directive check (`HasSseRetryDirective`). Two README accuracy fixes for the v0.1.0 entry-points table; expanded WHATWG default-event-name documentation. No breaking changes; v0.1.0 ApiCompat baseline preserved.

### Added

- `HasSseContentType(bool strict = false)` on `HttpResponseMessage`. Synchronous, header-only discriminator (does not read the body). Non-strict mode passes when `Content-Type`'s media type is `text/event-stream` (case-insensitive) with any trailing parameters such as `charset=utf-8`. Strict mode requires the bare media type with no parameters. Use as a lightweight smoke-test alternative to the `HasSseEvent(strictContentType)` form that reads and parses the body.
- `HasFirstSseEvent(string eventName)` on `string`, `Stream`, and `HttpResponseMessage`. Asserts the first parsed SSE frame's `event:` name. Unlabeled frames match `HasFirstSseEvent("message")` per the WHATWG default-event-name rule. `Stream` and `HttpResponseMessage` overloads are async with `CancellationToken`-bounded reads; the `HttpResponseMessage` overload validates `Content-Type` by default (opt-out via `strictContentType: false`). Failure diagnostics name the observed first event or report `"stream contained no events"`.
- `HasSseEventsInOrder(string[] eventNames)` on `string` (chain) with `.WithStrictOrdering()` modifier, plus `HasSseEventsInOrder(IReadOnlyList<string>, bool strictOrdering, ...)` flat form on `Stream` and `HttpResponseMessage`. Default (non-strict) mode requires each named event to appear in the given order with other events permitted between them; strict mode requires the named events to appear contiguously with no other events between them. An empty `eventNames` array trivially passes. Failure diagnostics name the violation (`"X (index N) appeared before Y (index M)"`, `"Z was not in the stream"`, or `"W appeared at index N instead of V"` for strict contiguous mismatches).
- `HasSseRetryDirective(int? millis = null)` on `string`, `Stream`, and `HttpResponseMessage`. With `millis: null` (default), passes when any frame carries a `retry:` directive (any value); with `millis: <n>`, passes when at least one frame carries `retry: <n>` (any-match semantics across multiple `retry:` directives in the same stream). `HttpResponseMessage` overload validates `Content-Type` by default (opt-out via `strictContentType: false`).
- `SseEventsInOrderAssertion` public sealed class consumed by TUnit's source generator to emit the `HasSseEventsInOrder` chain extension on `IAssertionSource<string>`. Exposes `Evaluate(events, expectedNames, strict)` as an internal helper so the flat `Stream` / `HttpResponseMessage` overloads share the same ordering logic.

### Changed

- README entry-points table: corrected `IsServerSentEventsStream()`'s documented return type from `Task<AssertionResult>` to `AssertionResult` (the API is synchronous) and the cancellation parameter name from `ct` to `cancellationToken` for `HasSseEvent` on `Stream` and `HttpResponseMessage` (the actual API parameter; named-argument callers using `ct:` would not compile). The same fixes applied to the package README's entry-points table.
- Expanded the README "Default event name" bullet in the Wire-format syntax section with a "Practical consequence for test fixtures" note: unlabeled `data: ...\n\n` frames match `HasSseEvent("message")`, `HasFirstSseEvent("message")`, and `HasSseEventsInOrder("message")` per WHATWG; fixtures that emit unlabeled frames must assert against `"message"`, not `null`.

## [0.1.0] - 2026-05-17: Frame parser, fluent HasSseEvent entry points across three receivers, failure-message extension point

Minor release. Lifts the package from skeleton to functional: the WHATWG / W3C SSE wire-format frame parser ships, with `HasSseEvent` fluent entry points on `string`, `Stream`, and `HttpResponseMessage` receivers, plus a public `SseFailureMessage` factory surface for consumer-authored typed assertions.

### Added

- `SseFrameParser.Parse(string)` returns `IReadOnlyList<SseEvent>` for a WHATWG / W3C SSE wire-format body. Handles all three line terminators (`\n`, `\r\n`, `\r`), strips a single leading UTF-8 BOM at offset 0, ignores comment lines (lines starting with `:`), accumulates multi-line `data:` fields joined with `\n`, parses `retry:` as a non-negative integer (non-numeric values ignored per spec), tolerates unknown fields, and dispatches the trailing frame when the body lacks a final blank line. Per-event `Id` and `RetryMillis` semantics (a small deliberate deviation from the browser stream-wide model) so consumers can assert directly on the wire-format directives observed in each frame.
- `SseFailureMessage` public extension point with eight factory methods: `ParseFailure`, `EventNotFound`, `EventCountMismatch`, `DataPredicateNotMatched`, `DataDeserializationFailed`, `RetryMillisPredicateNotMatched`, `UnexpectedContentType`, `CancellationCutRead`. Truncation rules pinned across the family: per-event `Data` at 80 characters, body excerpts at 256 characters, U+2026 ellipsis as suffix.
- `SseCountComparison` public enum (`AtLeast`, `AtMost`, `Exactly`) backing the chain's count terminators and the typed comparison label in `SseFailureMessage.EventCountMismatch`.
- `HasSseEvent(string eventName)` chain entry point on the `string` receiver, via `[AssertionExtension("HasSseEvent")]`. Returns `SseHasEventAssertion`. Chain methods: `WithData(Func<string, bool>)` (narrow to frames whose `Data` satisfies the predicate), `AtLeast(int)`, `AtMost(int)`, `Exactly(int)`.
- `HasSseEvent(string eventName, int minCount = 1, CancellationToken ct = default)` flat entry point on the `Stream` receiver via `[GenerateAssertion]`. Returns `Task<AssertionResult>`. Reads the stream into a buffer via `ArrayPool`-backed `ReadAsync`; on `OperationCanceledException`, the partial buffer is parsed as best-effort SSE and asserted against. On chain pass the assertion passes; on chain fail the failure renders the `CancellationCutRead` diagnostic.
- `HasSseEvent(string eventName, int minCount = 1, bool strictContentType = true, CancellationToken ct = default)` flat entry point on the `HttpResponseMessage` receiver via `[GenerateAssertion]`. Validates `Content-Type: text/event-stream` by default (case-insensitive per RFC 9110 section 8.3.2); opt-out with `strictContentType: false` for test mocks that serve SSE without the canonical header. Body read uses `Content.ReadAsStreamAsync` plus the same partial-buffer cancellation pattern as the `Stream` receiver, with encoding resolved from the response's `Content-Type` charset (UTF-8 fallback per WHATWG default).

### Changed

- **BREAKING:** `SseEvent` record reshaped. v0.0.1 declared `SseEvent(string? EventName, string? Id, int? RetryMillis, string Data)`; v0.1.0 declares `SseEvent(string EventName, string Data, string? Id = null, int? RetryMillis = null)`. `EventName` is now non-nullable and the parser fills in `"message"` per the WHATWG default when no `event:` directive appears in the frame. Constructor parameter order shifts to put non-nullable fields first (`EventName`, `Data`) before nullable ones (`Id`, `RetryMillis`). The deliberate baseline break is recorded in `CompatibilitySuppressions.xml`. Migration note for v0.0.1 consumers: if your code matched `evt is SseEvent { EventName: null }` (the v0.0.1 idiom for "this frame had no `event:` directive"), the branch is dead at v0.1.0 because the parser populates `"message"` per the spec; switch the pattern to `evt is SseEvent { EventName: "message" }`. Named-argument constructor calls (`new SseEvent(EventName: ..., Data: ...)`) continue to compile; positional calls need to swap argument order to match the new shape.

## [0.0.1] - 2026-05-17: Initial preview, skeleton release establishing repository, package identifiers, and quality bar

First public release of the assertion family's 6th package. Two NuGet packages ship from day one to claim both identifiers on nuget.org: a framework-agnostic `SseAssertions` core and a TUnit-native `SseAssertions.TUnit` adapter. .NET 10, AOT-compatible, trimmable, no runtime reflection in the assertion path.

The 0.0.1 scope is intentionally narrow. The release exists to establish the repository, claim the `SseAssertions` and `SseAssertions.TUnit` package identifiers on nuget.org, and lock the API style and quality bar before the wider parser + per-frame assertion surface ships at 0.1.0.

### Added

- **`SseEvent` public record** with the field set defined by the WHATWG / W3C Server-Sent Events specification: `EventName` (the `event:` field, nullable), `Id` (the `id:` field, nullable), `RetryMillis` (the `retry:` field, nullable), `Data` (the joined `data:` lines, non-null). The stable public data type the assertion family consumes; the 0.1.0 frame parser produces `IEnumerable<SseEvent>`.
- **`SseFormat.LooksLikeServerSentEvents(string)`** lightweight discriminator returning `true` when the supplied text contains at least one SSE field marker (`event:`, `data:`, `id:`, `retry:`) followed by the frame-separator double newline. Intentionally cheap and forgiving; the full per-frame parser arrives in 0.1.0.
- **`IsServerSentEventsStream()`** fluent entry point on `string`, generated via TUnit's `[GenerateAssertion]`. Delegates to `SseFormat.LooksLikeServerSentEvents` and produces a structured failure message when the text doesn't look like an SSE stream.

Both namespaces ship in their respective shipped assemblies; both NuGet packages are independently versioned but evolve in lockstep at the v0.x stage.

[unreleased]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.11.1...HEAD
[0.11.1]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.11.0...v0.11.1
[0.11.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.9.0...v0.10.0
[0.9.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.8.0...v0.9.0
[0.8.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.5.1...v0.6.0
[0.5.1]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.4.1...v0.5.0
[0.4.1]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/JohnVerheij/SseAssertions.TUnit/compare/v0.0.1...v0.1.0
[0.0.1]: https://github.com/JohnVerheij/SseAssertions.TUnit/releases/tag/v0.0.1
