using Faturamento.Aplicacao;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Faturamento.Infra;

public static class InjecaoDeDependencia
{
    public static IServiceCollection AddFaturamento(this IServiceCollection servicos, IConfiguration config)
    {
        // lido só na criação do contexto, para os testes poderem trocar o banco
        servicos.AddDbContext<FaturamentoDbContext>((sp, o) => o.UseNpgsql(
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Faturamento")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:Faturamento.")));

        servicos.AddScoped<IRepositorioContratos, RepositorioContratos>();
        servicos.AddScoped<IRepositorioFaturas, RepositorioFaturas>();
        servicos.AddScoped<IEmissorBoleto, EmissorBoletoComFailover>();
        servicos.AddScoped<ServicoFaturamento>();

        // a ordem da configuração é a ordem do failover
        foreach (var provedor in config.GetSection("Boletos:Provedores").Get<ProvedorSimuladoOpcoes[]>() ?? [])
            servicos.AddSingleton<IProvedorBoleto>(new ProvedorBoletoSimulado(provedor));

        return servicos;
    }
}
