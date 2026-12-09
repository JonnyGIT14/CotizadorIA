using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using CotizadorIA.Data;
using CotizadorIA.Models;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Services;

public class ExcelImportService
{
    private const int MaxFileBytes = 10 * 1024 * 1024;
    private const int MaxRows = 10_000;
    private const int MaxColumns = 100;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ApplicationDbContext _context;

    public ExcelImportService(ApplicationDbContext context)
    {
        _context = context;
    }

    public IReadOnlyList<ImportacionCampoViewModel> ObtenerCampos(string entidad)
    {
        return entidad switch
        {
            "Cliente" =>
            [
                Campo("Nombre", "Nombre o razón social", "text", true),
                Campo("Categoria", "Categoría", "category", true),
                Campo("Zona", "Zona", "zone", true),
                Campo("CodigoSap", "Código SAP", "text"),
                Campo("FactorGeneral", "Factor general", "decimal", true),
                Campo("FactorStreamline", "Factor Streamline", "decimal"),
                Campo("Direccion", "Dirección", "text"),
                Campo("Email", "Correo electrónico", "email"),
                Campo("Telefono", "Teléfono", "text"),
                Campo("Apellido", "Contacto / apellido", "text"),
                Campo("Activo", "Activo", "boolean")
            ],
            "Producto" =>
            [
                Campo("Sku", "SKU / código", "text", true),
                Campo("Descripcion", "Descripción", "text", true),
                Campo("Unidad", "Unidad", "text", true),
                Campo("Familia", "Familia", "text", true),
                Campo("Subfamilia", "Subfamilia", "text", true),
                Campo("Calibre", "Calibre", "text"),
                Campo("Caudal", "Caudal", "text"),
                Campo("Espaciamiento", "Espaciamiento", "text"),
                Campo("Clasificacion", "Clasificación", "text", true),
                Campo("SemanasEntrega", "Semanas de entrega", "decimal"),
                Campo("CantidadMinima", "Cantidad mínima", "decimal"),
                Campo("CantidadMinimaTexto", "Mínimo mostrado", "text"),
                Campo("PrecioLista", "Precio de lista", "decimal", true),
                Campo("Activo", "Activo", "boolean")
            ],
            _ => Array.Empty<ImportacionCampoViewModel>()
        };
    }

