# Faturamento API

[![CI](https://github.com/VitorSantosH/faturamento-api/actions/workflows/ci.yml/badge.svg)](https://github.com/VitorSantosH/faturamento-api/actions/workflows/ci.yml)

API de faturamento recorrente em **.NET 8**: lê os contratos ativos, gera uma fatura por mês para cada um e emite o boleto, trocando de banco quando um deles cai.

É um projeto de demonstração. Os dados são fictícios e os bancos são simulados.

## Rodar

```bash
docker compose up --build
```

A documentação interativa fica em <http://localhost:8080/swagger>.

```bash
# cria o contrato (o CNPJ pode ser numérico ou alfanumérico)
curl -X POST localhost:8080/contratos -H 'Content-Type: application/json' \
  -d '{"cliente":"Transportes Exemplo","cnpj":"12.ABC.345/01DE-35","valorPorVeiculo":49.90,"diaVencimento":10}'

# adiciona um veículo, usando o id devolvido acima
curl -X POST localhost:8080/contratos/{id}/veiculos -H 'Content-Type: application/json' -d '{"placa":"ABC1D23"}'

# fatura o mês e consulta o resultado
curl -X POST localhost:8080/faturamentos -H 'Content-Type: application/json' -d '{"competencia":"2026-12"}'
curl 'localhost:8080/faturas?competencia=2026-12'
```

Para ver o failover, suba com `Boletos__Provedores__0__Disponivel=false` no ambiente da API: os boletos passam a sair pelo Banco B.

## Testes

```bash
dotnet test tests/Faturamento.TestesUnidade       # não precisa de banco
docker compose up -d db
dotnet test tests/Faturamento.TestesIntegracao    # API inteira sobre PostgreSQL real
```

A CI roda os dois, monta a imagem Docker e confere se a API responde.

## Estrutura

| Projeto | Papel |
|---|---|
| `Dominio` | Contrato, fatura, CNPJ e competência, com as regras. Não depende de nada |
| `Aplicacao` | Geração do mês, failover e as interfaces de que precisa |
| `Infra` | EF Core, PostgreSQL e os bancos simulados |
| `Api` | Rotas HTTP e tradução de erros para `ProblemDetails` |

## Decisões

- **Repetir o mês não cobra duas vezes.** Um índice único por contrato e competência garante isso no banco, mesmo com execuções simultâneas.
- **A fatura é gravada antes do boleto.** Se todos os bancos caírem, ela fica pendente e a próxima execução emite só o que faltou.
- **O id da fatura é a chave de idempotência** enviada ao banco, para uma nova tentativa não criar outro boleto.
- **Pagar e cancelar ao mesmo tempo:** a concorrência otimista (`xmin`) deixa só um vencer; o outro recebe `409`.
- **Testes de integração em PostgreSQL**, não em memória: índice único e concorrência só se provam no banco de verdade.

## Limites conhecidos

- Se um banco emitir o boleto e a resposta se perder, o failover pode criar um segundo no outro banco. Em produção, seria preciso consultar o primeiro antes de trocar.
- Uma fatura cancelada não pode ser refeita na mesma competência.
- Não há autenticação, e a geração percorre os contratos em sequência.
