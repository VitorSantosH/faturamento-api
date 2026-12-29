namespace Faturamento.Dominio;

/// <summary>
/// CNPJ validado, guardado sem pontuação. Aceita o formato numérico e o
/// alfanumérico: nos dois, cada caractere vale o seu código ASCII menos 48.
/// </summary>
public sealed record Cnpj
{
    private static readonly int[] Pesos = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    public string Valor { get; }

    private Cnpj(string valor) => Valor = valor;

    public static Cnpj Criar(string? texto)
    {
        var limpo = new string((texto ?? "").Where(c => c is not ('.' or '/' or '-' or ' ')).ToArray())
            .ToUpperInvariant();

        if (!Valido(limpo))
            throw new RegraDeNegocioException("CNPJ inválido.");

        return new Cnpj(limpo);
    }

    private static bool Valido(string cnpj) =>
        cnpj.Length == 14
        && cnpj.All(char.IsAsciiLetterOrDigit)
        && cnpj.Distinct().Count() > 1
        && cnpj[12] == Digito(cnpj[..12])
        && cnpj[13] == Digito(cnpj[..13]);

    private static char Digito(string parte)
    {
        var pesos = Pesos[^parte.Length..];
        var resto = parte.Select((c, i) => (c - '0') * pesos[i]).Sum() % 11;
        return (char)('0' + (resto < 2 ? 0 : 11 - resto));
    }

    public override string ToString() => Valor;
}
