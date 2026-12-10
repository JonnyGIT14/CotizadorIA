# CotizadorIA

## Descripción

Sistema web para la gestión de cotizaciones desarrollado con ASP.NET Core MVC, Entity Framework Core y PostgreSQL.

El objetivo del sistema es facilitar la creación y administración de cotizaciones, así como integrar funcionalidades de inteligencia artificial para asistir en la selección de materiales y estimación de requerimientos.

---

## Tecnologías Utilizadas

- C#
- ASP.NET Core MVC
- Entity Framework Core
- PostgreSQL
- Visual Studio Code
- Git y GitHub

---

## Arquitectura

El proyecto sigue el patrón MVC (Model - View - Controller).

### Model

Contiene las entidades del sistema.

Ejemplos:

- Producto
- Cliente
- Cotizacion

### View

Contiene las interfaces de usuario.

### Controller

Gestiona la lógica de negocio y la comunicación entre modelos y vistas.

---

## Base de Datos

Motor:

- PostgreSQL

ORM:

- Entity Framework Core

Metodología:

- Code First

Las tablas son generadas mediante migraciones.

---

## Catálogo de cultivos

Las migraciones sincronizan el catálogo con las 93 filas de `Libro2.xlsx`, usando las columnas **Cultivo** y **Crop Group Desc**; los códigos de **Crop Group** no definen grupos distintos. Los cultivos que no aparecen en el archivo y los grupos que queden sin cultivos se eliminan. Los IDs internos de `GruposCultivo` se renumeran desde 1 y las relaciones con cultivos se conservan. Los administradores pueden consultar y mantener el catálogo desde **Cultivos**; al crear una cotización, se selecciona el cultivo junto con su grupo.

Para aplicar los cambios en la base de datos configurada, ejecuta `dotnet ef database update`. La sincronización elimina cultivos que no estén en el Excel y la renumeración no se puede revertir; respalda la base de datos antes de ejecutarla.

---

## Estructura del Proyecto

```text
CotizadorIA/
│
├── Controllers/
├── Models/
├── Views/
├── Data/
├── wwwroot/
├── Migrations/
├── appsettings.json
└── Program.cs

# CotizadorIA

## Descripción

CotizadorIA es una aplicación web desarrollada con ASP.NET Core MVC, Entity Framework Core y PostgreSQL.

Su propósito es facilitar la administración de productos, clientes y cotizaciones, además de integrar funcionalidades de inteligencia artificial para brindar recomendaciones automáticas durante la elaboración de cotizaciones.

---

## Objetivos

- Gestionar productos.
- Administrar clientes.
- Generar cotizaciones.
- Asignar una zona al cliente (inicialmente Norte, Sur o Centro) y consultar cotizaciones en una tabla por producto con filtros por usuario, SKU, cultivo, cliente, zona y fecha, con exportación a Excel de todos los resultados filtrados.
- Almacenar información en una base de datos PostgreSQL.
- Integrar asistencia basada en IA para recomendaciones de materiales.

---

## Tecnologías Utilizadas

### Backend

- C#
- ASP.NET Core MVC
- Entity Framework Core

### Base de Datos

- PostgreSQL

### Herramientas

- Visual Studio Code
- Git
- GitHub

---

## Arquitectura

El proyecto utiliza el patrón MVC.

### Model

Representa los datos del sistema.

Ejemplos:

- Producto
- Cliente
- Cotizacion

### View

Interfaz visual para el usuario.

### Controller

Gestiona la lógica de negocio y comunicación entre vistas y modelos.

---

## Estructura del Proyecto

```text
CotizadorIA
│
├── Controllers
├── Models
├── Views
├── Data
├── Migrations
├── docs
├── wwwroot
├── appsettings.json
└── Program.cs
```

---

## Estado Actual

### Configuración Inicial

- [x] Proyecto ASP.NET Core MVC creado
- [x] Repositorio Git inicializado
- [x] PostgreSQL instalado
- [x] Configuración de Entity Framework Core
- [x] Primera migración creada

### Desarrollo

- [ ] CRUD Productos
- [ ] CRUD Clientes
- [ ] Gestión de Cotizaciones
- [x] Asistente local de análisis y chat contextual de cotizaciones

---

## Pruebas automatizadas

Ejecuta las pruebas unitarias desde la raíz del repositorio con:

```powershell
dotnet test tests\CotizadorIA.Tests\CotizadorIA.Tests.csproj --configuration Release
```

La suite cubre el hash y la verificación de contraseñas, además de reglas de cálculo de cotizaciones.

---

## Configuración local y trabajo entre equipos

Cada equipo necesita su propia instalación de .NET y PostgreSQL, su base de datos
y sus credenciales. `appsettings.json` y `appsettings.Development.json` contienen
valores predeterminados compartidos; no guardes contraseñas ni ajustes específicos
de un equipo en ellos. El perfil de desarrollo carga User Secrets, que se guardan
fuera del repositorio y no se comparten por Git. No están cifrados.

Desde PowerShell, en la raíz del proyecto, configura la conexión local sin escribir
la contraseña en el comando:

```powershell
$segura = Read-Host 'Contraseña de PostgreSQL' -AsSecureString
$conexion = [System.Data.Common.DbConnectionStringBuilder]::new()
$conexion['Host'] = 'localhost'
$conexion['Port'] = '5432'
$conexion['Database'] = 'CotizadorDB'
$conexion['Username'] = 'postgres'
$conexion['Password'] = [System.Net.NetworkCredential]::new('', $segura).Password
@{ 'ConnectionStrings:DefaultConnection' = $conexion.get_ConnectionString() } |
    ConvertTo-Json -Compress | dotnet user-secrets set
