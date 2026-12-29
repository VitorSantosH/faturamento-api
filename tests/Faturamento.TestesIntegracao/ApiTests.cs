using System.Net;
using System.Net.Http.Json;
using Faturamento.Api;
using Faturamento.Aplicacao;
using Faturamento.Infra;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Faturamento.TestesIntegracao;

/// <summary>Sobe a API inteira sobre um PostgreSQL real, num banco descartável por teste.</summary>
public sealed class ApiTests : IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _api;
    private readonly HttpClient _http;

    public ApiTests()
    {
        var servidor = Environment.GetEnvironmentVariable("POSTGRES_TESTE")
            ?? "Host=localhost;Port=5433;Username=faturamento;Password=faturamento";
        var conexao = new NpgsqlConnectionStringBuilder(servidor) { Database = $"teste_{Guid.NewGuid():N}" };

        _api = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Faturamento", conexao.ConnectionString);
            b.UseSetting("Boletos:Provedores:0:Disponivel", "false"); // força o failover
        });
        _http = _api.CreateClient();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        using (var escopo = _api.Services.CreateScope())
            await escopo.ServiceProvider.GetRequiredService<FaturamentoDbContext>().Database.EnsureDeletedAsync();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Do_contrato_ao_pagamento()
    {
        await CriarContratoAsync("ABC1D23", "XYZ1234");

        Assert.Equal(new ResultadoFaturamento(1, 0, 0), await FaturarAsync());
        Assert.Equal(new ResultadoFaturamento(0, 1, 0), await FaturarAsync());

        var fatura = Assert.Single(await ListarAsync());
        Assert.Equal(99.80m, fatura.Valor);
        Assert.Equal(new DateOnly(2027, 1, 31), fatura.Vencimento);
        Assert.Equal("Banco B", fatura.Provedor);

        var pagamento = new PedidoPagamento(new DateOnly(2027, 1, 20));
        var paga = await _http.PostAsJsonAsync($"/faturas/{fatura.Id}/pagamento", pagamento);
        Assert.Equal("Paga", (await paga.Content.ReadFromJsonAsync<FaturaResposta>())!.Status);

        var cancelamento = await _http.PostAsync($"/faturas/{fatura.Id}/cancelamento", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cancelamento.StatusCode);
        Assert.Equal("application/problem+json", cancelamento.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Execucoes_simultaneas_geram_uma_fatura_por_contrato()
    {
        for (var i = 0; i < 5; i++) await CriarContratoAsync($"ABC1D2{i}");

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            _http.PostAsJsonAsync("/faturamentos", new PedidoFaturamento("2026-12"))));

        // quem perde a corrida pode receber 409, nunca um erro inesperado
        Assert.All(respostas, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));

        Assert.Equal(0, (await FaturarAsync()).BoletosPendentes);
        var faturas = await ListarAsync();
        Assert.Equal(5, faturas.Length);
        Assert.Equal(5, faturas.Select(f => f.ContratoId).Distinct().Count());
        Assert.All(faturas, f => Assert.NotNull(f.LinhaDigitavel));
    }

    [Fact]
    public async Task Contrato_encerrado_nao_e_faturado()
    {
        var contrato = await CriarContratoAsync("ABC1D23");
        (await _http.PostAsync($"/contratos/{contrato.Id}/encerramento", null)).EnsureSuccessStatusCode();

        Assert.Equal(new ResultadoFaturamento(0, 0, 0), await FaturarAsync());
    }

    [Fact]
    public async Task Erros_do_cliente_nao_viram_500()
    {
        var cnpjInvalido = await _http.PostAsJsonAsync("/contratos", new NovoContrato("X", "123", 10, 10));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cnpjInvalido.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/contratos/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _http.GetAsync("/faturas")).StatusCode);
    }

    [Fact]
    public async Task Modelo_e_migracoes_estao_em_dia_e_a_saude_responde()
    {
        Assert.Equal("Healthy", await _http.GetStringAsync("/saude"));

        using var escopo = _api.Services.CreateScope();
        var banco = escopo.ServiceProvider.GetRequiredService<FaturamentoDbContext>().Database;
        Assert.Empty(await banco.GetPendingMigrationsAsync());
    }

    private async Task<ContratoResposta> CriarContratoAsync(params string[] placas)
    {
        var resposta = await _http.PostAsJsonAsync(
            "/contratos", new NovoContrato("Transportes Exemplo", "12.ABC.345/01DE-35", 49.90m, 31));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var contrato = (await resposta.Content.ReadFromJsonAsync<ContratoResposta>())!;

        foreach (var placa in placas)
            (await _http.PostAsJsonAsync($"/contratos/{contrato.Id}/veiculos", new NovoVeiculo(placa)))
                .EnsureSuccessStatusCode();

        return contrato;
    }

    private async Task<ResultadoFaturamento> FaturarAsync()
    {
        var resposta = await _http.PostAsJsonAsync("/faturamentos", new PedidoFaturamento("2026-12"));
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ResultadoFaturamento>())!;
    }

    private async Task<FaturaResposta[]> ListarAsync() =>
        (await _http.GetFromJsonAsync<FaturaResposta[]>("/faturas?competencia=2026-12"))!;
}
