namespace Faturas.Shared;

// "Contratos" são as classes que viajam entre o frontend (Blazor) e a API.
// Como os dois projetos referenciam este, o formato fica igual dos dois lados.
// "record" é um tipo imutável do C#, ótimo para transportar dados.
// "Mes" é sempre texto no formato "2026-11" (ano-mês).

// ---------- Login ----------
public record LoginRequest(string Usuario, string Senha);
public record LoginResponse(string Token, DateTimeOffset ExpiraEm, int UsuarioId = 0, string Nome = "", string Papel = Papeis.Usuario);

// ---------- Usuários ----------
public static class Papeis
{
    public const string Admin = "Admin";      // vê e gerencia tudo
    public const string Usuario = "Usuario";  // vê só o que ele mesmo importou
}

public record UsuarioDto(int Id, string Nome, string Papel, DateTimeOffset CriadoEm, int Faturas, int Lancamentos);
public record UsuarioNovo(string Nome, string Senha, string Papel = Papeis.Usuario);
public record AlterarSenhaPedido(string Usuario, string SenhaAtual, string NovaSenha);
public record RedefinirSenha(string NovaSenha);

// ---------- Faturas e compras ----------
/// <summary>Uma linha lida do CSV, antes de ser salva.</summary>
public record Transacao(DateOnly Data, string Descricao, decimal Valor, string Categoria = "Outros");

/// <summary>Banco = nome que você dá à fatura (ex.: "Nubank"). Faturas do mesmo banco se somam no resumo.</summary>
public record FaturaDto(int Id, string Mes, string Banco, string NomeArquivo, DateTimeOffset ImportadaEm, int Quantidade, decimal Total);
public record FaturaAlteracao(string Banco);

public record CompraDto(int Id, int FaturaId, DateOnly Data, string Descricao, string DescricaoOriginal, decimal Valor, string Categoria);

/// <summary>Mudança em uma compra. Campos nulos não mudam.
/// Com LembrarRegra = true, a mudança vale também para compras iguais deste e dos próximos meses.</summary>
public record CompraAlteracao(string? Descricao, string? Categoria, bool LembrarRegra = true);

public record ImportacaoResultado(IReadOnlyList<FaturaDto> Faturas, int Compras, string Fonte, IReadOnlyList<string> Erros);

// ---------- Receitas e gastos fixos ----------
/// <summary>Usado para receitas (salário, freela...) e gastos fixos (aluguel, luz, água...).</summary>
/// <summary>Pago só faz sentido nos gastos fixos (a caixinha "já paguei").</summary>
public record LancamentoDto(int Id, string Mes, string Descricao, decimal Valor, string Categoria, bool Pago = false);
public record LancamentoNovo(string Mes, string Descricao, decimal Valor, string Categoria, bool Pago = false);

// ---------- Resumo do mês ----------
public record ResumoCategoria(string Categoria, decimal Total, decimal Percentual, int Quantidade);

/// <summary>Uma linha da tabela de resumo por banco (soma das faturas daquele banco no mês).</summary>
public record ResumoBanco(string Banco, decimal Total, int Faturas, int Compras);

public record ResumoMes(
    string Mes,
    decimal TotalReceitas,
    decimal TotalFaturas,
    decimal TotalGastosFixos,
    decimal GastosFixosPagos,
    decimal GastosFixosPendentes,
    decimal Saldo,                       // receitas - faturas - gastos fixos
    IReadOnlyList<ResumoBanco> Bancos,
    IReadOnlyList<ResumoCategoria> Categorias,
    IReadOnlyList<string> Sugestoes,
    IReadOnlyList<FaturaDto> Faturas);

// ---------- Chat com a IA ----------
public record ChatMensagem(string Papel, string Texto); // Papel: "usuario" ou "ia"
public record ChatRequest(string Mes, IReadOnlyList<ChatMensagem> Historico, string Mensagem);

/// <summary>Alteração que a IA sugere. Só é aplicada se você clicar em "Aplicar".</summary>
public record AcaoSugerida(string Tipo, int CompraId, string NovoValor, string Explicacao); // Tipo: "categoria" ou "nome"
public record ChatResposta(string Texto, IReadOnlyList<AcaoSugerida> Acoes);

public static class Categorias
{
    public static readonly string[] Todas =
    [
        "Alimentação", "Mercado", "Transporte", "Moradia", "Contas da casa", "Saúde", "Educação",
        "Lazer", "Assinaturas", "Compras", "Viagem", "Serviços", "Outros"
    ];

    public static readonly string[] Receitas = ["Salário", "Freela", "Investimentos", "Reembolso", "Outros"];
}
