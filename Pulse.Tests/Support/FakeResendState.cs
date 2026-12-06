using System.Collections.Concurrent;

namespace Pulse.Tests.Support;

public sealed class FakeResendState
{
    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = new();
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Handler { get; set; }

    public void Record(HttpRequestMessage request)
    {
        Requests.Enqueue(request);
    }
}
