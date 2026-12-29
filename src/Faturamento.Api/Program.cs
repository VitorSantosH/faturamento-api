using Faturamento.Api;
using Faturamento.Infra;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFaturamento(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks().AddDbContextCheck<FaturamentoDbContext>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.MapHealthChecks("/saude");
app.MapContratos();
app.MapFaturas();

if (app.Configuration.GetValue<bool>("MigrarAoIniciar"))
{
    using var escopo = app.Services.CreateScope();
    await escopo.ServiceProvider.GetRequiredService<FaturamentoDbContext>().Database.MigrateAsync();
}

await app.RunAsync();

public partial class Program; // visível para os testes de integração
