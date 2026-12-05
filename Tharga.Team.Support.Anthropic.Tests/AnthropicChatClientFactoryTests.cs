using System.Net;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Tharga.Team.Support.Cases;

namespace Tharga.Team.Support.Anthropic.Tests;

/// <summary>
/// Reaching a provider over the Anthropic Messages API, against fake servers shaped like Neurolito and Anthropic: which
/// providers are offered and where, how the key is sent (as a bearer token, as the SDK sends it to both), what a model
/// list becomes, and how a failure is said.
/// </summary>
public class AnthropicChatClientFactoryTests
{
    private const string Key = "nl-team-key-0123456789";
    private const string Address = "https://neurolito.example";

    /// <summary>Neurolito's catalog: id, display name and type, without <c>created_at</c>.</summary>
    private const string NeurolitoModels = """
        {"data":[{"id":"claude-qwen3-coder:30b","display_name":"qwen3-coder:30b","type":"model"},{"id":"claude-llama3:70b","display_name":"llama3:70b","type":"model"}],"has_more":false,"first_id":"claude-qwen3-coder:30b","last_id":"claude-llama3:70b"}
        """;

    private const string Message = """
        {"id":"msg_1","type":"message","role":"assistant","model":"claude-qwen3-coder:30b","content":[{"type":"text","text":"I can answer."}],"stop_reason":"end_turn","stop_sequence":null,"usage":{"input_tokens":12,"output_tokens":4}}
        """;

    private readonly FakeServer _server = new();
    private readonly ManualClock _clock = new();

    /// <summary>Anthropic's catalog: id, display name, type and <c>created_at</c>.</summary>
    private const string AnthropicModels = """
        {"data":[{"type":"model","id":"claude-sonnet-4-5","display_name":"Claude Sonnet 4.5","created_at":"2025-09-29T00:00:00Z"},{"type":"model","id":"claude-haiku-4-5","display_name":"Claude Haiku 4.5","created_at":"2025-10-15T00:00:00Z"}],"has_more":false,"first_id":"claude-sonnet-4-5","last_id":"claude-haiku-4-5"}
        """;

    private const string AnthropicAddress = "https://api.anthropic.example";

    private static SupportAiEndpoint Endpoint(string model = "claude-qwen3-coder:30b") => new(SupportAiConnectionKind.Neurolito, Address, Key, model);

    [Fact]
    public void NeurolitoAndAnthropic_AreOffered_AtTheirAddresses()
    {
        var providers = Factory().Providers;

        Assert.Equal([SupportAiConnectionKind.Neurolito, SupportAiConnectionKind.Anthropic], providers.Select(x => x.Kind));
        Assert.Equal("https://neurolito.com", providers[0].BaseAddress);
        Assert.Equal("https://api.anthropic.com", providers[1].BaseAddress);
    }

    [Fact]
    public void TheStartingAddresses_AreTheHostsToChange()
    {
        var providers = Factory(o =>
        {
            o.NeurolitoBaseAddress = "http://localhost:5224";
            o.AnthropicBaseAddress = "https://anthropic.proxy.example";
        }).Providers;

        Assert.Equal(["http://localhost:5224", "https://anthropic.proxy.example"], providers.Select(x => x.BaseAddress));
    }

    /// <summary>A host that wants its teams on Neurolito only says so.</summary>
    [Fact]
    public void Anthropic_CanBeLeftOut()
    {
        var provider = Assert.Single(Factory(o => o.OfferAnthropic = false).Providers);

        Assert.Equal(SupportAiConnectionKind.Neurolito, provider.Kind);
    }

    [Fact]
    public async Task AnthropicsModels_AreListedFromItsAddress_WithTheKeyAsABearerToken()
    {
        _server.Respond(HttpStatusCode.OK, AnthropicModels);

        var list = await Factory().ListModelsAsync(new SupportAiEndpoint(SupportAiConnectionKind.Anthropic, AnthropicAddress, Key, null));

        Assert.Null(list.Problem);
        Assert.Equal(["claude-sonnet-4-5", "claude-haiku-4-5"], list.Models.Select(x => x.Id));
        Assert.Equal("Claude Sonnet 4.5", list.Models[0].DisplayName);

        var request = Assert.Single(_server.Requests);
        Assert.Equal($"{AnthropicAddress}/v1/models", request.Uri.GetLeftPart(UriPartial.Path));
        Assert.Equal($"Bearer {Key}", request.Headers["authorization"]);
    }

