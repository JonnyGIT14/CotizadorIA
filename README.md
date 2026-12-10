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

## Interfaz compartida

La navegación conserva las vistas Razor y utiliza una pequeña integración de React y Framer Motion para animar la entrada y mostrar el progreso de navegación. El archivo generado se incluye en el repositorio. Después de modificar `frontend/navigation.jsx` o sus dependencias, ejecuta `npm ci` y `npm run build:ui` para regenerarlo. Las animaciones respetan la preferencia del sistema para reducir el movimiento.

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

El acceso principal al asistente está separado de Inicio y utiliza una vista dedicada
tipo chat desde el menú **Asistente**. Inicio conserva únicamente una tarjeta de
entrada hacia esa funcionalidad. Las solicitudes de cotización abren un formulario
editable por pasos antes de la vista previa.

La configuración predeterminada utiliza Ollama localmente. Si se configura un servidor
remoto o un modelo en la nube, las consultas se envían a ese servicio.

En **Asistente**, el asistente comercial interpreta solicitudes para consultar precios
de lista de productos activos o iniciar una cotización asistida. Las consultas de
precios utilizan el catálogo de la base de datos; no se generan precios con IA.
También puede mostrar el precio de lista más alto entre los productos activos
del catálogo o entre los que coincidan con un SKU o descripción.
Puede consultar y contar cotizaciones por folio o cliente, indicar la más reciente
o antigua por fecha de creación y responder sobre una única cotización mostrada
previamente en la conversación actual. Las listas muestran como máximo cinco
resultados. Los filtros por fecha todavía deben usarse en la tabla de cotizaciones.
Las consultas respetan el acceso existente al historial completo de cotizaciones;
al pedir explícitamente las propias, se filtran por el usuario autenticado.
La interpretación del modelo puede equivocarse, por lo que se deben verificar
los resultados. El asistente puede resolver operaciones aritméticas explícitas
con números y mostrar la fórmula. También puede estimar líneas paralelas a partir
del ancho y separación máxima, suponiendo una línea en cada extremo, o tramos
rectos a partir de la longitud total y la longitud de cada tramo, suponiendo cortes
sin desperdicio adicional. Pide las medidas en metros, centímetros o kilómetros,
muestra los datos y supuestos interpretados y exige confirmación antes de calcular.
Conserva temporalmente hasta seis mensajes del cálculo en el navegador; se borran
al iniciar un chat nuevo, cambiar de tema o completar la estimación. No realiza un
diseño hidráulico ni sustituye la revisión técnica. No ejecuta SQL generado por
la IA ni guarda cambios por sí solo.
Los cuatro roles que pueden cotizar pueden usar estas funciones. Las ventas, los
pedidos y las existencias no están disponibles en este sistema.

Al solicitar una cotización en lenguaje natural, el asistente propone
cliente, cultivo y productos con cantidades en el formulario por pasos. Solo usa
coincidencias únicas del catálogo activo; los datos no reconocidos, ambiguos o sin
cantidad se indican para completarlos manualmente. El usuario debe revisar y
corregir las sugerencias: la IA puede equivocarse. También se puede abrir el
formulario directamente. Las condiciones de pago se anotan en observaciones.
La vista previa usa el cálculo habitual y no guarda la cotización hasta
la confirmación. Si los datos o precios cambian, o la revisión caduca tras 15 minutos,
se solicita revisar nuevamente. La cotización convencional sigue disponible para
productos de terceros. Esta función no requiere migraciones ni cambios en credenciales.
El asistente requiere Ollama y JavaScript. Si Ollama no responde, se muestra un
aviso y se puede abrir directamente el formulario asistido o la cotización manual.

### Requisitos

1. Instalar Ollama en la máquina donde se ejecuta el sistema.
2. Descargar el modelo configurado:

```powershell
ollama pull qwen2.5:3b
```

3. Confirmar que Ollama está disponible en `http://localhost:11434`.

La configuración predeterminada está en `Ollama` dentro de `appsettings.json`:

```json
"Ollama": {
  "Enabled": true,
  "BaseUrl": "http://localhost:11434",
  "Model": "qwen2.5:3b",
  "TimeoutSeconds": 180
}
```

Después de recibir este cambio, descarga el modelo en **cada equipo** y reinicia
la aplicación. El modelo anterior no se elimina automáticamente. Si un equipo
configuró `Ollama:Model` o `Ollama:TimeoutSeconds` en User Secrets o variables
de entorno, esos valores prevalecen sobre los compartidos.

