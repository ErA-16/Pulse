using System.Collections.Concurrent;

namespace Pulse.Tests.Support;

public sealed class FakeAuth0State
{
    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = new();
    public ConcurrentQueue<string> RequestSummaries { get; } = new();
    public ConcurrentDictionary<string, string> UsersByEmail { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string Subject { get; set; } = "auth0|test-user";
    public string PulseUserId { get; set; } = "7f6d3d2f-4c8a-4f0a-9e7d-2b1c3d4e5f60";
    public string? HospitalId { get; set; } = "9f1c2a3b-4d5e-4f60-8a7b-1c2d3e4f5a6b";
    public string UserName { get; set; } = "owner@hospital.test";
    public string[] Roles { get; set; } = ["hospital"];

    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Handler { get; set; }

    public void Record(HttpRequestMessage request)
    {
        Requests.Enqueue(request);
        RequestSummaries.Enqueue($"{request.Method} {request.RequestUri}");
    }
}
