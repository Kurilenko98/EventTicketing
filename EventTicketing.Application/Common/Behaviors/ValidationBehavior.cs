using FluentValidation;
using MediatR;

namespace EventTicketing.Application.Common.Behaviors
{
    /// <summary>
    /// MediatR pipeline behavior that validates incoming requests using all
    /// registered <see cref="IValidator{T}"/> implementations. If any
    /// validation errors are found, a <see cref="ValidationException"/> is
    /// thrown, short-circuiting the pipeline.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <typeparam name="TResponse">The type of the response.</typeparam>
    public class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        private readonly IEnumerable<IValidator<TRequest>> _validators;

        /// <summary>
        /// Initializes a new instance with the validators resolved from DI.
        /// </summary>
        /// <param name="validators">All registered validators for the request type.</param>
        public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
        {
            _validators = validators;
        }

        /// <summary>
        /// Executes all validators and, if any fail, throws a
        /// <see cref="ValidationException"/> containing the aggregated errors.
        /// Otherwise, calls the next delegate in the pipeline.
        /// </summary>
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            if (_validators.Any())
            {
                var context = new ValidationContext<TRequest>(request);
                var validationResults = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)));
                var failures = validationResults.SelectMany(r => r.Errors).Where(f => f != null).ToList();
                if (failures.Count != 0)
                    throw new ValidationException(failures);
            }
            return await next();
        }
    }
}