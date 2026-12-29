namespace Faturamento.Dominio;

/// <summary>Pedido válido na forma, mas recusado por uma regra do negócio.</summary>
public sealed class RegraDeNegocioException(string mensagem) : Exception(mensagem);
