using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using TUnit.Assertions.Exceptions;

namespace SseAssertions.TUnit.Tests;

/// <summary>
/// The README recipe for testing a producer without HTTP (cookbook pattern 8): the producer's
/// <c>IAsyncEnumerable&lt;SseItem&lt;T&gt;&gt;</c> is written with the runtime's <see cref="SseFormatter"/>, the writer
/// ASP.NET Core uses, into a buffer, and the text is asserted with the <see cref="string"/> receiver. Also pins what
/// the recipe's notes say: a control item without an id fails <c>HasSseEventIds()</c>, and a producer that reads a
/// channel ends, so <c>WriteAsync</c> returns, once the channel is completed.
/// </summary>
[Category("Smoke")]
[Timeout(10_000)]
internal sealed partial class SseFormatterRecipeTests
{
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
                static json => JsonSerializer.Deserialize(json, RecipeJsonContext.Default.RecipeOrderEvent),
                static order => order is { Status: "shipped" });
    }

    /// <summary>The wire text the formatter writes for the recipe's producer, so a change in the runtime's writer
    /// shows here first.</summary>
    [Test]
    public async Task OrderUpdates_WireText(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await SseFormatter.WriteAsync(OrderUpdates(42, ct), buffer, WriteJson, ct);

        await Assert.That(Encoding.UTF8.GetString(buffer.ToArray())).IsEqualTo(
            "event: retry\ndata: \nretry: 5000\n\n"
            + "event: order-update\ndata: {\"orderId\":42,\"status\":\"packed\"}\nid: 1\n\n"
            + "event: order-update\ndata: {\"orderId\":42,\"status\":\"shipped\"}\nid: 2\n\n");
    }

    /// <summary>The control item carries no id, so <c>HasSseEventIds()</c>, which requires one on every event, fails
    /// on it; the recipe asserts ids per event type instead.</summary>
    [Test]
    public async Task OrderUpdates_ControlItemWithoutId_FailsHasSseEventIds(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await SseFormatter.WriteAsync(OrderUpdates(42, ct), buffer, WriteJson, ct);
        var body = Encoding.UTF8.GetString(buffer.ToArray());

        var exception = await Assert.That(async () => await Assert.That(body).HasSseEventIds().Sequential(1))
            .Throws<AssertionException>();

        await Assert.That(exception!.Message).Contains("but event 1 (retry) carries no id");
    }

    /// <summary>A producer that reads a channel ends once the channel is completed, so <c>WriteAsync</c> returns with
    /// what the channel held.</summary>
    [Test]
    public async Task ChannelProducer_CompletedFirst_WritesWhatItHeld(CancellationToken ct)
    {
        var channel = Channel.CreateUnbounded<RecipeOrderEvent>();
        await channel.Writer.WriteAsync(new RecipeOrderEvent(1, "packed"), ct);
        await channel.Writer.WriteAsync(new RecipeOrderEvent(2, "packed"), ct);
        channel.Writer.Complete();

        using var buffer = new MemoryStream();
        await SseFormatter.WriteAsync(FromChannel(channel.Reader, ct), buffer, WriteJson, ct);
        var body = Encoding.UTF8.GetString(buffer.ToArray());

        await Assert.That(body).HasSseEvent("order-update").WithAnyId().Exactly(2);
        await Assert.That(body).HasSseEvent("order-update").WithDataParsedAs(
            static json => JsonSerializer.Deserialize(json, RecipeJsonContext.Default.RecipeOrderEvent),
            static order => order?.OrderId == 2);
    }

    // Writes an item's data as the endpoint does: JSON through the source-generated context; a control item has none.
    private static void WriteJson(SseItem<RecipeOrderEvent?> item, IBufferWriter<byte> writer)
    {
        if (item.Data is null)
        {
            return;
        }

        using var json = new Utf8JsonWriter(writer);
        JsonSerializer.Serialize(json, item.Data, RecipeJsonContext.Default.RecipeOrderEvent);
    }

    // The producer under test: a reconnection control item, then the updates, each with an event id.
    private static async IAsyncEnumerable<SseItem<RecipeOrderEvent?>> OrderUpdates(
        int orderId, [EnumeratorCancellation] CancellationToken ct)
    {
        yield return new SseItem<RecipeOrderEvent?>(null, "retry") { ReconnectionInterval = TimeSpan.FromSeconds(5) };
        await Task.Yield();
        ct.ThrowIfCancellationRequested();
        yield return new SseItem<RecipeOrderEvent?>(new RecipeOrderEvent(orderId, "packed"), "order-update") { EventId = "1" };
        yield return new SseItem<RecipeOrderEvent?>(new RecipeOrderEvent(orderId, "shipped"), "order-update") { EventId = "2" };
    }

    private static async IAsyncEnumerable<SseItem<RecipeOrderEvent?>> FromChannel(
        ChannelReader<RecipeOrderEvent> reader, [EnumeratorCancellation] CancellationToken ct)
    {
        var id = 0;
        await foreach (var order in reader.ReadAllAsync(ct))
        {
            id++;
            yield return new SseItem<RecipeOrderEvent?>(order, "order-update")
            {
                EventId = id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };
        }
    }

    /// <summary>An order update as the producer of the recipe sends it.</summary>
    /// <param name="OrderId">The order the update is about.</param>
    /// <param name="Status">The new status of the order.</param>
    internal sealed record RecipeOrderEvent(int OrderId, string Status);

    /// <summary>The source-generated JSON context of <see cref="RecipeOrderEvent"/>, with the web defaults (camelCase)
    /// that an ASP.NET Core endpoint serializes with unless the app changes its JSON options.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(RecipeOrderEvent))]
    internal sealed partial class RecipeJsonContext : JsonSerializerContext;
}
