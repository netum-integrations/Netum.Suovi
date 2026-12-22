using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Netum.Suovi.MessageRelay.Definitions;
using Netum.Suovi.MessageRelay.Helpers;

namespace Netum.Suovi.MessageRelay;

/// <summary>Frends task for Suovi Message Relay operations.</summary>
public static class Suovi
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Sends Suomi.fi messages, checks mailboxes and retrieves message statuses through the Suovi Message Relay API.
    /// [Documentation](https://tasks.frends.com/tasks/frends-tasks/Netum-Suovi-MessageRelay)
    /// </summary>
    /// <param name="input">Essential parameters.</param>
    /// <param name="connection">Connection and authentication parameters.</param>
    /// <param name="options">Additional parameters.</param>
    /// <param name="cancellationToken">Cancellation token supplied by Frends.</param>
    /// <returns>Object { string Body, int StatusCode, Dictionary(string, string) Headers, string ContentType, bool Success, Error Error }.&#10;&#10;Body contains the raw response text on success. Parse it as JSON to read the operation's fields.&#10;&#10;- **GetAccessToken** returns accessToken, tokenType, and expiresIn.&#10;- **Ping** returns status, timestamp, apiKeyId, and organizationId.&#10;- **CheckMailbox** returns receiverIdentity and mailboxEnabled.&#10;- **SendMessage** returns messageId, externalIdentifier, and status (for example, queued).&#10;- **GetMessageStatus** returns the status of one message.&#10;- **GetMessageStatusBatch** returns statuses for the last 24 hours, up to 100 message IDs or external identifiers, or a last-modified date range. Choose the criterion in Search By.&#10;- **GetMessage** returns message content or a full thread with optional Base64 attachments.&#10;&#10;If ThrowErrorOnFailure is false, failures return Success = false and Error { string Message, Exception AdditionalInfo }.</returns>
    public static async Task<Result> MessageRelay(
        [PropertyTab] Input input,
        [PropertyTab] Connection connection,
        [PropertyTab] Options options,
        CancellationToken cancellationToken)
    {
        try
        {
            Validate(input, connection, options);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            using var client = new HttpClient();
            using var request = CreateRequest(input, connection);
            using var response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Suovi API returned status code {(int)response.StatusCode}: {body}", null, response.StatusCode);

            return new Result
            {
                Success = true,
                Body = body,
                ContentType = response.Content.Headers.ContentType?.ToString() ?? string.Empty,
                Headers = GetHeaders(response),
                StatusCode = (int)response.StatusCode,
            };
        }
        catch (Exception exception)
        {
            return exception.Handle(options);
        }
    }

    private static void Validate(Input input, Connection connection, Options options)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(options);
        Validator.ValidateObject(connection, new ValidationContext(connection), true);
        Validator.ValidateObject(input, new ValidationContext(input), true);
        Validator.ValidateObject(options, new ValidationContext(options), true);
        connection.ValidateAuthentication(input.Operation);

        if (input.Operation == Operation.GetAccessToken)
        {
            Require(connection.ClientId, nameof(connection.ClientId));
            Require(connection.ClientSecret, nameof(connection.ClientSecret));
            return;
        }

        Require(connection.AccessToken, nameof(connection.AccessToken));

        if (input.Operation is Operation.CheckMailbox or Operation.SendMessage)
        {
            Require(input.ReceiverIdentity, nameof(input.ReceiverIdentity));
            if (!System.Text.RegularExpressions.Regex.IsMatch(input.ReceiverIdentity, "^[0-9A-Za-z]{9}$|^[0-9]{6}[-+A-FU-Y][0-9]{3}[0-9A-Za-z]$"))
                throw new ArgumentException("ReceiverIdentity must be a valid personal or business identity code.");
        }

        if (input.Operation == Operation.SendMessage)
        {
            Require(input.ReceiverName, nameof(input.ReceiverName));
            Require(input.Subject, nameof(input.Subject));
            Require(input.Message, nameof(input.Message));
            foreach (var attachment in input.Attachments ?? [])
                Validator.ValidateObject(attachment, new ValidationContext(attachment), true);
        }

        if (input.Operation is Operation.GetMessageStatus or Operation.GetMessage &&
            !input.MessageId.HasValue && string.IsNullOrWhiteSpace(input.ExternalIdentifier))
            throw new ArgumentException("MessageId or ExternalIdentifier must be provided.");

        if (input.Operation == Operation.GetMessageStatusBatch)
            ValidateBatchQuery(input);
    }

    private static void ValidateBatchQuery(Input input)
    {
        switch (input.SearchBy)
        {
            case BatchSearchBy.Last24Hours:
                break;
            case BatchSearchBy.MessageIds:
                if (input.MessageIds is not { Length: >= 1 and <= 100 })
                    throw new ArgumentException("MessageIds must contain 1 to 100 entries.");
                break;
            case BatchSearchBy.ExternalIdentifiers:
                if (input.ExternalIdentifiers is not { Length: >= 1 and <= 100 })
                    throw new ArgumentException("ExternalIdentifiers must contain 1 to 100 entries.");
                break;
            case BatchSearchBy.DateRange:
                if (!input.DateRangeFrom.HasValue || !input.DateRangeTo.HasValue)
                    throw new ArgumentException("DateRangeFrom and DateRangeTo must be provided together.");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(input.SearchBy));
        }
    }

    private static void Require(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{name} is required.");
    }

    private static HttpRequestMessage CreateRequest(Input input, Connection connection)
    {
        var request = new HttpRequestMessage(GetMethod(input.Operation), BuildUri(connection.BaseUrl, GetPath(input.Operation)));
        if (input.Operation == Operation.GetAccessToken)
        {
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = connection.ClientId,
                ["client_secret"] = connection.ClientSecret,
            });
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.AccessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            var body = CreateBody(input);
            if (body != null)
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        return request;
    }

    private static string CreateBody(Input input) => input.Operation switch
    {
        Operation.CheckMailbox => JsonSerializer.Serialize(new { input.ReceiverIdentity }, JsonOptions),
        Operation.SendMessage => JsonSerializer.Serialize(new
        {
            input.ReceiverName,
            input.ReceiverIdentity,
            input.Subject,
            input.Message,
            input.ExternalIdentifier,
            input.AllowResponse,
            Attachments = input.Attachments?.Length > 0 ? input.Attachments : null,
        }, JsonOptions),
        Operation.GetMessageStatus => JsonSerializer.Serialize(new { input.MessageId, input.ExternalIdentifier }, JsonOptions),
        Operation.GetMessage => JsonSerializer.Serialize(new
        {
            input.MessageId,
            input.ExternalIdentifier,
            input.Thread,
            Attachments = input.IncludeAttachments,
        }, JsonOptions),
        Operation.GetMessageStatusBatch => JsonSerializer.Serialize(new
        {
            MessageId = input.SearchBy == BatchSearchBy.MessageIds ? input.MessageIds : null,
            ExternalIdentifier = input.SearchBy == BatchSearchBy.ExternalIdentifiers ? input.ExternalIdentifiers : null,
            DateRangeFrom = input.SearchBy == BatchSearchBy.DateRange ? input.DateRangeFrom : null,
            DateRangeTo = input.SearchBy == BatchSearchBy.DateRange ? input.DateRangeTo : null,
            input.Threads,
            input.SentMessages,
            input.ReceivedMessages,
        }, JsonOptions),
        _ => null,
    };

    private static HttpMethod GetMethod(Operation operation) => operation == Operation.Ping ? HttpMethod.Get : HttpMethod.Post;

    private static string GetPath(Operation operation) => operation switch
    {
        Operation.GetAccessToken => "/message-relay/oauth/token",
        Operation.Ping => "/message-relay/v1/ping",
        Operation.CheckMailbox => "/message-relay/v1/check-mailbox",
        Operation.SendMessage => "/message-relay/v1/send-message",
        Operation.GetMessageStatus => "/message-relay/v1/message-status",
        Operation.GetMessageStatusBatch => "/message-relay/v1/message-status-batch",
        Operation.GetMessage => "/message-relay/v1/get-message",
        _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null),
    };

    private static Uri BuildUri(string baseUrl, string path)
    {
        var root = baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/";
        return new Uri(new Uri(root), path.TrimStart('/'));
    }

    private static Dictionary<string, string> GetHeaders(HttpResponseMessage response) =>
        response.Headers.Concat(response.Content.Headers)
            .ToDictionary(header => header.Key, header => string.Join(";", header.Value), StringComparer.OrdinalIgnoreCase);
}
