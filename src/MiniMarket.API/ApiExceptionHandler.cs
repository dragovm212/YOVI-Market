using MiniMarket.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace MiniMarket.API;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, message) = exception switch
        {
            DbUpdateConcurrencyException => (409, "Conflicto de inventario", "Otro cambio modificó el inventario. Actualiza la página y vuelve a intentar."),
            BadHttpRequestException { StatusCode: 400 } => (400, "Solicitud inválida", "Revisa el formato de los datos enviados."),
            ArgumentOutOfRangeException => (400, "Dato fuera de rango", "Revisa los valores ingresados."),
            ArgumentException error => (400, "Datos inválidos", error.Message),
            OperationConflictException error => (409, "Conflicto de operación", error.Message),
            _ => (500, "Error interno", "Ocurrió un error al procesar la operación.")
        };

        if (status == 500)
            logger.LogError(exception, "Error en {RequestPath}", context.Request.Path);

        await Results.Problem(statusCode: status, title: title, detail: message,
            extensions: new Dictionary<string, object?> { ["message"] = message }).ExecuteAsync(context);
        return true;
    }
}
