using System.Globalization;
using Faturas.Web.Services;
using Microsoft.AspNetCore.Components;

namespace Faturas.Web.Components;

/// <summary>
/// Classe base das páginas que exigem login. Ela:
/// 1) manda para /login quem não entrou;
/// 2) recarrega os dados quando o mês do topo muda.
/// As páginas herdam com: @inherits PaginaProtegida
/// </summary>
public abstract class PaginaProtegida : ComponentBase, IDisposable
{
    [Inject] protected ApiCliente Api { get; set; } = default!;
    [Inject] protected Sessao Sessao { get; set; } = default!;
    [Inject] protected EstadoMes EstadoMes { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;

    protected bool Carregando { get; set; } = true;
    protected string? Erro { get; set; }
    protected string Mes => EstadoMes.Mes;

    protected override async Task OnInitializedAsync()
    {
        await Sessao.CarregarAsync();
        if (!Sessao.Logado)
        {
            Nav.NavigateTo("login");
            return;
        }
        EstadoMes.Mudou += AoMudarMes;
        Sessao.VisaoMudou += AoMudarMes; // admin trocou de usuário: recarrega igual à troca de mês
        await RecarregarAsync();
    }

    /// <summary>Cada página diz como buscar os seus dados.</summary>
    protected abstract Task CarregarAsync();

    protected async Task RecarregarAsync()
    {
        Carregando = true;
        Erro = null;
        await ExecutarAsync(CarregarAsync);
        Carregando = false;
    }

    /// <summary>Roda uma ação e mostra o erro na tela se ela falhar.</summary>
    protected async Task ExecutarAsync(Func<Task> acao)
    {
        try
        {
            Erro = null;
            await acao();
        }
        catch (ErroApi ex)
        {
            Erro = ex.Message;
            if (!Sessao.Logado) Nav.NavigateTo("login");
        }
    }

    private void AoMudarMes() => InvokeAsync(async () =>
    {
        await RecarregarAsync();
        StateHasChanged();
    });

    protected static string Moeda(decimal valor) => valor.ToString("C", CultureInfo.GetCultureInfo("pt-BR"));

    public virtual void Dispose()
    {
        EstadoMes.Mudou -= AoMudarMes;
        Sessao.VisaoMudou -= AoMudarMes;
    }
}
