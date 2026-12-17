using System.Runtime.CompilerServices;

namespace Funca.Abstractions.Containers;

/// <summary>
///     Railway combinators for asynchronous pipelines.
///     <para>
///         Sync-named operations (<c>Map</c>, <c>Bind</c>, <c>Ensure</c>, <c>Tap</c>, <c>Match</c>) receive synchronous
///         functions and continue an awaited result. <c>*Async</c> operations receive functions that return
///         <see cref="ValueTask{TResult}" /> or <see cref="Task{TResult}" />. Every pipeline returns a
///         <see cref="ValueTask{TResult}" />, so it can be awaited once at the end.
///     </para>
///     <para>
///         Overloads taking <see cref="Task" />-returning functions have higher overload priority, so an
///         <c>async</c> lambda (valid for both delegate shapes) binds to them without ambiguity.
///     </para>
/// </summary>
public static class ResultAsyncModule
{
    private const string NotInitialized = "The result must be initialized.";
    private const string BinderNotInitialized = "The binder returned an uninitialized result.";

    extension<T>(Result<T> result)
    {
        public async ValueTask<Result<TOut>> MapAsync<TOut>(Func<T, ValueTask<TOut>> mapper)
        {
            ArgumentNullException.ThrowIfNull(mapper);

            if (result.IsFail(out var errors))
                return errors;

            return Result<TOut>.Ok(await mapper(SuccessValue(result)).ConfigureAwait(false));
        }

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<TOut>> MapAsync<TOut>(Func<T, Task<TOut>> mapper)
        {
            ArgumentNullException.ThrowIfNull(mapper);

            return result.MapAsync(value => new ValueTask<TOut>(mapper(value)));
        }

        public async ValueTask<Result<TOut>> BindAsync<TOut>(Func<T, ValueTask<Result<TOut>>> binder)
        {
            ArgumentNullException.ThrowIfNull(binder);

            if (result.IsFail(out var errors))
                return errors;

            var bound = await binder(SuccessValue(result)).ConfigureAwait(false);

            return bound.HasValue ? bound : throw new InvalidOperationException(BinderNotInitialized);
        }

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<TOut>> BindAsync<TOut>(Func<T, Task<Result<TOut>>> binder)
        {
            ArgumentNullException.ThrowIfNull(binder);

            return result.BindAsync(value => new ValueTask<Result<TOut>>(binder(value)));
        }

        public async ValueTask<Result<T>> EnsureAsync(Func<T, ValueTask<bool>> predicate, Error error)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            if (result.IsFail(out _))
                return result;

