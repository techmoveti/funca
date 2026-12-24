using System.Text.Json;
using Funca.Abstractions.Data;
using Funca.Abstractions.Data.EF;
using Funca.Abstractions.Shell;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Funca.Abstractions.Tests.Data;

public sealed class EFEventStoreTests : IAsyncLifetime
{
    private static readonly Guid PedidoId = Guid.Parse("0193f0b2-0000-7000-8000-000000000002");
    private static readonly DateTimeOffset Instante = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await using var context = NewContext();
        await context.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    [Fact]
    public async Task Append_and_load_keep_the_event_metadata()
    {
        var metadata = new EventMetadata
        {
            Name = "pedido.criado.v1", CausationId = Guid.NewGuid(), RecordedAt = Instante.AddMinutes(1)
        };
        var request = new RequestContext();
        request.SetTenant(new TenantId("tenant"));
        var evento = new PedidoCriado(PedidoId, Instante);
        var envelope = request.WrapEvent("pedido", PedidoId, 1, evento, metadata);
        await using (var context = NewContext())
            await new EFEventStore<TestContext>(context).AppendAsync(envelope, default);

        await using var leitura = NewContext();
        var lidos = new List<EventEnvelopeState>();
        await foreach (var item in new EFEventStore<TestContext>(leitura).LoadAsync("pedido", PedidoId, default))
            lidos.Add(item);

        var lido = Assert.Single(lidos);
        Assert.True(lido.Sequence > 0);
        Assert.Equal(envelope.Id, lido.Id);
        Assert.Equal(metadata.CausationId, lido.CausationId);
        Assert.Equal(metadata.RecordedAt, lido.RecordedAt);
        Assert.Equal(evento, EventTypes.Named(("pedido.criado.v1", typeof(PedidoCriado))).Read(lido).Unwrap());
    }

    private TestContext NewContext()
        => new(new DbContextOptionsBuilder<TestContext>().UseSqlite(_connection).Options);

    public sealed record PedidoCriado(Guid Id, DateTimeOffset Timestamp) : IEvent;

    public sealed class TestContext(DbContextOptions<TestContext> options) : EFDbContextWrapper(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<EventEnvelopeState>(b =>
            {
                b.HasKey(e => e.Sequence);
                b.Property(e => e.Sequence).ValueGeneratedOnAdd();
                b.Property(e => e.TenantId).HasConversion(t => t.Value, t => new TenantId(t));
                b.Property(e => e.Payload)
                    .HasConversion(p => p.GetRawText(), t => JsonDocument.Parse(t, default).RootElement);
            });
    }
}
