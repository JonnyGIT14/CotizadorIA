using CotizadorIA.Models;
using CotizadorIA.Services;

namespace CotizadorIA.Tests;

public class CotizacionCalculatorTests
{
    private readonly CotizacionCalculator _calculator = new();

    [Fact]
    public void Calcular_AppliesEligibleDiscountAndIva()
    {
        var cliente = new Cliente { Nombre = "Cliente", FactorGeneral = 0.55m };
        var producto = CrearProducto("General");

        var resultado = _calculator.Calcular(
            cliente,
            new[]
            {
                new SolicitudLineaCotizacion
                {
                    Producto = producto,
                    CodigoCatalogo = "SKU-1",
                    DescripcionProducto = "Producto",
                    Unidad = "PZA",
                    PrecioListaUnitario = 100m,
                    Cantidad = 2m
                }
            },
            aplicarIva: true,
            porcentajeDescuento: 20m);

        Assert.Equal(110m, resultado.Subtotal);
        Assert.Equal(22m, resultado.MontoDescuento);
        Assert.Equal(88m, resultado.Neto);
        Assert.Equal(14.08m, resultado.MontoIva);
        Assert.Equal(102.08m, resultado.Total);
        Assert.Equal(20m, resultado.Lineas.Single().PorcentajeDescuento);
    }

    [Fact]
    public void Calcular_DoesNotApplyDiscountOrIvaToStreamlineOnlyQuote()
    {
        var cliente = new Cliente
        {
            Nombre = "Cliente",
            FactorGeneral = 0.55m,
            FactorStreamline = 0.7m
        };
        var producto = CrearProducto("Streamline");

        var resultado = _calculator.Calcular(
            cliente,
            new[]
            {
                new SolicitudLineaCotizacion
                {
                    Producto = producto,
                    CodigoCatalogo = "SKU-STREAM",
                    DescripcionProducto = "Streamline product",
                    Unidad = "PZA",
                    PrecioListaUnitario = 100m,
                    Cantidad = 1m
                }
            },
            aplicarIva: true,
            porcentajeDescuento: 10m);

        Assert.Equal(70m, resultado.Subtotal);
        Assert.Equal(0m, resultado.PorcentajeDescuento);
        Assert.Equal(0m, resultado.MontoIva);
        Assert.Equal(70m, resultado.Total);
    }

    [Fact]
    public void Calcular_ThirdPartyLineUsesPriceWithoutClientFactor()
    {
        var cliente = new Cliente { Nombre = "Cliente" };

        var resultado = _calculator.Calcular(
            cliente,
            new[]
            {
                new SolicitudLineaCotizacion
                {
                    CodigoCatalogo = "THIRD-1",
                    DescripcionProducto = "Producto externo",
                    Unidad = "PZA",
                    PrecioListaUnitario = 125m,
                    Cantidad = 2m,
                    EsProductoTercero = true
                }
            },
            aplicarIva: false,
            porcentajeDescuento: 10m);

        Assert.Equal(250m, resultado.Subtotal);
        Assert.Equal(0m, resultado.MontoDescuento);
        Assert.Null(resultado.Lineas.Single().FactorAplicado);
        Assert.Equal(250m, resultado.Total);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(20.01)]
    public void Calcular_RejectsDiscountOutsideAllowedRange(decimal discount)
    {
        var cliente = new Cliente { Nombre = "Cliente" };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _calculator.Calcular(
                cliente,
                Array.Empty<SolicitudLineaCotizacion>(),
                aplicarIva: false,
                porcentajeDescuento: discount));
    }

    private static Producto CrearProducto(string familia)
    {
        return new Producto
        {
            CodigoCatalogo = "SKU-1",
            Descripcion = "Producto",
            Unidad = "PZA",
            PrecioLista = 100m,
            Subfamilia = new SubfamiliaProducto
            {
                Familia = new FamiliaProducto { Nombre = familia }
            }
        };
    }
}
