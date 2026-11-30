using System.Globalization;
using CakeBoss.Backend.Features.Ordering;
using CakeBoss.Backend.Features.Orders;
using CakeBoss.Backend.Shared;
using CakeBoss.Frontend.Site;

namespace CakeBoss.Frontend.Pages.Orders;

/// <summary>
/// O que o formulário público envia. Não valida regra de negócio: só converte os campos para o comando do backend
/// (o domínio recusa o que for inválido, com mensagem em português). A única conferência daqui é de formulário:
/// massa, recheios e cobertura são caixas de seleção, então um valor fora das opções só chega se alguém montar o envio à mão.
/// </summary>
public sealed class OrderForm
{
    // Contato
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? CustomerEmail { get; set; }

    // O bolo
    public string? Batter { get; set; }
    public string? Filling1 { get; set; }
    public string? Filling2 { get; set; }
    public string? Filling3 { get; set; }
    public string? Frosting { get; set; }

    /// <summary>Texto, porque o navegador manda "2.5" e quem digita à mão escreve "2,5".</summary>
    public string? WeightKg { get; set; }

    public string? Decoration { get; set; }

    // Retirada ou entrega, data e horário
    public DeliveryType DeliveryType { get; set; } = DeliveryType.Pickup;
    public string? DeliveryAddress { get; set; }
    public DateOnly? Date { get; set; }
    public TimeOnly? Time { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Pix;
    public string? Notes { get; set; }

    /// <summary>Campo escondido que gente não vê: se vier preenchido, quem enviou foi um robô.</summary>
    public string? Website { get; set; }

    /// <exception cref="DomainException">Quando falta a data, o horário ou o peso não é um número.</exception>
    public PlaceOrderCommand ToCommand()
    {
        var date = Date ?? throw new DomainException("Escolha a data do pedido.");
        var time = Time ?? throw new DomainException("Escolha o horário do pedido.");

        var fillings = new[] { Filling1, Filling2, Filling3 }
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .ToList();

        RequireOption(Batter, FormOptions.Batters, "Escolha o sabor da massa na lista.");
        RequireOption(Frosting, FormOptions.Frostings, "Escolha a cobertura na lista.");
        foreach (var filling in fillings)
            RequireOption(filling, FormOptions.Fillings, "Escolha os recheios na lista.");

        var item = new PlaceOrderItem(Batter, fillings, Frosting, ParseWeight(), Decoration);

        return new PlaceOrderCommand(
            CustomerName,
            CustomerPhone,
            CustomerEmail,
            DeliveryType,
            DeliveryAddress,
            date,
            time,
            PaymentMethod,
            Notes,
            [item],
            []);
    }

    /// <summary>Lê o peso como o cliente digita: "2,5" ou "2.5".</summary>
    public static bool TryParseWeight(string? text, out decimal weight) =>
        decimal.TryParse(
            text?.Trim().Replace(',', '.'),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out weight);

    /// <summary>
    /// Vazio passa (quem avisa que falta é o domínio); preenchido precisa ser uma das opções da caixa de seleção.
    /// </summary>
    private static void RequireOption(string? value, IReadOnlyCollection<string> options, string message)
    {
        if (string.IsNullOrWhiteSpace(value)) return;

        if (!options.Contains(value.Trim(), StringComparer.Ordinal))
            throw new DomainException(message);
    }

    private decimal ParseWeight()
    {
        if (!TryParseWeight(WeightKg, out var weight))
            throw new DomainException("Informe o tamanho do bolo em kg (por exemplo, 2,5).");

        return weight;
    }
}
