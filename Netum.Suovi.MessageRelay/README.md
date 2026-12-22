# Netum.Suovi.MessageRelay

Send Suomi.fi messages and check delivery status through the Suovi Message Relay API. Each invocation runs one operation.

- `GetAccessToken` obtains an OAuth 2.0 access token.
- `Ping` checks API availability.
- `CheckMailbox` checks whether a recipient has an active mailbox.
- `SendMessage` submits a message with optional attachments.
- `GetMessageStatus` retrieves one message's status by message ID or external identifier.
- `GetMessageStatusBatch` retrieves multiple message statuses in one request.
- `GetMessage` retrieves message content by `MessageId` or `ExternalIdentifier`. Supply at least one identifier. Enable **Thread** to retrieve the full conversation or **Include attachments** to include Base64-encoded files. Both options default to false. The raw JSON response is available in `Result.Body`.

## Connection

Set the base URL and select **Authentication** on the Connection tab.

- For `GetAccessToken`, select `ClientCredentials` and enter the client ID and client secret.
- For all other operations, select `AccessToken` and enter the token without the Bearer prefix.

## GetMessageStatusBatch

Choose a criterion in **Search by**. Only the selected criterion is sent.

- `Last24Hours` uses the API default and needs no search fields.
- `MessageIds` accepts 1 to 100 message IDs.
- `ExternalIdentifiers` accepts 1 to 100 external references.
- `DateRange` requires both `DateRangeFrom` and `DateRangeTo` and filters by last modification time.

**Threads** is unchecked by default. Select it to include other messages in matching conversations. **Sent messages** and **Received messages** are checked by default and apply to date range searches or when **Threads** is checked.

The task sends an authenticated POST to `/message-relay/v1/message-status-batch` and returns the raw JSON in `Result.Body`. The API omits missing or unauthorized identifiers, and an empty response list is a valid success.

## Installing

You can install the Task via Frends UI Task View.

## Building

### Clone a copy of the repository

`git clone https://github.com/netum-integrations/Netum.Suovi.git`

### Build the project

`dotnet build`

### Run tests

Run the tests

`dotnet test`

### Create a NuGet package

`dotnet pack --configuration Release`

### StyleCop.Analyzers Version

This project uses StyleCop.Analyzers 1.2.0-beta.556, as recommended by the author, to get the latest fixes and improvements not available in the last stable release.