    public async Task<ImportacionCarga> CrearCargaAsync(
        IFormFile archivo,
        string entidad,
        string usuario,
        CancellationToken cancellationToken)
    {
        if (ObtenerCampos(entidad).Count == 0)
        {
            throw new InvalidDataException("El módulo de importación no es válido.");
        }

        if (archivo.Length == 0 || archivo.Length > MaxFileBytes)
        {
            throw new InvalidDataException("El archivo debe tener contenido y no superar los 10 MB.");
        }

        if (!string.Equals(Path.GetExtension(archivo.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Solo se permiten archivos Excel con extensión .xlsx.");
        }

        await using var stream = archivo.OpenReadStream();
        using var workbook = new XLWorkbook(stream);
        var hoja = workbook.Worksheets.FirstOrDefault()
            ?? throw new InvalidDataException("El archivo no contiene hojas de cálculo.");
        var filaEncabezado = hoja.FirstRowUsed()
            ?? throw new InvalidDataException("La primera hoja está vacía.");
        var ultimaColumna = filaEncabezado.LastCellUsed()?.Address.ColumnNumber ?? 0;
        if (ultimaColumna == 0 || ultimaColumna > MaxColumns)
        {
            throw new InvalidDataException($"El archivo debe tener entre 1 y {MaxColumns} columnas.");
        }

        var columnas = Enumerable.Range(1, ultimaColumna)
            .Select(indice => filaEncabezado.Cell(indice).GetFormattedString().Trim())
            .ToList();
        if (columnas.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException("Todos los encabezados deben tener nombre.");
        }

        if (columnas.Select(Normalizar).Distinct(StringComparer.Ordinal).Count() != columnas.Count)
        {
            throw new InvalidDataException("El archivo contiene encabezados duplicados.");
        }

        var ultimaFila = hoja.LastRowUsed()?.RowNumber() ?? filaEncabezado.RowNumber();
        var filasLeidas = new List<ImportacionFila>();
        for (var numeroFila = filaEncabezado.RowNumber() + 1; numeroFila <= ultimaFila; numeroFila++)
        {
            var datos = Enumerable.Range(1, ultimaColumna)
                .ToDictionary(
                    indice => columnas[indice - 1],
                    indice => hoja.Row(numeroFila).Cell(indice).GetFormattedString().Trim(),
                    StringComparer.Ordinal);

            if (datos.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (filasLeidas.Count >= MaxRows)
            {
                throw new InvalidDataException($"El archivo supera el límite de {MaxRows} filas de datos.");
            }

            var json = JsonSerializer.Serialize(datos, JsonOptions);
            filasLeidas.Add(new ImportacionFila
            {
                NumeroFila = numeroFila,
                DatosOrigenJson = json,
                DatosJson = "{}"
            });
        }

        if (filasLeidas.Count == 0)
        {
            throw new InvalidDataException("El archivo no contiene filas con datos.");
        }

        var carga = new ImportacionCarga
        {
            Usuario = usuario,
            Entidad = entidad,
            NombreArchivo = Path.GetFileName(archivo.FileName),
            ColumnasJson = JsonSerializer.Serialize(columnas, JsonOptions),
            FechaCreacion = DateTime.UtcNow,
            Filas = filasLeidas
        };
        _context.Importaciones.Add(carga);
        await _context.SaveChangesAsync(cancellationToken);
        return carga;
    }

    public async Task<ImportacionMapeoViewModel?> ObtenerMapeoAsync(
        int id,
        string usuario,
        int? perfilId,
        CancellationToken cancellationToken)
    {
        var carga = await ObtenerCargaAsync(id, usuario, cancellationToken);
        if (carga is null)
        {
            return null;
        }

        var columnas = DeserializarLista(carga.ColumnasJson);
        var mapaActual = DeserializarDiccionario(carga.MapeoJson)
            ?? new(StringComparer.Ordinal);
        if (mapaActual.Count == 0)
        {
            mapaActual = SugerirMapeo(carga.Entidad, columnas);
        }

        var perfiles = await _context.ImportacionPerfiles
            .Where(x => x.Usuario == usuario && x.Entidad == carga.Entidad)
            .OrderBy(x => x.Nombre)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        if (perfilId is not null)
        {
            var perfil = perfiles.FirstOrDefault(x => x.Id == perfilId);
            if (perfil is not null)
            {
                mapaActual = DeserializarDiccionario(perfil.MapeoJson);
            }
        }

        return new ImportacionMapeoViewModel
        {
            ImportacionId = carga.Id,
            Entidad = carga.Entidad,
            NombreArchivo = carga.NombreArchivo,
            PerfilId = perfilId,
            Columnas = columnas.Select(columna => new ImportacionColumnaViewModel
            {
                ColumnaExcel = columna,
                CampoSistema = mapaActual.GetValueOrDefault(columna, string.Empty)
            }).ToList(),
            Perfiles = perfiles,
            Campos = ObtenerCampos(carga.Entidad)
        };
    }

    public async Task<bool> GuardarMapeoAsync(
        int id,
        string usuario,
        IReadOnlyList<ImportacionColumnaViewModel> columnasMapeadas,
        string? nombrePerfil,
        CancellationToken cancellationToken)
    {
        var carga = await ObtenerCargaAsync(id, usuario, cancellationToken);
        if (carga is null)
        {
            return false;
        }

        var columnasOriginales = DeserializarLista(carga.ColumnasJson);
        var campos = ObtenerCampos(carga.Entidad);
        var camposValidos = campos.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        if (columnasMapeadas.Count != columnasOriginales.Count
            || !columnasOriginales.OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(columnasMapeadas.Select(x => x.ColumnaExcel).OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal))
        {
            throw new InvalidDataException("El mapeo no corresponde a las columnas del archivo.");
        }

        var mapeo = columnasMapeadas
            .Where(x => !string.IsNullOrWhiteSpace(x.CampoSistema))
            .ToDictionary(x => x.ColumnaExcel, x => x.CampoSistema, StringComparer.Ordinal);
        if (mapeo.Values.Any(x => !camposValidos.Contains(x)))
        {
            throw new InvalidDataException("Se seleccionó un campo de sistema no válido.");
        }

        if (mapeo.Values.Distinct(StringComparer.Ordinal).Count() != mapeo.Count)
        {
            throw new InvalidDataException("Cada campo del sistema solo puede mapearse una vez.");
        }

        carga.MapeoJson = JsonSerializer.Serialize(mapeo, JsonOptions);
        var filas = await _context.ImportacionFilas
            .Where(x => x.ImportacionCargaId == id)
            .ToListAsync(cancellationToken);
        foreach (var fila in filas)
        {
            var datosOrigen = JsonSerializer.Deserialize<Dictionary<string, string>>(fila.DatosOrigenJson, JsonOptions)
                ?? new(StringComparer.Ordinal);
            var datosMapeados = mapeo.ToDictionary(
                x => x.Value,
                x => datosOrigen.GetValueOrDefault(x.Key, string.Empty),
                StringComparer.Ordinal);
            fila.DatosJson = JsonSerializer.Serialize(datosMapeados, JsonOptions);
            fila.Estado = "Pendiente";
            fila.ErrorJson = null;
        }

        if (!string.IsNullOrWhiteSpace(nombrePerfil))
        {
            var nombre = nombrePerfil.Trim();
            if (nombre.Length > 100)
            {
                throw new InvalidDataException("El nombre del perfil no puede superar 100 caracteres.");
            }

            var perfil = await _context.ImportacionPerfiles.FirstOrDefaultAsync(
                x => x.Usuario == usuario && x.Entidad == carga.Entidad && x.Nombre == nombre,
                cancellationToken);
            if (perfil is null)
            {
                perfil = new ImportacionPerfil
                {
                    Usuario = usuario,
                    Entidad = carga.Entidad,
                    Nombre = nombre,
                    MapeoJson = carga.MapeoJson
                };
                _context.ImportacionPerfiles.Add(perfil);
            }
            else
            {
                perfil.MapeoJson = carga.MapeoJson;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<ImportacionResumenViewModel?> ObtenerResumenAsync(
        int id,
        string usuario,
        CancellationToken cancellationToken)
    {
        var carga = await ObtenerCargaAsync(id, usuario, cancellationToken);
        if (carga is null)
        {
            return null;
        }

        var filas = await _context.ImportacionFilas
            .Where(x => x.ImportacionCargaId == id)
            .OrderBy(x => x.NumeroFila)
            .ToListAsync(cancellationToken);
        var columnas = DeserializarLista(carga.ColumnasJson);
        var mapeoActual = DeserializarDiccionario(carga.MapeoJson);
        if (mapeoActual.Count == 0)
        {
            mapeoActual = SugerirMapeo(carga.Entidad, columnas);
        }

        var validaciones = await ValidarFilasAsync(
            carga.Entidad,
            JsonSerializer.Serialize(mapeoActual, JsonOptions),
            filas,
            cancellationToken);
        var nombresCampos = ObtenerCampos(carga.Entidad)
            .ToDictionary(x => x.Id, x => x.Nombre, StringComparer.Ordinal);
        var resultado = new ImportacionResumenViewModel
        {
            Id = carga.Id,
            Entidad = carga.Entidad,
            NombreArchivo = carga.NombreArchivo,
            FechaCreacion = carga.FechaCreacion
        };

        foreach (var fila in filas)
        {
            var (errores, operacion, datos) = validaciones[fila.Id];
            if (errores.Count == 0 && fila.Estado == "Error" && !string.IsNullOrWhiteSpace(fila.ErrorJson))
            {
                var errorPersistido = DeserializarErrores(fila.ErrorJson);
                if (errorPersistido?.Any(x => string.IsNullOrEmpty(x.Campo)) == true)
                {
                    errores = errorPersistido;
                }
            }

            var procesada = fila.Estado == "Procesado";
            if (procesada)
            {
                resultado.Procesados++;
            }
            else if (errores.Count > 0)
            {
                resultado.Errores++;
                fila.Estado = "Error";
                fila.ErrorJson = JsonSerializer.Serialize(errores, JsonOptions);
            }
            else
            {
                fila.Estado = "Pendiente";
                fila.ErrorJson = null;
                resultado.TienePendientesValidos = true;
                if (operacion == "Nuevo") resultado.Nuevos++;
                if (operacion == "Actualizar") resultado.Actualizaciones++;
            }

            resultado.Filas.Add(new ImportacionFilaViewModel
            {
                Id = fila.Id,
                NumeroFila = fila.NumeroFila,
                Estado = procesada ? "Procesado" : errores.Count > 0 ? "Error" : "Válido",
                Operacion = procesada ? "Procesado" : operacion,
                Datos = datos,
                Errores = procesada
                    ? new()
                    : errores.Select(error => new ImportacionErrorViewModel
                    {
                        Campo = error.Campo,
                        NombreCampo = nombresCampos.GetValueOrDefault(error.Campo, error.Campo),
                        Mensaje = error.Mensaje
                    }).ToList()
            });
        }

        carga.RegistrosConError = resultado.Errores;
        var encabezados = DeserializarLista(carga.ColumnasJson);
        resultado.Advertencias = encabezados.Count(x => !mapeoActual.ContainsKey(x));
        await _context.SaveChangesAsync(cancellationToken);
        return resultado;
    }

    public async Task<ImportacionCorreccionViewModel?> ObtenerCorreccionAsync(
        int cargaId,
        int filaId,
        string usuario,
        CancellationToken cancellationToken)
    {
        var resumen = await ObtenerResumenAsync(cargaId, usuario, cancellationToken);
        var fila = resumen?.Filas.FirstOrDefault(x => x.Id == filaId);
        if (resumen is null || fila is null)
        {
            return null;
        }

        return new ImportacionCorreccionViewModel
        {
            ImportacionId = cargaId,
            FilaId = filaId,
            NumeroFila = fila.NumeroFila,
            Entidad = resumen.Entidad,
            Datos = fila.Datos,
            Errores = fila.Errores,
            Campos = ObtenerCampos(resumen.Entidad)
        };
    }

    public async Task<bool> GuardarCorreccionAsync(
        int cargaId,
        int filaId,
        string usuario,
        IReadOnlyDictionary<string, string> datos,
        CancellationToken cancellationToken)
    {
        var carga = await ObtenerCargaAsync(cargaId, usuario, cancellationToken);
        if (carga is null)
        {
            return false;
        }

        var fila = await _context.ImportacionFilas.FirstOrDefaultAsync(
            x => x.Id == filaId && x.ImportacionCargaId == cargaId,
            cancellationToken);
        if (fila is null || fila.Estado == "Procesado")
        {
            return false;
        }

        var permitidos = ObtenerCampos(carga.Entidad).Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        if (datos.Keys.Any(x => !permitidos.Contains(x)))
        {
            throw new InvalidDataException("La corrección contiene campos no válidos.");
        }

        fila.DatosJson = JsonSerializer.Serialize(
            datos.Where(x => permitidos.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal),
            JsonOptions);
        fila.Estado = "Pendiente";
        fila.ErrorJson = null;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<ImportacionResumenViewModel?> ProcesarAsync(
        int id,
        string usuario,
        CancellationToken cancellationToken)
    {
        var resumen = await ObtenerResumenAsync(id, usuario, cancellationToken);
        if (resumen is null)
        {
            return null;
        }
        if (resumen.Errores > 0)
        {
            return resumen;
        }

        var carga = await ObtenerCargaAsync(id, usuario, cancellationToken);
        if (carga is null)
        {
            return null;
        }

        var productos = await _context.Productos.ToListAsync(cancellationToken);
        var productosPorSku = productos
            .GroupBy(x => Normalizar(x.CodigoCatalogo), StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
        var clientes = await _context.Clientes.ToListAsync(cancellationToken);
        var familias = await _context.FamiliasProducto.AsNoTracking().ToListAsync(cancellationToken);
        var subfamilias = await _context.SubfamiliasProducto.AsNoTracking().ToListAsync(cancellationToken);
        var clientesPorClave = clientes
            .GroupBy(ClaveCliente, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);

        var validos = resumen.Filas.Where(x => x.Estado == "Válido").ToList();
        foreach (var filaResumen in validos)
        {
            var fila = await _context.ImportacionFilas.FirstAsync(x => x.Id == filaResumen.Id, cancellationToken);
            try
            {
                var nuevo = false;
                Producto? productoProcesado = null;
                Cliente? clienteProcesado = null;
                if (carga.Entidad == "Producto")
                {
                    var clave = Normalizar(Valor(filaResumen.Datos, "Sku"));
                    var existente = productosPorSku.GetValueOrDefault(clave);
                    nuevo = existente is null;
                    productoProcesado = ProcesarProducto(filaResumen.Datos, existente, familias, subfamilias);
                    if (nuevo)
                    {
                        _context.Productos.Add(productoProcesado);
                    }
                }
                else
                {
                    var clave = ClaveCliente(filaResumen.Datos);
                    var codigoSap = Normalizar(Valor(filaResumen.Datos, "CodigoSap"));
                    var existente = !string.IsNullOrWhiteSpace(codigoSap)
                        ? clientes.FirstOrDefault(x => Normalizar(x.CodigoSap ?? string.Empty) == codigoSap)
                        : clientesPorClave.GetValueOrDefault(clave);
                    nuevo = existente is null;
                    clienteProcesado = ProcesarCliente(filaResumen.Datos, existente);
                    if (nuevo)
                    {
                        _context.Clientes.Add(clienteProcesado);
                    }
                }

                fila.Estado = "Procesado";
                fila.ErrorJson = null;
                await _context.SaveChangesAsync(cancellationToken);
                if (nuevo) carga.RegistrosCreados++;
                else carga.RegistrosActualizados++;
                if (carga.Entidad == "Producto")
                {
                    productosPorSku[Normalizar(Valor(filaResumen.Datos, "Sku"))] = productoProcesado!;
                    fila.EntidadId = productoProcesado!.Id;
                }
                else
                {
                    clientesPorClave[ClaveCliente(clienteProcesado!)] = clienteProcesado!;
                    fila.EntidadId = clienteProcesado!.Id;
                }
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                foreach (var entry in _context.ChangeTracker.Entries()
                    .Where(x => x.Entity is Producto or Cliente or Auditoria)
                    .ToList())
                {
                    entry.State = EntityState.Detached;
                }

                fila.Estado = "Pendiente";
                fila.ErrorJson = JsonSerializer.Serialize(
                    new[] { new ImportacionErrorViewModel { Campo = string.Empty, Mensaje = "No se pudo guardar por un conflicto con otro registro. Revisa la llave única y vuelve a corregir la fila." } },
                    JsonOptions);
                carga.RegistrosConError++;
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException)
            {
                fila.Estado = "Pendiente";
                fila.ErrorJson = JsonSerializer.Serialize(
                    new[] { new ImportacionErrorViewModel { Campo = string.Empty, Mensaje = ex.Message } },
                    JsonOptions);
                carga.RegistrosConError++;
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return await ObtenerResumenAsync(id, usuario, cancellationToken);
    }

    public async Task<IReadOnlyList<ImportacionResumenViewModel>> ObtenerHistorialAsync(
        string usuario,
        CancellationToken cancellationToken)
    {
        var cargas = await _context.Importaciones
            .Where(x => x.Usuario == usuario)
            .OrderByDescending(x => x.FechaCreacion)
            .Take(100)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var ids = cargas.Select(x => x.Id).ToList();
        var estadisticas = await _context.ImportacionFilas
            .Where(x => ids.Contains(x.ImportacionCargaId))
            .GroupBy(x => x.ImportacionCargaId)
            .Select(grupo => new
            {
                ImportacionId = grupo.Key,
                Total = grupo.Count(),
                Errores = grupo.Count(x => x.Estado != "Procesado" && x.ErrorJson != null)
            })
            .ToDictionaryAsync(x => x.ImportacionId, cancellationToken);

        var resultado = new List<ImportacionResumenViewModel>();
        foreach (var carga in cargas)
        {
            estadisticas.TryGetValue(carga.Id, out var estadistica);
            resultado.Add(new ImportacionResumenViewModel
            {
                Id = carga.Id,
                Entidad = carga.Entidad,
                NombreArchivo = carga.NombreArchivo,
                FechaCreacion = carga.FechaCreacion,
                Nuevos = carga.RegistrosCreados,
                Actualizaciones = carga.RegistrosActualizados,
                Errores = estadistica?.Errores ?? 0,
                Procesados = carga.RegistrosCreados + carga.RegistrosActualizados,
                TienePendientesValidos = estadistica is not null
                    && estadistica.Total > carga.RegistrosCreados + carga.RegistrosActualizados + estadistica.Errores
            });
        }

        return resultado;
    }

    private async Task<Dictionary<int, (List<ImportacionErrorViewModel> Errores, string Operacion, Dictionary<string, string> Datos)>>
        ValidarFilasAsync(
            string entidad,
            string mapeoJson,
            IReadOnlyList<ImportacionFila> filas,
            CancellationToken cancellationToken)
    {
        var mapeo = DeserializarDiccionario(mapeoJson);
        var datosFilas = filas.ToDictionary(
            x => x.Id,
            x => DeserializarDatosFila(x, mapeo));
        var salida = new Dictionary<int, (List<ImportacionErrorViewModel>, string, Dictionary<string, string>)>();
        if (entidad == "Producto")
        {
            var productos = await _context.Productos.AsNoTracking().ToListAsync(cancellationToken);
            var familias = await _context.FamiliasProducto.AsNoTracking().ToListAsync(cancellationToken);
            var subfamilias = await _context.SubfamiliasProducto.AsNoTracking().ToListAsync(cancellationToken);
            var productosAgrupados = productos.GroupBy(x => Normalizar(x.CodigoCatalogo), StringComparer.Ordinal).ToList();
            var porSku = productosAgrupados.ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
            var skusAmbiguos = productosAgrupados.Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
            var conteo = datosFilas.Values
                .Select(x => Valor(x, "Sku"))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .GroupBy(Normalizar, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.Count(), StringComparer.Ordinal);
            foreach (var fila in filas)
            {
                var datos = datosFilas[fila.Id];
                var sku = Normalizar(Valor(datos, "Sku"));
                porSku.TryGetValue(sku, out var existente);
                var errores = ValidarProducto(datos, familias, subfamilias, existente is null);
                if (!string.IsNullOrWhiteSpace(sku) && conteo.GetValueOrDefault(sku) > 1)
                    errores.Add(Error("Sku", "El archivo contiene más de una fila con este SKU."));
                if (skusAmbiguos.Contains(sku))
                    errores.Add(Error("Sku", "Hay más de un producto existente con este SKU ignorando mayúsculas y acentos."));
                salida[fila.Id] = (errores, existente is null ? "Nuevo" : "Actualizar", datos);
            }
        }
        else
        {
            var clientes = await _context.Clientes.AsNoTracking().ToListAsync(cancellationToken);
            var clientesSap = clientes
                .Where(x => !string.IsNullOrWhiteSpace(x.CodigoSap))
                .GroupBy(x => Normalizar(x.CodigoSap!), StringComparer.Ordinal)
                .ToList();
            var porSap = clientesSap.ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
            var sapAmbiguos = clientesSap.Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
            var clavesClienteAmbiguas = clientes
                .GroupBy(ClaveCliente, StringComparer.Ordinal)
                .Where(x => x.Count() > 1)
                .Select(x => x.Key)
                .ToHashSet(StringComparer.Ordinal);
            var conteo = datosFilas.Values
                .Where(x => !string.IsNullOrWhiteSpace(Valor(x, "Nombre")) && TryCategoria(Valor(x, "Categoria"), out _))
                .Select(ClaveCliente)
                .GroupBy(x => x, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.Count(), StringComparer.Ordinal);
            foreach (var fila in filas)
            {
                var datos = datosFilas[fila.Id];
                var codigoSap = Normalizar(Valor(datos, "CodigoSap"));
                var clave = ClaveCliente(datos);
                var existente = !string.IsNullOrWhiteSpace(codigoSap)
                    ? porSap.GetValueOrDefault(codigoSap)
                    : clientes.FirstOrDefault(x => ClaveCliente(x) == clave);
                var errores = ValidarCliente(datos, existente is null);
                if (conteo.GetValueOrDefault(clave) > 1)
                    errores.Add(Error("CodigoSap", "El archivo contiene más de una fila para la misma llave de cliente."));
                if (!string.IsNullOrWhiteSpace(codigoSap) && sapAmbiguos.Contains(codigoSap))
                    errores.Add(Error("CodigoSap", "Hay más de un cliente existente con este código SAP ignorando mayúsculas y acentos."));
                if (string.IsNullOrWhiteSpace(codigoSap) && clavesClienteAmbiguas.Contains(clave))
                    errores.Add(Error("Nombre", "Hay más de un cliente existente con la misma categoría, nombre y dirección."));
                salida[fila.Id] = (errores, existente is null ? "Nuevo" : "Actualizar", datos);
            }
        }

        return salida;
    }

    private List<ImportacionErrorViewModel> ValidarProducto(
        Dictionary<string, string> datos,
        IReadOnlyList<FamiliaProducto> familias,
        IReadOnlyList<SubfamiliaProducto> subfamilias,
        bool nuevo)
    {
        var errores = new List<ImportacionErrorViewModel>();
        Requerido(datos, "Sku", "SKU", errores, 50);
        Requerido(datos, "Descripcion", "Descripción", errores, 500, requerido: nuevo);
        Requerido(datos, "Unidad", "Unidad", errores, 20, requerido: nuevo);
        Requerido(datos, "Familia", "Familia", errores, 120, requerido: nuevo || !string.IsNullOrWhiteSpace(Valor(datos, "Subfamilia")));
        Requerido(datos, "Subfamilia", "Subfamilia", errores, 160, requerido: nuevo || !string.IsNullOrWhiteSpace(Valor(datos, "Familia")));
        Requerido(datos, "Clasificacion", "Clasificación", errores, 100, requerido: nuevo);
        Decimal(datos, "PrecioLista", "Precio de lista", errores, requerido: nuevo, max: 999999999999);
        Decimal(datos, "SemanasEntrega", "Semanas de entrega", errores, max: 10000);
        Decimal(datos, "CantidadMinima", "Cantidad mínima", errores, max: 100000000);
        Booleano(datos, "Activo", errores);

        var familia = familias.FirstOrDefault(x => Normalizar(x.Nombre) == Normalizar(Valor(datos, "Familia")));
        if (!string.IsNullOrWhiteSpace(Valor(datos, "Familia")) && familia is null)
            errores.Add(Error("Familia", "La familia indicada no existe en el catálogo."));
        if (!string.IsNullOrWhiteSpace(Valor(datos, "Subfamilia")))
        {
            var encontrada = subfamilias.Any(x => Normalizar(x.Nombre) == Normalizar(Valor(datos, "Subfamilia"))
                && (familia is null || x.FamiliaProductoId == familia.Id));
            if (!encontrada)
                errores.Add(Error("Subfamilia", familia is null
                    ? "La subfamilia no existe en el catálogo."
                    : "La subfamilia no existe dentro de la familia seleccionada."));
        }

        return errores;
    }

    private static List<ImportacionErrorViewModel> ValidarCliente(Dictionary<string, string> datos, bool nuevo)
    {
        var errores = new List<ImportacionErrorViewModel>();
        Requerido(datos, "Nombre", "Nombre", errores, 250, requerido: nuevo);
        Requerido(datos, "Categoria", "Categoría", errores, 30, requerido: nuevo);
        Requerido(datos, "Zona", "Zona", errores, 50, requerido: nuevo);
        Decimal(datos, "FactorGeneral", "Factor general", errores, requerido: nuevo, min: 0, max: 1);
        Decimal(datos, "FactorStreamline", "Factor Streamline", errores, min: 0, max: 1);
        Requerido(datos, "CodigoSap", "Código SAP", errores, 50, requerido: false);
        Requerido(datos, "Direccion", "Dirección", errores, 1000, requerido: false);
        Requerido(datos, "Email", "Correo electrónico", errores, 254, requerido: false);
        Requerido(datos, "Telefono", "Teléfono", errores, 100, requerido: false);
        Requerido(datos, "Apellido", "Contacto / apellido", errores, 150, requerido: false);
        Booleano(datos, "Activo", errores);

        if (!string.IsNullOrWhiteSpace(Valor(datos, "Categoria")) && !TryCategoria(Valor(datos, "Categoria"), out _))
            errores.Add(Error("Categoria", "La categoría debe ser Dealer, SubDealer o ClienteFinal."));
        if (!string.IsNullOrWhiteSpace(Valor(datos, "Zona"))
            && !ZonaCatalogo.Disponibles.Contains(Valor(datos, "Zona"), StringComparer.OrdinalIgnoreCase))
            errores.Add(Error("Zona", "La zona no existe en el catálogo."));
        if (!string.IsNullOrWhiteSpace(Valor(datos, "Email")))
        {
            try { _ = new MailAddress(Valor(datos, "Email")); }
            catch (FormatException) { errores.Add(Error("Email", "El formato del correo electrónico no es válido.")); }
        }

        return errores;
    }

    private static Producto ProcesarProducto(
        Dictionary<string, string> datos,
        Producto? producto,
        IReadOnlyList<FamiliaProducto> familias,
        IReadOnlyList<SubfamiliaProducto> subfamilias)
    {
        var sku = Valor(datos, "Sku").Trim();
        var nuevo = producto is null;
        producto ??= new Producto { FechaCreacion = DateTime.UtcNow };
        var nombreFamilia = Valor(datos, "Familia");
        var nombreSubfamilia = Valor(datos, "Subfamilia");
        if (nombreFamilia.Length > 0 && nombreSubfamilia.Length > 0)
        {
            var familia = familias.First(x => Normalizar(x.Nombre) == Normalizar(nombreFamilia));
            producto.SubfamiliaProductoId = subfamilias.First(x =>
                x.FamiliaProductoId == familia.Id && Normalizar(x.Nombre) == Normalizar(nombreSubfamilia)).Id;
        }

        producto.CodigoCatalogo = sku;
        producto.Codigo = sku;
        producto.Descripcion = ObtenerValor(datos, "Descripcion", producto.Descripcion, nuevo).Trim();
        producto.Nombre = producto.Descripcion;
        producto.Unidad = ObtenerValor(datos, "Unidad", producto.Unidad, nuevo).Trim();
        producto.Calibre = Opcional(datos, "Calibre", producto.Calibre, nuevo);
        producto.Caudal = Opcional(datos, "Caudal", producto.Caudal, nuevo);
        producto.Espaciamiento = Opcional(datos, "Espaciamiento", producto.Espaciamiento, nuevo);
        producto.Clasificacion = ObtenerValor(datos, "Clasificacion", producto.Clasificacion, nuevo).Trim();
        producto.SemanasEntrega = DecimalValue(datos, "SemanasEntrega", producto.SemanasEntrega, nuevo);
        producto.CantidadMinima = DecimalValue(datos, "CantidadMinima", producto.CantidadMinima, nuevo);
        producto.CantidadMinimaTexto = Opcional(datos, "CantidadMinimaTexto", producto.CantidadMinimaTexto, nuevo);
        producto.PrecioLista = DecimalValue(datos, "PrecioLista", producto.PrecioLista, nuevo) ?? 0;
        producto.Activo = BoolValue(datos, "Activo", producto.Activo, nuevo, defaultValue: true);
        producto.FechaModificacion = DateTime.UtcNow;
        return producto;
    }

    private static Cliente ProcesarCliente(Dictionary<string, string> datos, Cliente? cliente)
    {
        var codigoSap = NullableValue(datos, "CodigoSap");
        var nuevo = cliente is null;
        var categoria = string.IsNullOrWhiteSpace(Valor(datos, "Categoria"))
            ? cliente?.Categoria ?? throw new InvalidDataException("La categoría es obligatoria para crear un cliente.")
            : ParseCategoria(Valor(datos, "Categoria"));
        cliente ??= new Cliente
        {
            FechaCreacion = DateTime.UtcNow,
            ClaveImportacion = string.IsNullOrWhiteSpace(codigoSap) ? ClaveCliente(datos) : "SAP:" + Normalizar(codigoSap)
        };

        cliente.CodigoSap = ObtenerValor(datos, "CodigoSap", cliente.CodigoSap ?? string.Empty, nuevo).Trim() is { Length: > 0 } sap ? sap : null;
        cliente.Categoria = categoria;
        cliente.Nombre = ObtenerValor(datos, "Nombre", cliente.Nombre, nuevo).Trim();
        var zona = Valor(datos, "Zona");
        cliente.Zona = zona.Length == 0 && !nuevo
            ? cliente.Zona
            : ZonaCatalogo.Disponibles.First(x => string.Equals(x, zona, StringComparison.OrdinalIgnoreCase));
        cliente.FactorGeneral = DecimalValue(datos, "FactorGeneral", cliente.FactorGeneral, nuevo);
        cliente.FactorStreamline = DecimalValue(datos, "FactorStreamline", cliente.FactorStreamline, nuevo);
        cliente.Direccion = Opcional(datos, "Direccion", cliente.Direccion, nuevo);
        cliente.Email = ObtenerValor(datos, "Email", cliente.Email, nuevo).Trim();
        cliente.Telefono = ObtenerValor(datos, "Telefono", cliente.Telefono, nuevo).Trim();
        cliente.Apellido = ObtenerValor(datos, "Apellido", cliente.Apellido, nuevo).Trim();
        cliente.Activo = BoolValue(datos, "Activo", cliente.Activo, nuevo, defaultValue: true);
        cliente.FechaModificacion = DateTime.UtcNow;
        return cliente;
    }

    private async Task<ImportacionCarga?> ObtenerCargaAsync(int id, string usuario, CancellationToken cancellationToken)
    {
        return await _context.Importaciones
            .FirstOrDefaultAsync(x => x.Id == id && x.Usuario == usuario, cancellationToken);
    }

    private Dictionary<string, string> SugerirMapeo(string entidad, IReadOnlyList<string> columnas)
    {
        var campos = ObtenerCampos(entidad);
        return columnas
            .Select(columna => new { Columna = columna, Campo = SugerirCampo(entidad, columna, campos) })
            .Where(x => !string.IsNullOrEmpty(x.Campo))
            .GroupBy(x => x.Campo!, StringComparer.Ordinal)
            .SelectMany(grupo => grupo.Take(1))
            .ToDictionary(x => x.Columna, x => x.Campo!, StringComparer.Ordinal);
    }

    private static string? SugerirCampo(
        string entidad,
        string columna,
        IReadOnlyList<ImportacionCampoViewModel> campos)
    {
        var encabezado = Normalizar(columna);

        var coincidenciaExacta = campos.FirstOrDefault(campo =>
            Normalizar(campo.Id) == encabezado
            || Normalizar(campo.Nombre) == encabezado);
        if (coincidenciaExacta is not null)
        {
            return coincidenciaExacta.Id;
        }

        var sinonimos = entidad == "Producto"
            ? new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["Sku"] = ["SKU", "Product Code", "Item Number", "Item No", "Part Number", "Código", "Codigo"],
                ["Descripcion"] = ["Description", "Product Description", "Item Description", "Descripción"],
                ["Unidad"] = ["Unit", "UOM", "Unidad"],
                ["Familia"] = ["Family", "Product Family", "Category", "Familia"],
                ["Subfamilia"] = ["Subfamily", "Product Subfamily", "Sub Category", "Subfamilia"],
                ["Clasificacion"] = ["Classification", "Class", "Clasificación"],
                ["PrecioLista"] = ["Price", "List Price", "Unit Price", "Precio", "Precio Lista"],
                ["SemanasEntrega"] = ["Lead Time", "Leadtime", "Delivery Weeks", "Semanas de entrega"],
                ["CantidadMinima"] = ["Minimum Quantity", "MOQ", "Cantidad mínima"],
                ["Calibre"] = ["Gauge", "Calibre"],
                ["Caudal"] = ["Flow", "Flow Rate", "Caudal"],
                ["Espaciamiento"] = ["Spacing", "Espaciamiento"]
            }
            : new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["Nombre"] = ["Name", "Customer", "Customer Name", "Company", "Nombre"],
                ["Categoria"] = ["Category", "Customer Type", "Tipo", "Categoría"],
                ["Zona"] = ["Zone", "Region", "Zona"],
                ["CodigoSap"] = ["SAP", "SAP Code", "Customer Code", "Código SAP"],
                ["FactorGeneral"] = ["General Factor", "Factor", "Discount Factor", "Factor general"],
                ["FactorStreamline"] = ["Streamline Factor", "Factor Streamline"],
                ["Direccion"] = ["Address", "Dirección"],
                ["Email"] = ["Email", "E-mail", "Correo"],
                ["Telefono"] = ["Phone", "Telephone", "Teléfono"],
                ["Apellido"] = ["Contact", "Contact Name", "Contacto"],
                ["Activo"] = ["Active", "Status", "Activo"]
            };

        foreach (var (field, values) in sinonimos)
        {
            if (values.Any(x => Normalizar(x) == encabezado)
                && campos.Any(x => x.Id == field))
            {
                return field;
            }
        }

        return null;
    }

    private static string Valor(IReadOnlyDictionary<string, string> datos, string campo)
    {
        return datos.GetValueOrDefault(campo, string.Empty).Trim();
    }

    private static string ObtenerValor(
        IReadOnlyDictionary<string, string> datos,
        string campo,
        string actual,
        bool nuevo)
    {
        var valor = Valor(datos, campo);
        return valor.Length > 0 || nuevo ? valor : actual;
    }

    private static string? Opcional(
        IReadOnlyDictionary<string, string> datos,
        string campo,
        string? actual,
        bool nuevo)
    {
        var valor = Valor(datos, campo);
        return valor.Length > 0 ? valor : nuevo ? null : actual;
    }

    private static string? NullableValue(IReadOnlyDictionary<string, string> datos, string campo)
    {
        var valor = Valor(datos, campo);
        return valor.Length == 0 ? null : valor;
    }

    private static decimal? DecimalValue(
        IReadOnlyDictionary<string, string> datos,
        string campo,
        decimal? actual,
        bool nuevo)
    {
        var value = Valor(datos, campo);
        if (value.Length == 0) return nuevo ? null : actual;
        return TryDecimal(value, out var parsed) ? parsed : actual;
    }

    private static bool BoolValue(
        IReadOnlyDictionary<string, string> datos,
        string campo,
        bool actual,
        bool nuevo,
        bool defaultValue)
    {
        var value = Valor(datos, campo);
        if (value.Length == 0) return nuevo ? defaultValue : actual;
        return TryBoolean(value, out var parsed) ? parsed : actual;
    }

    private static void Requerido(
        IReadOnlyDictionary<string, string> datos,
        string campo,
        string etiqueta,
        ICollection<ImportacionErrorViewModel> errores,
        int maximo,
        bool requerido = true)
    {
        var valor = Valor(datos, campo);
        if (requerido && valor.Length == 0)
            errores.Add(Error(campo, $"{etiqueta} es obligatorio."));
        if (valor.Length > maximo)
            errores.Add(Error(campo, $"{etiqueta} no puede superar {maximo} caracteres."));
    }

    private static void Decimal(
        IReadOnlyDictionary<string, string> datos,
        string campo,
        string etiqueta,
        ICollection<ImportacionErrorViewModel> errores,
        bool requerido = false,
        decimal? min = 0,
        decimal? max = null)
    {
        var valor = Valor(datos, campo);
        if (valor.Length == 0)
        {
            if (requerido) errores.Add(Error(campo, $"{etiqueta} es obligatorio."));
            return;
        }

        if (!TryDecimal(valor, out var numero))
        {
            errores.Add(Error(campo, $"{etiqueta} debe ser un número válido."));
            return;
        }

        if ((min is not null && numero < min) || (max is not null && numero > max))
            errores.Add(Error(campo, $"{etiqueta} debe estar entre {min} y {max}."));
    }

    private static void Booleano(IReadOnlyDictionary<string, string> datos, string campo, ICollection<ImportacionErrorViewModel> errores)
    {
        var valor = Valor(datos, campo);
        if (valor.Length > 0 && !TryBoolean(valor, out _))
            errores.Add(Error(campo, "El valor debe ser Sí/No o verdadero/falso."));
    }

    private static bool TryDecimal(string valor, out decimal resultado)
    {
        var texto = valor.Trim();
        var porcentaje = texto.EndsWith('%');
        if (porcentaje)
        {
            texto = texto[..^1].Trim();
        }
        texto = new string(texto
            .Where(x => CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.CurrencySymbol)
            .ToArray())
            .Trim();

        var estilos = NumberStyles.Currency;
        var tieneComa = texto.Contains(',');
        var tienePunto = texto.Contains('.');
        var culturas = tieneComa && tienePunto
            ? new[]
            {
                texto.LastIndexOf(',') > texto.LastIndexOf('.')
                    ? CultureInfo.GetCultureInfo("es-ES")
                    : CultureInfo.GetCultureInfo("en-US")
            }
            : tieneComa
                && texto.LastIndexOf(',') == texto.Length - 4
                && !texto.StartsWith("0,", StringComparison.Ordinal)
                ? new[] { CultureInfo.InvariantCulture }
                : tieneComa
                    ? new[] { CultureInfo.GetCultureInfo("es-ES") }
                    : new[] { CultureInfo.InvariantCulture };
        var culturasFallback = new[]
        {
            CultureInfo.GetCultureInfo("en-US"),
            CultureInfo.GetCultureInfo("es-MX"),
            CultureInfo.GetCultureInfo("es-ES"),
            CultureInfo.CurrentCulture
        };
        foreach (var cultura in culturas.Concat(culturasFallback).Distinct())
        {
            if (decimal.TryParse(texto, estilos, cultura, out resultado))
            {
                if (porcentaje)
                {
                    resultado /= 100;
                }

                return true;
            }
        }

        resultado = 0;
        return false;
    }

    private static bool TryBoolean(string valor, out bool resultado)
    {
        switch (Normalizar(valor))
        {
            case "TRUE":
            case "SI":
            case "YES":
            case "ACTIVO":
            case "1":
                resultado = true;
                return true;
            case "FALSE":
            case "NO":
            case "INACTIVO":
            case "0":
                resultado = false;
                return true;
            default:
                resultado = false;
                return false;
        }
    }

    private static bool TryCategoria(string valor, out CategoriaCliente categoria)
    {
        switch (Normalizar(valor))
        {
            case "DEALER":
            case "DISTRIBUIDOR":
                categoria = CategoriaCliente.Dealer;
                return true;
            case "SUBDEALER":
            case "SUB DEALER":
            case "SUB DISTRIBUIDOR":
                categoria = CategoriaCliente.SubDealer;
                return true;
            case "CLIENTEFINAL":
            case "CLIENTE FINAL":
            case "END USER":
                categoria = CategoriaCliente.ClienteFinal;
                return true;
            default:
                categoria = default;
                return false;
        }
    }

    private static CategoriaCliente ParseCategoria(string valor)
    {
        return TryCategoria(valor, out var categoria)
            ? categoria
            : throw new InvalidDataException("La categoría de cliente no es válida.");
    }

    private static string ClaveCliente(IReadOnlyDictionary<string, string> datos)
    {
        var sap = Valor(datos, "CodigoSap");
        return !string.IsNullOrWhiteSpace(sap)
            ? "SAP:" + Normalizar(sap)
            : ClaveCliente(
                TryCategoria(Valor(datos, "Categoria"), out var categoria) ? categoria : (CategoriaCliente?)null,
                Valor(datos, "Nombre"),
                Valor(datos, "Direccion"));
    }

    private static string ClaveCliente(Cliente cliente)
    {
        return ClaveCliente(cliente.Categoria, cliente.Nombre, cliente.Direccion ?? string.Empty);
    }

    private static string ClaveCliente(CategoriaCliente? categoria, string nombre, string direccion)
    {
        var identidad = string.Join("|", categoria?.ToString() ?? string.Empty, Normalizar(nombre), Normalizar(direccion));
        return "SIN-SAP:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identidad)));
    }

    private static string Normalizar(string valor)
    {
        var normalizado = valor.Trim().Normalize(NormalizationForm.FormD);
        var sinAcentos = new string(normalizado
            .Where(x => CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark)
            .ToArray());
        return string.Join(" ", sinAcentos.ToUpperInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static ImportacionErrorViewModel Error(string campo, string mensaje)
    {
        return new ImportacionErrorViewModel { Campo = campo, Mensaje = mensaje };
    }

    private static ImportacionCampoViewModel Campo(string id, string nombre, string tipo, bool obligatorio = false)
    {
        return new ImportacionCampoViewModel { Id = id, Nombre = nombre, Tipo = tipo, Obligatorio = obligatorio };
    }

    private static List<string> DeserializarLista(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    private static Dictionary<string, string> DeserializarDiccionario(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new(StringComparer.Ordinal);
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions)
                ?? new(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new(StringComparer.Ordinal);
        }
    }

    private static List<ImportacionErrorViewModel>? DeserializarErrores(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<List<ImportacionErrorViewModel>>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Dictionary<string, string> DeserializarDatosFila(
        ImportacionFila fila,
        IReadOnlyDictionary<string, string> mapeo)
    {
        var datos = DeserializarDiccionario(fila.DatosJson);
        if (datos.Count > 0)
        {
            return datos;
        }

        var origen = DeserializarDiccionario(fila.DatosOrigenJson);
        if (origen.Count == 0 || mapeo.Count == 0)
        {
            return new(StringComparer.Ordinal);
        }

        return mapeo
            .GroupBy(x => x.Value, StringComparer.Ordinal)
            .ToDictionary(
                grupo => grupo.Key,
                grupo => origen.GetValueOrDefault(grupo.First().Key, string.Empty),
                StringComparer.Ordinal);
    }
}
