# SseAssertions.TUnit

[![CI](https://github.com/JohnVerheij/SseAssertions.TUnit/actions/workflows/ci.yml/badge.svg)](https://github.com/JohnVerheij/SseAssertions.TUnit/actions/workflows/ci.yml)
[![CodeQL](https://github.com/JohnVerheij/SseAssertions.TUnit/actions/workflows/codeql.yml/badge.svg)](https://github.com/JohnVerheij/SseAssertions.TUnit/actions/workflows/codeql.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/JohnVerheij/SseAssertions.TUnit/badge)](https://scorecard.dev/viewer/?uri=github.com/JohnVerheij/SseAssertions.TUnit)
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/16143/badge)](https://www.bestpractices.dev/projects/16143)
[![codecov](https://codecov.io/gh/JohnVerheij/SseAssertions.TUnit/branch/main/graph/badge.svg)](https://codecov.io/gh/JohnVerheij/SseAssertions.TUnit)
[![NuGet](https://img.shields.io/nuget/v/SseAssertions.TUnit.svg)](https://www.nuget.org/packages/SseAssertions.TUnit/)
[![Downloads](https://img.shields.io/nuget/dt/SseAssertions.TUnit.svg)](https://www.nuget.org/packages/SseAssertions.TUnit/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-512BD4.svg)](https://dotnet.microsoft.com/download/dotnet)

TUnit-native Server-Sent Events (SSE) assertions for .NET. Fluent entry points over TUnit's `Assert.That(...)` pipeline for asserting on SSE event streams from HTTP response bodies, streams, and strings. For a live endpoint, `SseStream.OpenAsync` returns once the server's first frame has arrived (it has subscribed), so a test can trigger events and assert on them without a sleep; the event assertions read only until their outcome is decided. AOT-compatible, trimmable, no runtime reflection in the assertion path.

> **Scope:** Test projects only. Not intended for production code.

> Part of the **[DotNetAssertions](https://dotnetassertions.dev)** family of assertion extensions for TUnit.

---

## Table of contents

- [Why this package](#why-this-package)
- [Install](#install)
- [Package layout](#package-layout)
- [Namespaces](#namespaces)
- [Quick start](#quick-start)
- [Wire-format syntax](#wire-format-syntax)
- [Entry points](#entry-points)
- [Failure diagnostics](#failure-diagnostics)
- [Cookbook](#cookbook)
- [Out of scope](#out-of-scope)
- [Design notes](#design-notes)
- [Stability intent (pre-1.0)](#stability-intent-pre-10)
- [Roadmap](#roadmap)
- [Family compatibility](#family-compatibility)
- [Pair with](#pair-with)
- [Contributing](#contributing)
- [License](#license)

## Why this package

Server-Sent Events is a small, well-defined wire format that turns up frequently in
test code: an HTTP endpoint streams `event: tick\ndata: 1\n\n` frames; a test wants to
assert "the endpoint emitted at least 3 tick events" or "the order-update with id
42 carried status `shipped`". Without a dedicated assertion library that means
writing a small ad-hoc parser per test, or reaching for a heavier framework whose
mental model doesn't match the wire format.

`SseAssertions.TUnit` ships a focused fluent surface for that case:

- A WHATWG / W3C-compliant frame parser (`SseFrameParser.Parse(string)`) that
  produces `IReadOnlyList<SseEvent>` records.
- A single TUnit `HasSseEvent("tick")` chain on the `string`, `Stream`, and
  `HttpResponseMessage` receivers with the `WithData(predicate)` /
  `WithDataParsedAs<T>(parse, predicate)` / `WithId(id)` / `WithAnyId()` /
  `WithRetryMillis(predicate)` narrowers and `AtLeast(n)` / `AtMost(n)` /
  `Exactly(n)` terminators.
- On the `Stream` and `HttpResponseMessage` receivers the same chain adds
  cancellation-bounded partial-buffer reads and default-on
  `Content-Type: text/event-stream` validation, so per-frame payload can be
  asserted against a live, open SSE response.
- A public `SseFailureMessage` extension point so consumer-authored typed SSE
  assertions produce failure messages in the same shape as the shipped surface.

No runtime reflection. No `Microsoft.AspNetCore.*` dependency. AOT-clean from
day one. The framework-agnostic `SseAssertions` core ships separately so
non-TUnit consumers can reuse the parser.

## Install

```bash
# TUnit consumers install the adapter; the core is pulled transitively:
dotnet add package SseAssertions.TUnit

# Framework-agnostic consumers (rare in test projects) can pull the core directly:
dotnet add package SseAssertions
```

**Requirements:** TUnit 1.95.10 or later, .NET 10 or .NET 11. AOT-compatible, trimmable.

## Package layout

| Package | Purpose | Depends on |
|---|---|---|
| [`SseAssertions`](https://www.nuget.org/packages/SseAssertions/) | Framework-agnostic core: `SseStream` (connect to a live endpoint), `SseEventReader` (read events as they arrive), `SseEvent` record, `SseFrameParser`, `SseFailureMessage`, `SseCountComparison`, `SseFormat` | BCL only |
| [`SseAssertions.TUnit`](https://www.nuget.org/packages/SseAssertions.TUnit/) | TUnit adapter: `HasSseEvent` and `HasSseEventIds` chains on `string`, `Stream`, and `HttpResponseMessage`, plus first-event, in-order, retry-directive, and `IsServerSentEventsStream()` checks | `SseAssertions` + `TUnit.Assertions` + `TUnit.Core` |

Install `SseAssertions.TUnit` for TUnit test projects; `SseAssertions` comes
transitively. The `SseAssertions` core has no test-framework dependency, so a
project that only needs the parser and `SseStream` can use it on its own.

## Namespaces

| Type / member | Namespace | Auto-imported? |
|---|---|---|
| Fluent entry points (`HasSseEvent`, `HasSseEventIds`, `IsServerSentEventsStream`, ...) | `TUnit.Assertions.Extensions` | Yes (TUnit auto-imports) |
| Core types (`SseStream`, `SseEventReader`, `SseEvent`, `SseFrameParser`, `SseFailureMessage`, `SseCountComparison`, `SseFormat`) | `SseAssertions` | No - needs `using SseAssertions;` |
| Chain assertion class (`SseHasEventAssertion`) | `SseAssertions.TUnit` | No - generally invisible to consumers; only surfaces in failure-message types |

A `GlobalUsings.cs` in your test project:

```csharp
global using SseAssertions;
global using SseAssertions.TUnit;
```

makes both namespaces available everywhere. The fluent entry points
`HasSseEvent` and `IsServerSentEventsStream` are auto-imported via
`TUnit.Assertions.Extensions` so they need no `using` of their own.

## Quick start

**Assert on an SSE wire-format string:**

```csharp
[Test]
public async Task TickEndpoint_EmitsThreeTicks()
{
    const string body = "event: tick\ndata: 1\n\nevent: tick\ndata: 2\n\nevent: tick\ndata: 3\n\n";

    await Assert.That(body).HasSseEvent("tick").Exactly(3);
}
```

**Assert on an HTTP response body:**

```csharp
[Test]
public async Task NotificationEndpoint_PublishesTickEveryTwoSeconds(CancellationToken ct)
{
    using var response = await _client.GetAsync("/notifications/ticks?take=3", ct);

    await Assert.That(response).HasSseEvent("tick", ct).AtLeast(3);
}
```

**Connect to a live endpoint, trigger, assert:**

```csharp
[Test]
public async Task Cycle_PublishesPredictionThenCompletion(CancellationToken ct)
{
    // Returns once the endpoint has written its first frame: it has subscribed, so nothing is missed.
    await using var sse = await SseStream.OpenAsync(_client, new Uri("/cycles/events", UriKind.Relative), ct);

    await _client.PostAsync("/cycles/start", content: null, ct);

    // Each assertion reads only until it is decided, and the next one continues from there.
    await Assert.That(sse).HasSseEvent("prediction", ct).WithAnyId();
    await Assert.That(sse).HasSseEvent("cycleCompleted", ct);
}
```

**Assert per-frame payload directly against the open response (no full materialization):**

```csharp
[Test]
public async Task OrderUpdates_StreamHasShippedEventForExpectedOrder(CancellationToken ct)
{
    using var response = await _client.GetAsync("/orders/42/updates?take=5", ct);

    await Assert.That(response)
        .HasSseEvent("order-update", ct)
        .WithData(json => json.Contains("\"orderId\":42", StringComparison.Ordinal)
            && json.Contains("\"status\":\"shipped\"", StringComparison.Ordinal))
        .AtLeast(1);
}
```

## Wire-format syntax

Quick refresher of the WHATWG / W3C SSE wire format. The parser honors every
rule described here.

- **Field lines** have the form `field-name: field-value`. A single leading
  space after the colon is stripped per spec; subsequent spaces are preserved.
- **Recognized field names** are `event`, `data`, `id`, and `retry`. Unknown
  field names are ignored.
- **Comment lines** start with `:` and are ignored. They are typically used as
  keepalive heartbeats.
- **`data:` lines accumulate** within a frame, joined with `\n` (LF). A final
  trailing LF is stripped before dispatch.
- **A blank line dispatches the frame** as one event. A frame without any
  `data:` line is dropped per spec; the assertion library therefore never
  produces a frame with empty `EventName` and no observed data.
- **Default event name** is `"message"` when no explicit `event:` directive
  appears in the frame. `SseEvent.EventName` is non-nullable; the parser fills
  in the default. **Practical consequence for test fixtures**: a `data: ...\n\n`
  frame with no `event:` directive matches `HasSseEvent("message")`,
  `HasFirstSseEvent("message")`, and `HasSseEventsInOrder("message")`. This is
  per spec, not an assertion-library quirk: the WHATWG SSE algorithm dispatches
  unlabeled frames as `event: message`. Test fixtures that emit unlabeled
  frames must assert against `"message"`, not `null`.
- **`retry:` values** must be non-negative ASCII digits; non-numeric values are
  ignored. A `retry:` field counts even in a frame without `data:`, which is
  not dispatched as an event; the retry-directive assertions read these fields
  directly.
- **`retry:` is a directive field, not a named event.** `HasSseRetryDirectiveFirst`
  matches the WHATWG `retry:` directive field, not an `event: retry` named event.
  A stream that emits `event: retry` followed by a `data:` field but no `retry:`
  field line fails ("no retry directive was found"). The check is spec-strict and
  reads the wire-level field, not the dispatched event name.
- **An empty `data:` line does not count as data.** The standard ASP.NET Core SSE
  writer serializes a reconnection control frame as `event: retry`, then an empty
  `data:` line, then `retry: <ms>` (the runtime fixes field order to event, data,
  id, retry). `HasSseRetryDirectiveFirst` ignores empty `data:` lines, so this
  control frame passes: the `retry:` directive is present and is the first event.
  Only a non-empty `data:` value before the first `retry:` fails.
- **Pin position and value in one read.** `HasSseRetryDirectiveFirst(millis)` asserts
  the leading `retry:` directive's position *and* value together, for a forward-only
  `HttpResponseMessage` body that cannot be read twice (the position-only
  `HasSseRetryDirectiveFirst()` and the value-only `HasSseRetryDirective(millis)`
  each consume the body, so they cannot both inspect the same response).
- **Line terminators**: `\n`, `\r\n`, and `\r` are all valid.
- **UTF-8 BOM** at byte offset 0 is consumed and ignored. A BOM-like character
  appearing mid-stream is treated as a regular character of its containing
  field's value.

## Entry points

| Receiver | Entry point | Returns | Chain methods |
|---|---|---|---|
| `string` | `.HasSseEvent(eventName)` | `SseHasEventAssertion` (chain) | `WithData(Func<string, bool>)`, `WithDataParsedAs<T>(Func<string, T>, Func<T, bool>)`, `WithId(string)`, `WithId(Func<string?, bool>)`, `WithAnyId()`, `WithRetryMillis(Func<int?, bool>)`, `Until(string)`, `AtLeast(int)`, `AtMost(int)`, `Exactly(int)` |
| `string` | `.IsServerSentEventsStream()` | flat - `AssertionResult` | - |
| `Stream` (incl. `SseStream`) | `.HasSseEvent(eventName, cancellationToken)` | `SseStreamHasEventAssertion` (chain) | `WithData`, `WithDataParsedAs<T>`, `WithId` (both), `WithAnyId()`, `WithRetryMillis`, `Until`, `AtLeast(int)`, `AtMost(int)`, `Exactly(int)` |
| `HttpResponseMessage` | `.HasSseEvent(eventName, cancellationToken)` or `.HasSseEvent(eventName, strictContentType, cancellationToken)` | `SseResponseHasEventAssertion` (chain) | `WithData`, `WithDataParsedAs<T>`, `WithId` (both), `WithAnyId()`, `WithRetryMillis`, `Until`, `AtLeast(int)`, `AtMost(int)`, `Exactly(int)` |
| `string` | `.HasSseEventIds()` | `SseEventIdsAssertion` (chain) | `StrictlyIncreasing()`, `Sequential()`, `Sequential(long startingAt)`, `Until(string)` |
| `Stream` (incl. `SseStream`) | `.HasSseEventIds(cancellationToken)` | `SseStreamEventIdsAssertion` (chain) | `StrictlyIncreasing()`, `Sequential()`, `Sequential(long startingAt)`, `Until(string)` |
| `HttpResponseMessage` | `.HasSseEventIds(cancellationToken)` or `.HasSseEventIds(strictContentType, cancellationToken)` | `SseResponseEventIdsAssertion` (chain) | `StrictlyIncreasing()`, `Sequential()`, `Sequential(long startingAt)`, `Until(string)` |
| `HttpResponseMessage` | `.HasSseContentType(strict)` | flat - `AssertionResult` | - |
| `SseStream` | `.HasSseContentType(strict)` | flat - `AssertionResult` | - |
| `string` | `.HasFirstSseEvent(eventName)` | flat - `AssertionResult` | - |
| `Stream` | `.HasFirstSseEvent(eventName, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `SseStream` | `.HasFirstSseEvent(eventName, cancellationToken)` | flat - `Task<AssertionResult>` | Asserts on `FirstFrame` only; does not read the body |
| `HttpResponseMessage` | `.HasFirstSseEvent(eventName, cancellationToken)` or `.HasFirstSseEvent(eventName, strictContentType, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `string` | `.HasSseEventsInOrder(eventNames)` | `SseEventsInOrderAssertion` (chain) | `WithStrictOrdering()` |
| `Stream` | `.HasSseEventsInOrder(eventNames, cancellationToken)` or `.HasSseEventsInOrder(eventNames, strictOrdering, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `HttpResponseMessage` | `.HasSseEventsInOrder(eventNames, cancellationToken)`, `.HasSseEventsInOrder(eventNames, strictOrdering, cancellationToken)` or `.HasSseEventsInOrder(eventNames, strictOrdering, strictContentType, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `string` | `.HasSseRetryDirective(millis)` | flat - `AssertionResult` | - |
| `Stream` | `.HasSseRetryDirective(cancellationToken)` or `.HasSseRetryDirective(millis, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `HttpResponseMessage` | `.HasSseRetryDirective(cancellationToken)`, `.HasSseRetryDirective(millis, cancellationToken)` or `.HasSseRetryDirective(millis, strictContentType, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `string` | `.HasSseRetryDirectiveFirst()` | flat - `AssertionResult` | - |
| `Stream` | `.HasSseRetryDirectiveFirst(cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `SseStream` | `.HasSseRetryDirectiveFirst(cancellationToken)` | flat - `Task<AssertionResult>` | Asserts on `FirstFrame` only; does not read the body |
| `HttpResponseMessage` | `.HasSseRetryDirectiveFirst(cancellationToken)` or `.HasSseRetryDirectiveFirst(strictContentType, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `string` | `.HasSseRetryDirectiveFirst(millis)` | flat - `AssertionResult` | - |
| `Stream` | `.HasSseRetryDirectiveFirst(millis, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `SseStream` | `.HasSseRetryDirectiveFirst(millis, cancellationToken)` | flat - `Task<AssertionResult>` | Asserts on `FirstFrame` only; does not read the body |
| `HttpResponseMessage` | `.HasSseRetryDirectiveFirst(millis, cancellationToken)` or `.HasSseRetryDirectiveFirst(millis, strictContentType, cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `Stream` | `.EndsCleanlyOnCancellation(cancellationToken)` | flat - `Task<AssertionResult>` | - |
| `HttpResponseMessage` | `.EndsCleanlyOnCancellation(cancellationToken)` or `.EndsCleanlyOnCancellation(strictContentType, cancellationToken)` | flat - `Task<AssertionResult>` | - |

The token can always be passed positionally. Where optional arguments come
before it, a shorter form leaves them out and takes the token right after the
required ones: `Assert.That(response).EndsCleanlyOnCancellation(ct)`. A form that
leaves out `strictContentType` keeps the `Content-Type` check on, one that leaves
out `strictOrdering` allows other events between the named ones, and one that
leaves out `millis` accepts any `retry:` value. The full forms keep their
defaults, so `cancellationToken: ct` and every other call that named or skipped
an argument before binds as it did. The shorter `HttpResponseMessage` forms apply
to an exactly typed `HttpResponseMessage`; for a type derived from it, use the
full forms.

The same `HasSseEvent(eventName)` chain is available on all three receivers. On
the `string` receiver the body is already in memory; on the `Stream` and
`HttpResponseMessage` receivers the body is read event by event inside the
assertion, and the read stops as soon as the outcome is decided: `AtLeast(n)`
passes at the n-th match, `AtMost` and `Exactly` fail once the count is exceeded,
`HasFirstSseEvent` reads one event, `HasSseEventsInOrder` stops once the sequence is
complete, and `HasSseEventIds` stops at the first violation. `Until(eventName)`
ends the observation window after the first event of that type, which bounds
`AtMost`, `Exactly`, and `HasSseEventIds` on an endless stream. Otherwise the read
runs to the end of the body or until the cancellation token ends it. The
retry-directive assertions read the whole body and look at the `retry:` fields
themselves, because a `retry:` can sit in a frame without `data:` (which is no
event) and can come at any point. When the token ends that read inside a line,
the line is left out, so `retry: 3` cut from `retry: 3000` is no directive. On an
open `SseStream`, `HasFirstSseEvent` and `HasSseRetryDirectiveFirst` assert on
`FirstFrame` only (they do not read the body or wait for more frames); other
assertions continue from the stream's current position.
The `string` receiver stops at the same point, so a body
gives the same verdict on every receiver. Bodies are decoded as UTF-8, as the
SSE specification requires.

`HasSseContentType(strict)` checks the `Content-Type` header only, without
reading the body, on an `HttpResponseMessage` and on an open `SseStream`, so a
stream test keeps one subject (`Assert.That(sse)`) instead of switching to
`sse.Response`. `SseStream.OpenAsync` already throws when the response is not
`text/event-stream`, so on a stream only `strict: true` (the header must carry no
parameters such as `charset`) can fail.

`HasSseEventIds()` asserts that every event carries an `id:` (the property a
`Last-Event-ID` reconnection relies on); `StrictlyIncreasing()` and
`Sequential()` add the order of integer ids. Its failure lists the ids seen:

```csharp
await Assert.That(sse).HasSseEventIds(ct).Sequential(startingAt: 1).Until("cycleCompleted");
```

To require an `id:` on the events of one type only, whatever its value, narrow
the `HasSseEvent` chain with `WithAnyId()`; an `id:` with an empty value counts,
as it does for `HasSseEventIds()`:

```csharp
await Assert.That(sse).HasSseEvent("order-update", ct).WithAnyId().AtLeast(1);
```

## Failure diagnostics

Every failure has two lines in TUnit's usual shape: `Expected ...` states what
the assertion required, and `but ...` states only what was found. The texts
below are real output.

`SseFailureMessage` is the factory behind the `but` lines. It is also `public`
and intended as the extension point for consumer-authored typed SSE
assertions - see [Cookbook pattern 4](#pattern-4-consumer-authored-typed-sse-assertions).

**Missing event** (the chain looked for `"tick"`, none found):

```text
Expected to find at least 1 event(s) of type "tick"
but observed 0 events of type "tick" out of 2 total event(s) captured:
    [0] event=ping data="alive"
    [1] event=heartbeat data=""
```

**Count mismatch** (chain asked for at least 5 but observed 3):

```text
Expected to find at least 5 event(s) of type "tick"
but observed 3 event(s) of type "tick"
```

**Data-predicate did not match** (chain found events of the right type but the
data predicate rejected all of them; `WithId`, `WithAnyId`, `WithRetryMillis` and
`WithDataParsedAs` give the same two lines with their own wording):

```text
Expected to find at least 1 event(s) of type "tick" whose Data satisfies the predicate
but observed 3 event(s) of type "tick", none whose Data satisfied the predicate:
    data: "1"
    data: "2"
    data: "3"
```

**Several narrowers rejected events** (each event counts for the first narrower it
failed; the `but` line counts every event of the type, then each narrower with the
events it rejected and its usual detail lines):

```text
Expected to find at least 1 event(s) of type "tick" with an id whose RetryMillis satisfies the predicate
but observed 2 event(s) of type "tick", none that passed every narrower:
  1 without an id
  1 whose RetryMillis did not satisfy the predicate:
    retry: <absent>
```

**Content-Type mismatch** (`HttpResponseMessage` with `strictContentType: true`,
response carried `application/json`):

```text
Expected to find at least 1 event(s) of type "tick"
but the response Content-Type was "application/json" (expected "text/event-stream")
```

**`Until` event never arrived** (the token ended the read before the event that
closes the window; the count itself was met):

```text
Expected to find at most 5 event(s) of type "tick", observed until an event of type "done"
but the read was canceled after 4 event(s), before an event of type "done" arrived to end the observation window
```

**Cancellation cut the read** (the `CancellationToken` fired while waiting; the
events that arrived were asserted and did not satisfy the expectation):

```text
Expected to find at least 1 event(s) of type "tick"
but the read was canceled after 14 byte(s); parsed 0 event(s) from the partial buffer
  partial body excerpt: event: tick
```

The excerpt holds the complete lines read; bytes of a line that had not ended
yet count in the byte total but are not shown. Per-event `Data` is truncated at
80 characters in the failure list; body excerpts (parse failures and
cancellation excerpts) are truncated at 256 characters. Truncations use the
U+2026 ellipsis (`…`).

The flat assertions follow the same shape, for example
`HasFirstSseEvent("other")`:

```text
Expected to have the first event named 'other'
but the first event was "tick"
```

## Cookbook

### Pattern 1: Assert events from a finite-output HTTP-response SSE stream

For SSE endpoints that emit a bounded number of events and close, the receiver
overload on `HttpResponseMessage` works end-to-end in one call:

```csharp
[Test]
public async Task NotificationEndpoint_PublishesAtLeastThreeTicks(CancellationToken ct)
{
    using var response = await _client.GetAsync("/notifications/ticks?take=3", ct);

    await Assert.That(response).HasSseEvent("tick", ct).AtLeast(3);
}
```

### Pattern 2: JSON-payload composition without a JsonAssertions reference

Per the family's cross-package references rule, this package does not depend on
`JsonAssertions.TUnit`. Compose the two at the consumer's call site by reading
the body to a string and writing a `WithData` predicate that uses your
`JsonSerializerContext`:

```csharp
using System.Text.Json;

[Test]
public async Task OrderUpdates_StreamHasShippedEventForExpectedOrder(CancellationToken ct)
{
    using var response = await _client.GetAsync("/orders/42/updates?take=5", ct);
    var body = await response.Content.ReadAsStringAsync(ct);

    await Assert.That(body)
        .HasSseEvent("order-update")
        .WithData(json =>
        {
            var update = JsonSerializer.Deserialize(json, MyJsonContext.Default.OrderEvent);
            return update?.OrderId == 42 && update.Status == "shipped";
        })
        .AtLeast(1);
}
```

`MyJsonContext` is a consumer-defined `[JsonSerializable(typeof(OrderEvent))]`
context; deserialization stays AOT-clean. Give it the options the endpoint writes
with: an ASP.NET Core endpoint writes camelCase property names by default, which
`[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]` on the context matches.

### Pattern 3: Waiting for an event without polling

For "the endpoint will emit a `cache-ready` event within ten seconds", open the
stream and assert on the event itself: the read returns the moment the event
arrives, and the token bounds the wait. There is no need to poll the endpoint with
TUnit's `Eventually`.

```csharp
[Test]
public async Task CacheWarmup_EmitsReadyEvent(CancellationToken ct)
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(10));

    await using var sse = await SseStream.OpenAsync(_client, new Uri("/cache/status", UriKind.Relative), timeout.Token);
    await Assert.That(sse).HasSseEvent("cache-ready", timeout.Token);
}
```

### Pattern 4: Consumer-authored typed SSE assertions

`SseFailureMessage` is public so consumer-authored assertions can produce
failure messages that match this package's diagnostic style. The factories
return only the text that follows `but` in a failure (what was found), so state
the expectation in `ExpectationMessage`. Compose `SseFrameParser.Parse` with one
of the factory methods:

```csharp
using System;
using System.Text.Json;
using SseAssertions;
using TUnit.Assertions.Attributes;
using TUnit.Assertions.Core;

public static class OrderEventAssertions
{
    [GenerateAssertion(ExpectationMessage = "to contain a shipped order-update for order {orderId}")]
    public static AssertionResult HasOrderShippedFor(this string body, int orderId)
    {
        var events = SseFrameParser.Parse(body);
        foreach (var evt in events)
        {
            if (!string.Equals(evt.EventName, "order-update", StringComparison.Ordinal))
            {
                continue;
            }

            var order = JsonSerializer.Deserialize(evt.Data, MyJsonContext.Default.OrderEvent);
            if (order?.OrderId == orderId && order.Status == "shipped")
            {
                return AssertionResult.Passed;
            }
        }

        return AssertionResult.Failed(SseFailureMessage.EventNotFound("order-update", events));
    }
}

// Test:
await Assert.That(responseBody).HasOrderShippedFor(orderId: 42);
```

### Pattern 5: Testing endpoints that never end

Production SSE endpoints typically stream indefinitely with heartbeats. Every
streaming assertion stops reading once its outcome is decided, so most of them
need nothing special:

```csharp
[Test]
public async Task Ticks_ArriveInOrderWithSequentialIds(CancellationToken ct)
{
    await using var sse = await SseStream.OpenAsync(_client, new Uri("/notifications/ticks", UriKind.Relative), ct);

    await Assert.That(sse).HasSseEvent("tick", ct).AtLeast(2);                     // stops at the 2nd tick
    await Assert.That(sse).HasSseEventIds(ct).Sequential().Until("checkpoint");    // stops at the checkpoint
}
```

`AtMost`, `Exactly`, and a passing `HasSseEventIds` need the end of a window to
decide: give it with `Until(eventName)` (the window ends after that event), or let
the token end the read. When the token ends the read before the `Until` event, the
assertion fails naming the event, even if the count was met; without `Until`, the
events that arrived before the token fired are evaluated.

Successive assertions on one `SseStream` continue where the previous one stopped.
To read events yourself, enumerate `sse.ReadEventsAsync(ct)` or use an
`SseEventReader`; stopping the enumeration leaves the stream at the next event.

A test-mode query parameter (`/notifications/ticks?take=3`, after which the
endpoint closes) still works and makes the read end with the body.

### Pattern 6: Open, trigger, assert with two subscribers

An endpoint that fans out to several subscribers can be tested with one
`SseStream` per subscriber. Each `SseStream.OpenAsync` returns once the endpoint
has written its first frame (it has subscribed that client), each stream has its
own response body and its own position, and an assertion on one never consumes
what the other still has to read. So: open every subscriber first, trigger once,
then assert each stream on its own:

```csharp
[Test]
public async Task Cycle_ReachesBothSubscribers(CancellationToken ct)
{
    var events = new Uri("/cycles/events", UriKind.Relative);

    await using var first = await SseStream.OpenAsync(_client, events, ct);
    await using var second = await SseStream.OpenAsync(_client, events, ct);

    await _client.PostAsync("/cycles/start", content: null, ct);

    await Assert.That(first).HasSseEvent("cycleCompleted", ct);
    await Assert.That(second).HasSseEvent("cycleCompleted", ct);
}
```

The assertions may also run concurrently (`Task.WhenAll`), and a stream
continues after what its own previous assertion read, as in
[Pattern 5](#pattern-5-testing-endpoints-that-never-end).

### Pattern 7: Testing an ASP.NET Core endpoint end to end

An endpoint written with `TypedResults.ServerSentEvents` (or `Results.ServerSentEvents`)
can be tested through `WebApplicationFactory` with the same calls as any other
endpoint: `CreateClient()` gives a client over the in-memory test server, and the
response streams, so the assertions see each event as the endpoint writes it. The
endpoint has to write a first frame when a client subscribes (below, a `ready`
event); `SseStream.OpenAsync` returns once that frame has arrived, and every event
triggered after that is read.

```csharp no-compile
app.MapGet("/ticks", (Channel<string> channel, CancellationToken ct) =>
    TypedResults.ServerSentEvents(Ticks(channel, ct)));

static async IAsyncEnumerable<SseItem<string>> Ticks(
    Channel<string> channel, [EnumeratorCancellation] CancellationToken ct)
{
    yield return new SseItem<string>(string.Empty, "ready");   // first frame: the client is subscribed
    await foreach (var value in channel.Reader.ReadAllAsync(ct))
    {
        yield return new SseItem<string>(value, "tick");
    }
}
```

```csharp no-compile
public class TicksEndpointTests : WebApplicationFactory<Program>
{
    [Test]
    public async Task Ticks_ArriveAsTheyArePosted(CancellationToken ct)
    {
        using var client = CreateClient();

        await using var sse = await SseStream.OpenAsync(client, new Uri("/ticks", UriKind.Relative), ct);
        await client.PostAsync("/tick?value=a", content: null, ct);

        await Assert.That(sse).HasSseContentType();
        await Assert.That(sse).HasSseEvent("tick", ct).WithData(data => data is "a").Exactly(1).Until("tick");
    }
}
```

The block is not compiled with the other samples: this package has no
`Microsoft.AspNetCore.*` dependency, and the test project that hosts the endpoint
needs `Microsoft.AspNetCore.Mvc.Testing`.

### Pattern 8: Testing a producer without HTTP

The `IAsyncEnumerable<SseItem<T>>` that an endpoint passes to
`TypedResults.ServerSentEvents` can be tested without a server. `SseFormatter`
(`System.Net.ServerSentEvents`, part of the .NET runtime) writes it in the SSE
wire format, as ASP.NET Core does, so write it into a buffer and assert on the
text with the `string` receiver.

Write each item's data the way the endpoint does. ASP.NET Core's
`TypedResults.ServerSentEvents` writes the data of an `SseItem<string>` sequence
as it is. For any other item type it writes nothing when the data is null, the
bytes of a `byte[]` as they are, and anything else (a `string` too) as JSON with
the app's `JsonOptions` (`Microsoft.AspNetCore.Http.Json.JsonOptions`), whose
defaults are the web defaults: camelCase property names. So serialize with the
same options, here a source-generated context with the web defaults:

```csharp
using System.Buffers;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

// The options the endpoint serializes with: ASP.NET Core's defaults are the web defaults (camelCase).
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(OrderEvent))]
public partial class OrderJsonContext : JsonSerializerContext;

[Test]
public async Task OrderUpdates_StartWithRetryThenCarryIds(CancellationToken ct)
{
    using var buffer = new MemoryStream();
    await SseFormatter.WriteAsync(OrderUpdates(42, ct), buffer, WriteJson, ct);
    var body = Encoding.UTF8.GetString(buffer.ToArray());

    await Assert.That(body).HasSseRetryDirectiveFirst(5000);
    await Assert.That(body).HasSseEventsInOrder(["retry", "order-update", "order-update"]).WithStrictOrdering();
    await Assert.That(body).HasSseEvent("order-update").WithAnyId().Exactly(2);
    await Assert.That(body).HasSseEvent("order-update")
        .WithData(static json => json.Contains("\"orderId\":42", StringComparison.Ordinal)).Exactly(2);
    await Assert.That(body).HasSseEvent("order-update").WithId("2")
        .WithDataParsedAs(
            static json => JsonSerializer.Deserialize(json, OrderJsonContext.Default.OrderEvent),
            static order => order is { Status: "shipped" });
}

// Writes an item's data as the endpoint does: JSON through the source-generated context; a control item has none.
private static void WriteJson(SseItem<OrderEvent?> item, IBufferWriter<byte> writer)
{
    if (item.Data is null)
    {
        return;
    }

    using var json = new Utf8JsonWriter(writer);
    JsonSerializer.Serialize(json, item.Data, OrderJsonContext.Default.OrderEvent);
}

// The producer under test: a reconnection control item, then the updates, each with an event id.
private static async IAsyncEnumerable<SseItem<OrderEvent?>> OrderUpdates(
    int orderId, [EnumeratorCancellation] CancellationToken ct)
{
    yield return new SseItem<OrderEvent?>(null, "retry") { ReconnectionInterval = TimeSpan.FromSeconds(5) };
    await Task.Yield();
    ct.ThrowIfCancellationRequested();
    yield return new SseItem<OrderEvent?>(new OrderEvent(orderId, "packed"), "order-update") { EventId = "1" };
    yield return new SseItem<OrderEvent?>(new OrderEvent(orderId, "shipped"), "order-update") { EventId = "2" };
}
```

- `WriteAsync` returns when the sequence ends. A producer that reads a channel
  ends once the channel is completed, so complete it before the call.
- The `retry` control item has no `id:`, so `HasSseEventIds()`, which requires an
  id on every event, fails on this body. Check the ids per event type instead, with
  `WithAnyId()` and `WithId(...)` as above.
- The buffer holds what a client receives. A test that steps through the items one
  at a time, for example between moves of a fake clock, enumerates the sequence
  itself.

## Out of scope

Read this before opening a feature request.

- **`OfType(name)` chain method.** Redundant with `HasSseEvent(name)`.
- **`InAnyOrder()` chain method.** Set-semantics adds complexity for marginal
  benefit; the dominant pattern is order-insensitive `AtLeast(n)`.
- **`WithDataMatching(JsonPath)`.** Cross-package coupling rule prohibits a
  direct `JsonAssertions` reference. Compose via `WithData` and a
  consumer-provided deserialize delegate at the call site.
- **Server-side SSE production helpers.** This is an assertion library, not a
  producer. To test what a producer writes, see
  [Pattern 8](#pattern-8-testing-a-producer-without-http).
- **Reconnection / last-event-id replay logic.** Consumer responsibility.
- **`xUnit` / `NUnit` / `MSTest` adapters.** TUnit only.

## Design notes

- **One `HasSseEvent` chain across all three receivers.** SSE assertions compose, so a chain (`HasSseEvent(name).WithData(...).AtLeast(n)`) stays linear where flat overloads would explode combinatorially. Same shape as `LogAssertions`' `HasLogged().WithException<T>().AtLeast(n)`. The `Stream` and `HttpResponseMessage` receivers read the body inside the assertion's `CheckAsync`, so the narrowers configure the matcher synchronously and the single async read happens once at evaluation time. The `string`, `Stream`, and `HttpResponseMessage` chains all delegate to the shared `SseEventMatcher`, so their diagnostics are identical.
- **`minCount` is `.AtLeast(n)`.** The streaming entry methods carry only what must precede the read (`strictContentType`, `cancellationToken`); the count is a terminator like every other receiver, which is why the pre-0.7.0 `HasSseEvent(eventName, minCount, ...)` flat form was replaced.
- **Content-Type `text/event-stream` validation is on by default.** It catches the foot-gun where a test hits the wrong endpoint and gets HTML / JSON / a 500: without it the parser silently yields zero events and the failure is confusing. Opt out with `strictContentType: false`. Comparison is case-insensitive (RFC 9110).
- **Caller-supplied deserialization, not `JsonTypeInfo<T>`.** `WithData` takes a `Func<string, bool>` and `WithDataParsedAs<T>` takes a `Func<string, T>` parse delegate, so any deserialization strategy stays at your call site. Neither forces a `System.Text.Json` dependency or an adapter; per the family's cross-package rule the package takes no `JsonAssertions` reference. Supply a source-generated `JsonTypeInfo<T>` inside the delegate to keep parsing AOT-compatible.
- **Incremental reads that stop when decided.** The `Stream` / `HttpResponseMessage` receivers read through `SseEventReader`, which parses events as bytes arrive, so an assertion stops at the event that decides it instead of waiting for the end of the body or the token. Lines are split at the byte level (in UTF-8, `\r` and `\n` never occur inside another character), so the bytes after the last event read stay unread: on an `SseStream`, the next assertion continues exactly there. When the token ends the read, the events that arrived are evaluated, and an unmet expectation reports the cancellation cut. Bodies are decoded as UTF-8, as the SSE specification requires; a `Content-Type` charset is ignored.
- **`SseStream` is the body stream.** The connect step returns a `Stream`, positioned after the first frame, so every existing streaming assertion applies to it unchanged. A separate receiver type would have duplicated every chain, and asserting on the response after a read would have lost the bytes already consumed.
- **The token without its name.** Where optional arguments precede the token, a shorter form takes it right after the required ones, so a test writes `HasSseEventsInOrder(["a", "b"], ct)` instead of naming it. The shorter forms are written by hand into the class TUnit generates the extensions into (`TUnit.Assertions.Extensions.SseStreamAndHttpAssertions`), take the token without a default, and return the assertion of the full form with the left-out arguments at their defaults. Their overload resolution priority is below that of the full forms, so a call that a full form accepts (`default` in an optional position, a named token) still binds the full form. The `HttpResponseMessage` forms take `IAssertionSource<HttpResponseMessage>`, so they apply to an exactly typed `HttpResponseMessage`: as generic methods they would have the same parameters as the `Stream` forms in the same class. A method group whose delegate type the compiler infers (`var f = Assert.That(response).EndsCleanlyOnCancellation;`) needs the delegate type where the group holds a shorter form. A project that sets `LangVersion` below 13 ignores the priority; there, a call that names the token or passes `default` for an optional argument is ambiguous (CS0121), and a call whose trailing arguments are all `default` can bind a shorter form, which turns the `Content-Type` check on.
- **The token is required where it is the only bound.** `SseStream.OpenAsync` and `SseEventReader.ReadAsync` take a `CancellationToken` without a default: nothing else ends a wait for a frame that never comes.

## Stability intent (pre-1.0)

This is a 0.x release and the public API may evolve.

- **Additive changes** (new entry points, new chain methods) ship in any patch
  without breaking ApiCompat.
- **Breaking changes** to existing signatures bump the minor version (0.X.0)
  and are called out in the [CHANGELOG](CHANGELOG.md).
- `PackageValidationBaselineVersion` pins to the previous shipped version so
  ApiCompat catches binary breaks at pack time; `CompatibilitySuppressions.xml`
  records accepted differences.

The 1.0 milestone signals API stability.

## Roadmap

Nothing planned beyond the current surface.

## Family compatibility

The nine assertion-family packages: `LogAssertions.TUnit`, `TimeAssertions.TUnit`, `SnapshotAssertions.TUnit`, `MathAssertions.TUnit`, `JsonAssertions.TUnit`, `SseAssertions.TUnit`, `GrpcAssertions.TUnit`, `TracingAssertions.TUnit`, and `MetricsAssertions.TUnit`: release independently and target every .NET version that is in Microsoft support (`net10.0` and `net11.0` today; see the [TFM policy in CONVENTIONS.md](CONVENTIONS.md#tfm-policy)). **Mix versions freely.** Each package ships under SemVer with `EnablePackageValidation` strict-mode ApiCompat against its previous baseline, so binary breaks within a version line are caught at pack time.

For per-package release notes:
- [LogAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/LogAssertions.TUnit/blob/main/CHANGELOG.md)
- [TimeAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/TimeAssertions.TUnit/blob/main/CHANGELOG.md)
- [SnapshotAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/SnapshotAssertions.TUnit/blob/main/CHANGELOG.md)
- [MathAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/MathAssertions.TUnit/blob/main/CHANGELOG.md)
- [JsonAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/JsonAssertions.TUnit/blob/main/CHANGELOG.md)
- [SseAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/SseAssertions.TUnit/blob/main/CHANGELOG.md)
- [GrpcAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/GrpcAssertions.TUnit/blob/main/CHANGELOG.md)
- [TracingAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/TracingAssertions.TUnit/blob/main/CHANGELOG.md)
- [MetricsAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/MetricsAssertions.TUnit/blob/main/CHANGELOG.md)

## Pair with

- **[`LogAssertions.TUnit`](https://www.nuget.org/packages/LogAssertions.TUnit/)**: fluent log assertions over `Microsoft.Extensions.Logging.Testing.FakeLogCollector`.
- **[`TimeAssertions.TUnit`](https://www.nuget.org/packages/TimeAssertions.TUnit/)**: `TimeProvider`-aware time assertions and cross-cutting `.WithinTimeBudget(...)` chain methods.
- **[`SnapshotAssertions.TUnit`](https://www.nuget.org/packages/SnapshotAssertions.TUnit/)**: text-snapshot assertions for API-surface tests and similar deterministic-string scenarios. Coexists with Verify; covers the 80% case without coverage friction.
- **[`MathAssertions.TUnit`](https://www.nuget.org/packages/MathAssertions.TUnit/)**: tolerance-aware fluent assertions over numeric and geometric types (vectors, quaternions, matrices, planes, complex numbers, arrays).
- **[`JsonAssertions.TUnit`](https://www.nuget.org/packages/JsonAssertions.TUnit/)**: fluent JSON assertions over `System.Text.Json`, HTTP response bodies (including RFC 7807 ProblemDetails), and source-generated `JsonSerializerContext` registration.
- **[`GrpcAssertions.TUnit`](https://www.nuget.org/packages/GrpcAssertions.TUnit/)**: fluent gRPC outcome assertions (`ThrowsGrpcException` with `StatusCode` shorthands and detail refinements) plus the `GrpcCallBuilder` test-double helper.
- **[`TracingAssertions.TUnit`](https://www.nuget.org/packages/TracingAssertions.TUnit/)**: fluent OpenTelemetry distributed-tracing (`Activity` / span) assertions: operation name, tags, status, and parent/child and same-trace relationships, captured via a raw `ActivityListener` with no OpenTelemetry SDK dependency.
- **[`MetricsAssertions.TUnit`](https://www.nuget.org/packages/MetricsAssertions.TUnit/)**: fluent assertions over `System.Diagnostics.Metrics` instruments (counters, histograms, gauges), built on `MetricCollector`.

## Contributing

Issues and pull requests welcome. Before opening a PR:

- Run `dotnet build` and `dotnet test` locally; the CI pipeline enforces the same quality bar (zero warnings as errors, 90% line / 90% branch coverage minimum).
- Match the existing code style (`.editorconfig` is authoritative; `dotnet format` covers formatting).
- For new assertions, include a test for both the happy path and a representative failure case.

For larger ideas, open a [Discussion](https://github.com/JohnVerheij/SseAssertions.TUnit/discussions) first to align on direction before investing implementation time.

See [CONTRIBUTING.md](CONTRIBUTING.md) for the full PR review checklist, and [CONVENTIONS.md](CONVENTIONS.md) for the family-wide code conventions shared across `LogAssertions.TUnit`, `SnapshotAssertions.TUnit`, `TimeAssertions.TUnit`, `MathAssertions.TUnit`, `JsonAssertions.TUnit`, and this repo.

## License

[MIT](LICENSE). Copyright (c) 2026 John Verheij.