            return await predicate(SuccessValue(result)).ConfigureAwait(false)
                ? result
                : Result<T>.Fail(error);
        }

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<T>> EnsureAsync(Func<T, Task<bool>> predicate, Error error)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            return result.EnsureAsync(value => new ValueTask<bool>(predicate(value)), error);
        }

        public async ValueTask<Result<T>> TapAsync(Func<T, ValueTask> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (result.IsFail(out _))
                return result;

            await action(SuccessValue(result)).ConfigureAwait(false);

            return result;
        }

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<T>> TapAsync(Func<T, Task> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            return result.TapAsync(value => new ValueTask(action(value)));
        }
    }

    extension<T>(ValueTask<Result<T>> task)
    {
        public async ValueTask<Result<TOut>> Map<TOut>(Func<T, TOut> mapper)
            => (await task.ConfigureAwait(false)).Map(mapper);

        public async ValueTask<Result<TOut>> Bind<TOut>(Func<T, Result<TOut>> binder)
            => (await task.ConfigureAwait(false)).Bind(binder);

        public async ValueTask<Result<T>> Ensure(Func<T, bool> predicate, Error error)
            => (await task.ConfigureAwait(false)).Ensure(predicate, error);

        public async ValueTask<Result<T>> Tap(Action<T> action)
            => (await task.ConfigureAwait(false)).Tap(action);

        public async ValueTask<Result<T>> Recover(Func<ErrorCollection, Result<T>> recovery)
            => (await task.ConfigureAwait(false)).Recover(recovery);

        public async ValueTask<TOut> Match<TOut>(Func<T, TOut> onSuccess, Func<ErrorCollection, TOut> onFailure)
            => (await task.ConfigureAwait(false)).Match(onSuccess, onFailure);

        public async ValueTask<Result<TOut>> MapAsync<TOut>(Func<T, ValueTask<TOut>> mapper)
            => await (await task.ConfigureAwait(false)).MapAsync(mapper).ConfigureAwait(false);

        [OverloadResolutionPriority(1)]
        public async ValueTask<Result<TOut>> MapAsync<TOut>(Func<T, Task<TOut>> mapper)
            => await (await task.ConfigureAwait(false)).MapAsync(mapper).ConfigureAwait(false);

        public async ValueTask<Result<TOut>> BindAsync<TOut>(Func<T, ValueTask<Result<TOut>>> binder)
            => await (await task.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

        [OverloadResolutionPriority(1)]
        public async ValueTask<Result<TOut>> BindAsync<TOut>(Func<T, Task<Result<TOut>>> binder)
            => await (await task.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

        public async ValueTask<Result<T>> EnsureAsync(Func<T, ValueTask<bool>> predicate, Error error)
            => await (await task.ConfigureAwait(false)).EnsureAsync(predicate, error).ConfigureAwait(false);

        [OverloadResolutionPriority(1)]
        public async ValueTask<Result<T>> EnsureAsync(Func<T, Task<bool>> predicate, Error error)
            => await (await task.ConfigureAwait(false)).EnsureAsync(predicate, error).ConfigureAwait(false);

        public async ValueTask<Result<T>> TapAsync(Func<T, ValueTask> action)
            => await (await task.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

        [OverloadResolutionPriority(1)]
        public async ValueTask<Result<T>> TapAsync(Func<T, Task> action)
            => await (await task.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);
    }

    extension<T>(Task<Result<T>> task)
    {
        public ValueTask<Result<TOut>> Map<TOut>(Func<T, TOut> mapper)
            => new ValueTask<Result<T>>(task).Map(mapper);

        public ValueTask<Result<TOut>> Bind<TOut>(Func<T, Result<TOut>> binder)
            => new ValueTask<Result<T>>(task).Bind(binder);

        public ValueTask<Result<T>> Ensure(Func<T, bool> predicate, Error error)
            => new ValueTask<Result<T>>(task).Ensure(predicate, error);

        public ValueTask<Result<T>> Tap(Action<T> action)
            => new ValueTask<Result<T>>(task).Tap(action);

        public ValueTask<Result<T>> Recover(Func<ErrorCollection, Result<T>> recovery)
            => new ValueTask<Result<T>>(task).Recover(recovery);

        public ValueTask<TOut> Match<TOut>(Func<T, TOut> onSuccess, Func<ErrorCollection, TOut> onFailure)
            => new ValueTask<Result<T>>(task).Match(onSuccess, onFailure);

        public ValueTask<Result<TOut>> MapAsync<TOut>(Func<T, ValueTask<TOut>> mapper)
            => new ValueTask<Result<T>>(task).MapAsync(mapper);

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<TOut>> MapAsync<TOut>(Func<T, Task<TOut>> mapper)
            => new ValueTask<Result<T>>(task).MapAsync(mapper);

        public ValueTask<Result<TOut>> BindAsync<TOut>(Func<T, ValueTask<Result<TOut>>> binder)
            => new ValueTask<Result<T>>(task).BindAsync(binder);

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<TOut>> BindAsync<TOut>(Func<T, Task<Result<TOut>>> binder)
            => new ValueTask<Result<T>>(task).BindAsync(binder);

        public ValueTask<Result<T>> EnsureAsync(Func<T, ValueTask<bool>> predicate, Error error)
            => new ValueTask<Result<T>>(task).EnsureAsync(predicate, error);

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<T>> EnsureAsync(Func<T, Task<bool>> predicate, Error error)
            => new ValueTask<Result<T>>(task).EnsureAsync(predicate, error);

        public ValueTask<Result<T>> TapAsync(Func<T, ValueTask> action)
            => new ValueTask<Result<T>>(task).TapAsync(action);

        [OverloadResolutionPriority(1)]
        public ValueTask<Result<T>> TapAsync(Func<T, Task> action)
            => new ValueTask<Result<T>>(task).TapAsync(action);
    }

    /// <summary>Reads the success value after the failure case was handled; rejects uninitialized results.</summary>
    static private T SuccessValue<T>(Result<T> result)
        => result.IsOk(out var success)
            ? success.Value
            : throw new InvalidOperationException(NotInitialized);
}
