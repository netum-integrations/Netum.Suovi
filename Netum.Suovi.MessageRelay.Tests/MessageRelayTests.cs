using System.Text.Json;
using System.Text.Json.Nodes;
using Netum.Suovi.MessageRelay.Definitions;
using NUnit.Framework;

namespace Netum.Suovi.MessageRelay.Tests;

[TestFixture]
public class MessageRelayTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task GetAccessTokenSendsClientCredentialsAsFormData(bool useSelector)
    {
        await using var server = new TestHttpServer("{\"access_token\":\"token-value\"}");

        var connection = new Connection
        {
            BaseUrl = server.BaseUrl,
            ClientId = "client id",
            ClientSecret = "client+secret",
            AccessToken = "unused",
        };
        if (useSelector)
            connection.Authentication = AuthenticationMethod.ClientCredentials;

        var result = await Suovi.MessageRelay(
            new Input { Operation = Operation.GetAccessToken },
            connection,
            DefaultOptions(),
            CancellationToken.None);
        var request = await server.Request;

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(result.Success, Is.True);
            Assert.That(result.StatusCode, Is.EqualTo(200));
            Assert.That(result.Body, Is.EqualTo("{\"access_token\":\"token-value\"}"));
            Assert.That(request.Method, Is.EqualTo("POST"));
            Assert.That(request.Path, Is.EqualTo("/message-relay/oauth/token"));
            Assert.That(request.Headers.ContainsKey("Authorization"), Is.False);
            Assert.That(request.Headers["Content-Type"], Does.StartWith("application/x-www-form-urlencoded"));
            Assert.That(request.Body, Does.Contain("grant_type=client_credentials"));
            Assert.That(request.Body, Does.Contain("client_id=client+id"));
            Assert.That(request.Body, Does.Contain("client_secret=client%2Bsecret"));
        }));
    }

    [TestCase(Operation.GetAccessToken, AuthenticationMethod.AccessToken, "ClientCredentials")]
    [TestCase(Operation.Ping, AuthenticationMethod.ClientCredentials, "AccessToken")]
    public async Task MismatchedAuthenticationReturnsRequiredMethod(Operation operation, AuthenticationMethod method, string expected)
    {
        var connection = DefaultConnection("http://127.0.0.1");
        connection.Authentication = method;
        var result = await Suovi.MessageRelay(
            new Input { Operation = operation },
            connection,
            new Options { ThrowErrorOnFailure = false },
            CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Error.Message, Does.Contain($"Select {expected}"));
    }

    [Test]
    public async Task PingSendsGetRequestWithBearerToken()
    {
        await using var server = new TestHttpServer("pong", contentType: "text/plain");

        var result = await Execute(server, new Input { Operation = Operation.Ping });
        var request = await server.Request;

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(result.Success, Is.True);
            Assert.That(result.Body, Is.EqualTo("pong"));
            Assert.That(result.ContentType, Does.StartWith("text/plain"));
            Assert.That(request.Method, Is.EqualTo("GET"));
            Assert.That(request.Path, Is.EqualTo("/message-relay/v1/ping"));
            Assert.That(request.Headers["Authorization"], Is.EqualTo("Bearer access-token"));
        }));
    }

    [Test]
    public async Task CheckMailboxSendsReceiverIdentityAsJson()
    {
        await using var server = new TestHttpServer();

        await Execute(server, new Input
        {
            Operation = Operation.CheckMailbox,
            ReceiverIdentity = "123456789",
        });
        var request = await server.Request;
        using var body = JsonDocument.Parse(request.Body);

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(request.Method, Is.EqualTo("POST"));
            Assert.That(request.Path, Is.EqualTo("/message-relay/v1/check-mailbox"));
            Assert.That(request.Headers["Content-Type"], Does.StartWith("application/json"));
            Assert.That(body.RootElement.GetProperty("receiverIdentity").GetString(), Is.EqualTo("123456789"));
        }));
    }

    [Test]
    public async Task SendMessageSendsAllMessageFieldsAndAttachment()
    {
        await using var server = new TestHttpServer("{\"messageId\":12345}");

        await Execute(server, new Input
        {
            Operation = Operation.SendMessage,
            ReceiverName = "Essi Esimerkki",
            ReceiverIdentity = "123456-7890",
            Subject = "Subject",
            Message = "Message body",
            ExternalIdentifier = "external-123",
            AllowResponse = true,
            Attachments = [new Attachment { Name = "document.txt", Base64 = "SGVsbG8=" }],
        });
        var request = await server.Request;
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(request.Path, Is.EqualTo("/message-relay/v1/send-message"));
            Assert.That(root.GetProperty("receiverName").GetString(), Is.EqualTo("Essi Esimerkki"));
            Assert.That(root.GetProperty("receiverIdentity").GetString(), Is.EqualTo("123456-7890"));
            Assert.That(root.GetProperty("subject").GetString(), Is.EqualTo("Subject"));
            Assert.That(root.GetProperty("message").GetString(), Is.EqualTo("Message body"));
            Assert.That(root.GetProperty("externalIdentifier").GetString(), Is.EqualTo("external-123"));
            Assert.That(root.GetProperty("allowResponse").GetBoolean(), Is.True);
            Assert.That(root.GetProperty("attachments")[0].GetProperty("name").GetString(), Is.EqualTo("document.txt"));
            Assert.That(root.GetProperty("attachments")[0].GetProperty("base64").GetString(), Is.EqualTo("SGVsbG8="));
        }));
    }

    [TestCase(12345, null)]
    [TestCase(null, "external-123")]
    public async Task GetMessageStatusAcceptsEitherIdentifier(long? messageId, string externalIdentifier)
    {
        await using var server = new TestHttpServer();

        await Execute(server, new Input
        {
            Operation = Operation.GetMessageStatus,
            MessageId = messageId,
            ExternalIdentifier = externalIdentifier,
        });
        var request = await server.Request;
        using var body = JsonDocument.Parse(request.Body);

        Assert.That(request.Path, Is.EqualTo("/message-relay/v1/message-status"));
        if (messageId.HasValue)
            Assert.That(body.RootElement.GetProperty("messageId").GetInt64(), Is.EqualTo(messageId.Value));
        else
            Assert.That(body.RootElement.GetProperty("externalIdentifier").GetString(), Is.EqualTo(externalIdentifier));
    }

    [TestCase("""{"Threads":true,"SentMessages":false}""", """{"threads":true,"sentMessages":false,"receivedMessages":true}""")]
    [TestCase("""{"SentMessages":false,"ReceivedMessages":false}""", """{"sentMessages":false,"receivedMessages":false,"threads":false}""")]
    [TestCase("""{"SearchBy":0,"MessageIds":[1],"Threads":false}""", """{"threads":false,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase("""{"SearchBy":1,"MessageIds":[1],"ExternalIdentifiers":["old"],"DateRangeFrom":"2026-11-25"}""", """{"messageId":[1],"threads":false,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase("""{"SearchBy":2,"MessageIds":[1],"ExternalIdentifiers":["ref"]}""", """{"externalIdentifier":["ref"],"threads":false,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase("""{"SearchBy":3,"MessageIds":[1],"DateRangeFrom":"2026-11-25","DateRangeTo":"2026-11-26"}""",
        """{"dateRangeFrom":"2026-11-25T00:00:00","dateRangeTo":"2026-11-26T00:00:00","threads":false,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase("{}", """{"threads":false,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase("""{"MessageIds":[],"ExternalIdentifiers":[]}""", """{"threads":false,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase("""{"MessageIds":[12345,12346],"Threads":true}""", """{"messageId":[12345,12346],"threads":true,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase("""{"ExternalIdentifiers":["external-123"]}""", """{"externalIdentifier":["external-123"],"threads":false,"sentMessages":true,"receivedMessages":true}""")]
    [TestCase(
        """{"DateRangeFrom":"2026-11-25T00:00:00","DateRangeTo":"2026-11-26T00:00:00","Threads":false,"SentMessages":true,"ReceivedMessages":true}""",
        """{"dateRangeFrom":"2026-11-25T00:00:00","dateRangeTo":"2026-11-26T00:00:00","threads":false,"sentMessages":true,"receivedMessages":true}""")]
    public async Task GetMessageStatusBatchSendsExpectedJson(string inputJson, string expectedBody)
    {
        await using var server = new TestHttpServer("[]");
        var input = JsonSerializer.Deserialize<Input>(inputJson)!;
        input.Operation = Operation.GetMessageStatusBatch;

        var result = await Execute(server, input);
        var request = await server.Request;

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(request.Method, Is.EqualTo("POST"));
            Assert.That(request.Path, Is.EqualTo("/message-relay/v1/message-status-batch"));
            Assert.That(request.Headers["Authorization"], Is.EqualTo("Bearer access-token"));
            Assert.That(request.Headers["Content-Type"], Does.StartWith("application/json"));
            Assert.That(JsonNode.DeepEquals(JsonNode.Parse(request.Body), JsonNode.Parse(expectedBody)), Is.True, request.Body);
            Assert.That(result.Success, Is.True);
            Assert.That(result.Body, Is.EqualTo("[]"));
        }));
    }

    [TestCase("""{"SearchBy":1,"ExternalIdentifiers":["old"]}""", "MessageIds must contain")]
    [TestCase("""{"SearchBy":2,"ExternalIdentifiers":[]}""", "ExternalIdentifiers must contain")]
    [TestCase("""{"SearchBy":3}""", "must be provided together")]
    [TestCase("""{"MessageIds":[1],"ExternalIdentifiers":["external-123"]}""", "at most one")]
    [TestCase("""{"DateRangeFrom":"2026-11-25T00:00:00"}""", "must be provided together")]
    public async Task GetMessageStatusBatchRejectsInvalidCriteria(string inputJson, string expectedError)
    {
        var input = JsonSerializer.Deserialize<Input>(inputJson)!;
        input.Operation = Operation.GetMessageStatusBatch;

        var result = await Suovi.MessageRelay(
            input,
            DefaultConnection("http://127.0.0.1"),
            new Options { ThrowErrorOnFailure = false },
            CancellationToken.None);

        Assert.That(result.Error.AdditionalInfo, Is.TypeOf<ArgumentException>());
        Assert.That(result.Error.Message, Does.Contain(expectedError));
    }

    [TestCase("""{"MessageId":12345}""", """{"messageId":12345,"thread":false,"attachments":false}""")]
    [TestCase("""{"ExternalIdentifier":"ref","Thread":true}""", """{"externalIdentifier":"ref","thread":true,"attachments":false}""")]
    [TestCase("""{"MessageId":12345,"ExternalIdentifier":"ref","IncludeAttachments":true}""",
        """{"messageId":12345,"externalIdentifier":"ref","thread":false,"attachments":true}""")]
    public async Task GetMessageSendsExpectedJson(string inputJson, string expectedBody)
    {
        const string response = """{"message":"Example"}""";
        await using var server = new TestHttpServer(response);
        var input = JsonSerializer.Deserialize<Input>(inputJson)!;
        input.Operation = Operation.GetMessage;

        var result = await Execute(server, input);
        var request = await server.Request;

        Assert.That(request.Method, Is.EqualTo("POST"));
        Assert.That(request.Path, Is.EqualTo("/message-relay/v1/get-message"));
        Assert.That(request.Headers["Authorization"], Is.EqualTo("Bearer access-token"));
        Assert.That(request.Headers["Content-Type"], Does.StartWith("application/json"));
        Assert.That(JsonNode.DeepEquals(JsonNode.Parse(request.Body), JsonNode.Parse(expectedBody)), Is.True, request.Body);
        Assert.That(result.Body, Is.EqualTo(response));
    }

    [TestCase(Operation.GetMessageStatus)]
    [TestCase(Operation.GetMessage)]
    public async Task ValidationFailureIsReturnedWhenThrowingIsDisabled(Operation operation)
    {
        var result = await Suovi.MessageRelay(
            new Input { Operation = operation },
            DefaultConnection("http://127.0.0.1"),
            new Options { ThrowErrorOnFailure = false },
            CancellationToken.None);

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(result.Success, Is.False);
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(result.Error.Message, Does.Contain("MessageId or ExternalIdentifier"));
            Assert.That(result.Error.AdditionalInfo, Is.TypeOf<ArgumentException>());
            Assert.That(result.StatusCode, Is.Zero);
        }));
    }

    [TestCase(400)]
    [TestCase(401)]
    [TestCase(403)]
    [TestCase(429)]
    [TestCase(500)]
    public async Task ApiFailureIsReturnedWhenThrowingIsDisabled(int statusCode)
    {
        await using var server = new TestHttpServer("{\"error\":\"request failed\"}", statusCode);

        var result = await Suovi.MessageRelay(
            new Input { Operation = Operation.Ping },
            DefaultConnection(server.BaseUrl),
            new Options { ThrowErrorOnFailure = false },
            CancellationToken.None);

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(result.Success, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(statusCode));
            Assert.That(result.Error.Message, Does.Contain($"status code {statusCode}"));
            Assert.That(result.Error.Message, Does.Contain("request failed"));
        }));
    }

    [Test]
    public async Task BatchApiFailurePreservesStatusWithCustomErrorMessage()
    {
        await using var server = new TestHttpServer("failure", 429);

        var result = await Suovi.MessageRelay(
            new Input { Operation = Operation.GetMessageStatusBatch },
            DefaultConnection(server.BaseUrl),
            new Options { ThrowErrorOnFailure = false, ErrorMessageOnFailure = "Custom failure" },
            CancellationToken.None);

        Assert.Multiple((TestDelegate)(() =>
        {
            Assert.That(result.Success, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(429));
            Assert.That(result.Error.Message, Is.EqualTo("Custom failure"));
        }));
    }

    [Test]
    public async Task ApiFailureStillThrowsWhenThrowingIsEnabled()
    {
        await using var server = new TestHttpServer("failure", 403);

        var exception = Assert.ThrowsAsync<Exception>(async () =>
            await Execute(server, new Input { Operation = Operation.Ping }));

        Assert.That(exception!.InnerException, Is.TypeOf<HttpRequestException>());
        Assert.That(((HttpRequestException)exception.InnerException!).StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
    }

    private static Task<Result> Execute(TestHttpServer server, Input input) =>
        Suovi.MessageRelay(input, DefaultConnection(server.BaseUrl), DefaultOptions(), CancellationToken.None);

    private static Connection DefaultConnection(string baseUrl) => new()
    {
        BaseUrl = baseUrl,
        AccessToken = "access-token",
        Authentication = AuthenticationMethod.AccessToken,
    };

    private static Options DefaultOptions() => new()
    {
        TimeoutSeconds = 5,
        ThrowErrorOnFailure = true,
    };
}
