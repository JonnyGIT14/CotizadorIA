using CotizadorIA.Services;

namespace CotizadorIA.Tests;

public class CalculoRiegoTests
{
    [Theory]
    [InlineData("paralelas", 100, 2, 51)]
    [InlineData("paralelas", 10, 3, 5)]
    [InlineData("tramos", 100, 6, 17)]
    [InlineData("tramos", 100, 5, 20)]
    public void Calcular_RedondeaSegunElCriterioConfirmado(string tipo, int longitud, int separacion, int esperado)
    {
        var propuesta = new PropuestaCalculoRiego
        {
            Tipo = tipo, LongitudMetros = longitud, SeparacionMetros = separacion
        };
        Assert.True(CalculoRiegoAsistente.TryCalcular(propuesta, out var cantidad));
        Assert.Equal((decimal)esperado, cantidad);
    }

    [Fact]
    public void Propuesta_ConvierteUnidadesExplicitas()
    {
        string[] mensajes = ["Son tramos para 1,5 km, cada tramo mide 500 cm"];
        var datos = new DatosCalculoRiego { Tipo = "tramos", Longitud = "1,5 km", Separacion = "500 cm" };
        var propuesta = CalculoRiegoAsistente.CrearPropuesta(datos, mensajes);
        Assert.NotNull(propuesta);
        Assert.Equal(1500m, propuesta.LongitudMetros);
        Assert.Equal(5m, propuesta.SeparacionMetros);
        Assert.True(CalculoRiegoAsistente.TryCalcular(propuesta, out var cantidad));
        Assert.Equal(300m, cantidad);
    }

    [Theory]
    [InlineData("Son tramos de 5 m para 100 m", "100 m", "8 m")]
    [InlineData("Son tramos de 5 m para 100 m", "100 m", "0 m")]
    [InlineData("Son tramos de 5 m para - 100 m", "100 m", "5 m")]
    [InlineData("Son tramos de 5 m para 100 metros", "10 m", "5 m")]
    public void Propuesta_RechazaMedidasInventadasONegativas(string mensaje, string longitud, string separacion)
    {
        var datos = new DatosCalculoRiego { Tipo = "tramos", Longitud = longitud, Separacion = separacion };
        Assert.Null(CalculoRiegoAsistente.CrearPropuesta(datos, [mensaje]));
    }

    [Fact]
    public void Propuesta_AceptaAbreviaturaDeUnidadSinAceptarDatosInventados()
    {
        var datos = new DatosCalculoRiego { Tipo = "paralelas", Longitud = "50 m", Separacion = "2 m" };
        var propuesta = CalculoRiegoAsistente.CrearPropuesta(datos,
            ["Líneas paralelas para 100 metros de ancho con separación de 2 metros", "no, el ancho es 50 metros"]);
        Assert.NotNull(propuesta);
        Assert.Equal(50m, propuesta.LongitudMetros);
    }

    [Fact]
    public void Propuesta_RequiereModoExplicitoYLimitaResultados()
    {
        var datos = new DatosCalculoRiego { Tipo = "paralelas", Longitud = "100 m", Separacion = "2 m" };
        Assert.Null(CalculoRiegoAsistente.CrearPropuesta(datos, ["Tengo un terreno de 100 m con separación 2 m"]));
        var propuesta = new PropuestaCalculoRiego { Tipo = "tramos", LongitudMetros = 1000000m, SeparacionMetros = 0.000001m };
        Assert.False(CalculoRiegoAsistente.TryCalcular(propuesta, out _));
    }
}
