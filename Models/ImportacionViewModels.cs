using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class ImportacionCargaViewModel
{
    [Required]
    public string Entidad { get; set; } = string.Empty;

    [Required]
    public IFormFile? Archivo { get; set; }
}

public class ImportacionMapeoViewModel
{
    public int ImportacionId { get; set; }
    public string Entidad { get; set; } = string.Empty;
    public string NombreArchivo { get; set; } = string.Empty;
    public string? NombrePerfil { get; set; }
    public int? PerfilId { get; set; }
    public List<ImportacionColumnaViewModel> Columnas { get; set; } = new();
    public IReadOnlyList<ImportacionPerfil> Perfiles { get; set; } = Array.Empty<ImportacionPerfil>();
    public IReadOnlyList<ImportacionCampoViewModel> Campos { get; set; } = Array.Empty<ImportacionCampoViewModel>();
}

public class ImportacionColumnaViewModel
{
    public string ColumnaExcel { get; set; } = string.Empty;
    public string CampoSistema { get; set; } = string.Empty;
}

public class ImportacionCampoViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Tipo { get; set; } = "text";
    public bool Obligatorio { get; set; }
}

public class ImportacionResumenViewModel
{
    public int Id { get; set; }
    public string Entidad { get; set; } = string.Empty;
    public string NombreArchivo { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public int Nuevos { get; set; }
    public int Actualizaciones { get; set; }
    public int Advertencias { get; set; }
    public int Errores { get; set; }
    public int Procesados { get; set; }
    public bool TienePendientesValidos { get; set; }
    public List<ImportacionFilaViewModel> Filas { get; set; } = new();
}

public class ImportacionFilaViewModel
{
    public int Id { get; set; }
    public int NumeroFila { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string Operacion { get; set; } = string.Empty;
    public Dictionary<string, string> Datos { get; set; } = new();
    public List<ImportacionErrorViewModel> Errores { get; set; } = new();
}

public class ImportacionErrorViewModel
{
    public string Campo { get; set; } = string.Empty;
    public string NombreCampo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
}

public class ImportacionCorreccionViewModel
{
    public int ImportacionId { get; set; }
    public int FilaId { get; set; }
    public int NumeroFila { get; set; }
    public string Entidad { get; set; } = string.Empty;
    public Dictionary<string, string> Datos { get; set; } = new();
    public IReadOnlyList<ImportacionCampoViewModel> Campos { get; set; } = Array.Empty<ImportacionCampoViewModel>();
    public IReadOnlyList<ImportacionErrorViewModel> Errores { get; set; } = Array.Empty<ImportacionErrorViewModel>();
    public bool SoloLectura { get; set; }
}
