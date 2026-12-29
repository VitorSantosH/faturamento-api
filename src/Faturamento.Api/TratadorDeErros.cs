using Faturamento.Dominio;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Faturamento.Api;

/// <summary>Traduz erros esperados para ProblemDetails; o resto segue como 500, sem vazar detalhes.</summary>
public sealed class TratadorDeErros(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception erro, CancellationToken ct)
    {
        var (status, detalhe) = erro switch
        {
            RegraDeNegocioException => (StatusCodes.Status422UnprocessableEntity, erro.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "O registro foi alterado por outra operação. Tente de novo."),
            _ => (0, ""),
        };

        if (status == 0)
            return false;

        http.Response.StatusCode = status;

        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = erro,
            ProblemDetails = new ProblemDetails { Status = status, Detail = detalhe },
        });
    }
}
