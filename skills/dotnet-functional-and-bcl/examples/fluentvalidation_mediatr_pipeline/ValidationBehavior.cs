using ErrorOr;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Example.InvoicePipeline;

internal sealed class ValidationBehavior<TRequest, TResult>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, ErrorOr<TResult>>
    where TRequest : IRequest<ErrorOr<TResult>>
{
    public async Task<ErrorOr<TResult>> Handle(
        TRequest request,
        RequestHandlerDelegate<ErrorOr<TResult>> next,
        CancellationToken ct)
    {
        IValidator<TRequest>[] active = [.. validators];
        if (active.Length == 0)
        {
            return await next().ConfigureAwait(false);
        }

        var context = new ValidationContext<TRequest>(request);
        List<Error> errors = [];

        foreach (IValidator<TRequest> validator in active)
        {
            ValidationResult result = await validator.ValidateAsync(context, ct).ConfigureAwait(false);
            if (!result.IsValid)
            {
                foreach (ValidationFailure failure in result.Errors)
                {
                    errors.Add(Error.Validation(failure.PropertyName, failure.ErrorMessage));
                }
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return await next().ConfigureAwait(false);
    }
}
