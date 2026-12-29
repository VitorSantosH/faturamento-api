using Faturamento.Aplicacao;
using Faturamento.Dominio;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Faturamento.Infra;

public sealed class RepositorioContratos(FaturamentoDbContext db) : IRepositorioContratos
{
    public async Task AdicionarAsync(Contrato contrato, CancellationToken ct)
    {
        db.Contratos.Add(contrato);
        await db.SaveChangesAsync(ct);
    }

    public Task<Contrato?> ObterAsync(Guid id, CancellationToken ct) =>
        db.Contratos.SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Contrato>> ListarFaturaveisAsync(CancellationToken ct) =>
        await db.Contratos.AsNoTracking()
            .Where(c => c.Ativo && c.Veiculos.Any())
            .OrderBy(c => c.Cliente)
            .ToListAsync(ct);

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public sealed class RepositorioFaturas(FaturamentoDbContext db) : IRepositorioFaturas
{
    public async Task<bool> TentarAdicionarAsync(Fatura fatura, CancellationToken ct)
    {
        db.Faturas.Add(fatura);

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: FaturamentoDbContext.IndiceFaturaPorCompetencia,
        })
        {
            // outra execução chegou primeiro; solta a fatura para não tentar gravá-la de novo
            db.Entry(fatura).State = EntityState.Detached;
            return false;
        }
    }

    public Task<Fatura?> ObterAsync(Guid id, CancellationToken ct) =>
        db.Faturas.SingleOrDefaultAsync(f => f.Id == id, ct);

    public async Task<IReadOnlyList<Fatura>> ListarAsync(Competencia competencia, CancellationToken ct) =>
        await db.Faturas
            .Where(f => f.Competencia == competencia)
            .OrderBy(f => f.Vencimento).ThenBy(f => f.Id)
            .ToListAsync(ct);

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