El chat incluye los precios netos unitarios de la cotización guardada para
contestar preguntas de precios; el producto más caro se determina por unidad,
no por el importe total de la línea. Estos datos se envían a la dirección Ollama
configurada, que debe permanecer local cuando la información sea confidencial.
El modelo puede equivocarse, por lo que se deben verificar sus respuestas.

Si Ollama no está disponible, el análisis de cotizaciones usa automáticamente reglas locales de respaldo. El chat muestra un mensaje controlado y no modifica la cotización.

---

## Trabajo pendiente para backend

La interfaz de IA se implementó como experiencia asistida en las vistas del Inicio,
cotización guiada y vista previa. El equipo de backend debe conservar la separación
entre interpretación por IA y cálculos comerciales: el modelo puede sugerir datos,
pero precios, descuentos, totales, permisos y persistencia deben seguir resolviéndose
por código seguro del servidor.

### Integración del asistente

- Endurecer `AsistenteController.Consultar` y `InterpretarCotizacion` contra entradas
  inválidas, respuestas incompletas y fallos parciales de Ollama.
- Validar en el servidor que cliente, cultivo y productos sean activos y pertenezcan
  al catálogo vigente.
- Confirmar que los datos interpretados coincidan con nombres, códigos SAP y SKU
  existentes antes de devolverlos al flujo guiado.
- No permitir que el modelo escriba directamente precio, subtotal, IVA, descuento,
  vigencia económica o datos de persistencia sin validación posterior.
- Mantener antiforgery, autorización por rol y límites de longitud en las solicitudes
  JSON del asistente.
- Definir tiempos de espera consistentes y respuestas 503 controladas para Ollama.
- Registrar errores y resultados sin guardar consultas comerciales completas ni
  datos personales innecesarios.

### Flujo conversacional

- Incorporar resolución de ambigüedades: si existen varios clientes, cultivos o
  productos, el backend debe pedir una identificación exacta y no elegir arbitrariamente.
- Mejorar la extracción de varios datos en un solo mensaje y mantener el campo
  pendiente que recibe `/Asistente/InterpretarCotizacion`.
- Agregar confirmación y trazabilidad de los valores inferidos por el modelo.
- Tratar de forma explícita los datos inválidos, cantidades fuera de rango, fechas
  contradictorias y respuestas sin cambios.
- Revisar si el modelo puede modificar campos sensibles después de una interpretación
  previa y mantener el borrador protegido contra cambios maliciosos.

### Contrato sugerido para respuestas

Las respuestas deben seguir validándose con un esquema definido en backend. Para
cotizaciones, el contrato debe incluir únicamente los campos que el usuario puede
confirmar: cliente, productos, cultivo, vigencia, tipo de cambio, descuento, IVA,
observaciones y proyecto GrowSphere.

Cada dato devuelto debe poder distinguirse entre:

- `confirmado`: coincide exactamente con el catálogo o fue proporcionado por el usuario.
- `inferido`: fue deducido por IA y requiere confirmación.
- `pendiente`: falta información.
- `ambiguo`: existen varias coincidencias.
- `rechazado`: el modelo respondió fuera del esquema o con un dato inválido.

### Búsqueda inteligente de cotizaciones

La intención `buscar_cotizacion` ya existe, pero actualmente sólo dirige al listado
existente. Pendientes de backend:

- Traducir lenguaje natural a filtros estructurados seguros.
- Restringir los filtros por rol y por los datos autorizados del usuario.
- Validar los parámetros antes de consultar PostgreSQL.
- Mostrar filtros aplicados sin aceptar SQL, rutas externas ni operaciones arbitrarias.
- Evitar ejecutar acciones destructivas o modificaciones desde texto libre.

### Pruebas backend pendientes

Agregar pruebas para:

- Respuestas válidas, parciales y vacías de Ollama.
- Timeout, HTTP 503 y reinicio de la conexión.
- Inyección de instrucciones y mensajes fuera del esquema JSON.
- Ambigüedad de clientes, cultivos y productos.
- Cantidades, fechas, vigencias, descuentos y tipos de cambio fuera de rango.
- Compatibilidad de productos, cliente y cultivo con el catálogo activo.
- Expiración de revisiones de cotización y cambios posteriores en catálogo o precios.
- Autorización por rol de todas las acciones del asistente.
- Ausencia de datos de inventario, ventas y pedidos en las respuestas.

### Criterio de aceptación

La integración backend estará lista para la siguiente etapa cuando ninguna respuesta
de IA pueda omitir validaciones, modificar precios o guardar una cotización sin
pasar por las reglas comerciales existentes. La cotización manual debe seguir
funcionando si Ollama no está disponible.

---

## Autor

Jonathan Beltran

IT Support Analyst | Orbia Netafim