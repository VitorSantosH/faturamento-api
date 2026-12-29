using Faturamento.Aplicacao;
using Faturamento.Dominio;
using Microsoft.Extensions.Logging.Abstractions;

namespace Faturamento.TestesUnidade;

public class EmissorBoletoComFailoverTests
{
    private static readonly PedidoBoleto Pedido =
        new(Guid.NewGuid(), "Cliente", Cnpj.Criar("11222333000181"), 100m, new DateOnly(2027, 1, 10));

    private static EmissorBoletoComFailover Emissor(params IProvedorBoleto[] provedores) =>
        new(provedores, NullLogger<EmissorBoletoComFailover>.Instance);

    [Fact]
    public async Task Usa_o_primeiro_e_nao_incomoda_o_segundo()
    {
        var reserva = new ProvedorFalso("B");
        var boleto = await Emissor(new ProvedorFalso("A"), reserva).EmitirAsync(Pedido, default);

        Assert.Equal("A", boleto.Provedor);
        Assert.Equal(0, reserva.Chamadas);
    }

    [Fact]
    public async Task Passa_para_o_segundo_quando_o_primeiro_cai()
    {
        var boleto = await Emissor(new ProvedorFalso("A") { ForaDoAr = true }, new ProvedorFalso("B"))
            .EmitirAsync(Pedido, default);

        Assert.Equal("B", boleto.Provedor);
    }

    [Fact]
    public async Task Avisa_quando_todos_caem() =>
        await Assert.ThrowsAsync<ProvedoresIndisponiveisException>(
            () => Emissor(new ProvedorFalso("A") { ForaDoAr = true }).EmitirAsync(Pedido, default));

    [Fact]
    public async Task Cancelamento_nao_vira_failover()
    {
        var reserva = new ProvedorFalso("B");
        var cancelado = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Emissor(new ProvedorFalso("A"), reserva).EmitirAsync(Pedido, cancelado));
        Assert.Equal(0, reserva.Chamadas);
    }
}

public class ServicoFaturamentoTests
{
    private static readonly Competencia Dezembro = new(2026, 12);
    private readonly ProvedorFalso _banco = new("A");
    private readonly RepositorioEmMemoria _repositorio = new();
    private readonly ServicoFaturamento _servico;

    public ServicoFaturamentoTests() => _servico = new ServicoFaturamento(
        _repositorio, _repositorio,
        new EmissorBoletoComFailover([_banco], NullLogger<EmissorBoletoComFailover>.Instance),
        NullLogger<ServicoFaturamento>.Instance);

    [Fact]
    public async Task Repetir_o_mes_nao_cobra_duas_vezes()
    {
        _repositorio.Contratos.Add(Exemplos.Contrato(50m, "ABC1D23"));

        Assert.Equal(new ResultadoFaturamento(1, 0, 0), await _servico.GerarAsync(Dezembro, default));
        Assert.Equal(new ResultadoFaturamento(0, 1, 0), await _servico.GerarAsync(Dezembro, default));
        Assert.Single(_repositorio.Faturas);
        Assert.Equal(1, _banco.Chamadas);
    }

    [Fact]
    public async Task Boleto_que_falhou_e_emitido_na_execucao_seguinte()
    {
        _repositorio.Contratos.Add(Exemplos.Contrato(50m, "ABC1D23"));

        _banco.ForaDoAr = true;
        Assert.Equal(new ResultadoFaturamento(1, 0, 1), await _servico.GerarAsync(Dezembro, default));

        _banco.ForaDoAr = false;
        Assert.Equal(new ResultadoFaturamento(0, 1, 0), await _servico.GerarAsync(Dezembro, default));
        Assert.Equal("A", Assert.Single(_repositorio.Faturas).Boleto?.Provedor);
    }

    [Fact]
    public async Task Fatura_criada_por_outra_execucao_nao_gera_boleto()
    {
        _repositorio.Contratos.Add(Exemplos.Contrato(50m, "ABC1D23"));
        _repositorio.SimularCorrida = true;

        Assert.Equal(new ResultadoFaturamento(0, 1, 0), await _servico.GerarAsync(Dezembro, default));
        Assert.Equal(0, _banco.Chamadas);
    }
}

internal sealed class ProvedorFalso(string nome) : IProvedorBoleto
{
    public string Nome => nome;
    public bool ForaDoAr { get; set; }
    public int Chamadas { get; private set; }

    public Task<string> EmitirAsync(PedidoBoleto pedido, CancellationToken ct)
    {
        Chamadas++;
        ct.ThrowIfCancellationRequested();
        return ForaDoAr ? throw new HttpRequestException("fora do ar") : Task.FromResult($"linha-{pedido.FaturaId}");
    }
}

internal sealed class RepositorioEmMemoria : IRepositorioContratos, IRepositorioFaturas
{
    public List<Contrato> Contratos { get; } = [];
    public List<Fatura> Faturas { get; } = [];
    public bool SimularCorrida { get; set; }

    public Task AdicionarAsync(Contrato contrato, CancellationToken ct)
    {
        Contratos.Add(contrato);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Contrato>> ListarFaturaveisAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Contrato>>(Contratos.Where(c => c.Ativo && c.Veiculos.Count > 0).ToList());

    public Task<bool> TentarAdicionarAsync(Fatura fatura, CancellationToken ct)
    {
        if (SimularCorrida) return Task.FromResult(false);
        Faturas.Add(fatura);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<Fatura>> ListarAsync(Competencia competencia, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Fatura>>(Faturas.Where(f => f.Competencia == competencia).ToList());

    Task<Contrato?> IRepositorioContratos.ObterAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Contratos.SingleOrDefault(c => c.Id == id));

    Task<Fatura?> IRepositorioFaturas.ObterAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Faturas.SingleOrDefault(f => f.Id == id));

    public Task SalvarAsync(CancellationToken ct) => Task.CompletedTask;
}
