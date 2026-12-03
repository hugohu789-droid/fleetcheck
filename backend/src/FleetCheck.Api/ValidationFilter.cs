using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace FleetCheck.Api;

/// <summary>
/// Runs the FluentValidation validator for each action argument that has one, and returns 400 with
/// problem details listing the fields when it fails (docs/backend.md, Validation). Runs after model
/// binding and before the action, so handlers only ever see valid requests.
/// </summary>
internal sealed class ValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null
                || services.GetService(typeof(IValidator<>).MakeGenericType(argument.GetType())) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var error in result.Errors)
            {
                context.ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }
        }

        if (!context.ModelState.IsValid)
        {
            var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
            context.Result = new BadRequestObjectResult(factory.CreateValidationProblemDetails(context.HttpContext, context.ModelState))
            {
                ContentTypes = { "application/problem+json" },
            };
            return;
        }

        await next();
    }
}