Remove-Variable segura, conexion
```

Adapta el host, puerto, base de datos y usuario a cada equipo. Los ajustes locales
de Ollama también se pueden guardar con `dotnet user-secrets set 'Ollama:Model' 'nombre-del-modelo'`
o `dotnet user-secrets set 'Ollama:BaseUrl' 'http://localhost:11434'`.
Las variables de entorno pueden sobrescribir estos valores.

`bin` y `obj` son generados y no deben versionarse. Al recibir el cambio que deja
de seguirlos, Git puede eliminarlos en otros equipos: antes de actualizar, revisa
su estado y guarda fuera del repositorio cualquier contenido local que necesites.
Resuelve los cambios locales y la divergencia de ramas antes de hacer pull, y
después ejecuta `dotnet build` para regenerarlos.

Los respaldos comunes y las carpetas `backup` y `backups` están ignorados. Los
archivos SQL fuera de esas carpetas no se ignoran para permitir scripts del proyecto:
mantén los respaldos SQL allí o fuera del repositorio. Revisa siempre `git status`
antes de agregar archivos; `.gitignore` no protege secretos ya versionados ni
elimina contenido del historial.

---

## Flujo de cotizaciones

Los administradores, Customer Services, gerentes comerciales y ejecutivos comerciales pueden crear cotizaciones, consultar el histórico de todos los usuarios, ver detalles, filtrar y exportar a Excel. Customer Services, gerentes y ejecutivos solo tienen disponibles **Inicio** y **Cotizaciones**; las secciones de clientes, productos, cultivos y usuarios son exclusivas de los administradores. Las cotizaciones no requieren aprobación y se consideran aceptadas al crearlas.

---

## Navegación contextual

Los enlaces y formularios conservan la pantalla de origen mediante una URL de retorno local. Al volver o completar una operación, se restaura esa pantalla con sus filtros, búsqueda y paginación; si no hay un origen válido, se usa la página principal del módulo. Los flujos de importación mantienen su paso actual y no aceptan destinos externos.

---

## Asistente local de cotizaciones con Ollama

La funcionalidad de análisis y chat utiliza Ollama localmente, sin una API pagada ni envío de información a terceros.

En **Inicio**, el asistente comercial interpreta solicitudes para consultar precios
de lista de productos activos o iniciar una cotización asistida. Las consultas de
precios utilizan el catálogo de la base de datos; no se generan precios con IA.
Los cuatro roles que pueden cotizar pueden usar estas funciones. Las ventas, los
pedidos y las existencias no están disponibles en este sistema.

La cotización asistida solicita cliente, productos del catálogo, cantidades y datos
comerciales mediante un formulario por pasos; no interpreta los datos de cada paso
en lenguaje natural. Las condiciones de pago pueden anotarse en observaciones.
La vista previa usa el cálculo habitual y no guarda la cotización hasta
la confirmación. Si los datos o precios cambian, o la revisión caduca tras 15 minutos,
se solicita revisar nuevamente. La cotización convencional sigue disponible para
productos de terceros. Esta función no requiere migraciones ni cambios en credenciales.
El asistente muestra un aviso cuando Ollama no responde; se puede abrir directamente
la cotización asistida sin Ollama.

### Requisitos

1. Instalar Ollama en la máquina donde se ejecuta el sistema.
2. Descargar el modelo configurado:

```powershell
ollama pull qwen3:4b
```

3. Confirmar que Ollama está disponible en `http://localhost:11434`.

La configuración predeterminada está en `Ollama` dentro de `appsettings.json`:

```json
"Ollama": {
  "Enabled": true,
  "BaseUrl": "http://localhost:11434",
  "Model": "qwen3:4b",
  "TimeoutSeconds": 60
}
```

Si Ollama no está disponible, el análisis de cotizaciones usa automáticamente reglas locales de respaldo. El chat muestra un mensaje controlado y no modifica la cotización.

---

## Autor

Jonathan Beltran

IT Support Analyst | Orbia Netafim