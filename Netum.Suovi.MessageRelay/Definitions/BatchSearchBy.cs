namespace Netum.Suovi.MessageRelay.Definitions;

/// <summary>Search criterion for batch message status requests.</summary>
public enum BatchSearchBy
{
    /// <summary>Use the API's default time range.</summary>
    Last24Hours,

    /// <summary>Search by internal message IDs.</summary>
    MessageIds,

    /// <summary>Search by external identifiers.</summary>
    ExternalIdentifiers,

    /// <summary>Search by the last modification time.</summary>
    DateRange,
}
