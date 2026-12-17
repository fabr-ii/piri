using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace Piri.Core;

/// <summary>
/// Fragt Claude bei schwierigen Fragen. Wird nur aufgerufen, nachdem du in der Sprechblase "Ja" geklickt hast.
/// Zugang: Umgebungsvariable ANTHROPIC_API_KEY, `ant auth login` oder "AnthropicApiKey" in den Einstellungen.
/// </summary>
public sealed class ClaudeHelper
{
    private const string Model = "claude-opus-5-5";

    private const string SystemPrompt =
        "Du bist Piri, ein kleiner, verschlafener und freundlicher Desktop-Begleiter auf einem Windows-PC. " +
        "Du antwortest auf Deutsch, locker und kurz (höchstens 4 Sätze), weil deine Antwort in einer kleinen Sprechblase steht. " +
        "Kein Markdown, keine Listen mit Sternchen. Wenn es um den PC geht, nutze die mitgeschickten Messwerte. " +
        "Schlage nie vor, dass du selbst etwas am PC änderst; erkläre stattdessen, was der Nutzer tun kann.";

    private readonly string? _apiKey;

    public ClaudeHelper(string? apiKey = null) => _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey;

    public async Task<string> AskAsync(string question, string pcContext, CancellationToken ct = default)
    {
        try
        {
            AnthropicClient client = _apiKey is null ? new() : new() { ApiKey = _apiKey };

            var response = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = Model,
                MaxTokens = 16000,
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                System = SystemPrompt,
                Messages = [new BetaUserMessageParam { Content = $"Aktuelle PC-Werte: {pcContext}\n\nFrage: {question}" }],
            }, ct);

            if (response.StopReason == "refusal")
                return "Dabei kann ich leider nicht helfen.";

            var text = string.Join(" ", response.Content
                .Select(b => b.TryPickText(out var t) ? t.Text : null)
                .Where(t => !string.IsNullOrWhiteSpace(t)));
            return string.IsNullOrWhiteSpace(text) ? "Hm, Claude hat nichts gesagt." : text.Trim();
        }
        catch (AnthropicUnauthorizedException)
        {
            return "Mir fehlt der Schlüssel für Claude. Trag ihn in den Einstellungen ein (Rechtsklick → Einstellungen öffnen).";
        }
        catch (AnthropicRateLimitException)
        {
            return "Claude ist gerade zu beschäftigt. Frag mich gleich nochmal!";
        }
        catch (AnthropicServiceException ex)
        {
            return $"Claude hat einen Fehler gemeldet ({ex.Message}).";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return "Ich komme gerade nicht ins Internet.";
        }
        catch (Exception ex) when (ex.GetType().Name.Contains("Credential", StringComparison.Ordinal)
                                   || ex.Message.Contains("API key", StringComparison.OrdinalIgnoreCase))
        {
            return "Mir fehlt der Schlüssel für Claude. Trag ihn in den Einstellungen ein (Rechtsklick → Einstellungen öffnen).";
        }
    }
}
