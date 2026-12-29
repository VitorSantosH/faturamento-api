using Faturamento.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Faturamento.Infra;

public sealed class FaturamentoDbContext(DbContextOptions<FaturamentoDbContext> opcoes) : DbContext(opcoes)
{
    public const string IndiceFaturaPorCompetencia = "ux_faturas_contrato_competencia";

    public DbSet<Contrato> Contratos => Set<Contrato>();
    public DbSet<Fatura> Faturas => Set<Fatura>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.Entity<Contrato>(e =>
        {
            e.ToTable("contratos");
            // os Ids nascem no domínio; sem isto o EF trataria filho novo como alteração
            e.Property(c => c.Id).ValueGeneratedNever();
            e.Property(c => c.Cliente).HasMaxLength(200);
            e.Property(c => c.Cnpj).HasConversion(c => c.Valor, v => Cnpj.Criar(v)).HasMaxLength(14);
            e.Property(c => c.ValorPorVeiculo).HasPrecision(14, 2);
            e.Ignore(c => c.ValorMensal);

            e.OwnsMany(c => c.Veiculos, v =>
            {
                v.ToTable("veiculos");
                v.WithOwner().HasForeignKey("ContratoId");
                v.HasKey(x => x.Id);
                v.Property(x => x.Id).ValueGeneratedNever();
                v.Property(x => x.Placa).HasMaxLength(7);
                v.HasIndex("ContratoId", nameof(Veiculo.Placa)).IsUnique();
            });
        });

        modelo.Entity<Fatura>(e =>
        {
            e.ToTable("faturas");
            e.Property(f => f.Id).ValueGeneratedNever();
            e.Property(f => f.Valor).HasPrecision(14, 2);
            e.Property(f => f.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(f => f.Competencia)
                .HasConversion(c => c.ToString(), v => Competencia.Criar(v))
                .HasMaxLength(7);
            e.Ignore(f => f.AguardaBoleto);

            e.OwnsOne(f => f.Boleto, b =>
            {
                b.Property(x => x.Provedor).HasColumnName("boleto_provedor").HasMaxLength(60);
                b.Property(x => x.LinhaDigitavel).HasColumnName("boleto_linha_digitavel").HasMaxLength(60);
            });

            e.HasOne<Contrato>().WithMany().HasForeignKey(f => f.ContratoId).OnDelete(DeleteBehavior.Restrict);

            // a garantia de não cobrar duas vezes fica no banco, não só no código
            e.HasIndex(f => new { f.ContratoId, f.Competencia })
                .IsUnique()
                .HasDatabaseName(IndiceFaturaPorCompetencia);

            // concorrência otimista: pagar e cancelar ao mesmo tempo, só um vence
            e.Property<uint>("xmin").IsRowVersion();
        });
    }
}
