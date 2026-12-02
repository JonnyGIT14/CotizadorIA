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
- [ ] Integración IA

---

## Pruebas automatizadas

Ejecuta las pruebas unitarias desde la raíz del repositorio con:

```powershell
dotnet test tests\CotizadorIA.Tests\CotizadorIA.Tests.csproj --configuration Release
```

La suite cubre el hash y la verificación de contraseñas, además de reglas de cálculo de cotizaciones.

---

## Flujo de cotizaciones

Los ejecutivos comerciales consultan sus propias cotizaciones; gerentes comerciales y administradores pueden consultar todas. El flujo es **Borrador → Pendiente de aprobación → Aprobada o Rechazada**; las aprobadas pueden marcarse como **Enviada** y luego **Aceptada**. Las cotizaciones no aceptadas pueden cancelarse conforme a los permisos del usuario.

---

## Autor

Jonathan Beltran

IT Support Analyst | Orbia Netafim