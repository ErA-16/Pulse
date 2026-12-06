using System.Net;

namespace Pulse.Tests.Support;

public sealed class FakeResendHandler(FakeResendState state) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        state.Record(request);

        if (state.Handler is not null)
        {
            return await state.Handler(request, cancellationToken);
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"id\":\"email_test\"}")
        };
    }
}
