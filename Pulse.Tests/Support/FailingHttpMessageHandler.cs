namespace Pulse.Tests.Support;

public sealed class FailingHttpMessageHandler(string serviceName) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException($"Unexpected outbound HTTP call to {serviceName}: {request.Method} {request.RequestUri}.");
    }
}
