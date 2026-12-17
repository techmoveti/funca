using Funca.Abstractions.Containers;

namespace Funca.Abstractions.Tests.Containers;

public sealed class ResultAsyncTests
{
    static private readonly Error Existing = Error.Invalid("existing", "Existing failure");

    static private T Never<T>() => throw new InvalidOperationException("The step must not run.");

    [Fact]
    public async Task Pipeline_mixes_sync_and_async_steps_and_awaits_once()
    {
        List<string> calls = [];

        var result = await Result<int>.Ok(20)
            .EnsureAsync(value => new ValueTask<bool>(value > 0), Error.Invalid("number", "Must be positive"))
            .MapAsync(value => Task.FromResult(value + 1))
            .Bind(value => Result<int>.Ok(value * 2))
            .TapAsync(value =>
            {
                calls.Add($"tap:{value}");

                return ValueTask.CompletedTask;
            })
            .BindAsync(value => Task.FromResult(Result<string>.Ok(value.ToString())))
            .Map(text => $"#{text}");

        Assert.Equal("#42", result.Unwrap());
        Assert.Equal(new[] { "tap:42" }, calls);
    }

    [Fact]
    public async Task Failure_short_circuits_every_later_step()
    {
        var result = await Result<int>.Fail(Existing)
            .MapAsync(_ => Never<ValueTask<int>>())
            .BindAsync(_ => Never<ValueTask<Result<int>>>())
            .EnsureAsync(_ => Never<ValueTask<bool>>(), Error.Failure())
            .TapAsync(_ => Never<ValueTask>())
            .Map<int>(_ => throw new InvalidOperationException())
            .Bind<int>(_ => throw new InvalidOperationException())
            .Ensure(_ => throw new InvalidOperationException(), Error.Failure())
            .Tap(_ => throw new InvalidOperationException());

        Assert.True(result.IsFail(out var errors));
        Assert.Equal(Existing, Assert.Single(errors.Errors));
    }

    [Fact]
    public async Task EnsureAsync_returns_the_given_error_when_the_predicate_fails()
    {
        var error = Error.Conflict("Versao", "Stale version");

        var result = await Result<int>.Ok(1).EnsureAsync(_ => Task.FromResult(false), error);

        Assert.True(result.IsFail(out var errors));
        Assert.Equal(error, Assert.Single(errors.Errors));
    }

    [Fact]
    public async Task BindAsync_propagates_a_failure_returned_by_the_binder()
    {
        var result = await Result<int>.Ok(1)
            .BindAsync(_ => new ValueTask<Result<string>>(Result<string>.Fail(Existing)))
            .Map(text => text.Length);

        Assert.True(result.IsFail(out var errors));
        Assert.Equal(Existing, Assert.Single(errors.Errors));
    }

    [Fact]
    public async Task BindAsync_rejects_an_uninitialized_result_from_the_binder()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await Result<int>.Ok(1).BindAsync(_ => new ValueTask<Result<string>>(default(Result<string>))));
    }

    [Fact]
    public async Task Async_operations_reject_an_uninitialized_source()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await default(Result<int>).MapAsync(value => new ValueTask<int>(value)));
    }

    [Fact]
    public async Task Async_lambdas_resolve_to_the_task_overload()
    {
        var result = await Result<int>.Ok(1)
            .BindAsync(async value =>
            {
                await Task.Yield();

                return Result<int>.Ok(value + 1);
            })
            .TapAsync(async _ => await Task.Yield());

        Assert.Equal(2, result.Unwrap());
    }

    [Fact]
    public async Task Task_sources_continue_the_pipeline()
    {
        static Task<Result<int>> Load() => Task.FromResult(Result<int>.Ok(5));

        var text = await Load()
            .Ensure(value => value > 0, Error.Invalid("number", "Must be positive"))
            .MapAsync(value => new ValueTask<int>(value * 2))
            .Match(value => $"ok:{value}", errors => $"fail:{errors.Errors.Length}");

        Assert.Equal("ok:10", text);
    }

    [Fact]
    public async Task Match_on_a_failed_pipeline_runs_the_failure_branch()
    {
        var text = await Result<int>.Ok(1)
            .EnsureAsync(_ => new ValueTask<bool>(false), Existing)
            .Match(_ => "ok", errors => errors.Errors[0].Message);

        Assert.Equal("Existing failure", text);
    }

    [Fact]
    public async Task Recover_replaces_a_failure_in_an_async_pipeline()
    {
        var result = await Result<int>.Ok(1)
            .BindAsync(_ => Task.FromResult(Result<int>.Fail(Existing)))
            .Recover(_ => Result<int>.Ok(0));

        Assert.Equal(0, result.Unwrap());
    }

    [Fact]
    public void Conflict_factories_create_conflict_errors()
    {
        Assert.Equal(new Error(null, ErrorType.Conflict, "conflict"), Error.Conflict());
        Assert.Equal(new Error("Versao", ErrorType.Conflict, "Stale"), Error.Conflict("Versao", "Stale"));
    }
}
