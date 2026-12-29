using Faturamento.Aplicacao;
using Faturamento.Dominio;

namespace Faturamento.Api;

public sealed record NovoContrato(string? Cliente, string? Cnpj, decimal ValorPorVeiculo, int DiaVencimento);
public sealed record NovoVeiculo(string? Placa);
public sealed record PedidoFaturamento(string? Competencia);
public sealed record PedidoPagamento(DateOnly Data);

public sealed record ContratoResposta(
    Guid Id, string Cliente, string Cnpj, decimal ValorPorVeiculo, int DiaVencimento, bool Ativo,
    decimal ValorMensal, IEnumerable<string> Placas)
{
    public static ContratoResposta De(Contrato c) => new(
        c.Id, c.Cliente, c.Cnpj.Valor, c.ValorPorVeiculo, c.DiaVencimento, c.Ativo,
        c.ValorMensal, c.Veiculos.Select(v => v.Placa).Order());
}

public sealed record FaturaResposta(
    Guid Id, Guid ContratoId, string Competencia, decimal Valor, DateOnly Vencimento, string Status,
    DateOnly? PagaEm, string? Provedor, string? LinhaDigitavel)
{
    public static FaturaResposta De(Fatura f) => new(
        f.Id, f.ContratoId, f.Competencia.ToString(), f.Valor, f.Vencimento, f.Status.ToString(),
        f.PagaEm, f.Boleto?.Provedor, f.Boleto?.LinhaDigitavel);
}

public static class Rotas
{
    public static void MapContratos(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/contratos").WithTags("Contratos");

        grupo.MapPost("/", async (NovoContrato pedido, IRepositorioContratos contratos, CancellationToken ct) =>
        {
            var contrato = new Contrato(
                pedido.Cliente, Cnpj.Criar(pedido.Cnpj), pedido.ValorPorVeiculo, pedido.DiaVencimento);
            await contratos.AdicionarAsync(contrato, ct);
            return Results.Created($"/contratos/{contrato.Id}", ContratoResposta.De(contrato));
        }).Produces<ContratoResposta>(StatusCodes.Status201Created);

        grupo.MapGet("/{id:guid}", (Guid id, IRepositorioContratos contratos, CancellationToken ct) =>
            ComContrato(id, contratos, _ => { }, ct)).Produces<ContratoResposta>();

        grupo.MapPost("/{id:guid}/veiculos",
            (Guid id, NovoVeiculo pedido, IRepositorioContratos contratos, CancellationToken ct) =>
                ComContrato(id, contratos, c => c.AdicionarVeiculo(pedido.Placa), ct)).Produces<ContratoResposta>();

        grupo.MapPost("/{id:guid}/encerramento", (Guid id, IRepositorioContratos contratos, CancellationToken ct) =>
            ComContrato(id, contratos, c => c.Encerrar(), ct)).Produces<ContratoResposta>();
    }

    public static void MapFaturas(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/faturas").WithTags("Faturas");

        app.MapPost("/faturamentos", (PedidoFaturamento pedido, ServicoFaturamento servico, CancellationToken ct) =>
            servico.GerarAsync(Competencia.Criar(pedido.Competencia), ct)).WithTags("Faturas");

        grupo.MapGet("/", async (string? competencia, IRepositorioFaturas faturas, CancellationToken ct) =>
            (await faturas.ListarAsync(Competencia.Criar(competencia), ct)).Select(FaturaResposta.De));

        grupo.MapPost("/{id:guid}/pagamento",
            (Guid id, PedidoPagamento pedido, IRepositorioFaturas faturas, CancellationToken ct) =>
                ComFatura(id, faturas, f => f.Pagar(pedido.Data), ct)).Produces<FaturaResposta>();

        grupo.MapPost("/{id:guid}/cancelamento", (Guid id, IRepositorioFaturas faturas, CancellationToken ct) =>
            ComFatura(id, faturas, f => f.Cancelar(), ct)).Produces<FaturaResposta>();
    }

    private static async Task<IResult> ComContrato(
        Guid id, IRepositorioContratos contratos, Action<Contrato> acao, CancellationToken ct)
    {
        if (await contratos.ObterAsync(id, ct) is not { } contrato)
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: "Contrato não encontrado.");

        acao(contrato);
        await contratos.SalvarAsync(ct);
        return Results.Ok(ContratoResposta.De(contrato));
    }

    private static async Task<IResult> ComFatura(
        Guid id, IRepositorioFaturas faturas, Action<Fatura> acao, CancellationToken ct)
    {
        if (await faturas.ObterAsync(id, ct) is not { } fatura)
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: "Fatura não encontrada.");

        acao(fatura);
        await faturas.SalvarAsync(ct);
        return Results.Ok(FaturaResposta.De(fatura));
    }
}
