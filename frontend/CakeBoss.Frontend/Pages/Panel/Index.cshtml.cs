using CakeBoss.Backend.Features.Management;
using CakeBoss.Backend.Features.Orders;
using CakeBoss.Backend.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CakeBoss.Frontend.Pages.Panel;

/// <summary>
/// Início do painel da dona: a lista de pedidos. Tudo em /painel exige login (regra no Program.cs), menos a tela de entrar.
/// Fino de propósito: a ordem e o limite da lista vêm do backend; aqui só se separa em blocos para mostrar.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class IndexModel(OrderManagementService orders, TimeProvider clock) : PageModel
{
    /// <summary>Filtros da fileira acima da lista, na ordem em que aparecem. O nome vai no endereço: /painel?situacao=pendentes.</summary>
    public static readonly IReadOnlyList<StatusFilter> StatusFilters =
    [
        new("pendentes", "Pendentes", OrderStatus.Pending),
        new("aguardando-sinal", "Aguardando sinal", OrderStatus.Approved),
        new("prazo-vencido", "Prazo vencido", OrderStatus.Expired),
        new("confirmados", "Confirmados", OrderStatus.Confirmed),
        new("concluidos", "Concluídos", OrderStatus.Completed),
        new("recusados", "Recusados", OrderStatus.Rejected),
        new("cancelados", "Cancelados", OrderStatus.Cancelled)
    ];

    /// <summary>Situação escolhida na fileira de filtros; vazia (ou desconhecida) mostra todos.</summary>
    [BindProperty(SupportsGet = true, Name = "situacao")]
    public string? Situation { get; set; }

    public OrderGroups Groups { get; private set; } = new([], [], [], [], []);

    /// <summary>Botões da fileira: só as situações que têm pedido, com a contagem de cada uma.</summary>
    public IReadOnlyList<FilterChip> Chips { get; private set; } = [];

    public StatusFilter? ActiveFilter { get; private set; }
    public int TotalCount { get; private set; }

    /// <summary>Pendentes de toda a lista (não só do filtro), para o aviso do topo.</summary>
    public int PendingCount { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(BrazilTime.Now(clock));
        var all = await orders.ListAsync(ct: ct);

        TotalCount = all.Count;
        PendingCount = all.Count(o => o.Status == OrderStatus.Pending);
        Chips = CountChips(all);
        ActiveFilter = FindFilter(Situation);

        // Com filtro, a tela mostra um bloco só, com o nome da situação; sem filtro, os blocos de sempre.
        Filtered = ActiveFilter is null ? [] : all.Where(o => o.Status == ActiveFilter.Status).ToList();
        Groups = ActiveFilter is null ? GroupByStage(all, today) : new([], [], [], [], []);
    }

    /// <summary>Pedidos da situação escolhida, na ordem que o backend deu (vazia quando não há filtro).</summary>
    public IReadOnlyList<OrderListItem> Filtered { get; private set; } = [];

    /// <summary>O filtro com esse nome no endereço, ou null (mostrar todos) se vier vazio ou desconhecido.</summary>
    public static StatusFilter? FindFilter(string? slug) =>
        StatusFilters.FirstOrDefault(f => string.Equals(f.Slug, slug?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Um botão por situação que tem pedido, na ordem de <see cref="StatusFilters"/>.</summary>
    public static IReadOnlyList<FilterChip> CountChips(IEnumerable<OrderListItem> items)
    {
        var counts = items.GroupBy(o => o.Status).ToDictionary(g => g.Key, g => g.Count());

        return StatusFilters
            .Where(f => counts.ContainsKey(f.Status))
            .Select(f => new FilterChip(f, counts[f.Status]))
            .ToList();
    }

    public sealed record StatusFilter(string Slug, string Label, OrderStatus Status);

    public sealed record FilterChip(StatusFilter Filter, int Count);

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("Login");
    }

    /// <summary>
    /// Separa a lista nos blocos da tela, mantendo a ordem que o backend deu dentro de cada um. Os expirados cuja data ainda não
    /// passou (<paramref name="today"/>, em Brasília) ganham um bloco próprio, porque ainda dá para reabri-los; os antigos vão para os encerrados.
    /// </summary>
    public static OrderGroups GroupByStage(IEnumerable<OrderListItem> items, DateOnly today)
    {
        var list = items.ToList();
        bool Reopenable(OrderListItem o) => o.Status == OrderStatus.Expired && o.Date >= today;

        return new OrderGroups(
            list.Where(o => o.Status == OrderStatus.Pending).ToList(),
            list.Where(o => o.Status == OrderStatus.Approved).ToList(),
            list.Where(Reopenable).ToList(),
            list.Where(o => o.Status == OrderStatus.Confirmed).ToList(),
            list.Where(o => o.Status is OrderStatus.Completed or OrderStatus.Rejected or OrderStatus.Cancelled
                || (o.Status == OrderStatus.Expired && !Reopenable(o))).ToList());
    }

    public sealed record OrderGroups(
        IReadOnlyList<OrderListItem> Pending,
        IReadOnlyList<OrderListItem> WaitingDeposit,
        IReadOnlyList<OrderListItem> DepositExpired,
        IReadOnlyList<OrderListItem> Confirmed,
        IReadOnlyList<OrderListItem> Closed)
    {
        public bool IsEmpty =>
            Pending.Count + WaitingDeposit.Count + DepositExpired.Count + Confirmed.Count + Closed.Count == 0;
    }
}
