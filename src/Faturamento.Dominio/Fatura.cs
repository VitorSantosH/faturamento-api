namespace Faturamento.Dominio;

public enum StatusFatura
{
    Aberta,
    Paga,
    Cancelada,
}

public sealed record Boleto(string Provedor, string LinhaDigitavel);

public sealed class Fatura
{
    public Guid Id { get; private set; }
    public Guid ContratoId { get; private set; }
    public Competencia Competencia { get; private set; }
    public decimal Valor { get; private set; }
    public DateOnly Vencimento { get; private set; }
    public StatusFatura Status { get; private set; }
    public DateOnly? PagaEm { get; private set; }
    public Boleto? Boleto { get; private set; }

    private Fatura() { } // usado pelo EF Core

    public Fatura(Contrato contrato, Competencia competencia)
    {
        if (!contrato.Ativo)
            throw new RegraDeNegocioException("Contrato encerrado não gera fatura.");
        if (contrato.Veiculos.Count == 0)
            throw new RegraDeNegocioException("Contrato sem veículos não gera fatura.");

        Id = Guid.NewGuid();
        ContratoId = contrato.Id;
        Competencia = competencia;
        Valor = contrato.ValorMensal;
        Vencimento = competencia.Vencimento(contrato.DiaVencimento);
        Status = StatusFatura.Aberta;
    }

    public bool AguardaBoleto => Status == StatusFatura.Aberta && Boleto is null;

    public void RegistrarBoleto(Boleto boleto)
    {
        if (!AguardaBoleto)
            throw new RegraDeNegocioException("A fatura não está aguardando boleto.");

        Boleto = boleto;
    }

    public void Pagar(DateOnly data)
    {
        ExigirAberta();
        Status = StatusFatura.Paga;
        PagaEm = data;
    }

    public void Cancelar()
    {
        ExigirAberta();
        Status = StatusFatura.Cancelada;
    }

    private void ExigirAberta()
    {
        if (Status != StatusFatura.Aberta)
            throw new RegraDeNegocioException($"A fatura já está {Status.ToString().ToLowerInvariant()}.");
    }
}
