using System.Text.RegularExpressions;

namespace Faturamento.Dominio;

public sealed partial class Contrato
{
    private readonly List<Veiculo> _veiculos = [];

    public Guid Id { get; private set; }
    public string Cliente { get; private set; } = null!;
    public Cnpj Cnpj { get; private set; } = null!;
    public decimal ValorPorVeiculo { get; private set; }
    public int DiaVencimento { get; private set; }
    public bool Ativo { get; private set; }
    public IReadOnlyCollection<Veiculo> Veiculos => _veiculos.AsReadOnly();

    private Contrato() { } // usado pelo EF Core

    public Contrato(string? cliente, Cnpj cnpj, decimal valorPorVeiculo, int diaVencimento)
    {
        if (string.IsNullOrWhiteSpace(cliente) || cliente.Trim().Length > 200)
            throw new RegraDeNegocioException("Informe o nome do cliente, com até 200 caracteres.");
        if (valorPorVeiculo is <= 0 or > 1_000_000 || decimal.Round(valorPorVeiculo, 2) != valorPorVeiculo)
            throw new RegraDeNegocioException("O valor por veículo deve ser positivo, de até 1 milhão, com no máximo 2 casas decimais.");
        if (diaVencimento is < 1 or > 31)
            throw new RegraDeNegocioException("O dia de vencimento deve estar entre 1 e 31.");

        Id = Guid.NewGuid();
        Cliente = cliente.Trim();
        Cnpj = cnpj;
        ValorPorVeiculo = valorPorVeiculo;
        DiaVencimento = diaVencimento;
        Ativo = true;
    }

    public decimal ValorMensal => ValorPorVeiculo * _veiculos.Count;

    public void AdicionarVeiculo(string? placa)
    {
        if (!Ativo)
            throw new RegraDeNegocioException("Contrato encerrado não recebe veículos.");

        var normalizada = (placa ?? "").Replace("-", "").Trim().ToUpperInvariant();

        if (!FormatoPlaca().IsMatch(normalizada))
            throw new RegraDeNegocioException("Placa inválida.");
        if (_veiculos.Any(v => v.Placa == normalizada))
            throw new RegraDeNegocioException("Este veículo já está no contrato.");

        _veiculos.Add(new Veiculo(normalizada));
    }

    public void Encerrar() => Ativo = false;

    // formato antigo (ABC1234) e Mercosul (ABC1D23)
    [GeneratedRegex("^[A-Z]{3}[0-9][A-Z0-9][0-9]{2}$")]
    private static partial Regex FormatoPlaca();
}

public sealed class Veiculo
{
    public Guid Id { get; private set; }
    public string Placa { get; private set; } = null!;

    private Veiculo() { } // usado pelo EF Core

    internal Veiculo(string placa)
    {
        Id = Guid.NewGuid();
        Placa = placa;
    }
}
