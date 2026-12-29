using Faturamento.Dominio;
using Microsoft.Extensions.Logging;

namespace Faturamento.Aplicacao;

/// <summary>Tenta os provedores na ordem em que foram registrados e fica com o primeiro que responder.</summary>
public sealed class EmissorBoletoComFailover(
    IEnumerable<IProvedorBoleto> provedores,
    ILogger<EmissorBoletoComFailover> log) : IEmissorBoleto
{
    public async Task<Boleto> EmitirAsync(PedidoBoleto pedido, CancellationToken ct)
    {
        foreach (var provedor in provedores)
        {
            try
            {
                return new Boleto(provedor.Nome, await provedor.EmitirAsync(pedido, ct));
            }
            catch (Exception erro) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(erro, "Provedor {Provedor} falhou na fatura {FaturaId}", provedor.Nome, pedido.FaturaId);
            }
        }

        throw new ProvedoresIndisponiveisException();
    }
}
