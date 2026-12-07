using System.Globalization;

namespace Faturas.Web.Services;

/// <summary>Guarda o mês escolhido no topo da página. Todas as abas usam o mesmo mês.</summary>
public class EstadoMes
{
    private string _mes = DateTime.Today.ToString("yyyy-MM");

    public event Action? Mudou;

    public string Mes
    {
        get => _mes;
        set
        {
            if (string.IsNullOrEmpty(value) || value == _mes) return;
            _mes = value;
            Mudou?.Invoke();
        }
    }

    public string MesAnterior => DateTime.ParseExact(_mes, "yyyy-MM", CultureInfo.InvariantCulture).AddMonths(-1).ToString("yyyy-MM");

    /// <summary>"2026-11" -> "novembro de 2026"</summary>
    public static string Nome(string mes) =>
        DateTime.ParseExact(mes, "yyyy-MM", CultureInfo.InvariantCulture)
            .ToString("MMMM 'de' yyyy", CultureInfo.GetCultureInfo("pt-BR"));
}
