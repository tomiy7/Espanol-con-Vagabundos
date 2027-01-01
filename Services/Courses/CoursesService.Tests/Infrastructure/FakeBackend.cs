using System.Net;
using System.Text;

namespace CoursesService.Tests.Infrastructure;

// Payments i Directus na nivou HTTP-a: provereno je i sta im se stvarno salje.
public sealed class FakeBackend : HttpMessageHandler
{
    public const string PaymentsUrl = "http://payments.test";
    public const string DirectusUrl = "http://directus.test";
    public const string DirectusToken = "courses-tests-directus-token";

    public List<(string Url, string? Token)> Requests { get; } = [];
    public HttpStatusCode PaymentsStatus { get; set; }
    public bool Paid { get; set; }
    public HttpStatusCode DirectusStatus { get; set; }
    public bool Down { get; set; }
    public byte[] File { get; } = "%PDF-1.7 test"u8.ToArray();

    public FakeBackend() => Reset();

    public void Reset()
    {
        Requests.Clear();
        PaymentsStatus = DirectusStatus = HttpStatusCode.OK;
        Paid = Down = false;
    }

    // Isti handler sluzi svim klijentima u testu.
    protected override void Dispose(bool disposing) { }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        Requests.Add((url, request.Headers.Authorization?.Parameter));
        if (Down) throw new HttpRequestException("connection refused");

        return Task.FromResult(url.StartsWith(PaymentsUrl)
            ? new HttpResponseMessage(PaymentsStatus)
                { Content = new StringContent($$"""{"hasAccess":{{(Paid ? "true" : "false")}}}""", Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(DirectusStatus) { Content = new ByteArrayContent(File) });
    }
}
