using Faturamento.Dominio;

namespace Faturamento.Aplicacao;

public interface IRepositorioContratos
{
    Task AdicionarAsync(Contrato contrato, CancellationToken ct);
    Task<Contrato?> ObterAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Contrato>> ListarFaturaveisAsync(CancellationToken ct);
    Task SalvarAsync(CancellationToken ct);
}

public interface IRepositorioFaturas
{
    /// <summary>Grava a fatura. Devolve false se o contrato já tem fatura na competência.</summary>
    Task<bool> TentarAdicionarAsync(Fatura fatura, CancellationToken ct);
    Task<Fatura?> ObterAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Fatura>> ListarAsync(Competencia competencia, CancellationToken ct);
    Task SalvarAsync(CancellationToken ct);
}

/// <param name="FaturaId">Serve de chave de idempotência no provedor.</param>
public sealed record PedidoBoleto(Guid FaturaId, string Cliente, Cnpj Cnpj, decimal Valor, DateOnly Vencimento);

/// <summary>Um banco ou intermediador capaz de emitir boletos.</summary>
public interface IProvedorBoleto
{
    string Nome { get; }
    Task<string> EmitirAsync(PedidoBoleto pedido, CancellationToken ct);
}

public interface IEmissorBoleto
{
    Task<Boleto> EmitirAsync(PedidoBoleto pedido, CancellationToken ct);
}

public sealed class ProvedoresIndisponiveisException()
    : Exception("Nenhum provedor de boleto respondeu.");
