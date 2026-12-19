using Funca.Abstractions.Containers;
using Funca.Abstractions.Data.EF;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Funca.Abstractions.Tests.Data;

public sealed class EFDbContextWrapperTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await using var context = NewContext();
        await context.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    [Fact]
    public async Task Success_saves_and_commits()
    {
        await using var context = NewContext();

        var result = await context.ExecuteTransactionAsync(_ =>
        {
            context.Items.Add(new Item { Name = "ok" });

            return ValueTask.FromResult(Result<string>.Ok("ok"));
        });

        Assert.Equal("ok", result.Unwrap());
        Assert.Equal(1, await CountAsync());
    }

    [Fact]
    public async Task Failure_rolls_back_even_after_save()
    {
        await using var context = NewContext();
        var error = Error.Conflict("Version", "Changed");

        var result = await context.ExecuteTransactionAsync(async ct =>
        {
            context.Items.Add(new Item { Name = "discarded" });
            await context.SaveChangesAsync(ct);

            return Result<string>.Fail(error);
        });

        Assert.True(result.IsFail(out var errors));
        Assert.Equal(new[] { error }, errors.Errors);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task Joins_active_transaction_without_committing()
    {
        await using var context = NewContext();
        await using var outer = await context.Database.BeginTransactionAsync();

        var result = await context.ExecuteTransactionAsync(async ct =>
        {
            context.Items.Add(new Item { Name = "inner" });
            await context.SaveChangesAsync(ct);

            return Result<int>.Ok(1);
        });

        Assert.Equal(1, result.Unwrap());
        Assert.Same(outer, context.Database.CurrentTransaction);

        await outer.RollbackAsync();
        Assert.Equal(0, await CountAsync());
    }

    private TestContext NewContext()
        => new(new DbContextOptionsBuilder<TestContext>().UseSqlite(_connection).Options);

    private async Task<int> CountAsync()
    {
        await using var context = NewContext();

        return await context.Items.CountAsync();
    }

    internal sealed class Item
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    internal sealed class TestContext(DbContextOptions<TestContext> options) : EFDbContextWrapper(options)
    {
        public DbSet<Item> Items => Set<Item>();
    }
}
