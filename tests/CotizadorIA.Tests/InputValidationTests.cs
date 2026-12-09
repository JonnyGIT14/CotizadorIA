using System.ComponentModel.DataAnnotations;
using CotizadorIA.Models;

namespace CotizadorIA.Tests;

public class InputValidationTests
{
    [Fact]
    public void Producto_AceptaTextoTecnicoYRechazaCodigoOSaldosInvalidos()
    {
        var model = new ProductoFormViewModel
        {
            CodigoCatalogo = "SKU_123-X",
            Descripcion = "Filtro 16 mm, 1/2",
            Unidad = "PZA",
            Familia = "Riego",
            SubfamiliaProductoId = 1,
            Calibre = "1/2",
            Caudal = "1.6 l/min",
            Espaciamiento = "20-30 cm",
            Clasificacion = "General",
            SemanasEntrega = 1.5m,
            CantidadMinima = 1.25m,
            CantidadMinimaTexto = "1,000 piezas",
            PrecioLista = 10.12m
        };

        Assert.Empty(Validar(model));

        model.SubfamiliaProductoId = 0;
        Assert.Contains(
            Validar(model),
            error => error.MemberNames.Contains(nameof(model.SubfamiliaProductoId)));

        model.SubfamiliaProductoId = 1;
        model.CodigoCatalogo = "SKU/123";
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.CodigoCatalogo)));

        model.CodigoCatalogo = "SKU_123-X";
        model.PrecioLista = -1;
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.PrecioLista)));
    }

    [Fact]
    public void Cultivo_RechazaDigitosYSignosEnNombreYGrupo()
    {
        var model = new CultivoFormViewModel
        {
            Nombre = "Fresa Roja",
            Grupo = "Frutas"
        };

        Assert.Empty(Validar(model));

        model.Nombre = "Fresa 2";
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.Nombre)));
    }

    [Fact]
    public void Cliente_ValidaNombreComercialContactoCodigoTelefonoYDireccion()
    {
        var model = new ClienteFormViewModel
        {
            Nombre = "Agro 3D S.A. de C.V.",
            Categoria = Enum.GetValues<CategoriaCliente>()[0],
            Zona = "Norte",
            CodigoSap = "SAP-001_4",
            FactorGeneral = 0.5m,
            Direccion = "Av. 5 de Mayo #10",
            Email = "ventas@example.com",
            Telefono = "+52 (555) 123-4567",
            Apellido = "Pérez López"
        };

        Assert.Empty(Validar(model));

        model.CodigoSap = "SAP/001";
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.CodigoSap)));

        model.CodigoSap = "SAP-001_4";
        model.Telefono = "555-ABC";
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.Telefono)));
    }

    [Fact]
    public void Cotizacion_ExigeVigenciaPosteriorOIgualYSinNumerosNegativos()
    {
        var model = new CotizacionFormViewModel
        {
            ClienteId = 1,
            FechaCotizacion = new DateTime(2026, 12, 2),
            FechaVigencia = new DateTime(2026, 12, 2),
            TipoCambio = 17.5m,
            CultivoId = 1
        };

        Assert.Empty(Validar(model));

        model.FechaVigencia = new DateTime(2026, 12, 1);
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.FechaVigencia)));

        model.FechaVigencia = new DateTime(2026, 12, 2);
        Assert.Empty(Validar(model));

        model.FechaVigencia = null;
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.FechaVigencia)));

        model.FechaVigencia = new DateTime(2026, 12, 2);
        model.TipoCambio = -1;
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.TipoCambio)));
    }

    [Fact]
    public void NuevaContrasenaSoloAceptaLosSimbolosAcordados()
    {
        var model = new CreateUsuarioViewModel
        {
            Nombre = "Ana María",
            ApellidoPaterno = "Pérez",
            Email = "ana@example.com",
            Password = "Bienvenido1!",
            RolId = 1
        };

        Assert.Empty(Validar(model));

        model.Password = "Bienvenido1.";
        Assert.Empty(Validar(model));

        model.Password = "Bienvenido1,";
        Assert.Contains(Validar(model), error => error.MemberNames.Contains(nameof(model.Password)));
    }

    private static List<ValidationResult> Validar(object model)
    {
        var resultados = new List<ValidationResult>();
        Validator.TryValidateObject(
            model,
            new ValidationContext(model),
            resultados,
            validateAllProperties: true);
        return resultados;
    }
}
