using System.Globalization;
using CakeBoss.Backend.Features.Orders;
using CakeBoss.Backend.Shared;
using CakeBoss.Frontend.Pages.Orders;
using CakeBoss.Frontend.Site;

namespace CakeBoss.Frontend.Tests.Orders;

public class OrderFormTests
{
    private static OrderForm ValidForm() => new()
    {
        CustomerName = "Maria Silva",
        CustomerPhone = "(11) 91234-5678",
        CustomerEmail = "maria@example.com",
        Batter = "Chocolate",
        Filling1 = "Brigadeiro",
        Frosting = "Chantilly",
        WeightKg = "2,5",
        Decoration = "Tema unicórnio",
        DeliveryType = DeliveryType.Pickup,
        Date = new DateOnly(2026, 11, 27),
        Time = new TimeOnly(15, 0),
        PaymentMethod = PaymentMethod.Pix,
        Notes = "Sem nozes"
    };

    [Fact]
    public void ToCommand_MapsEveryField()
    {
        var command = ValidForm().ToCommand();

        Assert.Equal("Maria Silva", command.CustomerName);
        Assert.Equal("(11) 91234-5678", command.CustomerPhone);
        Assert.Equal("maria@example.com", command.CustomerEmail);
        Assert.Equal(DeliveryType.Pickup, command.DeliveryType);
        Assert.Equal(new DateOnly(2026, 11, 27), command.Date);
        Assert.Equal(new TimeOnly(15, 0), command.Time);
        Assert.Equal(PaymentMethod.Pix, command.PaymentMethod);
        Assert.Equal("Sem nozes", command.Notes);
        Assert.Empty(command.Photos);

        var item = Assert.Single(command.Items);
        Assert.Equal("Chocolate", item.Batter);
        Assert.Equal("Chantilly", item.Frosting);
        Assert.Equal(2.5m, item.WeightKg);
        Assert.Equal("Tema unicórnio", item.Decoration);
    }

    [Fact]
    public void ToCommand_KeepsOnlyTheFilledFillings_InOrder()
    {
        var form = ValidForm();
        form.Filling1 = "Brigadeiro";
        form.Filling2 = "   ";
        form.Filling3 = "Ninho";

        var item = Assert.Single(form.ToCommand().Items);

        Assert.Equal(["Brigadeiro", "Ninho"], item.Fillings);
    }

    [Theory]
    [InlineData("2,5", 2.5)]
    [InlineData("2.5", 2.5)]
    [InlineData("  3  ", 3)]
    [InlineData("10", 10)]
    [InlineData("0,5", 0.5)]
    public void ToCommand_ParsesTheWeightWithCommaOrDot(string text, double expected)
    {
        var form = ValidForm();
        form.WeightKg = text;

        Assert.Equal((decimal)expected, Assert.Single(form.ToCommand().Items).WeightKg);
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void ToCommand_ParsesTheWeightRegardlessOfTheServerCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var form = ValidForm();
            form.WeightKg = "2.5";

            Assert.Equal(2.5m, Assert.Single(form.ToCommand().Items).WeightKg);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("dois")]
    public void ToCommand_WithAWeightThatIsNotANumber_Throws(string? text)
    {
        var form = ValidForm();
        form.WeightKg = text;

        var exception = Assert.Throws<DomainException>(() => form.ToCommand());

        Assert.Contains("kg", exception.Message);
    }

    [Fact]
    public void ToCommand_WithoutDate_Throws()
    {
        var form = ValidForm();
        form.Date = null;

        Assert.Throws<DomainException>(() => form.ToCommand());
    }

    [Fact]
    public void ToCommand_WithoutTime_Throws()
    {
        var form = ValidForm();
        form.Time = null;

        Assert.Throws<DomainException>(() => form.ToCommand());
    }

    [Fact]
    public void ToCommand_DoesNotValidateBusinessRules_ThatIsTheDomainsJob()
    {
        var form = ValidForm();
        form.CustomerName = "";
        form.Batter = null;

        var command = form.ToCommand();

        Assert.Equal("", command.CustomerName);
        Assert.Null(Assert.Single(command.Items).Batter);
    }

    // Massa, recheios e cobertura são caixas de seleção: valor fora da lista só chega montando o envio à mão.
    [Fact]
    public void ToCommand_WithABatterOutsideTheList_Throws()
    {
        var form = ValidForm();
        form.Batter = "Massa inventada";

        var exception = Assert.Throws<DomainException>(form.ToCommand);

        Assert.Equal("Escolha o sabor da massa na lista.", exception.Message);
    }

    [Fact]
    public void ToCommand_WithAFrostingOutsideTheList_Throws()
    {
        var form = ValidForm();
        form.Frosting = "Glacê de outro lugar";

        var exception = Assert.Throws<DomainException>(form.ToCommand);

        Assert.Equal("Escolha a cobertura na lista.", exception.Message);
    }

    [Theory]
    [InlineData("Recheio inventado", null, null)]
    [InlineData("Brigadeiro", "Recheio inventado", null)]
    [InlineData("Brigadeiro", null, "Recheio inventado")]
    public void ToCommand_WithAFillingOutsideTheList_Throws(string filling1, string? filling2, string? filling3)
    {
        var form = ValidForm();
        form.Filling1 = filling1;
        form.Filling2 = filling2;
        form.Filling3 = filling3;

        var exception = Assert.Throws<DomainException>(form.ToCommand);

        Assert.Equal("Escolha os recheios na lista.", exception.Message);
    }

    [Fact]
    public void ToCommand_AcceptsEveryOptionOfTheLists()
    {
        foreach (var batter in FormOptions.Batters)
            foreach (var frosting in FormOptions.Frostings)
            {
                var form = ValidForm();
                form.Batter = batter;
                form.Frosting = frosting;
                form.Filling1 = FormOptions.Fillings[0];
                form.Filling2 = FormOptions.Fillings[^1];

                var item = Assert.Single(form.ToCommand().Items);

                Assert.Equal(batter, item.Batter);
                Assert.Equal(frosting, item.Frosting);
            }
    }

    [Fact]
    public void NewForm_StartsWithPickupAndPix()
    {
        var form = new OrderForm();

        Assert.Equal(DeliveryType.Pickup, form.DeliveryType);
        Assert.Equal(PaymentMethod.Pix, form.PaymentMethod);
    }

    // O calendário usa a mesma leitura do peso para consultar os dias livres.
    [Theory]
    [InlineData("2,5", true, 2.5)]
    [InlineData("2.5", true, 2.5)]
    [InlineData("", false, 0)]
    [InlineData(null, false, 0)]
    [InlineData("abc", false, 0)]
    public void TryParseWeight_AcceptsCommaOrDot(string? text, bool expectedOk, double expected)
    {
        var ok = OrderForm.TryParseWeight(text, out var weight);

        Assert.Equal(expectedOk, ok);
        Assert.Equal((decimal)expected, weight);
    }
}
