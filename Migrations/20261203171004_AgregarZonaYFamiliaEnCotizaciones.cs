using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CotizadorIA.Migrations
{
    /// <inheritdoc />
    public partial class AgregarZonaYFamiliaEnCotizaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FamiliaProducto",
                table: "CotizacionesDetalle",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Zona",
                table: "Cotizaciones",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Zona",
                table: "Clientes",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "CotizacionesDetalle" AS detalle
                SET "FamiliaProducto" = familia."Nombre"
                FROM "Productos" AS producto
                INNER JOIN "SubfamiliasProducto" AS subfamilia
                    ON subfamilia."Id" = producto."SubfamiliaProductoId"
                INNER JOIN "FamiliasProducto" AS familia
                    ON familia."Id" = subfamilia."FamiliaProductoId"
                WHERE detalle."ProductoId" = producto."Id";

                UPDATE "CotizacionesDetalle"
                SET "FamiliaProducto" = 'Producto de terceros'
                WHERE "EsProductoTercero" = TRUE
                    AND "FamiliaProducto" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FamiliaProducto",
                table: "CotizacionesDetalle");

            migrationBuilder.DropColumn(
                name: "Zona",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "Zona",
                table: "Clientes");
        }
    }
}
