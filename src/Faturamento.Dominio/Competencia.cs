using System.Globalization;

namespace Faturamento.Dominio;

/// <summary>Mês de referência da cobrança, no formato AAAA-MM.</summary>
public readonly record struct Competencia
{
    public int Ano { get; }
    public int Mes { get; }

    public Competencia(int ano, int mes)
    {
        if (ano is < 2000 or > 2100 || mes is < 1 or > 12)
            throw new RegraDeNegocioException("Competência inválida.");

        Ano = ano;
        Mes = mes;
    }

    public static Competencia Criar(string? texto) =>
        DateOnly.TryParseExact(texto, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data)
            ? new Competencia(data.Year, data.Month)
            : throw new RegraDeNegocioException("Competência inválida. Use o formato AAAA-MM.");

    /// <summary>A cobrança vence no mês seguinte; dia 31 vira o último dia de um mês curto.</summary>
    public DateOnly Vencimento(int dia)
    {
        var seguinte = new DateOnly(Ano, Mes, 1).AddMonths(1);
        var ultimoDia = DateTime.DaysInMonth(seguinte.Year, seguinte.Month);
        return new DateOnly(seguinte.Year, seguinte.Month, Math.Min(dia, ultimoDia));
    }

    public override string ToString() => $"{Ano:D4}-{Mes:D2}";
}
