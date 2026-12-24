using System.Collections.Frozen;

namespace Funca.Abstractions.Data;

/// <summary>
///     Applies one event to the previous state (<see langword="null" /> before the first event). Must be deterministic:
///     no clock, database or external service.
/// </summary>
public delegate Result<TState> Evolve<TState>(TState? state, IEvent @event) where TState : class, IState;

/// <summary>
///     Maps the <see cref="EventEnvelopeState.EventType" /> written by <c>WrapEvent</c> back to its CLR type, so stored
///     envelopes can be read as events. The constructor uses the CLR type names; <see cref="Named" /> uses explicit ones.
/// </summary>
public sealed class EventTypes
{
    private readonly FrozenDictionary<string, Type> _types;

    public EventTypes(params IEnumerable<Type> types) : this(types.Select(type => (type.Name, type)).ToArray())
    {
    }

    private EventTypes((string Name, Type Type)[] types)
    {
        var notEvent = types.FirstOrDefault(entry => !typeof(IEvent).IsAssignableFrom(entry.Type)).Type;
        if (notEvent is not null)
            throw new ArgumentException($"{notEvent.Name} does not implement {nameof(IEvent)}.", nameof(types));

        if (types.Any(entry => string.IsNullOrWhiteSpace(entry.Name)))
            throw new ArgumentException("Event type name must be informed.", nameof(types));

        var duplicated = types.GroupBy(entry => entry.Name).FirstOrDefault(group => group.Count() > 1);
        if (duplicated is not null)
            throw new ArgumentException($"Event type name {duplicated.Key} is registered more than once.",
                nameof(types));

        _types = types.ToFrozenDictionary(entry => entry.Name, entry => entry.Type);
    }

    /// <summary>
    ///     Registers events by the names informed in <see cref="EventMetadata.Name" />. The same type may have more than
    ///     one name; a name belongs to a single type.
    /// </summary>
    public static EventTypes Named(params IEnumerable<(string Name, Type Type)> types) => new(types.ToArray());

    public Result<IEvent> Read(EventEnvelopeState envelope, JsonSerializerOptions? options = null)
    {
        if (!_types.TryGetValue(envelope.EventType, out var type))
            return Result<IEvent>.Fail(Error.Invalid(nameof(EventEnvelopeState.EventType),
                $"Event type {envelope.EventType} is not registered."));

        try
        {
            return envelope.Payload.Deserialize(type, options) is IEvent @event
                ? Result<IEvent>.Ok(@event)
                : PayloadError(envelope);
        }
        catch (JsonException)
        {
            return PayloadError(envelope);
        }
    }

    private static Result<IEvent> PayloadError(EventEnvelopeState envelope)
        => Result<IEvent>.Fail(Error.Invalid(nameof(EventEnvelopeState.Payload),
            $"Payload of {envelope.EventType} version {envelope.Version} cannot be read."));
}

public static class EventSourcingModule
{
    /// <summary>
    ///     Rebuilds the state by applying the events in order, starting from <paramref name="snapshot" /> when given.
    ///     Stops at the first failure. Without snapshot and events, returns <see cref="ErrorType.NotFound" />.
    /// </summary>
    public static Result<TState> Replay<TState>(
        IEnumerable<IEvent> events,
        Evolve<TState> evolve,
        TState? snapshot = null)
        where TState : class, IState
    {
        var state = snapshot;

        foreach (var @event in events)
        {
            var next = evolve(state, @event);
            if (!next.IsOk(out var ok))
                return next;

            state = ok.Value;
        }

        return Found(state);
    }

    /// <summary>
    ///     Rebuilds the state from stored envelopes, such as <see cref="IEventStore.LoadAsync" />. Envelopes at or below
    ///     <paramref name="afterVersion" /> are skipped, so a snapshot and its version can be used as the starting point.
    /// </summary>
    public static async ValueTask<Result<TState>> ReplayAsync<TState>(
        IAsyncEnumerable<EventEnvelopeState> envelopes,
        EventTypes types,
        Evolve<TState> evolve,
        TState? snapshot = null,
        int afterVersion = 0,
        CancellationToken cancellationToken = default)
        where TState : class, IState
    {
        var state = snapshot;

        await foreach (var envelope in envelopes.WithCancellation(cancellationToken))
        {
            if (envelope.Version <= afterVersion)
                continue;

            var next = types.Read(envelope).Bind(@event => evolve(state, @event));
            if (!next.IsOk(out var ok))
                return next;

            state = ok.Value;
        }

        return Found(state);
    }

    private static Result<TState> Found<TState>(TState? state) where TState : class, IState
        => state is null
            ? Result<TState>.Fail(Error.NotFound("No events to rebuild the state."))
            : Result<TState>.Ok(state);
}
