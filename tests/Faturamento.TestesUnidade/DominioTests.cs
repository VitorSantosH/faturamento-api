using Faturamento.Dominio;

namespace Faturamento.TestesUnidade;

public class CnpjTests
{
    [Theory]
    [InlineData("11.222.333/0001-81", "11222333000181")]
    [InlineData("12.ABC.345/01DE-35", "12ABC34501DE35")]
    [InlineData("12abc34501de35", "12ABC34501DE35")]
    public void Aceita_numerico_e_alfanumerico(string texto, string esperado) =>
        Assert.Equal(esperado, Cnpj.Criar(texto).Valor);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("11222333000182")]
    [InlineData("12ABC34501DE36")]
    [InlineData("00000000000000")]
    [InlineData("1122233300018")]
    public void Recusa_invalido(string? texto) =>
        Assert.Throws<RegraDeNegocioException>(() => Cnpj.Criar(texto));
}

public class CompetenciaTests
{
    [Theory]
    [InlineData("2027-01", 31, "2027-02-28")]
    [InlineData("2028-01", 31, "2028-02-29")]
    [InlineData("2026-12", 10, "2027-01-10")]
    public void Vence_no_mes_seguinte_respeitando_o_tamanho_do_mes(string competencia, int dia, string esperado) =>
        Assert.Equal(DateOnly.Parse(esperado), Competencia.Criar(competencia).Vencimento(dia));

    [Theory]
    [InlineData(null)]
    [InlineData("2026-13")]
    [InlineData("12/2026")]
    public void Recusa_formato_invalido(string? texto) =>
        Assert.Throws<RegraDeNegocioException>(() => Competencia.Criar(texto));
}

public class ContratoTests
{
    [Fact]
    public void Valor_mensal_acompanha_a_frota()
    {
        var contrato = Exemplos.Contrato(valor: 49.90m, "ABC1D23", "ABC-1234");
        Assert.Equal(99.80m, contrato.ValorMensal);
    }

    [Theory]
    [InlineData("ABC-1D23")]
    [InlineData("abc1d23")]
    public void Recusa_a_mesma_placa_escrita_de_outro_jeito(string placa)
    {
        var contrato = Exemplos.Contrato(50m, "ABC1D23");
        Assert.Throws<RegraDeNegocioException>(() => contrato.AdicionarVeiculo(placa));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("AB12345")]
    public void Recusa_placa_invalida(string? placa) =>
        Assert.Throws<RegraDeNegocioException>(() => Exemplos.Contrato(50m).AdicionarVeiculo(placa));

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    [InlineData(10.001, 10)]
    [InlineData(10, 0)]
    [InlineData(10, 32)]
    public void Recusa_valor_ou_vencimento_invalido(double valor, int dia) =>
        Assert.Throws<RegraDeNegocioException>(
            () => new Contrato("Cliente", Cnpj.Criar("11222333000181"), (decimal)valor, dia));

    [Fact]
    public void Encerrado_nao_recebe_veiculo_nem_gera_fatura()
    {
        var contrato = Exemplos.Contrato(50m, "ABC1D23");
        contrato.Encerrar();

        Assert.Throws<RegraDeNegocioException>(() => contrato.AdicionarVeiculo("XYZ1234"));
        Assert.Throws<RegraDeNegocioException>(() => new Fatura(contrato, new Competencia(2026, 12)));
    }
}

public class FaturaTests
{
    private readonly Fatura _fatura = new(Exemplos.Contrato(50m, "ABC1D23"), new Competencia(2026, 12));

    [Fact]
    public void Paga_nao_pode_ser_cancelada_nem_paga_de_novo()
    {
        _fatura.Pagar(new DateOnly(2027, 1, 5));

        Assert.Equal(StatusFatura.Paga, _fatura.Status);
        Assert.Throws<RegraDeNegocioException>(_fatura.Cancelar);
        Assert.Throws<RegraDeNegocioException>(() => _fatura.Pagar(new DateOnly(2027, 1, 6)));
    }

    [Fact]
    public void Recebe_um_unico_boleto()
    {
        _fatura.RegistrarBoleto(new Boleto("Banco A", "123"));
        Assert.Throws<RegraDeNegocioException>(() => _fatura.RegistrarBoleto(new Boleto("Banco B", "456")));
    }

    [Fact]
    public void Cancelada_nao_recebe_boleto()
    {
        _fatura.Cancelar();
        Assert.Throws<RegraDeNegocioException>(() => _fatura.RegistrarBoleto(new Boleto("Banco A", "123")));
    }
}

internal static class Exemplos
{
    public static Contrato Contrato(decimal valor, params string[] placas)
    {
        var contrato = new Contrato("Transportes Exemplo", Cnpj.Criar("11222333000181"), valor, 10);
        foreach (var placa in placas) contrato.AdicionarVeiculo(placa);
        return contrato;
    }
}
