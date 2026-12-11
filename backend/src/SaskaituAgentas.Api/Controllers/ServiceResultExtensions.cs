using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

internal static class ServiceResultExtensions
{
    public static ActionResult ToProblem<T>(this ControllerBase controller, ServiceResult<T> result) =>
        result.Error switch
        {
            ServiceError.NotFound => controller.Problem(result.Message, statusCode: StatusCodes.Status404NotFound),
            ServiceError.Conflict => controller.Problem(result.Message, statusCode: StatusCodes.Status409Conflict),
            ServiceError.Validation => controller.Problem(result.Message, statusCode: StatusCodes.Status400BadRequest),
            ServiceError.Unauthorized => controller.Problem(result.Message, statusCode: StatusCodes.Status401Unauthorized),
            ServiceError.Forbidden => controller.Problem(result.Message, statusCode: StatusCodes.Status403Forbidden),
            ServiceError.TooManyRequests => controller.Problem(result.Message, statusCode: StatusCodes.Status429TooManyRequests),
            ServiceError.Unavailable => controller.Problem(result.Message, statusCode: StatusCodes.Status503ServiceUnavailable),
            _ => controller.Problem(result.Message),
        };
}
