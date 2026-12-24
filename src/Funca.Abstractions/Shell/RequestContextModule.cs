using Funca.Abstractions.Data;

namespace Funca.Abstractions.Shell;

public static class RequestContextModule
{
    extension(RequestContext @this)
    {
        public EventEnvelopeState WrapEvent<TEvent>(
            string aggregateType,
            Guid aggregateId,
            int version,
            TEvent @event) where TEvent : IEvent
            => @this.WrapEvent(aggregateType, aggregateId, version, @event, new EventMetadata());

        public EventEnvelopeState WrapEvent<TEvent>(
            string aggregateType,
            Guid aggregateId,
            int version,
            TEvent @event,
            EventMetadata metadata) where TEvent : IEvent
            => new(
                0,
                version,
                @this.GetTenant(),
                aggregateType,
                aggregateId,
                @event.Timestamp,
                @this.UserContext?.UserId,
                @this.UserContext?.UserName,
                @this.CorrelationId,
                metadata.Name ?? @event.GetType().Name,
                JsonSerializer.SerializeToElement(@event, @event.GetType()))
            {
                Id = metadata.Id ?? GuidModule.Sequential(),
                CausationId = metadata.CausationId,
                RecordedAt = metadata.RecordedAt
            };

        public EventEnvelopeState WrapEvent<TEvent, TAggregate>(
            Guid aggregateId,
            int version,
            TEvent @event)
            where TEvent : IEvent
            => @this.WrapEvent(typeof(TAggregate).Name, aggregateId, version, @event);

        public EventEnvelopeState WrapEvent<TEvent, TAggregate>(
            Guid aggregateId,
            int version,
            TEvent @event,
            EventMetadata metadata)
            where TEvent : IEvent
            => @this.WrapEvent(typeof(TAggregate).Name, aggregateId, version, @event, metadata);
    }
}