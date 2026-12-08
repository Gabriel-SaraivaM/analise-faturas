namespace Faturas.Api.Dados;

// Entidades = classes que viram tabelas no banco (o Entity Framework faz isso por nós).
// Cada propriedade vira uma coluna; "Id" vira a chave primária automaticamente.

public class Fatura
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }             // dono da fatura
    public string Mes { get; set; } = "";          // "2026-11"
    public string NomeArquivo { get; set; } = "";
    public string Banco { get; set; } = "";        // nome que você escolhe: "Nubank", "Itaú"...
    public DateTimeOffset ImportadaEm { get; set; }
    public List<Compra> Compras { get; set; } = [];
}

public class Compra
{
    public int Id { get; set; }
    public int FaturaId { get; set; }
    public Fatura? Fatura { get; set; }
    public DateOnly Data { get; set; }
    public string DescricaoOriginal { get; set; } = "";  // como veio do banco
    public string Descricao { get; set; } = "";          // como você quer ver (editável)
    public decimal Valor { get; set; }
    public string Categoria { get; set; } = "Outros";
}

/// <summary>Receita (salário etc.) ou gasto fixo (aluguel etc.). O campo Tipo separa os dois.</summary>
public class Lancamento
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public TipoLancamento Tipo { get; set; }
    public string Mes { get; set; } = "";
    public string Descricao { get; set; } = "";
    public decimal Valor { get; set; }
    public string Categoria { get; set; } = "Outros";
    public bool Pago { get; set; }                 // caixinha "já paguei" dos gastos fixos
}

public enum TipoLancamento { Receita = 1, GastoFixo = 2 }

/// <summary>
/// Quando você renomeia ou recategoriza uma compra, guardamos uma regra.
/// Na próxima fatura, compras com a mesma descrição original já chegam do seu jeito.
/// </summary>
public class RegraUsuario
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string Chave { get; set; } = "";   // descrição original normalizada (minúsculas, sem espaços extras)
    public string? Descricao { get; set; }
    public string? Categoria { get; set; }

    public static string Normalizar(string descricao) =>
        string.Join(' ', descricao.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>Quem pode entrar no site. O admin (Gabriel) vem da configuração; os outros são criados por ele.</summary>
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string SenhaHash { get; set; } = "";
    public string Papel { get; set; } = global::Faturas.Shared.Papeis.Usuario;
    public DateTimeOffset CriadoEm { get; set; }
}
