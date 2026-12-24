namespace Funca.Abstractions.Data;

/// <summary>
///     Optional data recorded with the event by <c>WrapEvent</c>.
/// </summary>
public sealed record EventMetadata
{
    /// <summary>
    ///     Identity of the event. Generated when not informed.
    /// </summary>
    public Guid? Id { get; init; }

    /// <summary>
    ///     Name written to <see cref="EventEnvelopeState.EventType" />, such as a versioned integration contract. The
    ///     CLR type name is used when not informed. Read it back with <see cref="EventTypes.Named" />.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    ///     Command or message that caused the event.
    /// </summary>
    public Guid? CausationId { get; init; }

    /// <summary>
    ///     When the event was recorded.
    /// </summary>
    public DateTimeOffset? RecordedAt { get; init; }
}