    [Fact]
    public async Task TheModels_AreListedFromTheAddress_WithTheKeyInItsHeader()
    {
        _server.Respond(HttpStatusCode.OK, NeurolitoModels);

        var list = await Factory().ListModelsAsync(Endpoint());

        Assert.Null(list.Problem);
        Assert.Equal(["claude-qwen3-coder:30b", "claude-llama3:70b"], list.Models.Select(x => x.Id));
        Assert.Equal("qwen3-coder:30b", list.Models[0].DisplayName);

        var request = Assert.Single(_server.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal($"{Address}/v1/models", request.Uri.GetLeftPart(UriPartial.Path));
        Assert.Equal($"Bearer {Key}", request.Headers["authorization"]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, AnthropicChatClientFactory.Refused)]
    [InlineData(HttpStatusCode.Forbidden, AnthropicChatClientFactory.NotPermitted)]
    [InlineData(HttpStatusCode.NotFound, AnthropicChatClientFactory.NoModelList)]
    [InlineData(HttpStatusCode.TooManyRequests, AnthropicChatClientFactory.Busy)]
    public async Task AFailure_IsSaidInWords_WithoutTheKey(HttpStatusCode status, string problem)
    {
        _server.Respond(status, "{\"type\":\"error\",\"error\":{\"type\":\"error\",\"message\":\"rejected " + Key + "\"}}");

        var list = await Factory().ListModelsAsync(Endpoint());

        Assert.Equal(problem, list.Problem);
        Assert.Empty(list.Models);
    }

    /// <summary>A wrong key will not become right on a second try, and somebody is waiting at the form.</summary>
    [Fact]
    public async Task AFailedListing_IsNotRetried()
    {
        _server.Respond(HttpStatusCode.InternalServerError, """{"type":"error","error":{"type":"api_error","message":"down"}}""");

        var list = await Factory().ListModelsAsync(Endpoint());

        Assert.Equal("The provider answered 500.", list.Problem);
        Assert.Single(_server.Requests);
    }

    [Fact]
    public async Task AnAddressThatCannotBeReached_IsSaidSo()
    {
        _server.Fail(new HttpRequestException("No such host is known."));

        Assert.Equal(AnthropicChatClientFactory.Unreachable, (await Factory().ListModelsAsync(Endpoint())).Problem);
    }

    /// <summary>The deadline is the factory's clock, not the machine's: here it passes only when the test moves the clock on (Tharga/Team#618).</summary>
    [Fact]
    public async Task AProviderThatDoesNotAnswerInTime_IsSaidSo()
    {
        _server.Hang();
        var listing = Factory().ListModelsAsync(Endpoint());
        await _server.Arrived;

        _clock.Advance(AnthropicChatClientFactory.ListTimeout - TimeSpan.FromMilliseconds(1));
        Assert.False(listing.IsCompleted);

        _clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(AnthropicChatClientFactory.TooSlow, (await listing).Problem);
    }

    [Fact]
    public async Task AKeyThatMayUseNoModel_IsSaidSo()
    {
        _server.Respond(HttpStatusCode.OK, """{"data":[],"has_more":false,"first_id":null,"last_id":null}""");

        Assert.Equal(AnthropicChatClientFactory.NoModels, (await Factory().ListModelsAsync(Endpoint())).Problem);
    }

    [Fact]
    public async Task AnAnswer_IsAskedOfTheChosenModel_AtTheAddress_WithTheKey()
    {
        _server.Respond(HttpStatusCode.OK, Message);

        using var chat = Factory().Create(Endpoint());
        var response = await chat.GetResponseAsync("Can you answer?");

        Assert.Equal("I can answer.", response.Text);
        var request = Assert.Single(_server.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal($"{Address}/v1/messages", request.Uri.GetLeftPart(UriPartial.Path));
        Assert.Equal($"Bearer {Key}", request.Headers["authorization"]);
        Assert.Contains("\"model\":\"claude-qwen3-coder:30b\"", request.Body);
    }

    [Fact]
    public void Registering_GivesTheFactory()
    {
        var services = new ServiceCollection();
        services.AddThargaSupportAiProviders(o => o.OfferAnthropic = false);

        using var provider = services.BuildServiceProvider();

        var factory = Assert.IsType<AnthropicChatClientFactory>(provider.GetRequiredService<ISupportChatClientFactory>());
        Assert.Single(factory.Providers);
    }

    /// <summary>Calling it again changes the options; it does not add a second factory offering the same kinds.</summary>
    [Fact]
    public void RegisteringTwice_KeepsOneFactory_WithTheLastOptions()
    {
        var services = new ServiceCollection();
        services.AddThargaSupportAiProviders();
        services.AddThargaSupportAiProviders(o => o.OfferAnthropic = false);

        using var provider = services.BuildServiceProvider();

        var factory = Assert.IsType<AnthropicChatClientFactory>(Assert.Single(provider.GetServices<ISupportChatClientFactory>()));
        Assert.Single(factory.Providers);
    }

    /// <summary>Another provider package, or the host's own factory, stays beside this one rather than being replaced.</summary>
    [Fact]
    public void AnotherFactory_IsKeptBesideIt()
    {
        var own = new OwnFactory();
        var services = new ServiceCollection();
        services.AddSingleton<ISupportChatClientFactory>(own);
        services.AddThargaSupportAiProviders();

        using var provider = services.BuildServiceProvider();

        var factories = provider.GetServices<ISupportChatClientFactory>().ToArray();
        Assert.Equal(2, factories.Length);
        Assert.Same(own, factories[0]);
        Assert.IsType<AnthropicChatClientFactory>(factories[1]);
    }

    /// <summary>The name it had before, kept so no host breaks on the rename.</summary>
    [Fact]
    public void TheOldName_StillGivesTheFactory()
    {
        var services = new ServiceCollection();
#pragma warning disable CS0618
        services.AddThargaSupportAnthropic(o => o.OfferAnthropic = false);
#pragma warning restore CS0618

        using var provider = services.BuildServiceProvider();

        var factory = Assert.IsType<AnthropicChatClientFactory>(provider.GetRequiredService<ISupportChatClientFactory>());
        Assert.Single(factory.Providers);
    }

    private AnthropicChatClientFactory Factory(Action<AnthropicSupportOptions> configure = null)
    {
        var options = new AnthropicSupportOptions();
        configure?.Invoke(options);

        var services = new ServiceCollection();
        services.AddHttpClient(AnthropicChatClientFactory.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _server);

        return new AnthropicChatClientFactory(services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>(), options, _clock);
    }

    private sealed record SeenRequest(HttpMethod Method, Uri Uri, Dictionary<string, string> Headers, string Body);

    private sealed class OwnFactory : ISupportChatClientFactory
    {
        public IReadOnlyList<SupportAiProviderDefault> Providers => [];

        public IChatClient Create(SupportAiEndpoint endpoint) => throw new NotSupportedException();

        public Task<SupportAiModelList> ListModelsAsync(SupportAiEndpoint endpoint, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        private HttpStatusCode _status = HttpStatusCode.OK;
        private string _body = "{}";
        private Exception _failure;
        private bool _hang;
        private readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<SeenRequest> Requests { get; } = [];

        public void Respond(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        public void Fail(Exception failure) => _failure = failure;

        /// <summary>Takes the request and never answers it, until the caller gives up; <see cref="Arrived"/> completes once it is taken.</summary>
        public void Hang() => _hang = true;

        public Task Arrived => _arrived.Task;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(x => x.Key.ToLowerInvariant(), x => string.Join(",", x.Value));
            var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new SeenRequest(request.Method, request.RequestUri, headers, body));

            if (_failure != null) throw _failure;
            if (_hang)
            {
                _arrived.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
        }
    }
}
