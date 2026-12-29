using Faturamento.Aplicacao;

namespace Faturamento.Infra;

public sealed class ProvedorSimuladoOpcoes
{
    public string Nome { get; init; } = "";
    public bool Disponivel { get; init; } = true;
}

/// <summary>
/// Faz o papel de um banco sem sair da máquina. A linha digitável depende só
/// da fatura: repetir o pedido devolve o mesmo boleto, como faria um banco que
/// respeita a chave de idempotência.
/// </summary>
public sealed class ProvedorBoletoSimulado(ProvedorSimuladoOpcoes opcoes) : IProvedorBoleto
{
    public string Nome => opcoes.Nome;

    public Task<string> EmitirAsync(PedidoBoleto pedido, CancellationToken ct)
    {
        if (!opcoes.Disponivel)
            throw new HttpRequestException($"{Nome} está fora do ar (simulado).");

        return Task.FromResult($"SIMULADO-{pedido.FaturaId:N}");
    }
}
