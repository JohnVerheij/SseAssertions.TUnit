using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions.Exceptions;
using TUnit.Assertions.Extensions;

namespace SseAssertions.TUnit.Tests;

/// <summary>A failure caused by an exception keeps it as the inner exception, so the test output shows its stack trace: one
/// that the parser of <c>WithDataParsedAs</c> threw, and one that ended a read that had to end cleanly.</summary>
[Category("Smoke")]
[Timeout(5_000)]
internal sealed class FailureKeepsTheExceptionTests
{
    private const string Body = "event: price\ndata: 10\n\n";

    [Test]
    public async Task HasSseEvent_ParserThrows_KeepsTheException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Body));
        using var response = new HttpResponseMessage { Content = new StringContent(Body, Encoding.UTF8, "text/event-stream") };

        await KeepsAsync<FormatException>(async () => await Assert.That(Body).HasSseEvent("price").WithDataParsedAs(Broken, static _ => true));
        await KeepsAsync<FormatException>(async () => await Assert.That(stream).HasSseEvent("price", ct).WithDataParsedAs(Broken, static _ => true));
        await KeepsAsync<FormatException>(async () => await Assert.That(response).HasSseEvent("price", cancellationToken: ct).WithDataParsedAs(Broken, static _ => true));
    }

    [Test]
    public async Task EndsCleanlyOnCancellation_KeepsTheException(CancellationToken ct)
    {
        using var reset = new FailingStream(new IOException("connection reset"));
        using var refused = new FailingStream(new HttpRequestException("refused"));
        using var timedOut = new FailingStream(new OperationCanceledException("timeout"));

        await KeepsAsync<IOException>(async () => await Assert.That(reset).EndsCleanlyOnCancellation(ct));
        await KeepsAsync<HttpRequestException>(async () => await Assert.That(refused).EndsCleanlyOnCancellation(ct));
        await KeepsAsync<OperationCanceledException>(async () => await Assert.That(timedOut).EndsCleanlyOnCancellation(ct));
    }

    [Test]
    public async Task NoException_LeavesNoInnerException(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var failure = await Assert.That(async () => await Assert.That(Body).HasSseEvent("order")).Throws<AssertionException>();

        await Assert.That(failure!.InnerException).IsNull();
    }

    private static async Task KeepsAsync<TException>(Func<Task> assertion)
        where TException : Exception
    {
        var failure = await Assert.That(assertion).Throws<AssertionException>();

        await Assert.That(failure!.InnerException).IsTypeOf<TException>();
    }

    private static int Broken(string data) => throw new FormatException("bad " + data);

    private sealed class FailingStream(Exception exception) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromException<int>(exception);
    }
}
