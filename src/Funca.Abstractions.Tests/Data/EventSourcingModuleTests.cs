using System.Text.Json;
using Funca.Abstractions.Containers;
using Funca.Abstractions.Data;
using Funca.Abstractions.Shell;

namespace Funca.Abstractions.Tests.Data;

public sealed class EventSourcingModuleTests
{
    private static readonly Guid ContaId = Guid.Parse("0193f0b2-0000-7000-8000-000000000001");
    private static readonly DateTimeOffset Instante = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly EventTypes Tipos = new(typeof(ContaAberta), typeof(ValorDepositado));
    private static readonly Evolve<Conta> Evolver = Aplicar;

    [Fact]
    public void Replay_applies_events_in_order()
    {
        var conta = EventSourcingModule.Replay([Aberta(), Deposito(10), Deposito(5)], Evolver).Unwrap();

        Assert.Equal(new Conta(ContaId, 15, 3), conta);
    }

    [Fact]
    public void Replay_stops_at_the_first_failure()
    {
        var result = EventSourcingModule.Replay([Deposito(10), Aberta()], Evolver);

        Assert.True(result.IsFail(out var errors));
        Assert.Equal(ErrorType.Invalid, errors.Errors.Single().Type);
    }

    [Fact]
    public void Replay_starts_from_the_snapshot()
    {
        var conta = EventSourcingModule.Replay([Deposito(5)], Evolver, new Conta(ContaId, 10, 2)).Unwrap();

        Assert.Equal(new Conta(ContaId, 15, 3), conta);
    }

    [Fact]
    public void Replay_without_snapshot_and_events_is_not_found()
    {
        var result = EventSourcingModule.Replay([], Evolver);

        Assert.True(result.IsFail(out var errors));
        Assert.Equal(ErrorType.NotFound, errors.Errors.Single().Type);
    }

    [Fact]
    public async Task ReplayAsync_reads_envelopes_and_skips_those_in_the_snapshot()
    {
        IEvent[] eventos = [Aberta(), Deposito(10), Deposito(5)];
        var envelopes = ComoAsync(eventos.Select((evento, i) => Envelope(evento, i + 1)));

        var conta = (await EventSourcingModule.ReplayAsync(envelopes, Tipos, Evolver,
            new Conta(ContaId, 10, 2), afterVersion: 2)).Unwrap();

        Assert.Equal(new Conta(ContaId, 15, 3), conta);
    }

    [Fact]
    public void Read_rejects_an_unregistered_event_type()
    {
        var envelope = Envelope(Aberta(), 1) with { EventType = "Desconhecido" };

        Assert.True(Tipos.Read(envelope).IsFail(out var errors));
        Assert.Equal(nameof(EventEnvelopeState.EventType), errors.Errors.Single().Key);
    }

    [Fact]
    public void EventTypes_rejects_non_events_and_duplicated_names()
    {
        Assert.Throws<ArgumentException>(() => new EventTypes(typeof(string)));
        Assert.Throws<ArgumentException>(() => new EventTypes(typeof(ContaAberta), typeof(ContaAberta)));
    }

    [Fact]
    public void WrapEvent_keeps_the_payload_of_an_event_typed_as_IEvent()
    {
        var contexto = new RequestContext();
        contexto.SetTenant(new TenantId("tenant"));
        IEvent evento = Deposito(10);

        var envelope = contexto.WrapEvent<IEvent, Conta>(ContaId, 2, evento);

        Assert.Equal(evento, Tipos.Read(envelope).Unwrap());
    }

    private static Result<Conta> Aplicar(Conta? conta, IEvent evento) => (conta, evento) switch
    {
        (null, ContaAberta aberta) => Result<Conta>.Ok(new Conta(aberta.Id, 0, 1)),
        ({ } atual, ValorDepositado deposito) when deposito.Valor > 0
            => Result<Conta>.Ok(atual with { Saldo = atual.Saldo + deposito.Valor, Version = atual.Version + 1 }),
        _ => Result<Conta>.Fail(Error.Invalid("Evento", "Evento não aplicável."))
    };

    private static async IAsyncEnumerable<EventEnvelopeState> ComoAsync(IEnumerable<EventEnvelopeState> envelopes)
    {
        foreach (var envelope in envelopes)
        {
            await Task.Yield();
            yield return envelope;
        }
    }

    private static ContaAberta Aberta() => new(ContaId, Instante);

    private static ValorDepositado Deposito(decimal valor) => new(valor, Instante);

    private static EventEnvelopeState Envelope(IEvent evento, int versao)
        => new(versao, versao, new TenantId("tenant"), nameof(Conta), ContaId, evento.Timestamp, null, null, null,
            evento.GetType().Name, JsonSerializer.SerializeToElement(evento, evento.GetType()));

    public sealed record Conta(Guid Id, decimal Saldo, int Version) : IState<Guid>;

    public sealed record ContaAberta(Guid Id, DateTimeOffset Timestamp) : IEvent;

    public sealed record ValorDepositado(decimal Valor, DateTimeOffset Timestamp) : IEvent;
}
