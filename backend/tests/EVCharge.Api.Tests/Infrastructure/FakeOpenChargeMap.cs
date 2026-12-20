using System.Net;
using System.Text;

namespace EVCharge.Api.Tests.Infrastructure;

/// <summary>Answers the import's request the way api.openchargemap.io would, with JSON set by the test.</summary>
public sealed class FakeOpenChargeMap : HttpMessageHandler
{
    public const string ApiKey = "test-ocm-key";

    public string ResponseJson { get; set; } = "[]";
    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        LastRequest = request;
        var key = request.Headers.TryGetValues("X-API-Key", out var values) ? values.Single() : null;
        if (key != ApiKey)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("You must specify an API key using the key query parameter or x-api-key header."),
            });
        }

        return Task.FromResult(new HttpResponseMessage(StatusCode)
        {
            Content = new StringContent(ResponseJson, Encoding.UTF8, "application/json"),
        });
    }
}
