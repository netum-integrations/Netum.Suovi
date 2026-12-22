using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Netum.Suovi.MessageRelay.Definitions;

/// <summary>Essential parameters.</summary>
public class Input
{
    private BatchSearchBy? searchBy;

    /// <summary>Operation to execute.</summary>
    /// <example>Ping</example>
    [DefaultValue(Operation.Ping)]
    public Operation Operation { get; set; } = Operation.Ping;

    /// <summary>Receiver's personal identity code or business identity code.</summary>
    /// <example>123456-7890</example>
    [DisplayFormat(DataFormatString = "Text")]
    [UIHint(nameof(Operation), "", Operation.CheckMailbox, Operation.SendMessage)]
    public string ReceiverIdentity { get; set; } = string.Empty;

    /// <summary>Receiver's name.</summary>
    /// <example>Essi Esimerkki</example>
    [MaxLength(50)]
    [UIHint(nameof(Operation), "", Operation.SendMessage)]
    public string ReceiverName { get; set; } = string.Empty;

    /// <summary>Message subject.</summary>
    /// <example>Message subject</example>
    [MaxLength(100)]
    [UIHint(nameof(Operation), "", Operation.SendMessage)]
    public string Subject { get; set; } = string.Empty;

    /// <summary>Message body.</summary>
    /// <example>Message body content</example>
    [MaxLength(50000)]
    [DisplayFormat(DataFormatString = "Text")]
    [UIHint(nameof(Operation), "", Operation.SendMessage)]
    public string Message { get; set; } = string.Empty;

    /// <summary>External reference identifier.</summary>
    /// <example>your-system-reference-123</example>
    [MaxLength(100)]
    [UIHint(nameof(Operation), "", Operation.SendMessage, Operation.GetMessageStatus, Operation.GetMessage)]
    public string ExternalIdentifier { get; set; }

    /// <summary>Whether the receiver may respond.</summary>
    /// <example>false</example>
    [DefaultValue(false)]
    [UIHint(nameof(Operation), "", Operation.SendMessage)]
    public bool AllowResponse { get; set; }

    /// <summary>Optional message attachments.</summary>
    /// <example>new [] { new Attachment { Name = "document.pdf", Base64 = "JVBERi0xLjQK..." } }</example>
    [DisplayFormat(DataFormatString = "Expression")]
    [UIHint(nameof(Operation), "", Operation.SendMessage)]
    public Attachment[] Attachments { get; set; } = [];

    /// <summary>Internal message ID.</summary>
    /// <example>12345</example>
    [UIHint(nameof(Operation), "", Operation.GetMessageStatus, Operation.GetMessage)]
    public long? MessageId { get; set; }

    /// <summary>Retrieve all messages in the conversation thread.</summary>
    /// <example>false</example>
    [DefaultValue(false)]
    [UIHint(nameof(Operation), "", Operation.GetMessage)]
    public bool Thread { get; set; }

    /// <summary>Include Base64-encoded attachment contents in the response.</summary>
    /// <example>false</example>
    [DefaultValue(false)]
    [UIHint(nameof(Operation), "", Operation.GetMessage)]
    public bool IncludeAttachments { get; set; }

    /// <summary>Choose how to find messages. Last24Hours uses the API default.</summary>
    /// <example>MessageIds</example>
    [DefaultValue(BatchSearchBy.Last24Hours)]
    [UIHint(nameof(Operation), "", Operation.GetMessageStatusBatch)]
    public BatchSearchBy SearchBy
    {
        get => searchBy ?? InferBatchSearch();
        set => searchBy = value;
    }

    /// <summary>Up to 100 message IDs to query.</summary>
    /// <example>new long[] { 12345, 12346 }</example>
    [DisplayFormat(DataFormatString = "Expression")]
    [UIHint(nameof(SearchBy), "", BatchSearchBy.MessageIds)]
    public long[] MessageIds { get; set; }

    /// <summary>Up to 100 external reference identifiers to query.</summary>
    /// <example>new[] { "your-system-reference-123" }</example>
    [DisplayFormat(DataFormatString = "Expression")]
    [UIHint(nameof(SearchBy), "", BatchSearchBy.ExternalIdentifiers)]
    public string[] ExternalIdentifiers { get; set; }

    /// <summary>Start of the LastModified date range. Provide both bounds to use a date range.</summary>
    /// <example>new DateTime(2026, 11, 25)</example>
    [UIHint(nameof(SearchBy), "", BatchSearchBy.DateRange)]
    public DateTime? DateRangeFrom { get; set; }

    /// <summary>End of the LastModified date range.</summary>
    /// <example>new DateTime(2026, 11, 26)</example>
    [UIHint(nameof(SearchBy), "", BatchSearchBy.DateRange)]
    public DateTime? DateRangeTo { get; set; }

    /// <summary>Include other messages in the same conversation threads as the matches.</summary>
    /// <example>false</example>
    [DefaultValue(false)]
    [UIHint(nameof(Operation), "", Operation.GetMessageStatusBatch)]
    public bool Threads { get; set; }

    /// <summary>Include sent messages when searching by date range or including threads.</summary>
    /// <example>true</example>
    [DefaultValue(true)]
    [UIHint(nameof(Operation), "", Operation.GetMessageStatusBatch)]
    public bool SentMessages { get; set; } = true;

    /// <summary>Include received messages when searching by date range or including threads.</summary>
    /// <example>true</example>
    [DefaultValue(true)]
    [UIHint(nameof(Operation), "", Operation.GetMessageStatusBatch)]
    public bool ReceivedMessages { get; set; } = true;

    // Older callers supplied the criterion without a selector.
    private BatchSearchBy InferBatchSearch()
    {
        var ids = MessageIds?.Length > 0;
        var references = ExternalIdentifiers?.Length > 0;
        var dates = DateRangeFrom.HasValue || DateRangeTo.HasValue;
        if ((ids && references) || (dates && (ids || references)))
            throw new ArgumentException("Provide at most one batch search criterion: MessageIds, ExternalIdentifiers, or a date range.");

        if (ids)
            return BatchSearchBy.MessageIds;
        if (references)
            return BatchSearchBy.ExternalIdentifiers;

        return dates ? BatchSearchBy.DateRange : BatchSearchBy.Last24Hours;
    }
}
