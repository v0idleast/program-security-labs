using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using StudyForge.Application.Documents;

namespace StudyForge.Api.Filters;

/// <summary>
/// Reads the multipart form before model binding so that a body over the size limit becomes a clear
/// <c>413 Payload Too Large</c> problem ("The file is larger than 10 MB.") instead of a generic model-binding
/// error. Runs after <see cref="RequestFormLimitsAttribute"/> (order 900), which sets the form limits.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UploadSizeGuardAttribute : Attribute, IAsyncResourceFilter, IOrderedFilter
{
    public int Order => 1000;

    /// <summary>What the student is told.</summary>
    public string Message { get; init; } = DocumentService.TooLargeMessage;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (request.HasFormContentType)
        {
            try
            {
                await request.ReadFormAsync(context.HttpContext.RequestAborted);
            }
            catch (Exception ex) when (ex is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } or InvalidDataException)
            {
                context.Result = new ObjectResult(new ProblemDetails
                {
                    Status = StatusCodes.Status413PayloadTooLarge,
                    Title = "Payload too large",
                    Detail = Message,
                })
                { StatusCode = StatusCodes.Status413PayloadTooLarge };
                return;
            }
        }

        await next();
    }
}
