using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace VideoPlayer.Core.Summary;

public sealed class SummaryModelException(string message) : Exception(message);

public sealed record OllamaProbe(bool Reachable, IReadOnlyList<string> Models);

/// <summary>Writes text from a prompt. A fake stands in for it in tests.</summary>
public interface ISummaryModel
{
    string ModelName { get; }

    Task<string> CompleteAsync(string system, string user, CancellationToken cancel);
}

/// <summary>
/// Talks to a local Ollama server. The address must be this computer: the transcript is never sent anywhere else,
/// and there is no key, account or header.
/// </summary>
public sealed class OllamaClient : ISummaryModel
{
    public const string DefaultAddress = "http://127.0.0.1:11434";
    public const string DefaultModel = "qwen2.5:14b";
    public static readonly TimeSpan CallTimeout = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;
    private readonly Uri _baseUri;

    public OllamaClient(HttpClient http, Uri baseUri, string model)
    {
        _http = http;
        _baseUri = baseUri;
        ModelName = model;
    }

    public string ModelName { get; }

    /// <summary>The address if it points at this computer over http, otherwise null.</summary>
    public static Uri? ParseLocalAddress(string? text)
    {
        var value = string.IsNullOrWhiteSpace(text) ? DefaultAddress : text.Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp)
        {
            return null;
        }

        var host = uri.Host.Trim('[', ']');
        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host is "127.0.0.1" or "::1"
            ? uri
            : null;
    }

    /// <summary>The wanted model if installed, else one with the same name before the tag, else the first text model.</summary>
    public static string? PickModel(string? wanted, IReadOnlyList<string> installed)
    {
        if (installed.Count == 0)
        {
            return null;
        }

        var want = string.IsNullOrWhiteSpace(wanted) ? DefaultModel : wanted.Trim();
        var exact = installed.FirstOrDefault(name => name.Equals(want, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var family = want.Split(':')[0];
        var sameFamily = installed.FirstOrDefault(name => name.Split(':')[0].Equals(family, StringComparison.OrdinalIgnoreCase));
        return sameFamily ?? installed.FirstOrDefault(name => !name.Contains("embed", StringComparison.OrdinalIgnoreCase));
    }

    public async Task<OllamaProbe> ProbeAsync(CancellationToken cancel)
    {
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await _http.GetAsync(new Uri(_baseUri, "api/tags"), limit.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new OllamaProbe(false, []);
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false), cancellationToken: limit.Token).ConfigureAwait(false);
            var names = new List<string>();
            if (document.RootElement.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
            {
                foreach (var model in models.EnumerateArray())
                {
                    if (model.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } text)
                    {
                        names.Add(text);
                    }
                }
            }

            return new OllamaProbe(true, names);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException && !cancel.IsCancellationRequested)
        {
            return new OllamaProbe(false, []);
        }
    }

    public async Task<string> CompleteAsync(string system, string user, CancellationToken cancel)
    {
        var body = new
        {
            model = ModelName,
            stream = false,
            options = new { temperature = 0.2, num_ctx = 8192 },
            messages = new object[]
            {
                new { role = "system", content = system },
                new { role = "user", content = user }
            }
        };

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(CallTimeout);
        try
        {
            using var response = await _http.PostAsJsonAsync(new Uri(_baseUri, "api/chat"), body, limit.Token).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new SummaryModelException(ErrorText(text) ?? $"Ollama {(int)response.StatusCode}");
            }

            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.TryGetProperty("error", out var error))
            {
                throw new SummaryModelException(error.GetString() ?? "Ollama");
            }

            if (root.TryGetProperty("message", out var message)
                && message.TryGetProperty("content", out var content)
                && content.GetString() is { } answer)
            {
                return answer;
            }

            throw new SummaryModelException("Ollama");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            throw new SummaryModelException(ex.Message);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw new SummaryModelException("timeout");
        }
    }

    private static string? ErrorText(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.TryGetProperty("error", out var error) ? error.GetString() : null;
        }
        catch (JsonException)
        {
            return text.Length > 0 ? text[..Math.Min(200, text.Length)] : null;
        }
    }

}
