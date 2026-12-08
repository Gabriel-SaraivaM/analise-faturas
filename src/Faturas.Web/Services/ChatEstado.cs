using Faturas.Shared;

namespace Faturas.Web.Services;

/// <summary>Guarda a conversa enquanto você troca de aba (some ao recarregar a página).</summary>
public class ChatEstado
{
    public List<ItemChat> Itens { get; } = [];
    /// <summary>De qual usuário é esta conversa (se o admin trocar de usuário, começa outra).</summary>
    public int DonoId { get; set; }
}

public class ItemChat(ChatMensagem mensagem, IReadOnlyList<AcaoSugerida>? acoes = null)
{
    public ChatMensagem Mensagem { get; } = mensagem;
    public IReadOnlyList<AcaoSugerida> Acoes { get; } = acoes ?? [];
    public HashSet<AcaoSugerida> Aplicadas { get; } = [];
}
