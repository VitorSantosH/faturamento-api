using Faturamento.Dominio;
using Microsoft.Extensions.Logging;

namespace Faturamento.Aplicacao;

public sealed record ResultadoFaturamento(int Geradas, int JaExistentes, int BoletosPendentes);

public sealed class ServicoFaturamento(
    IRepositorioContratos contratos,
    IRepositorioFaturas faturas,
    IEmissorBoleto emissor,
    ILogger<ServicoFaturamento> log)
{
    /// <summary>
    /// Fatura todos os contratos ativos do mês. Pode ser repetido sem cobrar
    /// duas vezes: quem já tem fatura é mantido, e só o boleto que faltou é
    /// tentado de novo.
    /// </summary>
    public async Task<ResultadoFaturamento> GerarAsync(Competencia competencia, CancellationToken ct)
    {
        var existentes = (await faturas.ListarAsync(competencia, ct)).ToDictionary(f => f.ContratoId);
        int geradas = 0, jaExistentes = 0, pendentes = 0;

        foreach (var contrato in await contratos.ListarFaturaveisAsync(ct))
        {
            if (existentes.TryGetValue(contrato.Id, out var fatura))
            {
                jaExistentes++;
            }
            else
            {
                // grava antes de emitir: o índice único reserva a competência,
                // e o Id da fatura vira a chave de idempotência no provedor
                fatura = new Fatura(contrato, competencia);

                if (!await faturas.TentarAdicionarAsync(fatura, ct))
                {
                    jaExistentes++;
                    continue;
                }

                geradas++;
            }

            if (fatura.AguardaBoleto && !await EmitirBoletoAsync(contrato, fatura, ct))
                pendentes++;
        }

        log.LogInformation(
            "Competência {Competencia}: {Geradas} geradas, {JaExistentes} já existentes, {Pendentes} sem boleto",
            competencia, geradas, jaExistentes, pendentes);

        return new ResultadoFaturamento(geradas, jaExistentes, pendentes);
    }

    private async Task<bool> EmitirBoletoAsync(Contrato contrato, Fatura fatura, CancellationToken ct)
    {
        try
        {
            var pedido = new PedidoBoleto(fatura.Id, contrato.Cliente, contrato.Cnpj, fatura.Valor, fatura.Vencimento);
            fatura.RegistrarBoleto(await emissor.EmitirAsync(pedido, ct));
            await faturas.SalvarAsync(ct);
            return true;
        }
        catch (ProvedoresIndisponiveisException)
        {
            log.LogError("Fatura {FaturaId} ficou sem boleto; a próxima execução tenta de novo", fatura.Id);
            return false;
        }
    }
}
